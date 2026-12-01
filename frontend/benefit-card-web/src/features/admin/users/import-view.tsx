"use client";

import { CheckCircle2, Download, FileSpreadsheet, Loader2, UploadCloud, XCircle } from "lucide-react";
import { useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Ltr, PageHeader, Section } from "@/components/common/page-header";
import { EmptyState, ErrorState } from "@/components/common/states";
import { ImportRowBadge, ImportStatusBadge } from "@/components/common/status-badges";
import { useConfirm } from "@/components/forms/confirm-dialog";
import { FormField } from "@/components/forms/field";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { errorMessage } from "@/lib/api/errors";
import { formatDateTime, formatNumber } from "@/lib/utils/format";
import { downloadImportErrors, downloadImportTemplate, useImportHistory, useImportJob, useImportMutations } from "../api";

const MAX_BYTES = 5 * 1024 * 1024;

export function ImportView() {
  const [jobId, setJobId] = useState<string | null>(null);
  const [file, setFile] = useState<File | null>(null);
  const [companyId, setCompanyId] = useState<string | null>(null);
  const [roleCode, setRoleCode] = useState<string>("EMPLOYEE");
  const inputRef = useRef<HTMLInputElement>(null);
  const { upload, confirm: confirmJob, cancel } = useImportMutations();
  const job = useImportJob(jobId);
  const history = useImportHistory({ pageSize: 8 });
  const confirm = useConfirm();

  function pick(f: File | null) {
    if (!f) return;
    if (!f.name.toLowerCase().endsWith(".xlsx")) { toast.error("فقط فایل اکسل (xlsx) پذیرفته می‌شود."); return; }
    if (f.size > MAX_BYTES) { toast.error("حجم فایل باید کمتر از ۵ مگابایت باشد."); return; }
    setFile(f);
  }

  async function validate() {
    if (!file) return;
    try {
      const j = await upload.mutateAsync({ file, companyId, roleCode: companyId ? roleCode : null });
      setJobId(j.id);
      toast.success("فایل بررسی شد. پیش‌نمایش را کنترل و سپس تأیید کنید.");
    } catch (e) { toast.error(errorMessage(e)); }
  }

  const j = job.data;
  const busy = j && ["Queued", "Processing"].includes(j.status);

  return (
    <div className="space-y-6">
      <PageHeader title="ورود کاربران از اکسل" description="۱) دریافت فایل نمونه ۲) بارگذاری و اعتبارسنجی (بدون ثبت) ۳) بررسی پیش‌نمایش ۴) تأیید و پردازش در پس‌زمینه"
        actions={<Button variant="outline" size="sm" onClick={() => downloadImportTemplate().catch((e) => toast.error(errorMessage(e)))}><Download /> فایل نمونه</Button>} />

      {!j && (
        <Section title="بارگذاری فایل">
          <div className="grid gap-5 p-5 lg:grid-cols-[1fr_320px]">
            <button type="button" onClick={() => inputRef.current?.click()}
              onDragOver={(e) => e.preventDefault()} onDrop={(e) => { e.preventDefault(); pick(e.dataTransfer.files[0] ?? null); }}
              className="flex min-h-44 flex-col items-center justify-center gap-3 rounded-xl border-2 border-dashed bg-muted/30 p-6 text-center transition hover:border-primary/50 hover:bg-accent/40">
              {file ? <FileSpreadsheet className="size-10 text-emerald-600" /> : <UploadCloud className="size-10 text-muted-foreground" />}
              <div className="text-sm font-medium">{file ? file.name : "فایل اکسل را اینجا رها کنید یا کلیک کنید"}</div>
              <div className="text-xs text-muted-foreground">{file ? `${formatNumber(Math.round(file.size / 1024))} کیلوبایت` : "xlsx — حداکثر ۵ مگابایت و ۱۰٬۰۰۰ ردیف"}</div>
            </button>
            <input ref={inputRef} type="file" accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" className="hidden" onChange={(e) => pick(e.target.files?.[0] ?? null)} />
            <div className="space-y-4">
              <FormField id="imp-company" label="افزودن به شرکت (اختیاری)" description="در صورت انتخاب، کاربران به عنوان عضو این شرکت ثبت می‌شوند.">
                <LookupSelect id="imp-company" endpoint="/admin/lookups/companies" value={companyId} onChange={setCompanyId} placeholder="بدون شرکت" />
              </FormField>
              {companyId && (
                <FormField id="imp-role" label="نقش اعضا">
                  <SimpleSelect id="imp-role" value={roleCode} onChange={(v) => v && setRoleCode(v)}
                    options={[{ value: "EMPLOYEE", label: "کارمند" }, { value: "COMPANY_MANAGER", label: "مدیر شرکت" }]} />
                </FormField>
              )}
              <Button className="w-full" disabled={!file || upload.isPending} onClick={validate}>{upload.isPending && <Loader2 className="animate-spin" />} بررسی فایل (بدون ثبت)</Button>
            </div>
          </div>
        </Section>
      )}

      {jobId && job.error && <ErrorState error={job.error} onRetry={() => job.refetch()} />}

      {j && (
        <Section title={`نتیجه بررسی: ${j.fileName}`} actions={<ImportStatusBadge status={j.status} />}>
          <div className="grid gap-3 border-b p-5 sm:grid-cols-5">
            {[
              ["کل ردیف‌ها", j.totalRows, ""], ["معتبر", j.validRows, "text-success"], ["نامعتبر", j.invalidRows, "text-danger"],
              ["ردشده (تکراری/موجود)", j.skippedCount, "text-muted-foreground"], ["واردشده", j.successCount, "text-success"],
            ].map(([l, v, cls]) => (
              <div key={String(l)} className="rounded-lg bg-muted/40 p-3"><div className="text-xs text-muted-foreground">{l}</div><div className={`text-xl font-bold tabular ${cls}`}>{formatNumber(Number(v))}</div></div>
            ))}
          </div>
          {j.error && <p className="border-b bg-amber-50 px-5 py-2 text-sm text-amber-800">{j.error}</p>}
          {busy && <div className="flex items-center gap-2 border-b px-5 py-3 text-sm text-muted-foreground"><Loader2 className="size-4 animate-spin" /> در حال پردازش در پس‌زمینه…</div>}
          {j.status === "Completed" && <div className="flex items-center gap-2 border-b bg-emerald-50 px-5 py-3 text-sm text-emerald-800"><CheckCircle2 className="size-4" /> ورود اطلاعات انجام شد: {formatNumber(j.successCount)} موفق، {formatNumber(j.failedCount)} ناموفق.</div>}
          {j.status === "Failed" && <div className="flex items-center gap-2 border-b bg-red-50 px-5 py-3 text-sm text-red-800"><XCircle className="size-4" /> پردازش ناموفق بود.</div>}

          <div className="max-h-[420px] overflow-auto">
            <Table>
              <TableHeader><TableRow className="bg-muted/40">
                <TableHead>ردیف</TableHead><TableHead>موبایل</TableHead><TableHead>نام</TableHead><TableHead>کد ملی</TableHead><TableHead>کد پرسنلی</TableHead><TableHead>وضعیت</TableHead><TableHead>علت</TableHead>
              </TableRow></TableHeader>
              <TableBody>
                {j.previewRows.map((r) => (
                  <TableRow key={r.row}>
                    <TableCell className="tabular">{formatNumber(r.row)}</TableCell>
                    <TableCell><Ltr>{r.mobile ?? "—"}</Ltr></TableCell>
                    <TableCell>{r.fullName ?? "—"}</TableCell>
                    <TableCell><Ltr>{r.nationalCode ?? "—"}</Ltr></TableCell>
                    <TableCell>{r.employeeCode ?? "—"}</TableCell>
                    <TableCell><ImportRowBadge status={r.status} /></TableCell>
                    <TableCell className="text-xs text-danger">{r.reason}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
          <div className="flex flex-wrap justify-end gap-2 border-t p-4">
            {(j.invalidRows > 0 || j.failedCount > 0 || j.skippedCount > 0) && (
              <Button variant="outline" size="sm" onClick={() => downloadImportErrors(j.id).catch((e) => toast.error(errorMessage(e)))}><Download /> گزارش خطا</Button>
            )}
            {j.status === "Validated" && <>
              <Button variant="outline" size="sm" disabled={cancel.isPending} onClick={() => cancel.mutateAsync(j.id).then(() => { setJobId(null); setFile(null); }).catch((e) => toast.error(errorMessage(e)))}>لغو</Button>
              <Button size="sm" disabled={j.validRows === 0 || confirmJob.isPending} onClick={() => confirm.ask(
                { title: "تأیید ورود کاربران", description: `${formatNumber(j.validRows)} ردیف معتبر وارد سامانه می‌شود${j.companyName ? ` و به شرکت «${j.companyName}» افزوده می‌شود` : ""}. ردیف‌های نامعتبر نادیده گرفته می‌شوند.`, confirmLabel: "تأیید و ورود" },
                async () => { try { await confirmJob.mutateAsync(j.id); toast.success("درخواست ورود در صف پردازش قرار گرفت."); } catch (e) { toast.error(errorMessage(e)); throw e; } },
              )}>تأیید و ورود {formatNumber(j.validRows)} ردیف</Button>
            </>}
            {(j.status === "Completed" || j.status === "Failed" || j.status === "Cancelled") && (
              <Button size="sm" onClick={() => { setJobId(null); setFile(null); }}>ورود فایل جدید</Button>
            )}
          </div>
        </Section>
      )}

      <Section title="سابقه ورود">
        {history.isLoading ? <p className="p-5 text-sm text-muted-foreground">در حال بارگذاری…</p> : history.error ? <ErrorState error={history.error} onRetry={() => history.refetch()} /> :
          !history.data?.items.length ? <EmptyState title="هنوز فایلی وارد نشده است" /> : (
            <ul className="divide-y">
              {history.data.items.map((h) => (
                <li key={h.id} className="flex flex-wrap items-center gap-3 px-5 py-3 text-sm">
                  <button type="button" className="font-medium hover:text-primary hover:underline" onClick={() => setJobId(h.id)}>{h.fileName}</button>
                  <ImportStatusBadge status={h.status} />
                  <span className="text-xs text-muted-foreground">{h.companyName ?? "بدون شرکت"}</span>
                  <span className="ms-auto text-xs text-muted-foreground tabular">{formatNumber(h.successCount)}/{formatNumber(h.totalRows)} · {formatDateTime(h.createdAt)}</span>
                </li>
              ))}
            </ul>
          )}
      </Section>
      {confirm.dialog}
    </div>
  );
}
