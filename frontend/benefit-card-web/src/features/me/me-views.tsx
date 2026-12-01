"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { ArrowRight, ChevronLeft, Loader2, TrendingDown, TrendingUp, WalletCards } from "lucide-react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useEffect, useState } from "react";
import { useForm } from "react-hook-form";
import { toast } from "sonner";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { BenefitCardVisual } from "@/components/cards/benefit-card-visual";
import { PeriodChart } from "@/components/charts/period-chart";
import { DetailGrid, Ltr, PageHeader, Section } from "@/components/common/page-header";
import { EmptyState, ErrorState, NoSourceData, PageSkeleton } from "@/components/common/states";
import { SimulatedBadge, TxStatusBadge } from "@/components/common/status-badges";
import { FormField } from "@/components/forms/field";
import { TransactionDetailSheet } from "@/features/shared/transaction-detail";
import { TransactionsView } from "@/features/shared/transactions-view";
import { ApiError, errorMessage } from "@/lib/api/errors";
import { formatDate, formatDateTime, formatLongDate, formatMoney, formatNumber, relativeDays } from "@/lib/utils/format";
import { txTypeLabel } from "@/lib/utils/labels";
import { profileSchema } from "@/lib/validation/schemas";
import type { Transaction } from "@/types/api";
import { useMeDashboard, useMyCard, useMyCards, useProfile, useUpdateProfile } from "./api";

function greeting() {
  const h = new Date().getHours();
  return h < 12 ? "صبح بخیر" : h < 17 ? "روز بخیر" : "عصر بخیر";
}

function TxRow({ t, onClick }: { t: Transaction; onClick: () => void }) {
  const credit = t.transactionType !== "Purchase";
  return (
    <li>
      <button type="button" onClick={onClick} className="flex w-full items-center gap-3 px-4 py-3 text-start hover:bg-muted/40 active:bg-muted/60">
        <div className={`flex size-9 shrink-0 items-center justify-center rounded-full ${credit ? "bg-emerald-50 text-emerald-600" : "bg-violet-50 text-violet-600"}`}>
          {credit ? <TrendingUp className="size-4" /> : <TrendingDown className="size-4" />}
        </div>
        <div className="min-w-0 flex-1">
          <div className="truncate text-sm font-medium">{t.merchantName ?? txTypeLabel[t.transactionType]}</div>
          <div className="text-xs text-muted-foreground tabular">{formatDateTime(t.transactionDate)}</div>
        </div>
        <div className="text-end">
          <div className={`text-sm font-semibold tabular ${credit ? "text-success" : ""}`}>{credit ? "+" : "−"}{formatMoney(t.amount)}</div>
          <div className="flex justify-end gap-1">{t.status !== "Completed" && <TxStatusBadge status={t.status} />}{t.isSimulated && <SimulatedBadge />}</div>
        </div>
      </button>
    </li>
  );
}

