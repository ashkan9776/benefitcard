"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { CheckCircle2, FileSpreadsheet, FileText, Loader2, Printer, RotateCcw, Sparkles } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { Controller, useForm } from "react-hook-form";
import { toast } from "sonner";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Ltr, PageHeader, Section } from "@/components/common/page-header";
import { FormField } from "@/components/forms/field";
import { JalaliDateInput } from "@/components/forms/jalali-date-input";
import { LookupSelect } from "@/components/forms/lookup-select";
import { ErrorState } from "@/components/common/states";
import { errorMessage } from "@/lib/api/errors";
import { formatDate, formatNumber, formatSerial } from "@/lib/utils/format";
import { todayIso } from "@/lib/utils/jalali";
import type { BulkCreateCardsResult } from "@/types/api";
import { downloadBatch, useCardMutations, useCardBatches } from "../api";

const schema = z.object({
  quantity: z.coerce.number<string>().int("عدد صحیح وارد کنید.").min(1, "حداقل ۱").max(10000, "حداکثر ۱۰٬۰۰۰"),
  expirationDate: z.string().nullable(),
  companyId: z.string().nullable(),
  label: z.string().trim().max(100).optional(),
});
type In = z.input<typeof schema>;
type Out = z.output<typeof schema>;

export function GenerateCardsView() {
  const { bulkCreate } = useCardMutations();
  const [result, setResult] = useState<BulkCreateCardsResult | null>(null);
  const [lastError, setLastError] = useState<unknown>(null);
  // One idempotency key per logical submission: a retry after a network failure reuses it (no duplicate batch).
  const [pendingKey, setPendingKey] = useState<string | null>(null);
  const form = useForm<In, unknown, Out>({ resolver: zodResolver(schema), defaultValues: { quantity: "100", expirationDate: null, companyId: null, label: "" } });
  const { errors } = form.formState;
  // A new parameter set is a new logical request: drop the retry key when the form changes.
  const onChangeCapture = () => { if (pendingKey && !bulkCreate.isPending) setPendingKey(null); };

  async function submit(v: Out) {
    const idempotencyKey = pendingKey ?? crypto.randomUUID();
    setPendingKey(idempotencyKey);
    setLastError(null);
    try {
      const r = await bulkCreate.mutateAsync({ quantity: v.quantity, expirationDate: v.expirationDate, companyId: v.companyId, label: v.label || null, idempotencyKey });
      setResult(r);
      setPendingKey(null);
      toast.success(r.replayed ? "این درخواست قبلاً انجام شده بود؛ همان نتیجه نمایش داده شد." : `${formatNumber(r.quantity)} کارت با موفقیت صادر شد.`);
    } catch (e) {
      setLastError(e);
      toast.error(errorMessage(e));
    }
  }

  if (result) return <GenerationResult result={result} onReset={() => { setResult(null); form.reset(); }} />;

  return (
    <div className="space-y-6">
      <PageHeader title="صدور کارت و تولید سریال" description="شماره سریال‌های ۱۶ رقمی داخلی به‌صورت تصادفی و یکتا در سرور تولید می‌شوند (این شماره، شماره کارت بانکی نیست)." />
      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
        <Section title="مشخصات صدور">
          <form noValidate onSubmit={form.handleSubmit(submit)} onChangeCapture={onChangeCapture} className="grid gap-4 p-5 sm:grid-cols-2">
            <FormField id="quantity" label="تعداد کارت" required error={errors.quantity?.message}>
              <Input id="quantity" dir="ltr" inputMode="numeric" className="ltr-num" aria-invalid={!!errors.quantity} {...form.register("quantity")} />
            </FormField>
            <FormField id="expirationDate" label="تاریخ انقضا" description="خالی = مدت اعتبار پیش‌فرض در تنظیمات">
              <Controller control={form.control} name="expirationDate" render={({ field }) => (
                <JalaliDateInput id="expirationDate" value={field.value} onChange={field.onChange} min={todayIso()} />
              )} />
            </FormField>
            <FormField id="companyId" label="تخصیص مستقیم به شرکت" description="اختیاری؛ کارت‌ها بدون دارنده به موجودی شرکت اضافه می‌شوند.">
              <Controller control={form.control} name="companyId" render={({ field }) => (
                <LookupSelect id="companyId" endpoint="/admin/lookups/companies" value={field.value} onChange={field.onChange} placeholder="بدون شرکت" />
              )} />
            </FormField>
            <FormField id="label" label="برچسب" error={errors.label?.message}>
              <Input id="label" placeholder="مثلاً: کارت رفاهی نوروز" {...form.register("label")} />
            </FormField>
            {lastError ? <div className="sm:col-span-2"><ErrorState error={lastError} title="صدور انجام نشد" onRetry={() => form.handleSubmit(submit)()} /></div> : null}
            <div className="flex justify-end sm:col-span-2">
              <Button type="submit" disabled={bulkCreate.isPending}>{bulkCreate.isPending ? <Loader2 className="animate-spin" /> : <Sparkles />} صدور کارت‌ها</Button>
            </div>
          </form>
        </Section>
        <RecentBatches />
      </div>
    </div>
  );
}

