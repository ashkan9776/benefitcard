using System.Security.Cryptography;
using BenefitCard.Application.Common;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Users;
using BenefitCard.Domain.Authorization;
using BenefitCard.Domain.Entities;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BenefitCard.Application.Features.Imports;

/// <summary>
/// Excel user import, two-phase:
///   1. Upload → parse + validate every row (dry run). Rows are stored; nothing is created. Returns a preview.
///   2. Confirm → a background job creates/updates users (and memberships when a company was chosen) for valid rows.
/// Re-confirming a job is a no-op (idempotent). Uploading a file identical to one already imported is flagged.
/// </summary>
public sealed class UserImportService(
    IAppDbContext db, IUserImportReader reader, IReportRenderer renderer, IAuditLogger audit, IRequestContext ctx,
    IBackgroundJobScheduler jobs, TimeProvider clock)
{
    public const int MaxRows = 10_000;
    public const long MaxFileBytes = 5 * 1024 * 1024;
    private const int PreviewSize = 200;

    public byte[] Template() => reader.CreateTemplate();

    public async Task<ImportJobDto> UploadAsync(Stream file, string fileName, long length, Guid? companyId, string? roleCode, CancellationToken ct)
    {
        if (length <= 0 || length > MaxFileBytes) throw new AppValidationException("file", "حجم فایل باید کمتر از ۵ مگابایت باشد.");
        if (!fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) throw new AppValidationException("file", "فقط فایل اکسل (xlsx) پذیرفته می‌شود.");

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        // xlsx is a ZIP container: "PK\x03\x04"
        if (bytes.Length < 4 || bytes[0] != 0x50 || bytes[1] != 0x4B || bytes[2] != 0x03 || bytes[3] != 0x04)
            throw new AppValidationException("file", "محتوای فایل اکسل معتبر نیست.");
        var hash = Convert.ToHexString(SHA256.HashData(bytes));

        Role? role = null;
        if (companyId is { } cid)
        {
            if (!await db.Companies.AnyAsync(c => c.Id == cid && c.IsActive, ct)) throw new AppValidationException("companyId", "شرکت یافت نشد یا غیرفعال است.");
            role = await db.Roles.FirstOrDefaultAsync(r => r.Code == (roleCode ?? RoleCodes.Employee) && r.Scope == RoleScope.Company, ct)
                   ?? throw new AppValidationException("roleCode", "نقش نامعتبر است.");
        }

        var sheet = reader.Read(new MemoryStream(bytes), MaxRows);
        var job = new ImportJob
        {
            FileName = Path.GetFileName(fileName), FileHash = hash, Status = ImportJobStatus.Validated,
            CompanyId = companyId, RoleId = role?.Id, CreatedByUserId = ctx.RequireUserId(), CreatedAt = clock.GetUtcNow(),
        };

        // Validation: format, duplicates inside the file, conflicts with existing users.
        var seen = new Dictionary<string, int>();
        var normalized = sheet.Select(r => (Row: r, Mobile: MobileNumber.TryNormalize(r.Mobile, out var m) ? m : null)).ToList();
        var mobiles = normalized.Where(x => x.Mobile != null).Select(x => x.Mobile!).Distinct().ToList();
        var existing = new Dictionary<string, (Guid Id, bool IsActive, bool IsMember)>();
        foreach (var chunk in mobiles.Chunk(1000))
        {
            var found = await db.Users.Where(u => chunk.Contains(u.Mobile))
                .Select(u => new { u.Mobile, u.Id, u.IsActive, IsMember = companyId != null && u.Memberships.Any(m => m.CompanyId == companyId && m.IsActive) })
                .ToListAsync(ct);
            foreach (var f in found) existing[f.Mobile] = (f.Id, f.IsActive, f.IsMember);
        }

        foreach (var (r, mobile) in normalized)
        {
            string? error = null;
            var fullName = r.FullName?.Trim();
            var nationalCode = string.IsNullOrWhiteSpace(r.NationalCode) ? null : MobileNumber.ToAsciiDigits(r.NationalCode.Trim());
            if (mobile is null) error = "شماره موبایل نامعتبر است";
            else if (string.IsNullOrWhiteSpace(fullName) || fullName.Length < 2) error = "نام و نام خانوادگی الزامی است";
            else if (fullName.Length > 150) error = "نام بیش از حد طولانی است";
            else if (nationalCode is not null && !IranianIds.IsValidNationalCode(nationalCode)) error = "کد ملی نامعتبر است";
            else if (seen.TryGetValue(mobile, out var firstRow)) error = $"شماره تکراری (ردیف {firstRow})";
            else if (existing.TryGetValue(mobile, out var ex) && !ex.IsActive) error = "کاربر با این شماره غیرفعال است";

            var status = error is null ? ImportRowStatus.Valid : ImportRowStatus.Invalid;
            if (error is null && existing.TryGetValue(mobile!, out var e2) && (companyId is null || e2.IsMember))
            {
                status = ImportRowStatus.Skipped;
                error = companyId is null ? "کاربر از قبل وجود دارد" : "کاربر از قبل عضو این شرکت است";
            }
            if (mobile is not null && !seen.ContainsKey(mobile)) seen[mobile] = r.RowNumber;

            job.Rows.Add(new ImportJobRow
            {
                RowNumber = r.RowNumber, Mobile = mobile ?? r.Mobile?.Trim(), FullName = fullName, NationalCode = nationalCode,
                EmployeeCode = r.EmployeeCode?.Trim(), Status = status, Error = error,
            });
        }

        job.TotalRows = job.Rows.Count;
        job.ValidRows = job.Rows.Count(r => r.Status == ImportRowStatus.Valid);
        job.InvalidRows = job.Rows.Count(r => r.Status == ImportRowStatus.Invalid);
        job.SkippedCount = job.Rows.Count(r => r.Status == ImportRowStatus.Skipped);
        if (job.TotalRows == 0) throw new AppValidationException("file", "فایل هیچ ردیف داده‌ای ندارد.");

        var duplicateFile = await db.ImportJobs.AnyAsync(j => j.FileHash == hash && j.Status == ImportJobStatus.Completed, ct);
        if (duplicateFile) job.Error = "این فایل قبلاً یک بار وارد شده است.";

        db.ImportJobs.Add(job);
        audit.Add("users.import.validated", "ImportJob", job.Id, companyId, null,
            new { job.FileName, job.TotalRows, job.ValidRows, job.InvalidRows, job.SkippedCount });
        await db.SaveChangesAsync(ct);
        return await GetAsync(job.Id, ct);
    }

    public async Task<ImportJobDto> ConfirmAsync(Guid jobId, CancellationToken ct)
    {
        var job = await db.ImportJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct) ?? throw new NotFoundException("import", jobId);
        // Validated → first run; Failed → manual retry (rows already imported are skipped). Anything else: idempotent no-op.
        if (job.Status is not (ImportJobStatus.Validated or ImportJobStatus.Failed)) return await GetAsync(jobId, ct);
        if (job.ValidRows == 0) throw new ConflictException("NOTHING_TO_IMPORT", "هیچ ردیف معتبری برای ورود وجود ندارد.");

        var retry = job.Status == ImportJobStatus.Failed;
        job.Status = ImportJobStatus.Queued;
        job.Error = null;
        audit.Add(retry ? "users.import.retried" : "users.import.confirmed", "ImportJob", job.Id, job.CompanyId, null, new { job.ValidRows });
        await db.SaveChangesAsync(ct);
        jobs.Enqueue<UserImportJob>(j => j.RunAsync(jobId, CancellationToken.None));
        return await GetAsync(jobId, ct);
    }

    public async Task<ImportJobDto> CancelAsync(Guid jobId, CancellationToken ct)
    {
        var job = await db.ImportJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct) ?? throw new NotFoundException("import", jobId);
        if (job.Status != ImportJobStatus.Validated) throw new ConflictException("NOT_CANCELLABLE", "فقط ورودهای تأییدنشده قابل لغو هستند.");
        job.Status = ImportJobStatus.Cancelled;
        await db.SaveChangesAsync(ct);
        return await GetAsync(jobId, ct);
    }

    public async Task<ImportJobDto> GetAsync(Guid jobId, CancellationToken ct)
    {
        var job = await db.ImportJobs.AsNoTracking().Where(j => j.Id == jobId).Select(j => new
        {
            j,
            CompanyName = db.Companies.Where(c => c.Id == j.CompanyId).Select(c => c.Name).FirstOrDefault(),
            RoleCode = db.Roles.Where(r => r.Id == j.RoleId).Select(r => r.Code).FirstOrDefault(),
        }).FirstOrDefaultAsync(ct) ?? throw new NotFoundException("import", jobId);

        // Preview: problems first, then the rest.
        var preview = await db.ImportJobRows.AsNoTracking().Where(r => r.ImportJobId == jobId)
            .OrderBy(r => r.Status == ImportRowStatus.Invalid || r.Status == ImportRowStatus.Failed ? 0 : 1).ThenBy(r => r.RowNumber)
            .Take(PreviewSize)
            .Select(r => new ImportRowDto(r.RowNumber, r.Mobile, r.FullName, r.NationalCode, r.EmployeeCode, r.Status, r.Error))
            .ToListAsync(ct);
        return ToDto(job.j, job.CompanyName, job.RoleCode, preview);
    }

    public async Task<PagedResult<ImportJobDto>> HistoryAsync(PageQuery q, CancellationToken ct)
    {
        var page = await db.ImportJobs.AsNoTracking().OrderByDescending(j => j.CreatedAt)
            .Select(j => new { j, CompanyName = db.Companies.Where(c => c.Id == j.CompanyId).Select(c => c.Name).FirstOrDefault(), RoleCode = db.Roles.Where(r => r.Id == j.RoleId).Select(r => r.Code).FirstOrDefault() })
            .ToPagedAsync(q, ct);
        return new PagedResult<ImportJobDto>(page.Items.Select(x => ToDto(x.j, x.CompanyName, x.RoleCode, [])).ToList(), page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<ImportResultSummary> SummaryAsync(Guid jobId, CancellationToken ct)
    {
        var job = await db.ImportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, ct) ?? throw new NotFoundException("import", jobId);
        var errors = await db.ImportJobRows.AsNoTracking()
            .Where(r => r.ImportJobId == jobId && (r.Status == ImportRowStatus.Invalid || r.Status == ImportRowStatus.Failed))
            .OrderBy(r => r.RowNumber).Select(r => new ImportRowError(r.RowNumber, r.Error ?? "")).ToListAsync(ct);
        return new ImportResultSummary(job.TotalRows, job.SuccessCount, job.InvalidRows + job.FailedCount, errors);
    }

    public async Task<RenderedFile> ErrorReportAsync(Guid jobId, CancellationToken ct)
    {
        var job = await db.ImportJobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, ct) ?? throw new NotFoundException("import", jobId);
        var rows = await db.ImportJobRows.AsNoTracking().Where(r => r.ImportJobId == jobId && r.Status != ImportRowStatus.Valid && r.Status != ImportRowStatus.Imported)
            .OrderBy(r => r.RowNumber).ToListAsync(ct);
        var doc = new TabularDocument("گزارش خطای ورود کاربران",
            [new("row", "ردیف", ColumnKind.Number), new("mobile", "موبایل"), new("fullName", "نام"), new("nationalCode", "کد ملی"), new("status", "وضعیت"), new("error", "علت")],
            rows.Select(r => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
            {
                ["row"] = r.RowNumber, ["mobile"] = r.Mobile, ["fullName"] = r.FullName, ["nationalCode"] = r.NationalCode,
                ["status"] = r.Status.ToString(), ["error"] = r.Error,
            }).ToList(),
            [new("فایل", job.FileName), new("تاریخ", Jalali.FormatDateTime(job.CreatedAt))]);
        return renderer.RenderExcel(doc, $"import-errors-{jobId:N}");
    }

    private static ImportJobDto ToDto(ImportJob j, string? companyName, string? roleCode, IReadOnlyList<ImportRowDto> preview) => new(
        j.Id, j.FileName, j.Status, j.CompanyId, companyName, roleCode, j.TotalRows, j.ValidRows, j.InvalidRows,
        j.SuccessCount, j.FailedCount, j.SkippedCount, j.Error, j.CreatedAt, j.CompletedAt, preview);
}

