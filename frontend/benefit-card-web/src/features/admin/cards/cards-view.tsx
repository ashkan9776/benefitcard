"use client";

import { MoreHorizontal, Plus, Printer, UserMinus, UserPlus } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { Ltr, PageHeader } from "@/components/common/page-header";
import { CardStatusBadge, SimulatedBadge } from "@/components/common/status-badges";
import { JalaliDateInput } from "@/components/forms/jalali-date-input";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { DataTable, type Column } from "@/components/tables/data-table";
import { ExportMenu } from "@/features/shared/export-menu";
import { useListParams } from "@/hooks/use-list-params";
import { P } from "@/lib/permissions";
import { RequirePermission, usePermissions } from "@/lib/permissions/guard";
import { formatDate, formatMoney, formatSerial } from "@/lib/utils/format";
import { CARD_STATUSES, cardStatusAction, cardStatusLabel } from "@/lib/utils/labels";
import type { CardListItem, CardStatus } from "@/types/api";
import { exportAdminReport, useAdminCards } from "../api";
import { AssignCardsDialog, SendCardSmsDialog, useCardCommands } from "./card-actions";

/** Next statuses reachable from each status (mirror of backend CardStatusRules; the API re-validates). */
const NEXT: Record<CardStatus, CardStatus[]> = {
  Created: ["Active", "Cancelled"], Active: ["Suspended", "Expired", "Cancelled"], Suspended: ["Active", "Expired", "Cancelled"], Expired: [], Cancelled: [],
};

