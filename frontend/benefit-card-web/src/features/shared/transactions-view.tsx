"use client";

import { useState } from "react";
import { DataTable, type Column } from "@/components/tables/data-table";
import { JalaliDateInput } from "@/components/forms/jalali-date-input";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { Ltr } from "@/components/common/page-header";
import { SimulatedBadge, TxStatusBadge } from "@/components/common/status-badges";
import { useListParams } from "@/hooks/use-list-params";
import { formatDateTime, formatMoney } from "@/lib/utils/format";
import { TX_STATUSES, TX_TYPES, txStatusLabel, txTypeLabel } from "@/lib/utils/labels";
import type { ReportFilters, Transaction, TransactionStatus, TransactionType } from "@/types/api";
import { usePaged } from "./query";
import { ExportMenu } from "./export-menu";
import { TransactionDetailSheet } from "./transaction-detail";

type Area = "admin" | "company" | "personal";

const PATHS: Record<Area, string> = { admin: "/admin/transactions", company: "/company/transactions", personal: "/me/transactions" };

function columns(area: Area): Column<Transaction>[] {
  const cols: Column<Transaction>[] = [
    { id: "date", header: "تاریخ", meta: { sortKey: "transactionDate" }, cell: ({ row }) => <span className="tabular whitespace-nowrap">{formatDateTime(row.original.transactionDate)}</span> },
    { id: "type", header: "نوع", meta: { sortKey: "type" }, cell: ({ row }) => txTypeLabel[row.original.transactionType] },
    { id: "merchant", header: "پذیرنده", meta: { sortKey: "merchant" }, cell: ({ row }) => <span className="block max-w-48 truncate">{row.original.merchantName ?? "—"}</span> },
    { id: "card", header: "کارت", cell: ({ row }) => <Ltr className="text-xs text-muted-foreground">{row.original.cardSerialMasked}</Ltr> },
  ];
  if (area !== "personal") cols.push({ id: "user", header: "دارنده", cell: ({ row }) => row.original.userFullName ?? "—" });
  if (area === "admin") cols.push({ id: "company", header: "شرکت", cell: ({ row }) => <span className="block max-w-40 truncate">{row.original.companyName ?? "—"}</span> });
  cols.push(
    { id: "ref", header: "شماره مرجع", meta: { label: "شماره مرجع" }, cell: ({ row }) => <Ltr className="text-xs">{row.original.referenceNumber}</Ltr> },
    { id: "status", header: "وضعیت", meta: { sortKey: "status" }, cell: ({ row }) => <div className="flex items-center gap-1.5"><TxStatusBadge status={row.original.status} />{row.original.isSimulated && <SimulatedBadge />}</div> },
    { id: "amount", header: "مبلغ", meta: { sortKey: "amount", className: "text-end" }, cell: ({ row }) => <span className={`tabular font-medium ${row.original.transactionType === "Purchase" ? "" : "text-success"}`}>{formatMoney(row.original.amount)}</span> },
  );
  return cols;
}

const COLS: Record<Area, Column<Transaction>[]> = { admin: columns("admin"), company: columns("company"), personal: columns("personal") };

export function TransactionsView({
  area, fixed, onExport,
}: { area: Area; fixed?: Record<string, string>; onExport?: (format: "xlsx" | "pdf", filters: ReportFilters) => Promise<unknown> }) {
  const { params, set, query } = useListParams();
  const q = { ...query, ...fixed };
  const { data, isLoading, isFetching, error, refetch } = usePaged<Transaction>([area === "personal" ? "me" : area, "transactions", fixed ?? {}], PATHS[area], q);
  const [detail, setDetail] = useState<Transaction | null>(null);
  const f = params.filters;

  const toolbar = (
    <>
      <JalaliDateInput className="w-36" placeholder="از تاریخ" value={f.from} onChange={(v) => set({ filters: { from: v } })} max={f.to} />
      <JalaliDateInput className="w-36" placeholder="تا تاریخ" value={f.to} onChange={(v) => set({ filters: { to: v } })} min={f.from} />
      <SimpleSelect className="w-36" allLabel="همه انواع" value={f.type as TransactionType | undefined} onChange={(v) => set({ filters: { type: v } })}
        options={TX_TYPES.map((t) => ({ value: t, label: txTypeLabel[t] }))} />
      <SimpleSelect className="w-36" allLabel="همه وضعیت‌ها" value={f.status as TransactionStatus | undefined} onChange={(v) => set({ filters: { status: v } })}
        options={TX_STATUSES.map((s) => ({ value: s, label: txStatusLabel[s] }))} />
      {area === "admin" && !fixed?.companyId && (
        <LookupSelect className="w-48" endpoint="/admin/lookups/companies" placeholder="همه شرکت‌ها" value={f.companyId} onChange={(v) => set({ filters: { companyId: v } })} />
      )}
      {area === "admin" && !fixed?.userId && (
        <LookupSelect className="w-48" endpoint="/admin/lookups/users" placeholder="همه کاربران" value={f.userId} onChange={(v) => set({ filters: { userId: v } })} />
      )}
      {onExport && (
        <ExportMenu onExport={(format) => onExport(format, {
          from: f.from, to: f.to, companyId: f.companyId ?? fixed?.companyId, userId: f.userId ?? fixed?.userId, type: f.type, status: f.status, search: params.search || null,
        })} />
      )}
    </>
  );

  return (
    <>
      <DataTable
        columns={COLS[area]}
        data={data?.items}
        getRowId={(r) => r.id}
        total={data?.totalCount}
        page={params.page}
        pageSize={params.pageSize}
        onPageChange={(page) => set({ page })}
        onPageSizeChange={(pageSize) => set({ pageSize })}
        sort={params.sort ?? "transactionDate"}
        order={params.order ?? "desc"}
        onSortChange={(sort, order) => set({ sort, order })}
        isLoading={isLoading}
        isFetching={isFetching}
        error={error}
        onRetry={() => refetch()}
        search={{ value: params.search, onChange: (search) => set({ search }), placeholder: "شماره مرجع یا پذیرنده…" }}
        toolbar={toolbar}
        emptyTitle="تراکنشی یافت نشد"
        emptyDescription="در صورت عدم اتصال منبع تراکنش، این فهرست خالی است. فیلترها را نیز بررسی کنید."
        onRowClick={setDetail}
        storageKey={`tx-${area}`}
        mobileRow={(t) => (
          <div className="flex items-center justify-between gap-3">
            <div className="min-w-0 space-y-1">
              <div className="truncate font-medium">{t.merchantName ?? txTypeLabel[t.transactionType]}</div>
              <div className="text-xs text-muted-foreground tabular">{formatDateTime(t.transactionDate)}</div>
            </div>
            <div className="space-y-1 text-end">
              <div className={`tabular font-semibold ${t.transactionType === "Purchase" ? "" : "text-success"}`}>{formatMoney(t.amount)}</div>
              <div className="flex justify-end gap-1"><TxStatusBadge status={t.status} />{t.isSimulated && <SimulatedBadge />}</div>
            </div>
          </div>
        )}
      />
      <TransactionDetailSheet tx={detail} onClose={() => setDetail(null)} showUser={area !== "personal"} />
    </>
  );
}
