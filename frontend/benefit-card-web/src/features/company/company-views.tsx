"use client";

import { ArrowRight, CreditCard, PauseCircle, Receipt, Users, Wallet } from "lucide-react";
import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { BenefitCardVisual } from "@/components/cards/benefit-card-visual";
import { PeriodChart } from "@/components/charts/period-chart";
import { StatusDonut } from "@/components/charts/status-donut";
import { DetailGrid, Ltr, PageHeader, Section } from "@/components/common/page-header";
import { ErrorState, NoSourceData, PageSkeleton } from "@/components/common/states";
import { ActiveBadge, CardStatusBadge, SimulatedBadge, TxStatusBadge } from "@/components/common/status-badges";
import { StatCard } from "@/components/dashboard/stat-card";
import { JalaliDateInput } from "@/components/forms/jalali-date-input";
import { SimpleSelect } from "@/components/forms/simple-select";
import { DataTable, type Column } from "@/components/tables/data-table";
import { ReportsView } from "@/features/shared/reports-view";
import { TransactionsView } from "@/features/shared/transactions-view";
import { useListParams } from "@/hooks/use-list-params";
import { P } from "@/lib/permissions";
import { usePermission } from "@/lib/permissions/guard";
import { formatDate, formatDateTime, formatMoney, formatNumber } from "@/lib/utils/format";
import { CARD_STATUSES, assignmentLabel, cardStatusLabel, roleLabel, txTypeLabel } from "@/lib/utils/labels";
import type { CardListItem, CardStatus, Membership } from "@/types/api";
import { exportCompanyReport, useCompanyCard, useCompanyCards, useCompanyDashboard, useCompanyMember, useCompanyMembers } from "./api";

// ---------------------------------------------------------------- dashboard

export function CompanyDashboardView() {
  const { data: d, isLoading, error, refetch } = useCompanyDashboard();
  if (isLoading) return <PageSkeleton />;
  if (error || !d) return <ErrorState error={error} onRetry={() => refetch()} />;
  const tx = d.transactionsThisMonth;
  return (
    <div className="space-y-6">
      <PageHeader eyebrow="پنل شرکت" title={d.companyName} description="وضعیت کارت‌ها، کارکنان و تراکنش‌های شرکت شما" />
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard label="کارکنان" value={formatNumber(d.employees.total)} hint={`${formatNumber(d.employees.active)} فعال`} icon={<Users />} accent="teal" />
        <StatCard label="کارت‌ها" value={formatNumber(d.cards.total)} hint={`${formatNumber(d.cards.active)} فعال · ${formatNumber(d.cards.unassigned)} بدون دارنده`} icon={<CreditCard />} accent="violet" />
        <StatCard label="کارت‌های مسدود" value={formatNumber(d.cards.suspended)} icon={<PauseCircle />} accent="amber" />
        <StatCard label="مجموع مانده‌ها" icon={<Wallet />} accent="primary"
          value={d.balance.knownCount > 0 ? formatMoney(d.balance.total) : "نامشخص"}
          hint={d.balance.knownCount > 0
            ? <span className="flex items-center gap-1">{formatNumber(d.balance.knownCount)} کارت{d.balance.unknownCount ? ` · ${formatNumber(d.balance.unknownCount)} نامشخص` : ""} {d.balance.includesSimulated && <SimulatedBadge />}</span>
            : "منبع مانده متصل نیست"} />
      </div>
      <div className="grid gap-4 xl:grid-cols-3">
        <Section title="تراکنش‌های ماهانه" description="حجم خرید موفق" className="xl:col-span-2" actions={tx.includesSimulated ? <SimulatedBadge /> : undefined}>
          <div className="p-4">{tx.hasData ? <PeriodChart data={d.monthlyTransactions} metric="volume" kind="area" color="var(--chart-2)" ariaLabel="نمودار تراکنش ماهانه شرکت" /> : <NoSourceData />}</div>
        </Section>
        <Section title="توزیع کارت‌ها"><div className="p-5"><StatusDonut data={d.cardDistribution} /></div></Section>
      </div>
      <div className="grid gap-4 xl:grid-cols-3">
        <StatCard label="تراکنش‌های این ماه" icon={<Receipt />} accent="deep" value={tx.hasData ? formatNumber(tx.count) : "—"} hint={tx.hasData ? `حجم خرید: ${formatMoney(tx.volume)}` : "داده‌ای دریافت نشده"} />
        <Section title="آخرین تراکنش‌ها" className="xl:col-span-2" actions={<Link href="/company/transactions" className="text-xs text-primary hover:underline">همه</Link>}>
          {d.recentTransactions.length === 0 ? <div className="p-4"><NoSourceData /></div> : (
            <ul className="divide-y">
              {d.recentTransactions.map((t) => (
                <li key={t.id} className="flex items-center gap-3 px-5 py-2.5 text-sm">
                  <div className="min-w-0 flex-1"><div className="truncate font-medium">{t.userFullName ?? "—"} · {t.merchantName ?? txTypeLabel[t.transactionType]}</div><div className="text-xs text-muted-foreground tabular">{formatDateTime(t.transactionDate)}</div></div>
                  <TxStatusBadge status={t.status} />
                  <span className="tabular font-medium">{formatMoney(t.amount)}</span>
                </li>
              ))}
            </ul>
          )}
        </Section>
      </div>
    </div>
  );
}