export function CardsTable({ fixed, title = true }: { fixed?: { companyId?: string; userId?: string }; title?: boolean }) {
  const { params, set, query } = useListParams();
  const q = { ...query, ...fixed };
  const { data, isLoading, isFetching, error, refetch } = useAdminCards(q);
  const [selection, setSelection] = useState<string[]>([]);
  const [assignOpen, setAssignOpen] = useState(false);
  const [smsCard, setSmsCard] = useState<string | null>(null);
  const can = usePermissions();
  const cmd = useCardCommands(() => setSelection([]));
  const router = useRouter();
  const f = params.filters;

  const columns: Column<CardListItem>[] = [
    { id: "serial", header: "شماره سریال", meta: { sortKey: "serial" }, cell: ({ row }) => (
      <Link href={`/admin/cards/${row.original.id}`} onClick={(e) => e.stopPropagation()} className="font-mono text-[13px] hover:text-primary hover:underline">
        <Ltr>{row.original.serial ? formatSerial(row.original.serial) : row.original.serialMasked}</Ltr>
      </Link>
    ) },
    { id: "status", header: "وضعیت", meta: { sortKey: "status" }, cell: ({ row }) => <CardStatusBadge status={row.original.status} /> },
    ...(fixed?.companyId ? [] : [{ id: "company", header: "شرکت", meta: { sortKey: "companyName" }, cell: ({ row }) => <span className="block max-w-40 truncate">{row.original.companyName ?? <span className="text-muted-foreground">تخصیص‌نیافته</span>}</span> } as Column<CardListItem>]),
    { id: "holder", header: "دارنده", meta: { sortKey: "holderName" }, cell: ({ row }) => row.original.holderName ?? <span className="text-muted-foreground">—</span> },
    { id: "expiry", header: "انقضا", meta: { sortKey: "expirationDate" }, cell: ({ row }) => <span className="tabular">{formatDate(row.original.expirationDate)}</span> },
    { id: "balance", header: "مانده", meta: { sortKey: "balance" }, cell: ({ row }) => row.original.balance == null
      ? <span className="text-xs text-muted-foreground">نامشخص</span>
      : <span className="flex items-center gap-1 tabular">{formatMoney(row.original.balance)}{row.original.isBalanceSimulated && <SimulatedBadge />}</span> },
    { id: "label", header: "برچسب", cell: ({ row }) => row.original.label ?? "—" },
    { id: "createdAt", header: "تاریخ صدور", meta: { sortKey: "createdAt" }, cell: ({ row }) => <span className="tabular">{formatDate(row.original.createdAt)}</span> },
    { id: "actions", header: "", enableHiding: false, cell: ({ row }) => {
      const c = row.original;
      return (
        <div onClick={(e) => e.stopPropagation()}>
          <DropdownMenu>
            <DropdownMenuTrigger asChild><Button variant="ghost" size="icon-sm" aria-label="عملیات کارت"><MoreHorizontal /></Button></DropdownMenuTrigger>
            <DropdownMenuContent align="end">
              <DropdownMenuItem onSelect={() => router.push(`/admin/cards/${c.id}`)}>جزئیات و تراکنش‌ها</DropdownMenuItem>
              {can(P.cardsStatusUpdate) && NEXT[c.status].length > 0 && <DropdownMenuSeparator />}
              {can(P.cardsStatusUpdate) && NEXT[c.status].map((s) => (
                <DropdownMenuItem key={s} variant={s === "Cancelled" ? "destructive" : "default"}
                  disabled={s === "Active" && !c.assignedUserId} onSelect={() => cmd.changeStatus(c.id, s)}>
                  {cardStatusAction[s]}{s === "Active" && !c.assignedUserId ? " (نیازمند دارنده)" : ""}
                </DropdownMenuItem>
              ))}
              {can(P.cardsAssign) && <DropdownMenuSeparator />}
              {can(P.cardsAssign) && <DropdownMenuItem onSelect={() => { setSelection([c.id]); setAssignOpen(true); }}>تخصیص…</DropdownMenuItem>}
              {can(P.cardsAssign) && c.assignedUserId && <DropdownMenuItem onSelect={() => cmd.unassign([c.id], "user")}>آزادسازی از دارنده</DropdownMenuItem>}
              {can(P.cardsAssign) && c.companyId && <DropdownMenuItem onSelect={() => cmd.unassign([c.id], "company")}>آزادسازی از شرکت</DropdownMenuItem>}
              {can(P.smsSend) && c.assignedUserId && <DropdownMenuItem onSelect={() => setSmsCard(c.id)}>ارسال پیامک</DropdownMenuItem>}
            </DropdownMenuContent>
          </DropdownMenu>
        </div>
      );
    } },
  ];

  const filters = { companyId: fixed?.companyId ?? f.companyId, userId: fixed?.userId, status: f.status, search: params.search || null };
  // Company filter can come from the URL / parent page; resolve its display name from the loaded rows.
  const defaultCompanyId = fixed?.companyId ?? f.companyId;
  const defaultCompanyName = data?.items.find((c) => c.companyId === defaultCompanyId)?.companyName ?? null;

  return (
    <>
      {title && (
        <PageHeader title="کارت‌ها" description="جستجو، تخصیص و مدیریت چرخه عمر کارت‌های رفاهی"
          actions={<>
            <Button variant="outline" size="sm" onClick={() => window.print()}><Printer /> چاپ</Button>
            <RequirePermission permission={P.reportsExport}>
              <ExportMenu onExport={(format) => exportAdminReport({ reportCode: "cards", format, filters })} />
            </RequirePermission>
            <RequirePermission permission={P.cardsCreate}>
              <Button asChild size="sm"><Link href="/admin/cards/generate"><Plus /> صدور کارت</Link></Button>
            </RequirePermission>
          </>} />
      )}
      <DataTable
        columns={columns} data={data?.items} getRowId={(r) => r.id} total={data?.totalCount}
        page={params.page} pageSize={params.pageSize} onPageChange={(page) => set({ page })} onPageSizeChange={(pageSize) => set({ pageSize })}
        sort={params.sort ?? "createdAt"} order={params.order ?? "desc"} onSortChange={(sort, order) => set({ sort, order })}
        isLoading={isLoading} isFetching={isFetching} error={error} onRetry={() => refetch()}
        search={{ value: params.search, onChange: (search) => set({ search }), placeholder: "سریال، دارنده، موبایل یا شرکت…" }}
        selectable={can(P.cardsAssign)} selection={selection} onSelectionChange={setSelection}
        bulkActions={(ids) => <>
          <Button size="xs" onClick={() => setAssignOpen(true)}><UserPlus /> تخصیص</Button>
          <Button size="xs" variant="outline" onClick={() => cmd.unassign(ids, "user")}><UserMinus /> آزادسازی از دارنده</Button>
          <Button size="xs" variant="outline" onClick={() => cmd.unassign(ids, "company")}>آزادسازی از شرکت</Button>
        </>}
        toolbar={<>
          <SimpleSelect className="w-36" allLabel="همه وضعیت‌ها" value={f.status as CardStatus | undefined} onChange={(v) => set({ filters: { status: v } })}
            options={CARD_STATUSES.map((s) => ({ value: s, label: cardStatusLabel[s] }))} />
          {!fixed?.companyId && <LookupSelect className="w-48" endpoint="/admin/lookups/companies" placeholder="همه شرکت‌ها" value={f.companyId} selectedLabel={defaultCompanyName} onChange={(v) => set({ filters: { companyId: v } })} />}
          <SimpleSelect className="w-36" allLabel="تخصیص: همه" value={f.assigned as "true" | "false" | undefined} onChange={(v) => set({ filters: { assigned: v } })}
            options={[{ value: "true", label: "دارای دارنده" }, { value: "false", label: "بدون دارنده" }]} />
          <JalaliDateInput className="w-36" placeholder="انقضا از" value={f.expiresFrom} onChange={(v) => set({ filters: { expiresFrom: v } })} />
          <JalaliDateInput className="w-36" placeholder="انقضا تا" value={f.expiresTo} onChange={(v) => set({ filters: { expiresTo: v } })} />
        </>}
        onRowClick={(r) => router.push(`/admin/cards/${r.id}`)}
        emptyTitle="کارتی یافت نشد" emptyDescription="فیلترها را تغییر دهید یا کارت جدید صادر کنید." storageKey="admin-cards"
        mobileRow={(c) => (
          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2"><Ltr className="font-mono text-sm">{c.serialMasked}</Ltr><CardStatusBadge status={c.status} /></div>
            <div className="flex justify-between text-xs text-muted-foreground"><span>{c.holderName ?? "بدون دارنده"} · {c.companyName ?? "—"}</span><span className="tabular">{formatDate(c.expirationDate)}</span></div>
          </div>
        )}
      />
      <AssignCardsDialog open={assignOpen} onOpenChange={setAssignOpen} cardIds={selection} defaultCompanyId={defaultCompanyId} defaultCompanyName={defaultCompanyName} onDone={() => setSelection([])} />
      <SendCardSmsDialog cardId={smsCard} onClose={() => setSmsCard(null)} />
      {cmd.dialog}
    </>
  );
}

export function CardsView() {
  return <CardsTable />;
}

