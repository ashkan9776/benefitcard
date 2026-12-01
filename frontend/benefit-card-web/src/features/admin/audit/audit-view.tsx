"use client";

import { useState } from "react";
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from "@/components/ui/sheet";
import { Ltr, PageHeader } from "@/components/common/page-header";
import { AuditResultBadge } from "@/components/common/status-badges";
import { JalaliDateInput } from "@/components/forms/jalali-date-input";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { DataTable, type Column } from "@/components/tables/data-table";
import { RequirePermission } from "@/lib/permissions/guard";
import { P } from "@/lib/permissions";
import { ExportMenu } from "@/features/shared/export-menu";
import { useListParams } from "@/hooks/use-list-params";
import { formatDateTime } from "@/lib/utils/format";
import { auditResultLabel } from "@/lib/utils/labels";
import type { AuditLog, AuditResult } from "@/types/api";
import { exportAdminReport, useAuditActions, useAuditLogs } from "../api";

function Json({ value }: { value?: string | null }) {
  if (!value) return <span className="text-muted-foreground">—</span>;
  let pretty = value;
  try { pretty = JSON.stringify(JSON.parse(value), null, 2); } catch { /* raw */ }
  return <pre dir="ltr" className="max-h-64 overflow-auto rounded-lg bg-slate-950 p-3 text-start text-[11px] leading-relaxed text-slate-100">{pretty}</pre>;
}

export function AuditView() {
  const { params, set, query } = useListParams(30);
  const { data, isLoading, isFetching, error, refetch } = useAuditLogs(query);
  const { data: actions } = useAuditActions();
  const [detail, setDetail] = useState<AuditLog | null>(null);
  const f = params.filters;

  const columns: Column<AuditLog>[] = [
    { id: "date", header: "زمان", cell: ({ row }) => <span className="tabular whitespace-nowrap text-xs">{formatDateTime(row.original.createdAt)}</span> },
    { id: "actor", header: "کاربر", cell: ({ row }) => row.original.actorName ?? <span className="text-muted-foreground">سیستم / ناشناس</span> },
    { id: "action", header: "عملیات", cell: ({ row }) => <Ltr className="font-mono text-xs">{row.original.action}</Ltr> },
    { id: "entity", header: "موجودیت", cell: ({ row }) => row.original.entityType ? <Ltr className="text-xs text-muted-foreground">{row.original.entityType}{row.original.entityId ? `:${row.original.entityId.slice(0, 13)}` : ""}</Ltr> : "—" },
    { id: "company", header: "شرکت", cell: ({ row }) => row.original.companyName ?? "—" },
    { id: "result", header: "نتیجه", cell: ({ row }) => <AuditResultBadge result={row.original.result} /> },
    { id: "ip", header: "IP", cell: ({ row }) => <Ltr className="text-xs">{row.original.ipAddress ?? "—"}</Ltr> },
  ];

  return (
    <div>
      <PageHeader title="لاگ ممیزی" description="ثبت غیرقابل تغییر عملیات حساس و رخدادهای امنیتی"
        actions={<RequirePermission permission={P.reportsExport}><ExportMenu onExport={(format) => exportAdminReport({ reportCode: "audit", format, filters: { from: f.from, to: f.to, companyId: f.companyId, userId: f.actorUserId, search: params.search || null } })} /></RequirePermission>} />
      <DataTable columns={columns} data={data?.items} getRowId={(r) => String(r.id)} total={data?.totalCount}
        page={params.page} pageSize={params.pageSize} onPageChange={(page) => set({ page })} onPageSizeChange={(pageSize) => set({ pageSize })}
        isLoading={isLoading} isFetching={isFetching} error={error} onRetry={() => refetch()}
        search={{ value: params.search, onChange: (search) => set({ search }), placeholder: "عملیات، شناسه، IP یا Request ID…" }}
        toolbar={<>
          <JalaliDateInput className="w-36" placeholder="از تاریخ" value={f.from} onChange={(v) => set({ filters: { from: v } })} />
          <JalaliDateInput className="w-36" placeholder="تا تاریخ" value={f.to} onChange={(v) => set({ filters: { to: v } })} />
          <SimpleSelect className="w-48" allLabel="همه عملیات" value={f.action} onChange={(v) => set({ filters: { action: v } })} options={(actions ?? []).map((a) => ({ value: a, label: a }))} />
          <SimpleSelect className="w-32" allLabel="همه نتایج" value={f.result as AuditResult | undefined} onChange={(v) => set({ filters: { result: v } })}
            options={(["Success", "Failure", "Denied"] as AuditResult[]).map((r) => ({ value: r, label: auditResultLabel[r] }))} />
          <LookupSelect className="w-44" endpoint="/admin/lookups/users" placeholder="کاربر…" value={f.actorUserId} onChange={(v) => set({ filters: { actorUserId: v } })} />
          <LookupSelect className="w-44" endpoint="/admin/lookups/companies" placeholder="شرکت…" value={f.companyId} onChange={(v) => set({ filters: { companyId: v } })} />
        </>}
        onRowClick={setDetail} emptyTitle="رویدادی یافت نشد" storageKey="admin-audit"
        mobileRow={(a) => (
          <div className="space-y-1">
            <div className="flex justify-between gap-2"><Ltr className="font-mono text-xs">{a.action}</Ltr><AuditResultBadge result={a.result} /></div>
            <div className="text-xs text-muted-foreground">{a.actorName ?? "سیستم"} · {formatDateTime(a.createdAt)}</div>
          </div>
        )} />
      <Sheet open={!!detail} onOpenChange={(o) => !o && setDetail(null)}>
        <SheetContent side="left" className="w-full overflow-y-auto sm:max-w-lg">
          {detail && (
            <>
              <SheetHeader>
                <SheetTitle><Ltr className="font-mono">{detail.action}</Ltr></SheetTitle>
                <SheetDescription>{formatDateTime(detail.createdAt)}</SheetDescription>
              </SheetHeader>
              <div className="space-y-4 px-4 pb-6 text-sm">
                <dl className="divide-y">
                  {[
                    ["نتیجه", <AuditResultBadge key="r" result={detail.result} />], ["کاربر", detail.actorName ?? "—"], ["شرکت", detail.companyName ?? "—"],
                    ["موجودیت", <Ltr key="e">{detail.entityType ?? "—"}</Ltr>], ["شناسه", <Ltr key="i" className="text-xs">{detail.entityId ?? "—"}</Ltr>],
                    ["IP", <Ltr key="ip">{detail.ipAddress ?? "—"}</Ltr>], ["Request ID", <Ltr key="rq" className="text-xs">{detail.requestId ?? "—"}</Ltr>],
                    ["توضیح", detail.details ?? "—"],
                  ].map(([k, v]) => <div key={String(k)} className="flex justify-between gap-4 py-2"><dt className="text-muted-foreground">{k}</dt><dd className="text-end">{v}</dd></div>)}
                </dl>
                <div><div className="mb-1 text-xs text-muted-foreground">مرورگر</div><p dir="ltr" className="break-all text-start text-xs">{detail.userAgent ?? "—"}</p></div>
                <div><div className="mb-1 text-xs text-muted-foreground">مقادیر قبلی</div><Json value={detail.oldValues} /></div>
                <div><div className="mb-1 text-xs text-muted-foreground">مقادیر جدید</div><Json value={detail.newValues} /></div>
              </div>
            </>
          )}
        </SheetContent>
      </Sheet>
    </div>
  );
}
