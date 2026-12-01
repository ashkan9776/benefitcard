"use client";

import { ArrowRight, BarChart3, ChevronLeft, ChevronRight, Printer } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Skeleton } from "@/components/ui/skeleton";
import { EmptyState, ErrorState, PageSkeleton } from "@/components/common/states";
import { PageHeader } from "@/components/common/page-header";
import { SimulatedBadge } from "@/components/common/status-badges";
import { JalaliDateInput } from "@/components/forms/jalali-date-input";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { exportAdminReport, useAdminReport, useAdminReportDefs } from "@/features/admin/api";
import { exportCompanyReport, useCompanyReport, useCompanyReportDefs } from "@/features/company/api";
import { useListParams } from "@/hooks/use-list-params";
import { usePermission } from "@/lib/permissions/guard";
import { P } from "@/lib/permissions";
import { formatDate, formatDateTime, formatMoney, formatNumber } from "@/lib/utils/format";
import { CARD_STATUSES, SMS_STATUSES, TX_STATUSES, TX_TYPES, cardStatusLabel, smsStatusLabel, txStatusLabel, txTypeLabel } from "@/lib/utils/labels";
import type { ReportColumn, ReportDefinition, ReportFilters } from "@/types/api";
import { ExportMenu } from "./export-menu";

function formatCell(value: unknown, type: ReportColumn["type"]) {
  if (value === null || value === undefined || value === "") return "—";
  switch (type) {
    case "money": return formatMoney(Number(value));
    case "number": return formatNumber(Number(value));
    case "date": return formatDate(String(value));
    case "datetime": return formatDateTime(String(value));
    default: return String(value);
  }
}

function statusOptions(code: string) {
  if (code === "transactions") return TX_STATUSES.map((s) => ({ value: s as string, label: txStatusLabel[s] }));
  if (code === "sms") return SMS_STATUSES.map((s) => ({ value: s as string, label: smsStatusLabel[s] }));
  if (code === "cards") return CARD_STATUSES.map((s) => ({ value: s as string, label: cardStatusLabel[s] }));
  return [{ value: "active", label: "فعال" }, { value: "inactive", label: "غیرفعال" }];
}