function RecentBatches() {
  const { data, isLoading } = useCardBatches({ pageSize: 6 });
  return (
    <Section title="آخرین دسته‌های صادرشده">
      {isLoading ? <p className="p-5 text-sm text-muted-foreground">در حال بارگذاری…</p> : (data?.items.length ?? 0) === 0 ? (
        <p className="p-5 text-sm text-muted-foreground">هنوز دسته‌ای صادر نشده است.</p>
      ) : (
        <ul className="divide-y">
          {data!.items.map((b) => (
            <li key={b.id} className="flex items-center gap-3 px-5 py-3 text-sm">
              <div className="min-w-0 flex-1">
                <div className="font-medium">{formatNumber(b.quantity)} کارت {b.label ? `· ${b.label}` : ""}</div>
                <div className="text-xs text-muted-foreground">{b.companyName ?? "بدون شرکت"} · {formatDate(b.createdAt)} · {b.createdBy}</div>
              </div>
              <Button variant="ghost" size="icon-sm" aria-label="دانلود اکسل" onClick={() => downloadBatch(b.id, "xlsx").catch((e) => toast.error(errorMessage(e)))}><FileSpreadsheet /></Button>
              <Button variant="ghost" size="sm" asChild><Link href={`/admin/cards?batchId=${b.id}`}>مشاهده</Link></Button>
            </li>
          ))}
        </ul>
      )}
    </Section>
  );
}

function GenerationResult({ result, onReset }: { result: BulkCreateCardsResult; onReset: () => void }) {
  const dl = (f: "xlsx" | "pdf") => downloadBatch(result.batchId, f).catch((e) => toast.error(errorMessage(e)));
  return (
    <div className="space-y-6">
      <div className="no-print flex flex-col gap-4 rounded-xl border border-emerald-200 bg-emerald-50 p-5 sm:flex-row sm:items-center">
        <CheckCircle2 className="size-8 shrink-0 text-emerald-600" />
        <div className="flex-1">
          <div className="font-semibold text-emerald-900">{formatNumber(result.cards.length)} کارت صادر شد{result.replayed ? " (نتیجه درخواست قبلی)" : ""}</div>
          <div className="text-sm text-emerald-800">تاریخ انقضا: {formatDate(result.expirationDate)}</div>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" size="sm" onClick={() => dl("xlsx")}><FileSpreadsheet /> اکسل</Button>
          <Button variant="outline" size="sm" onClick={() => dl("pdf")}><FileText /> PDF</Button>
          <Button variant="outline" size="sm" onClick={() => window.print()}><Printer /> چاپ</Button>
          <Button variant="outline" size="sm" asChild><Link href={`/admin/cards?batchId=${result.batchId}`}>مشاهده کارت‌ها</Link></Button>
          <Button size="sm" onClick={onReset}><RotateCcw /> صدور جدید</Button>
        </div>
      </div>
      <Section title="سریال‌های صادرشده" className="print-area">
        <ol className="grid gap-x-6 gap-y-1 p-5 text-sm sm:grid-cols-2 lg:grid-cols-3">
          {result.cards.map((c, i) => (
            <li key={c.id} className="flex items-center gap-3 border-b border-dashed py-1.5">
              <span className="w-10 text-xs text-muted-foreground tabular">{formatNumber(i + 1)}</span>
              <Ltr className="font-mono">{formatSerial(c.serial)}</Ltr>
            </li>
          ))}
        </ol>
      </Section>
    </div>
  );
}