export function MeDashboardView() {
  const { data: d, isLoading, error, refetch } = useMeDashboard();
  const [tx, setTx] = useState<Transaction | null>(null);
  if (isLoading) return <PageSkeleton />;
  if (error || !d) return <ErrorState error={error} onRetry={() => refetch()} />;
  const s = d.summary;
  const delta = s.spentLastMonth > 0 ? Math.round(((s.spentThisMonth - s.spentLastMonth) / s.spentLastMonth) * 100) : null;
  const primary = d.cards.find((c) => c.status === "Active") ?? d.cards[0];

  return (
    <div className="space-y-6">
      <div>
        <p className="text-sm text-muted-foreground">{greeting()}، {formatLongDate(new Date())}</p>
        <h1 className="text-2xl font-bold">{d.fullName}</h1>
      </div>

      {primary ? (
        <Link href={`/me/cards/${primary.id}`} className="block max-w-md" aria-label="جزئیات کارت">
          <BenefitCardVisual serialMasked={primary.serialMasked} holderName={d.fullName} companyName={primary.companyName} expirationDate={primary.expirationDate}
            status={primary.status} balance={primary.balance} isBalanceSimulated={primary.isBalanceSimulated} label={primary.label} />
        </Link>
      ) : (
        <Section><EmptyState icon={<WalletCards className="size-6" />} title="هنوز کارتی برای شما صادر نشده است" description="پس از تخصیص کارت توسط شرکت، اطلاعات آن اینجا نمایش داده می‌شود." /></Section>
      )}
      {d.cards.length > 1 && <Link href="/me/cards" className="inline-flex items-center gap-1 text-sm text-primary">همه کارت‌ها ({formatNumber(d.cards.length)}) <ChevronLeft className="size-4" /></Link>}

      <div className="grid grid-cols-2 gap-3">
        <div className="rounded-xl border bg-card p-4 shadow-card">
          <div className="text-xs text-muted-foreground">خرید این ماه</div>
          <div className="mt-1 text-lg font-bold tabular">{s.hasTransactionData ? formatMoney(s.spentThisMonth) : "—"}</div>
          {s.hasTransactionData && delta !== null && <div className={`mt-1 text-xs ${delta > 0 ? "text-warning" : "text-success"}`}>{formatNumber(Math.abs(delta))}٪ {delta > 0 ? "بیشتر" : "کمتر"} از ماه قبل</div>}
        </div>
        <div className="rounded-xl border bg-card p-4 shadow-card">
          <div className="flex items-center gap-1 text-xs text-muted-foreground">مانده کل {s.balance.includesSimulated && <SimulatedBadge />}</div>
          <div className="mt-1 text-lg font-bold tabular">{s.balance.knownCount > 0 ? formatMoney(s.balance.total) : "نامشخص"}</div>
          {s.balance.unknownCount > 0 && <div className="mt-1 text-xs text-muted-foreground">{formatNumber(s.balance.unknownCount)} کارت بدون اطلاعات مانده</div>}
        </div>
      </div>

      <Section title="روند خرید ماهانه" description="۶ ماه اخیر">
        <div className="p-4">{s.hasTransactionData ? <PeriodChart data={d.monthlySpending} metric="volume" color="var(--chart-3)" height={200} ariaLabel="نمودار خرید ماهانه" /> : <NoSourceData />}</div>
      </Section>

      <Section title="آخرین تراکنش‌ها" actions={<Link href="/me/transactions" className="text-xs text-primary">همه</Link>}>
        {d.recentTransactions.length === 0 ? <div className="p-4"><NoSourceData message="هنوز تراکنشی ثبت نشده است." /></div> : (
          <ul className="divide-y">{d.recentTransactions.map((t) => <TxRow key={t.id} t={t} onClick={() => setTx(t)} />)}</ul>
        )}
      </Section>
      <TransactionDetailSheet tx={tx} onClose={() => setTx(null)} showUser={false} />
    </div>
  );
}

export function MyCardsView() {
  const { data, isLoading, error, refetch } = useMyCards();
  if (isLoading) return <PageSkeleton />;
  if (error) return <ErrorState error={error} onRetry={() => refetch()} />;
  return (
    <div>
      <PageHeader title="کارت‌های من" />
      {!data?.items.length ? <Section><EmptyState icon={<WalletCards className="size-6" />} title="کارتی برای شما ثبت نشده است" /></Section> : (
        <div className="grid gap-5 sm:grid-cols-2">
          {data.items.map((c) => (
            <Link key={c.id} href={`/me/cards/${c.id}`} className="space-y-2">
              <BenefitCardVisual serialMasked={c.serialMasked} holderName={c.holderName} companyName={c.companyName} expirationDate={c.expirationDate}
                status={c.status} balance={c.balance} isBalanceSimulated={c.isBalanceSimulated} label={c.label} compact />
              {c.status === "Active" && relativeDays(c.expirationDate) <= 30 && relativeDays(c.expirationDate) >= 0 && (
                <p className="text-xs text-warning">این کارت {formatNumber(relativeDays(c.expirationDate))} روز دیگر منقضی می‌شود.</p>
              )}
            </Link>
          ))}
        </div>
      )}
    </div>
  );
}

