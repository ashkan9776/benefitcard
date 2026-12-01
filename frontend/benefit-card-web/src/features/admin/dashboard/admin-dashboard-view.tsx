"use client";

import { Activity, Building2, CreditCard, PauseCircle, Receipt, TimerOff, Users, Wallet } from "lucide-react";
import Link from "next/link";
import { PeriodChart } from "@/components/charts/period-chart";
import { StatusDonut } from "@/components/charts/status-donut";
import { PageHeader, Section } from "@/components/common/page-header";
import { ErrorState, NoSourceData, PageSkeleton } from "@/components/common/states";
import { AuditResultBadge, SimulatedBadge } from "@/components/common/status-badges";
import { StatCard } from "@/components/dashboard/stat-card";
import { formatDateTime, formatMoney, formatNumber } from "@/lib/utils/format";
import { useAdminDashboard } from "../api";

export function AdminDashboardView() {
  const { data, isLoading, error, refetch } = useAdminDashboard();
  if (isLoading) return <PageSkeleton />;
  if (error || !data) return <ErrorState error={error} onRetry={() => refetch()} />;
  const { cards, transactions: tx } = data;

  return (
    <div className="space-y-6">
      <PageHeader title="داشبورد سیستم" description="نمای کلی شرکت‌ها، کاربران، کارت‌ها و تراکنش‌ها" />

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard label="شرکت‌ها" value={formatNumber(data.companies.total)} hint={`${formatNumber(data.companies.active)} فعال`} icon={<Building2 />} accent="deep" />
        <StatCard label="کاربران" value={formatNumber(data.users.total)} hint={`${formatNumber(data.users.active)} فعال`} icon={<Users />} accent="primary" />
        <StatCard label="کل کارت‌ها" value={formatNumber(cards.total)} hint={`${formatNumber(cards.unassigned)} بدون دارنده`} icon={<CreditCard />} accent="violet" />
        <StatCard label="کارت‌های فعال" value={formatNumber(cards.active)} hint={`${formatNumber(cards.created)} صادرشده در انتظار فعال‌سازی`} icon={<Activity />} accent="teal" />
        <StatCard label="کارت‌های مسدود" value={formatNumber(cards.suspended)} icon={<PauseCircle />} accent="amber" />
        <StatCard label="کارت‌های منقضی" value={formatNumber(cards.expired)} hint={`${formatNumber(cards.cancelled)} باطل‌شده`} icon={<TimerOff />} accent="slate" />
        <StatCard label="تعداد تراکنش‌ها" value={tx.hasData ? formatNumber(tx.count) : "—"} hint={tx.hasData ? (tx.includesSimulated ? <SimulatedBadge /> : "از منبع تراکنش") : "منبع تراکنش متصل نیست"} icon={<Receipt />} accent="primary" />
        <StatCard label="حجم خرید" value={tx.hasData ? formatMoney(tx.volume) : "—"} hint={tx.hasData ? (tx.includesSimulated ? <SimulatedBadge /> : "خریدهای موفق") : "منبع تراکنش متصل نیست"} icon={<Wallet />} accent="teal" />
      </div>

      <div className="grid gap-4 xl:grid-cols-3">
        <Section title="صدور کارت" description="تعداد کارت‌های صادرشده در ۱۲ ماه اخیر" className="xl:col-span-2">
          <div className="p-4"><PeriodChart data={data.cardIssuance} metric="count" color="var(--chart-3)" ariaLabel="نمودار صدور ماهانه کارت" /></div>
        </Section>
        <Section title="وضعیت کارت‌ها">
          <div className="p-5">
            <StatusDonut data={[
              { status: "Created", count: cards.created }, { status: "Active", count: cards.active }, { status: "Suspended", count: cards.suspended },
              { status: "Expired", count: cards.expired }, { status: "Cancelled", count: cards.cancelled },
            ]} />
          </div>
        </Section>
      </div>

      <div className="grid gap-4 xl:grid-cols-3">
        <Section title="روند تراکنش‌ها" description="حجم خریدهای موفق ماهانه" className="xl:col-span-2"
          actions={tx.includesSimulated ? <SimulatedBadge /> : undefined}>
          <div className="p-4">{tx.hasData ? <PeriodChart data={data.transactionTrend} metric="volume" kind="area" color="var(--chart-2)" ariaLabel="نمودار حجم تراکنش ماهانه" /> : <NoSourceData />}</div>
        </Section>
        <Section title="شرکت‌های برتر" description="بر اساس تعداد کارت" actions={<Link href="/admin/companies?sort=cardCount&order=desc" className="text-xs text-primary hover:underline">همه</Link>}>
          <ul className="divide-y">
            {data.topCompanies.length === 0 && <li className="p-5 text-sm text-muted-foreground">شرکتی ثبت نشده است.</li>}
            {data.topCompanies.map((c, i) => (
              <li key={c.companyId}>
                <Link href={`/admin/companies/${c.companyId}`} className="flex items-center gap-3 px-5 py-3 hover:bg-muted/40">
                  <span className="flex size-7 items-center justify-center rounded-md bg-muted text-xs font-semibold tabular">{formatNumber(i + 1)}</span>
                  <div className="min-w-0 flex-1">
                    <div className="truncate text-sm font-medium">{c.name}</div>
                    <div className="text-xs text-muted-foreground">{formatNumber(c.memberCount)} عضو فعال</div>
                  </div>
                  <div className="text-end text-xs">
                    <div className="tabular font-semibold">{formatNumber(c.cardCount)}</div>
                    <div className="text-muted-foreground">{formatNumber(c.activeCardCount)} فعال</div>
                  </div>
                </Link>
              </li>
            ))}
          </ul>
        </Section>
      </div>

      <Section title="فعالیت‌های اخیر" actions={<Link href="/admin/audit-logs" className="text-xs text-primary hover:underline">لاگ ممیزی</Link>}>
        <ul className="divide-y">
          {data.recentActivity.length === 0 && <li className="p-5 text-sm text-muted-foreground">فعالیتی ثبت نشده است.</li>}
          {data.recentActivity.map((a) => (
            <li key={a.id} className="flex flex-wrap items-center gap-3 px-5 py-2.5 text-sm">
              <span dir="ltr" className="ltr-num rounded bg-muted px-1.5 py-0.5 font-mono text-xs">{a.action}</span>
              <span className="text-muted-foreground">{a.actorName ?? "سیستم"}</span>
              {a.companyName && <span className="text-muted-foreground">· {a.companyName}</span>}
              <span className="ms-auto flex items-center gap-2 text-xs text-muted-foreground"><AuditResultBadge result={a.result} /> {formatDateTime(a.createdAt)}</span>
            </li>
          ))}
        </ul>
      </Section>
    </div>
  );
}
