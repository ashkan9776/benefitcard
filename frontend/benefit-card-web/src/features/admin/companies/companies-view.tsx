"use client";

import { MoreHorizontal, Plus } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { PageHeader, Ltr } from "@/components/common/page-header";
import { ActiveBadge } from "@/components/common/status-badges";
import { useConfirm } from "@/components/forms/confirm-dialog";
import { SimpleSelect } from "@/components/forms/simple-select";
import { DataTable, type Column } from "@/components/tables/data-table";
import { ExportMenu } from "@/features/shared/export-menu";
import { useListParams } from "@/hooks/use-list-params";
import { errorMessage } from "@/lib/api/errors";
import { P } from "@/lib/permissions";
import { RequirePermission, usePermission } from "@/lib/permissions/guard";
import { formatDate, formatNumber } from "@/lib/utils/format";
import { companyTypeLabel } from "@/lib/utils/labels";
import type { CompanyListItem, CompanyType } from "@/types/api";
import { exportAdminReport, useCompanies, useCompanyStatus } from "../api";

export function CompaniesView() {
  const { params, set, query } = useListParams();
  const { data, isLoading, isFetching, error, refetch } = useCompanies(query);
  const status = useCompanyStatus();
  const confirm = useConfirm();
  const router = useRouter();
  const canUpdate = usePermission(P.companiesUpdate);

  const toggle = (c: CompanyListItem) =>
    confirm.ask(
      {
        title: c.isActive ? `غیرفعال‌سازی «${c.name}»` : `فعال‌سازی «${c.name}»`,
        description: c.isActive ? "با غیرفعال شدن شرکت، دسترسی مدیران و کارکنان آن به پنل شرکت قطع می‌شود. اطلاعات حذف نمی‌شود." : "دسترسی اعضای فعال شرکت دوباره برقرار می‌شود.",
        destructive: c.isActive, confirmLabel: c.isActive ? "غیرفعال‌سازی" : "فعال‌سازی", reason: c.isActive ? "required" : "optional",
      },
      async (reason) => {
        try { await status.mutateAsync({ id: c.id, isActive: !c.isActive, reason }); toast.success("وضعیت شرکت به‌روزرسانی شد."); }
        catch (e) { toast.error(errorMessage(e)); throw e; }
      },
    );

  const columns: Column<CompanyListItem>[] = [
    { id: "name", header: "نام شرکت", meta: { sortKey: "name" }, cell: ({ row }) => (
      <Link href={`/admin/companies/${row.original.id}`} className="font-medium hover:text-primary hover:underline" onClick={(e) => e.stopPropagation()}>{row.original.name}</Link>
    ) },
    { id: "type", header: "نوع", cell: ({ row }) => companyTypeLabel[row.original.companyType] },
    { id: "nationalId", header: "شناسه/کد ملی", meta: { sortKey: "nationalId" }, cell: ({ row }) => <Ltr>{row.original.nationalId}</Ltr> },
    { id: "owner", header: "مدیر", cell: ({ row }) => row.original.ownerName ?? "—" },
    { id: "mobile", header: "موبایل", cell: ({ row }) => <Ltr>{row.original.mobile}</Ltr> },
    { id: "cards", header: "کارت‌ها", meta: { sortKey: "cardCount" }, cell: ({ row }) => <span className="tabular">{formatNumber(row.original.cardCount)}</span> },
    { id: "members", header: "اعضا", meta: { sortKey: "memberCount" }, cell: ({ row }) => <span className="tabular">{formatNumber(row.original.memberCount)}</span> },
    { id: "status", header: "وضعیت", meta: { sortKey: "isActive" }, cell: ({ row }) => <ActiveBadge active={row.original.isActive} /> },
    { id: "createdAt", header: "تاریخ ثبت", meta: { sortKey: "createdAt" }, cell: ({ row }) => <span className="tabular">{formatDate(row.original.createdAt)}</span> },
    { id: "actions", header: "", enableHiding: false, cell: ({ row }) => (
      <div onClick={(e) => e.stopPropagation()}>
        <DropdownMenu>
          <DropdownMenuTrigger asChild><Button variant="ghost" size="icon-sm" aria-label="عملیات"><MoreHorizontal /></Button></DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuItem onSelect={() => router.push(`/admin/companies/${row.original.id}`)}>مشاهده جزئیات</DropdownMenuItem>
            <DropdownMenuItem onSelect={() => router.push(`/admin/companies/${row.original.id}?tab=members`)}>اعضا</DropdownMenuItem>
            <DropdownMenuItem onSelect={() => router.push(`/admin/companies/${row.original.id}?tab=cards`)}>کارت‌ها</DropdownMenuItem>
            {canUpdate && <>
              <DropdownMenuItem onSelect={() => router.push(`/admin/companies/${row.original.id}?tab=edit`)}>ویرایش</DropdownMenuItem>
              <DropdownMenuSeparator />
              <DropdownMenuItem variant={row.original.isActive ? "destructive" : "default"} onSelect={() => toggle(row.original)}>
                {row.original.isActive ? "غیرفعال‌سازی" : "فعال‌سازی"}
              </DropdownMenuItem>
            </>}
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    ) },
  ];

  return (
    <div>
      <PageHeader title="شرکت‌ها" description="مدیریت شرکت‌ها و اشخاص حقیقی/حقوقی طرف قرارداد"
        actions={<>
          <RequirePermission permission={P.reportsExport}>
            <ExportMenu onExport={(format) => exportAdminReport({ reportCode: "companies", format, filters: { status: params.filters.status, search: params.search || null } })} />
          </RequirePermission>
          <RequirePermission permission={P.companiesCreate}>
            <Button asChild size="sm"><Link href="/admin/companies/new"><Plus /> شرکت جدید</Link></Button>
          </RequirePermission>
        </>} />
      <DataTable
        columns={columns} data={data?.items} getRowId={(r) => r.id} total={data?.totalCount}
        page={params.page} pageSize={params.pageSize} onPageChange={(page) => set({ page })} onPageSizeChange={(pageSize) => set({ pageSize })}
        sort={params.sort ?? "createdAt"} order={params.order ?? "desc"} onSortChange={(sort, order) => set({ sort, order })}
        isLoading={isLoading} isFetching={isFetching} error={error} onRetry={() => refetch()}
        search={{ value: params.search, onChange: (search) => set({ search }), placeholder: "نام، شناسه ملی، موبایل یا مدیر…" }}
        toolbar={<>
          <SimpleSelect className="w-32" allLabel="همه انواع" value={params.filters.companyType as CompanyType | undefined}
            onChange={(v) => set({ filters: { companyType: v } })} options={[{ value: "Legal", label: "حقوقی" }, { value: "Individual", label: "حقیقی" }]} />
          <SimpleSelect className="w-32" allLabel="همه وضعیت‌ها" value={params.filters.isActive as "true" | "false" | undefined}
            onChange={(v) => set({ filters: { isActive: v } })} options={[{ value: "true", label: "فعال" }, { value: "false", label: "غیرفعال" }]} />
        </>}
        onRowClick={(r) => router.push(`/admin/companies/${r.id}`)}
        emptyTitle="شرکتی یافت نشد" storageKey="admin-companies"
        mobileRow={(c) => (
          <div className="space-y-1.5">
            <div className="flex items-center justify-between gap-2"><span className="truncate font-medium">{c.name}</span><ActiveBadge active={c.isActive} /></div>
            <div className="flex justify-between text-xs text-muted-foreground"><span>{companyTypeLabel[c.companyType]} · {c.ownerName ?? "—"}</span><span>{formatNumber(c.cardCount)} کارت</span></div>
          </div>
        )}
      />
      {confirm.dialog}
    </div>
  );
}