export function ReportsView({ area }: { area: "admin" | "company" }) {
  const { params, set, query } = useListParams(25);
  const code = params.filters.code ?? null;
  // Only the current panel's definitions are fetched (the other endpoint would 403 by design).
  const adminDefs = useAdminReportDefs(area === "admin");
  const companyDefs = useCompanyReportDefs(area === "company");
  const defs = area === "admin" ? adminDefs : companyDefs;
  const { code: _c, ...rest } = query as Record<string, unknown>;
  void _c;
  const adminRun = useAdminReport(area === "admin" ? code : null, rest as never);
  const companyRun = useCompanyReport(area === "company" ? code : null, rest as never);
  const run = area === "admin" ? adminRun : companyRun;
  const canExport = usePermission(area === "admin" ? P.reportsExport : P.companyReportsExport);

  if (defs.isLoading) return <PageSkeleton />;
  if (defs.error) return <ErrorState error={defs.error} onRetry={() => defs.refetch()} />;

  const def = defs.data?.find((d) => d.code === code);
  if (!def) return <ReportCatalog defs={defs.data ?? []} onPick={(c) => set({ filters: { code: c } })} area={area} />;

  const f = params.filters;
  const has = (k: string) => def.filters.includes(k);
  const filters: ReportFilters = {
    from: f.from, to: f.to, companyId: f.companyId, userId: f.userId, status: f.status, type: f.type, search: params.search || null,
  };
  const result = run.data;
  const totalPages = result ? Math.max(1, Math.ceil(result.totalCount / result.pageSize)) : 1;

  return (
    <div className="space-y-4">
      <PageHeader
        eyebrow={<button type="button" className="no-print inline-flex items-center gap-1 hover:underline" onClick={() => set({ filters: { code: null, from: null, to: null, status: null, type: null, companyId: null, userId: null }, search: "" })}><ArrowRight className="size-3.5" /> همه گزارش‌ها</button>}
        title={def.title}
        description={def.description}
        actions={<>
          <Button variant="outline" size="sm" onClick={() => window.print()} disabled={!result}><Printer /> چاپ</Button>
          {canExport && <ExportMenu onExport={(format) => (area === "admin" ? exportAdminReport : exportCompanyReport)({ reportCode: def.code, format, filters })} />}
        </>}
      />

      <div className="no-print flex flex-wrap items-center gap-2 rounded-xl border bg-card p-3 shadow-card">
        {has("from") && <JalaliDateInput className="w-36" placeholder="از تاریخ" value={f.from} onChange={(v) => set({ filters: { from: v } })} />}
        {has("to") && <JalaliDateInput className="w-36" placeholder="تا تاریخ" value={f.to} onChange={(v) => set({ filters: { to: v } })} />}
        {has("status") && (
          <SimpleSelect className="w-40" allLabel="همه وضعیت‌ها" value={f.status} onChange={(v) => set({ filters: { status: v } })} options={statusOptions(def.code)} />
        )}
        {has("type") && (
          <SimpleSelect className="w-36" allLabel="همه انواع" value={f.type} onChange={(v) => set({ filters: { type: v } })} options={TX_TYPES.map((t) => ({ value: t as string, label: txTypeLabel[t] }))} />
        )}
        {area === "admin" && has("companyId") && (
          <LookupSelect className="w-52" endpoint="/admin/lookups/companies" placeholder="همه شرکت‌ها" value={f.companyId} onChange={(v) => set({ filters: { companyId: v } })} />
        )}
        {area === "admin" && has("userId") && (
          <LookupSelect className="w-52" endpoint="/admin/lookups/users" placeholder="همه کاربران" value={f.userId} onChange={(v) => set({ filters: { userId: v } })} />
        )}
        {has("search") && (
          <input aria-label="جستجو" placeholder="جستجو…" defaultValue={params.search} onKeyDown={(e) => e.key === "Enter" && set({ search: (e.target as HTMLInputElement).value })}
            className="h-9 w-48 rounded-lg border bg-background px-3 text-sm outline-none focus-visible:ring-3 focus-visible:ring-ring/50" />
        )}
      </div>

      <div className="print-area overflow-hidden rounded-xl border bg-card shadow-card">
        <div className="print-only p-4">
          <div className="text-lg font-bold">{def.title}</div>
          {result && <div className="text-xs">تاریخ تهیه: {formatDateTime(result.generatedAt)} — تعداد: {formatNumber(result.totalCount)}</div>}
        </div>
        {run.error ? (
          <ErrorState error={run.error} onRetry={() => run.refetch()} />
        ) : !result ? (
          <div className="space-y-2 p-4">{Array.from({ length: 6 }).map((_, i) => <Skeleton key={i} className="h-6" />)}</div>
        ) : result.rows.length === 0 ? (
          <EmptyState title="داده‌ای برای این گزارش وجود ندارد" description="بازه زمانی یا فیلترها را تغییر دهید." />
        ) : (
          <>
            <div className="flex items-center justify-between border-b px-4 py-2 text-xs text-muted-foreground">
              <span>{formatNumber(result.totalCount)} ردیف — تهیه‌شده در {formatDateTime(result.generatedAt)}</span>
              {result.includesSimulated && <SimulatedBadge />}
            </div>
            <div className="overflow-x-auto">
              <Table>
                <TableHeader>
                  <TableRow className="bg-muted/40">
                    {result.columns.map((c) => <TableHead key={c.key} className={`text-xs ${c.type === "money" || c.type === "number" ? "text-end" : ""}`}>{c.title}</TableHead>)}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {result.rows.map((r, i) => (
                    <TableRow key={i}>
                      {result.columns.map((c) => (
                        <TableCell key={c.key} className={`text-sm ${c.type === "money" || c.type === "number" ? "text-end tabular" : ""}`}>
                          {/serial|card|mobile|reference|ip|nationalId/.test(c.key) ? <span dir="ltr" className="ltr-num">{formatCell(r[c.key], c.type)}</span> : formatCell(r[c.key], c.type)}
                        </TableCell>
                      ))}
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
            <div className="no-print flex items-center justify-end gap-2 border-t px-4 py-3 text-sm">
              <Button variant="outline" size="icon-sm" aria-label="صفحه قبل" disabled={params.page <= 1} onClick={() => set({ page: params.page - 1 })}><ChevronRight /></Button>
              <span className="tabular">{formatNumber(params.page)} / {formatNumber(totalPages)}</span>
              <Button variant="outline" size="icon-sm" aria-label="صفحه بعد" disabled={params.page >= totalPages} onClick={() => set({ page: params.page + 1 })}><ChevronLeft /></Button>
            </div>
          </>
        )}
      </div>
    </div>
  );
}

function ReportCatalog({ defs, onPick, area }: { defs: ReportDefinition[]; onPick: (code: string) => void; area: "admin" | "company" }) {
  return (
    <div>
      <PageHeader title={area === "admin" ? "مرکز گزارش" : "گزارش‌های شرکت"} description="گزارش مورد نظر را انتخاب کنید. همه گزارش‌ها قابلیت فیلتر، چاپ و خروجی دارند." />
      {defs.length === 0 ? (
        <EmptyState title="گزارشی در دسترس نیست" />
      ) : (
        <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
          {defs.map((d) => (
            <button key={d.code} type="button" onClick={() => onPick(d.code)}
              className="group flex items-start gap-3 rounded-xl border bg-card p-4 text-start shadow-card transition hover:border-area/30 hover:shadow-raised">
              <div className="flex size-10 shrink-0 items-center justify-center rounded-lg bg-area-soft text-area"><BarChart3 className="size-5" /></div>
              <div className="min-w-0 flex-1">
                <div className="font-semibold">{d.title}</div>
                <p className="mt-1 text-xs leading-relaxed text-muted-foreground">{d.description}</p>
              </div>
              <ChevronLeft className="size-4 self-center text-muted-foreground transition group-hover:-translate-x-0.5" />
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