/// <summary>Processes a confirmed import in batches. Safe to re-run: rows already Imported are not touched.</summary>
public sealed class UserImportJob(IAppDbContext db, IDataScope scope, IAuditLogger audit, TimeProvider clock, ILogger<UserImportJob> logger)
{
    private const int BatchSize = 250;

    public async Task RunAsync(Guid jobId, CancellationToken ct)
    {
        scope.UseSystem();
        var job = await db.ImportJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null || job.Status is not (ImportJobStatus.Queued or ImportJobStatus.Processing)) return;

        job.Status = ImportJobStatus.Processing;
        job.StartedAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(ct);

        try
        {
            while (true)
            {
                var rows = await db.ImportJobRows.Where(r => r.ImportJobId == jobId && r.Status == ImportRowStatus.Valid)
                    .OrderBy(r => r.RowNumber).Take(BatchSize).ToListAsync(ct);
                if (rows.Count == 0) break;
                await ProcessBatchAsync(job, rows, ct);
            }

            job.SuccessCount = await db.ImportJobRows.CountAsync(r => r.ImportJobId == jobId && r.Status == ImportRowStatus.Imported, ct);
            job.FailedCount = await db.ImportJobRows.CountAsync(r => r.ImportJobId == jobId && r.Status == ImportRowStatus.Failed, ct);
            job.Status = ImportJobStatus.Completed;
            job.CompletedAt = clock.GetUtcNow();
            audit.Add("users.import.completed", "ImportJob", job.Id, job.CompanyId, null, new { job.SuccessCount, job.FailedCount, job.SkippedCount });
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Import job {JobId} failed", jobId);
            job.Status = ImportJobStatus.Failed;
            job.Error = "خطای داخلی در پردازش فایل.";
            job.CompletedAt = clock.GetUtcNow();
            // Not rethrown: the outcome is recorded on the job, and an admin can retry it via confirm (safe: imported rows are skipped).
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    private async Task ProcessBatchAsync(ImportJob job, List<ImportJobRow> rows, CancellationToken ct)
    {
        await db.InTransactionAsync(async tx =>
        {
            var mobiles = rows.Select(r => r.Mobile!).ToList();
            var users = await db.Users.Include(u => u.Memberships).Where(u => mobiles.Contains(u.Mobile)).ToDictionaryAsync(u => u.Mobile, tx);
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

            foreach (var row in rows)
            {
                if (!users.TryGetValue(row.Mobile!, out var user))
                {
                    user = User.Create(row.Mobile!, row.FullName!, row.NationalCode);
                    db.Users.Add(user);
                    users[user.Mobile] = user;
                }
                else if (!user.IsActive) { row.Status = ImportRowStatus.Failed; row.Error = "کاربر غیرفعال است"; continue; }

                if (job.CompanyId is { } cid && job.RoleId is { } rid && !user.Memberships.Any(m => m.CompanyId == cid && m.IsActive))
                    db.CompanyMemberships.Add(CompanyMembership.Create(user.Id, cid, rid, today, row.EmployeeCode));

                row.UserId = user.Id;
                row.Status = ImportRowStatus.Imported;
            }
            await db.SaveChangesAsync(tx);
            return 0;
        }, ct);
    }
}
