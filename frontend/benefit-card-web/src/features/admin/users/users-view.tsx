"use client";

import { FileUp, MoreHorizontal, Plus, ShieldCheck } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { Ltr, PageHeader } from "@/components/common/page-header";
import { ActiveBadge } from "@/components/common/status-badges";
import { useConfirm } from "@/components/forms/confirm-dialog";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { DataTable, type Column } from "@/components/tables/data-table";
import { useListParams } from "@/hooks/use-list-params";
import { errorMessage } from "@/lib/api/errors";
import { P } from "@/lib/permissions";
import { RequirePermission, usePermission } from "@/lib/permissions/guard";
import { formatDate, formatDateTime, formatNumber } from "@/lib/utils/format";
import type { UserListItem } from "@/types/api";
import { useUserMutations, useUsers } from "../api";
import { UserFormDialog } from "./user-form-dialog";

export function UsersView() {
  const { params, set, query } = useListParams();
  const { data, isLoading, isFetching, error, refetch } = useUsers(query);
  const { status } = useUserMutations();
  const [createOpen, setCreateOpen] = useState(false);
  const confirm = useConfirm();
  const router = useRouter();
  const canUpdate = usePermission(P.usersUpdate);

  const columns: Column<UserListItem>[] = [
    { id: "name", header: "نام", meta: { sortKey: "fullName" }, cell: ({ row }) => (
      <Link href={`/admin/users/${row.original.id}`} onClick={(e) => e.stopPropagation()} className="inline-flex items-center gap-1.5 font-medium hover:text-primary hover:underline">
        {row.original.fullName}{row.original.isSystemAdmin && <ShieldCheck className="size-3.5 text-brand-deep" aria-label="مدیر سیستم" />}
      </Link>
    ) },
    { id: "mobile", header: "موبایل", meta: { sortKey: "mobile" }, cell: ({ row }) => <Ltr>{row.original.mobile}</Ltr> },
    { id: "nc", header: "کد ملی", cell: ({ row }) => row.original.nationalCode ? <Ltr>{row.original.nationalCode}</Ltr> : "—" },
    { id: "memberships", header: "عضویت فعال", cell: ({ row }) => <span className="tabular">{formatNumber(row.original.membershipCount)}</span> },
    { id: "cards", header: "کارت", meta: { sortKey: "cardCount" }, cell: ({ row }) => <span className="tabular">{formatNumber(row.original.cardCount)}</span> },
    { id: "lastLogin", header: "آخرین ورود", meta: { sortKey: "lastLoginAt" }, cell: ({ row }) => <span className="tabular text-xs">{formatDateTime(row.original.lastLoginAt)}</span> },
    { id: "status", header: "وضعیت", meta: { sortKey: "isActive" }, cell: ({ row }) => <ActiveBadge active={row.original.isActive} /> },
    { id: "createdAt", header: "تاریخ ثبت", meta: { sortKey: "createdAt" }, cell: ({ row }) => <span className="tabular">{formatDate(row.original.createdAt)}</span> },
    { id: "actions", header: "", enableHiding: false, cell: ({ row }) => (
      <div onClick={(e) => e.stopPropagation()}>
        <DropdownMenu>
          <DropdownMenuTrigger asChild><Button variant="ghost" size="icon-sm" aria-label="عملیات"><MoreHorizontal /></Button></DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuItem onSelect={() => router.push(`/admin/users/${row.original.id}`)}>جزئیات</DropdownMenuItem>
            {canUpdate && (
              <DropdownMenuItem variant={row.original.isActive ? "destructive" : "default"} onSelect={() => confirm.ask(
                { title: row.original.isActive ? `غیرفعال‌سازی ${row.original.fullName}` : `فعال‌سازی ${row.original.fullName}`, description: row.original.isActive ? "کاربر از همه نشست‌ها خارج می‌شود و دیگر نمی‌تواند وارد شود." : undefined, destructive: row.original.isActive, reason: row.original.isActive ? "required" : "optional" },
                async (reason) => {
                  try { await status.mutateAsync({ id: row.original.id, isActive: !row.original.isActive, reason }); toast.success("وضعیت کاربر تغییر کرد."); }
                  catch (e) { toast.error(errorMessage(e)); throw e; }
                })}>{row.original.isActive ? "غیرفعال‌سازی" : "فعال‌سازی"}</DropdownMenuItem>
            )}
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    ) },
  ];

  return (
    <div>
      <PageHeader title="کاربران" description="همه کاربران سامانه، عضویت‌ها و کارت‌های آنان"
        actions={<>
          <RequirePermission permission={P.usersImport}><Button asChild variant="outline" size="sm"><Link href="/admin/users/import"><FileUp /> ورود از اکسل</Link></Button></RequirePermission>
          <RequirePermission permission={P.usersCreate}><Button size="sm" onClick={() => setCreateOpen(true)}><Plus /> کاربر جدید</Button></RequirePermission>
        </>} />
      <DataTable columns={columns} data={data?.items} getRowId={(r) => r.id} total={data?.totalCount}
        page={params.page} pageSize={params.pageSize} onPageChange={(page) => set({ page })} onPageSizeChange={(pageSize) => set({ pageSize })}
        sort={params.sort ?? "createdAt"} order={params.order ?? "desc"} onSortChange={(sort, order) => set({ sort, order })}
        isLoading={isLoading} isFetching={isFetching} error={error} onRetry={() => refetch()}
        search={{ value: params.search, onChange: (search) => set({ search }), placeholder: "نام، موبایل یا کد ملی…" }}
        toolbar={<>
          <SimpleSelect className="w-32" allLabel="همه وضعیت‌ها" value={params.filters.isActive as "true" | "false" | undefined} onChange={(v) => set({ filters: { isActive: v } })}
            options={[{ value: "true", label: "فعال" }, { value: "false", label: "غیرفعال" }]} />
          <SimpleSelect className="w-36" allLabel="همه نقش‌ها" value={params.filters.isSystemAdmin as "true" | "false" | undefined} onChange={(v) => set({ filters: { isSystemAdmin: v } })}
            options={[{ value: "true", label: "مدیران سیستم" }, { value: "false", label: "سایر کاربران" }]} />
          <LookupSelect className="w-48" endpoint="/admin/lookups/companies" placeholder="عضو شرکت…" value={params.filters.companyId} onChange={(v) => set({ filters: { companyId: v } })} />
        </>}
        onRowClick={(r) => router.push(`/admin/users/${r.id}`)} emptyTitle="کاربری یافت نشد" storageKey="admin-users"
        mobileRow={(u) => (
          <div className="flex items-center justify-between gap-2">
            <div><div className="font-medium">{u.fullName}</div><Ltr className="text-xs text-muted-foreground">{u.mobile}</Ltr></div>
            <ActiveBadge active={u.isActive} />
          </div>
        )} />
      <UserFormDialog open={createOpen} onOpenChange={setCreateOpen} onSaved={(u) => router.push(`/admin/users/${u.id}`)} />
      {confirm.dialog}
    </div>
  );
}
