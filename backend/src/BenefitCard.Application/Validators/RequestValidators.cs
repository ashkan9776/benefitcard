using BenefitCard.Contracts.Auth;
using BenefitCard.Contracts.Cards;
using BenefitCard.Contracts.Companies;
using BenefitCard.Contracts.Memberships;
using BenefitCard.Contracts.Reports;
using BenefitCard.Contracts.Settings;
using BenefitCard.Contracts.Sms;
using BenefitCard.Contracts.Users;
using BenefitCard.Domain.Enums;
using BenefitCard.Domain.ValueObjects;
using FluentValidation;

namespace BenefitCard.Application.Validators;

internal static class Rules
{
    public static IRuleBuilderOptions<T, string> Mobile<T>(this IRuleBuilder<T, string> rb) =>
        rb.NotEmpty().WithMessage("شماره موبایل الزامی است.")
          .Must(m => MobileNumber.TryNormalize(m, out _)).WithMessage("شماره موبایل معتبر نیست (مثال: 09123456789).");

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rb) =>
        rb.NotEmpty().WithMessage("نام الزامی است.").MinimumLength(2).WithMessage("نام خیلی کوتاه است.").MaximumLength(150).WithMessage("نام خیلی طولانی است.");

    public static IRuleBuilderOptions<T, string?> OptionalNationalCode<T>(this IRuleBuilder<T, string?> rb) =>
        rb.Must(v => string.IsNullOrWhiteSpace(v) || IranianIds.IsValidNationalCode(v)).WithMessage("کد ملی معتبر نیست.");

    public static IRuleBuilderOptions<T, string?> OptionalEmail<T>(this IRuleBuilder<T, string?> rb) =>
        rb.Must(v => string.IsNullOrWhiteSpace(v) || (v.Length <= 200 && v.Contains('@') && !v.Contains(' '))).WithMessage("ایمیل معتبر نیست.");
}

public sealed class RequestOtpValidator : AbstractValidator<RequestOtpRequest>
{
    public RequestOtpValidator() => RuleFor(x => x.Mobile).Mobile();
}

public sealed class VerifyOtpValidator : AbstractValidator<VerifyOtpRequest>
{
    public VerifyOtpValidator()
    {
        RuleFor(x => x.Mobile).Mobile();
        RuleFor(x => x.Code).NotEmpty().WithMessage("کد تأیید الزامی است.")
            .Must(c => MobileNumber.ToAsciiDigits(c ?? "").Trim() is { Length: >= 4 and <= 8 } s && s.All(char.IsAsciiDigit))
            .WithMessage("کد تأیید باید عددی باشد.");
    }
}

public sealed class CreateCompanyValidator : AbstractValidator<CreateCompanyRequest>
{
    public CreateCompanyValidator()
    {
        RuleFor(x => x.CompanyType).IsInEnum();
        RuleFor(x => x.Name).NotEmpty().WithMessage("نام شرکت الزامی است.").MaximumLength(200);
        RuleFor(x => x.NationalId).NotEmpty().WithMessage("شناسه ملی الزامی است.");
        RuleFor(x => x.NationalId).Must(IranianIds.IsValidNationalCode).When(x => x.CompanyType == CompanyType.Individual)
            .WithMessage("کد ملی ۱۰ رقمی معتبر نیست.");
        RuleFor(x => x.NationalId).Must(IranianIds.IsValidLegalNationalId).When(x => x.CompanyType == CompanyType.Legal)
            .WithMessage("شناسه ملی ۱۱ رقمی شخص حقوقی معتبر نیست.");
        RuleFor(x => x.RegistrationNumber).NotEmpty().When(x => x.CompanyType == CompanyType.Legal).WithMessage("شماره ثبت برای شخص حقوقی الزامی است.")
            .MaximumLength(30);
        RuleFor(x => x.Mobile).Mobile();
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.Owner).NotNull().WithMessage("اطلاعات مدیر الزامی است.");
        RuleFor(x => x.Owner.Mobile).Mobile().When(x => x.Owner is not null);
        RuleFor(x => x.Owner.FullName).PersonName().When(x => x.Owner is not null);
        RuleFor(x => x.Owner.NationalCode).OptionalNationalCode().When(x => x.Owner is not null);
    }
}

public sealed class UpdateCompanyValidator : AbstractValidator<UpdateCompanyRequest>
{
    public UpdateCompanyValidator()
    {
        RuleFor(x => x.CompanyType).IsInEnum();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NationalId).Must(IranianIds.IsValidNationalCode).When(x => x.CompanyType == CompanyType.Individual).WithMessage("کد ملی ۱۰ رقمی معتبر نیست.");
        RuleFor(x => x.NationalId).Must(IranianIds.IsValidLegalNationalId).When(x => x.CompanyType == CompanyType.Legal).WithMessage("شناسه ملی ۱۱ رقمی شخص حقوقی معتبر نیست.");
        RuleFor(x => x.RegistrationNumber).NotEmpty().When(x => x.CompanyType == CompanyType.Legal).WithMessage("شماره ثبت برای شخص حقوقی الزامی است.");
        RuleFor(x => x.Mobile).Mobile();
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class CreateUserValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.Mobile).Mobile();
        RuleFor(x => x.FullName).PersonName();
        RuleFor(x => x.NationalCode).OptionalNationalCode();
        RuleFor(x => x.Email).OptionalEmail();
    }
}