// ---------------------------------------------------------------- cards

export function CompanyCardsTable({ fixedUserId, urlPrefix = "" }: { fixedUserId?: string; urlPrefix?: string }) {
  const { params, set, query } = useListParams(20, urlPrefix);
  const { data, isLoading, isFetching, error, refetch } = useCompanyCards(fixedUserId ? { ...query, userId: fixedUserId } : query);
  const router = useRouter();
  const columns: Column<CardListItem>[] = [
    { id: "serial", header: "کارت", meta: { sortKey: "serial" }, cell: ({ row }) => <Ltr className="font-mono text-[13px]">{row.original.serialMasked}</Ltr> },
    { id: "status", header: "وضعیت", meta: { sortKey: "status" }, cell: ({ row }) => <CardStatusBadge status={row.original.status} /> },
    { id: "holder", header: "دارنده", meta: { sortKey: "holderName" }, cell: ({ row }) => row.original.holderName ?? <span className="text-muted-foreground">بدون دارنده</span> },
    { id: "mobile", header: "موبایل", cell: ({ row }) => row.original.holderMobile ? <Ltr>{row.original.holderMobile}</Ltr> : "—" },
    { id: "expiry", header: "انقضا", meta: { sortKey: "expirationDate" }, cell: ({ row }) => <span className="tabular">{formatDate(row.original.expirationDate)}</span> },
    { id: "balance", header: "مانده", meta: { sortKey: "balance" }, cell: ({ row }) => row.original.balance == null ? <span className="text-xs text-muted-foreground">نامشخص</span> : <span className="flex items-center gap-1 tabular">{formatMoney(row.original.balance)}{row.original.isBalanceSimulated && <SimulatedBadge />}</span> },
  ];
  return (
    <DataTable columns={columns} data={data?.items} getRowId={(r) => r.id} total={data?.totalCount}
      page={params.page} pageSize={params.pageSize} onPageChange={(page) => set({ page })} onPageSizeChange={(pageSize) => set({ pageSize })}
      sort={params.sort ?? "createdAt"} order={params.order ?? "desc"} onSortChange={(sort, order) => set({ sort, order })}
      isLoading={isLoading} isFetching={isFetching} error={error} onRetry={() => refetch()}
      search={{ value: params.search, onChange: (search) => set({ search }), placeholder: "نام، موبایل یا ۴ رقم آخر کارت…" }}
      toolbar={<>
        <SimpleSelect className="w-36" allLabel="همه وضعیت‌ها" value={params.filters.status as CardStatus | undefined} onChange={(v) => set({ filters: { status: v } })} options={CARD_STATUSES.map((s) => ({ value: s, label: cardStatusLabel[s] }))} />
        {!fixedUserId && <SimpleSelect className="w-36" allLabel="تخصیص: همه" value={params.filters.assigned as "true" | "false" | undefined} onChange={(v) => set({ filters: { assigned: v } })} options={[{ value: "true", label: "دارای دارنده" }, { value: "false", label: "بدون دارنده" }]} />}
        <JalaliDateInput className="w-36" placeholder="انقضا تا" value={params.filters.expiresTo} onChange={(v) => set({ filters: { expiresTo: v } })} />
      </>}
      onRowClick={(r) => router.push(`/company/cards/${r.id}`)} emptyTitle="کارتی یافت نشد" storageKey="company-cards"
      mobileRow={(c) => (
        <div className="space-y-1">
          <div className="flex justify-between gap-2"><Ltr className="font-mono text-sm">{c.serialMasked}</Ltr><CardStatusBadge status={c.status} /></div>
          <div className="flex justify-between text-xs text-muted-foreground"><span>{c.holderName ?? "بدون دارنده"}</span><span>{c.balance == null ? "مانده نامشخص" : formatMoney(c.balance)}</span></div>
        </div>
      )} />
  );
}