export function MyCardDetailView() {
  const { id } = useParams<{ id: string }>();
  const { data: c, isLoading, error, refetch } = useMyCard(id);
  if (isLoading) return <PageSkeleton />;
  if (error || !c) return <ErrorState error={error} onRetry={() => refetch()} />;
  return (
    <div className="space-y-6">
      <PageHeader eyebrow={<Link href="/me/cards" className="inline-flex items-center gap-1"><ArrowRight className="size-3.5" /> کارت‌های من</Link>} title="جزئیات کارت" />
      <div className="max-w-md">
        <BenefitCardVisual serialMasked={c.serialMasked} holderName={c.holderName} companyName={c.companyName} expirationDate={c.expirationDate}
          status={c.status} balance={c.balance} isBalanceSimulated={c.isBalanceSimulated} label={c.label} />
      </div>
      <Section>
        <DetailGrid items={[
          { label: "شماره کارت", value: <Ltr className="font-mono">{c.serialMasked}</Ltr> },
          { label: "شرکت", value: c.companyName ?? "—" },
          { label: "تاریخ انقضا", value: formatDate(c.expirationDate) },
          { label: "مانده", value: c.balance == null ? "نامشخص" : <span className="flex items-center gap-1">{formatMoney(c.balance)}{c.isBalanceSimulated && <SimulatedBadge />}</span> },
          { label: "آخرین به‌روزرسانی مانده", value: formatDateTime(c.balanceUpdatedAt) },
          { label: "تاریخ فعال‌سازی", value: formatDateTime(c.activatedAt) },
        ]} />
      </Section>
      <div className="space-y-3"><h2 className="text-sm font-semibold">تراکنش‌های این کارت</h2><TransactionsView area="personal" fixed={{ cardId: c.id }} /></div>
    </div>
  );
}

export function MyTransactionsView() {
  return (
    <div>
      <PageHeader title="تراکنش‌های من" />
      <TransactionsView area="personal" />
    </div>
  );
}

type PIn = z.input<typeof profileSchema>;
type POut = z.output<typeof profileSchema>;

export function ProfileView() {
  const { data, isLoading, error, refetch } = useProfile();
  const update = useUpdateProfile();
  const form = useForm<PIn, unknown, POut>({ resolver: zodResolver(profileSchema), defaultValues: { fullName: "", email: "" } });
  useEffect(() => { if (data) form.reset({ fullName: data.fullName, email: data.email ?? "" }); }, [data, form]);
  if (isLoading) return <PageSkeleton />;
  if (error || !data) return <ErrorState error={error} onRetry={() => refetch()} />;
  const { errors, isDirty } = form.formState;

  return (
    <div className="max-w-xl">
      <PageHeader title="پروفایل من" />
      <Section>
        <form noValidate className="space-y-4 p-5" onSubmit={form.handleSubmit(async (v) => {
          try { await update.mutateAsync({ fullName: v.fullName, email: v.email || null }); toast.success("پروفایل ذخیره شد."); }
          catch (e) {
            if (e instanceof ApiError) for (const [k, m] of Object.entries(e.fieldErrors())) form.setError(k as keyof PIn, { message: m });
            toast.error(errorMessage(e));
          }
        })}>
          <FormField id="p-mobile" label="شماره موبایل" description="شماره موبایل شناسه ورود شماست و فقط توسط مدیر سامانه قابل تغییر است.">
            <Input id="p-mobile" dir="ltr" className="ltr-num" value={data.mobile} readOnly disabled />
          </FormField>
          {data.nationalCode && <FormField id="p-nc" label="کد ملی"><Input id="p-nc" dir="ltr" className="ltr-num" value={data.nationalCode} readOnly disabled /></FormField>}
          <FormField id="p-name" label="نام و نام خانوادگی" required error={errors.fullName?.message}>
            <Input id="p-name" aria-invalid={!!errors.fullName} {...form.register("fullName")} />
          </FormField>
          <FormField id="p-email" label="ایمیل" error={errors.email?.message}>
            <Input id="p-email" dir="ltr" type="email" aria-invalid={!!errors.email} {...form.register("email")} />
          </FormField>
          <div className="flex justify-end">
            <Button type="submit" disabled={!isDirty || update.isPending}>{update.isPending && <Loader2 className="animate-spin" />} ذخیره</Button>
          </div>
        </form>
      </Section>
    </div>
  );
}