public sealed class UpdateUserValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserValidator()
    {
        RuleFor(x => x.Mobile).Mobile();
        RuleFor(x => x.FullName).PersonName();
        RuleFor(x => x.NationalCode).OptionalNationalCode();
        RuleFor(x => x.Email).OptionalEmail();
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class AddMemberValidator : AbstractValidator<AddMemberRequest>
{
    public AddMemberValidator()
    {
        RuleFor(x => x.RoleCode).NotEmpty();
        RuleFor(x => x).Must(x => x.UserId is not null || !string.IsNullOrWhiteSpace(x.Mobile)).WithMessage("کاربر یا شماره موبایل را مشخص کنید.");
        RuleFor(x => x.Mobile!).Mobile().When(x => x.UserId is null && !string.IsNullOrWhiteSpace(x.Mobile));
        RuleFor(x => x.NationalCode).OptionalNationalCode();
        RuleFor(x => x.EmployeeCode).MaximumLength(50);
        RuleFor(x => x.JobTitle).MaximumLength(100);
    }
}

public sealed class UpdateMemberValidator : AbstractValidator<UpdateMemberRequest>
{
    public UpdateMemberValidator()
    {
        RuleFor(x => x.RoleCode).NotEmpty();
        RuleFor(x => x.EmployeeCode).MaximumLength(50);
        RuleFor(x => x.JobTitle).MaximumLength(100);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class CreateCardValidator : AbstractValidator<CreateCardRequest>
{
    public CreateCardValidator() => RuleFor(x => x.Label).MaximumLength(100);
}

public sealed class BulkCreateCardsValidator : AbstractValidator<BulkCreateCardsRequest>
{
    public BulkCreateCardsValidator()
    {
        RuleFor(x => x.Quantity).InclusiveBetween(1, 10_000).WithMessage("تعداد باید بین ۱ و ۱۰٬۰۰۰ باشد.");
        RuleFor(x => x.IdempotencyKey).NotEmpty().WithMessage("کلید یکتایی الزامی است.").MaximumLength(100);
        RuleFor(x => x.Label).MaximumLength(100);
    }
}

public sealed class AssignCardsValidator : AbstractValidator<AssignCardsRequest>
{
    public AssignCardsValidator()
    {
        RuleFor(x => x.CardIds).NotEmpty().WithMessage("هیچ کارتی انتخاب نشده است.");
        RuleFor(x => x.CompanyId).NotEmpty().WithMessage("شرکت الزامی است.");
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class UnassignCardsValidator : AbstractValidator<UnassignCardsRequest>
{
    public UnassignCardsValidator()
    {
        RuleFor(x => x.CardIds).NotEmpty();
        RuleFor(x => x.Scope).Must(s => s is "user" or "company").WithMessage("محدوده باید user یا company باشد.");
        RuleFor(x => x.Reason).MaximumLength(500);
    }
}

public sealed class ChangeCardStatusValidator : AbstractValidator<ChangeCardStatusRequest>
{
    public ChangeCardStatusValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Reason).MaximumLength(500);
        RuleFor(x => x.Reason).NotEmpty().When(x => x.Status is CardStatus.Cancelled or CardStatus.Suspended).WithMessage("علت تغییر وضعیت را وارد کنید.");
    }
}

public sealed class SendSmsValidator : AbstractValidator<SendSmsRequest>
{
    public SendSmsValidator()
    {
        RuleFor(x => x).Must(x => x.UserId is not null ^ !string.IsNullOrWhiteSpace(x.Mobile))
            .WithMessage("دقیقاً یکی از کاربر یا شماره موبایل را مشخص کنید.");
        RuleFor(x => x.Mobile!).Mobile().When(x => !string.IsNullOrWhiteSpace(x.Mobile));
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.TemplateCode) || !string.IsNullOrWhiteSpace(x.Body)).WithMessage("قالب یا متن پیامک را مشخص کنید.");
        RuleFor(x => x.Body).MaximumLength(700);
    }
}

public sealed class BulkSmsValidator : AbstractValidator<BulkSmsRequest>
{
    public BulkSmsValidator()
    {
        RuleFor(x => x.RecipientType).Must(t => t is "users" or "company" or "mobiles").WithMessage("نوع گیرنده نامعتبر است.");
        RuleFor(x => x.UserIds).NotEmpty().When(x => x.RecipientType == "users");
        RuleFor(x => x.CompanyId).NotEmpty().When(x => x.RecipientType == "company");
        RuleFor(x => x.Mobiles).NotEmpty().When(x => x.RecipientType == "mobiles");
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.TemplateCode) || !string.IsNullOrWhiteSpace(x.Body)).WithMessage("قالب یا متن پیامک را مشخص کنید.");
        RuleFor(x => x.Body).MaximumLength(700);
    }
}

public sealed class UpsertTemplateValidator : AbstractValidator<UpsertSmsTemplateRequest>
{
    public UpsertTemplateValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(50).Matches("^[A-Za-z0-9_]+$").WithMessage("کد فقط شامل حروف لاتین، عدد و _ باشد.");
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(700);
        RuleFor(x => x.Category).IsInEnum();
    }
}

public sealed class ExportReportValidator : AbstractValidator<ExportReportRequest>
{
    public ExportReportValidator()
    {
        RuleFor(x => x.ReportCode).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Format).Must(f => f is "xlsx" or "pdf").WithMessage("قالب خروجی باید xlsx یا pdf باشد.");
    }
}

public sealed class UpdateSettingsValidator : AbstractValidator<UpdateSettingsRequest>
{
    public UpdateSettingsValidator() => RuleFor(x => x.Values).NotEmpty();
}

public sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileValidator()
    {
        RuleFor(x => x.FullName).PersonName();
        RuleFor(x => x.Email).OptionalEmail();
    }
}

public sealed class SetSystemRolesValidator : AbstractValidator<SetSystemRolesRequest>
{
    public SetSystemRolesValidator() => RuleFor(x => x.RoleCodes).NotNull();
}