export function CompanyCardsView() {
  return (
    <div>
      <PageHeader title="کارت‌های شرکت" description="کارت‌های تخصیص‌یافته به شرکت و کارکنان" />
      <CompanyCardsTable />
    </div>
  );
}

export function CompanyCardDetailView() {
  const { id } = useParams<{ id: string }>();
  const { data: c, isLoading, error, refetch } = useCompanyCard(id);
  const canTx = usePermission(P.companyTransactionsRead);
  if (isLoading) return <PageSkeleton />;
  if (error || !c) return <ErrorState error={error} onRetry={() => refetch()} />;
  return (
    <div className="space-y-6">
      <PageHeader eyebrow={<Link href="/company/cards" className="inline-flex items-center gap-1 hover:underline"><ArrowRight className="size-3.5" /> کارت‌ها</Link>} title={`کارت ${c.serialMasked}`} />
      <div className="grid gap-6 lg:grid-cols-[minmax(0,360px)_1fr]">
        <BenefitCardVisual serialMasked={c.serialMasked} holderName={c.holderName} companyName={c.companyName} expirationDate={c.expirationDate} status={c.status} balance={c.balance} isBalanceSimulated={c.isBalanceSimulated} label={c.label} />
        <Section title="مشخصات">
          <DetailGrid items={[
            { label: "وضعیت", value: <CardStatusBadge status={c.status} /> },
            { label: "دارنده", value: c.holderName ?? "—" },
            { label: "موبایل دارنده", value: c.holderMobile ? <Ltr>{c.holderMobile}</Ltr> : "—" },
            { label: "انقضا", value: formatDate(c.expirationDate) },
            { label: "مانده", value: c.balance == null ? "نامشخص" : formatMoney(c.balance) },
            { label: "به‌روزرسانی مانده", value: formatDateTime(c.balanceUpdatedAt) },
            { label: "فعال‌سازی", value: formatDateTime(c.activatedAt) },
            { label: "صدور", value: formatDateTime(c.createdAt) },
          ]} />
        </Section>
      </div>
      {c.assignmentHistory.length > 0 && (
        <Section title="تاریخچه تخصیص">
          <ul className="divide-y">
            {c.assignmentHistory.map((h) => (
              <li key={h.id} className="flex flex-wrap gap-2 px-5 py-2.5 text-sm"><span className="font-medium">{assignmentLabel[h.action]}</span><span className="text-muted-foreground">{h.userName ?? ""}</span><span className="ms-auto text-xs text-muted-foreground">{formatDateTime(h.createdAt)}</span></li>
            ))}
          </ul>
        </Section>
      )}
      {canTx && <div className="space-y-3"><h2 className="text-sm font-semibold">تراکنش‌های کارت</h2><TransactionsView area="company" fixed={{ cardId: c.id }} /></div>}
    </div>
  );
}

// ---------------------------------------------------------------- employees

export function CompanyEmployeesView() {
  const { params, set, query } = useListParams();
  const { data, isLoading, isFetching, error, refetch } = useCompanyMembers(query);
  const router = useRouter();
  const columns: Column<Membership>[] = [
    { id: "name", header: "نام", meta: { sortKey: "name" }, cell: ({ row }) => <span className="font-medium">{row.original.userFullName}</span> },
    { id: "mobile", header: "موبایل", cell: ({ row }) => <Ltr>{row.original.userMobile}</Ltr> },
    { id: "emp", header: "کد پرسنلی", cell: ({ row }) => row.original.employeeCode ?? "—" },
    { id: "job", header: "سمت", cell: ({ row }) => row.original.jobTitle ?? "—" },
    { id: "role", header: "نقش", meta: { sortKey: "role" }, cell: ({ row }) => roleLabel[row.original.roleCode] ?? row.original.roleName },
    { id: "cards", header: "کارت", meta: { sortKey: "cardCount" }, cell: ({ row }) => <span className="tabular">{formatNumber(row.original.cardCount)}</span> },
    { id: "start", header: "شروع همکاری", meta: { sortKey: "startDate" }, cell: ({ row }) => <span className="tabular">{formatDate(row.original.startDate)}</span> },
    { id: "status", header: "وضعیت", meta: { sortKey: "isActive" }, cell: ({ row }) => <ActiveBadge active={row.original.isActive} /> },
  ];
  return (
    <div>
      <PageHeader title="کارکنان" description="اعضای شرکت و کارت‌های تخصیص‌یافته به آنان" />
      <DataTable columns={columns} data={data?.items} getRowId={(r) => r.id} total={data?.totalCount}
        page={params.page} pageSize={params.pageSize} onPageChange={(page) => set({ page })} onPageSizeChange={(pageSize) => set({ pageSize })}
        sort={params.sort ?? "createdAt"} order={params.order ?? "desc"} onSortChange={(sort, order) => set({ sort, order })}
        isLoading={isLoading} isFetching={isFetching} error={error} onRetry={() => refetch()}
        search={{ value: params.search, onChange: (search) => set({ search }), placeholder: "نام، موبایل یا کد پرسنلی…" }}
        toolbar={<SimpleSelect className="w-32" allLabel="همه" value={params.filters.isActive as "true" | "false" | undefined} onChange={(v) => set({ filters: { isActive: v } })} options={[{ value: "true", label: "فعال" }, { value: "false", label: "غیرفعال" }]} />}
        onRowClick={(m) => router.push(`/company/employees/${m.id}`)} emptyTitle="کارمندی یافت نشد" storageKey="company-employees"
        mobileRow={(m) => (
          <div className="flex items-center justify-between gap-2">
            <div><div className="font-medium">{m.userFullName}</div><div className="text-xs text-muted-foreground">{m.jobTitle ?? roleLabel[m.roleCode]} · {formatNumber(m.cardCount)} کارت</div></div>
            <ActiveBadge active={m.isActive} />
          </div>
        )} />
    </div>
  );
}

export function CompanyEmployeeDetailView() {
  const { id } = useParams<{ id: string }>();
  const { data: m, isLoading, error, refetch } = useCompanyMember(id);
  const canCards = usePermission(P.companyCardsRead);
  const canTx = usePermission(P.companyTransactionsRead);
  if (isLoading) return <PageSkeleton />;
  if (error || !m) return <ErrorState error={error} onRetry={() => refetch()} />;
  return (
    <div className="space-y-6">
      <PageHeader eyebrow={<Link href="/company/employees" className="inline-flex items-center gap-1 hover:underline"><ArrowRight className="size-3.5" /> کارکنان</Link>}
        title={m.userFullName} description={m.jobTitle ?? roleLabel[m.roleCode]} actions={<ActiveBadge active={m.isActive} />} />
      <Section title="اطلاعات همکاری">
        <DetailGrid items={[
          { label: "موبایل", value: <Ltr>{m.userMobile}</Ltr> }, { label: "کد پرسنلی", value: m.employeeCode ?? "—" }, { label: "نقش", value: roleLabel[m.roleCode] ?? m.roleName },
          { label: "شروع همکاری", value: formatDate(m.startDate) }, { label: "پایان", value: m.endDate ? formatDate(m.endDate) : "—" }, { label: "تعداد کارت", value: formatNumber(m.cardCount) },
        ]} />
      </Section>
      {canCards && <div className="space-y-3"><h2 className="text-sm font-semibold">کارت‌ها</h2><CompanyCardsTable fixedUserId={m.userId} urlPrefix="c_" /></div>}
      {canTx && <div className="space-y-3"><h2 className="text-sm font-semibold">تراکنش‌ها</h2><TransactionsView area="company" fixed={{ userId: m.userId }} /></div>}
    </div>
  );
}

// ---------------------------------------------------------------- transactions & reports

export function CompanyTransactionsView() {
  const canExport = usePermission(P.companyReportsExport);
  return (
    <div>
      <PageHeader title="تراکنش‌های شرکت" description="تراکنش کارت‌های کارکنان این شرکت" />
      <TransactionsView area="company" onExport={canExport ? (format, filters) => exportCompanyReport({ reportCode: "transactions", format, filters }) : undefined} />
    </div>
  );
}

export function CompanyReportsView() {
  return <ReportsView area="company" />;
}
