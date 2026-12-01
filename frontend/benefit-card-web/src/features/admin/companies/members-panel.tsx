"use client";

import { Loader2, MoreHorizontal, Plus } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { Input } from "@/components/ui/input";
import { Tabs, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { Ltr } from "@/components/common/page-header";
import { ActiveBadge } from "@/components/common/status-badges";
import { useConfirm } from "@/components/forms/confirm-dialog";
import { FormField } from "@/components/forms/field";
import { JalaliDateInput } from "@/components/forms/jalali-date-input";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { DataTable, type Column } from "@/components/tables/data-table";
import { ApiError, errorMessage } from "@/lib/api/errors";
import { P } from "@/lib/permissions";
import { usePermission } from "@/lib/permissions/guard";
import { formatDate, formatNumber } from "@/lib/utils/format";
import { normalizeMobile } from "@/lib/validation/iran";
import type { Membership } from "@/types/api";
import { useMemberMutations, useMembers, usePermissionList, useRoles } from "../api";


function RoleSelect({ value, onChange, id }: { value: string; onChange: (v: string) => void; id?: string }) {
  const { data } = useRoles();
  const roles = (data ?? []).filter((r) => r.scope === "Company");
  return <SimpleSelect id={id} value={value} onChange={(v) => v && onChange(v)} options={roles.map((r) => ({ value: r.code, label: r.name }))} />;
}

function ExtraPermissions({ value, onChange }: { value: string[]; onChange: (v: string[]) => void }) {
  const { data } = usePermissionList("Company");
  return (
    <div className="grid gap-2 sm:grid-cols-2">
      {(data ?? []).map((p) => (
        <label key={p.code} className="flex items-start gap-2 rounded-md border p-2 text-xs">
          <Checkbox checked={value.includes(p.code)} onCheckedChange={(c) => onChange(c ? [...value, p.code] : value.filter((x) => x !== p.code))} />
          <span><span className="block font-medium">{p.description}</span><span dir="ltr" className="ltr-num text-muted-foreground">{p.code}</span></span>
        </label>
      ))}
    </div>
  );
}

function AddMemberDialog({ companyId, open, onOpenChange }: { companyId: string; open: boolean; onOpenChange: (o: boolean) => void }) {
  const { add } = useMemberMutations(companyId);
  const [mode, setMode] = useState<"existing" | "new">("existing");
  const [userId, setUserId] = useState<string | null>(null);
  const [mobile, setMobile] = useState("");
  const [fullName, setFullName] = useState("");
  const [nationalCode, setNationalCode] = useState("");
  const [roleCode, setRoleCode] = useState("EMPLOYEE");
  const [startDate, setStartDate] = useState<string | null>(null);
  const [employeeCode, setEmployeeCode] = useState("");
  const [jobTitle, setJobTitle] = useState("");
  const [extra, setExtra] = useState<string[]>([]);
  const [errors, setErrors] = useState<Record<string, string>>({});

  async function submit() {
    const errs: Record<string, string> = {};
    if (mode === "existing" && !userId) errs.userId = "کاربر را انتخاب کنید.";
    if (mode === "new" && !normalizeMobile(mobile)) errs.mobile = "شماره موبایل معتبر نیست.";
    if (mode === "new" && fullName.trim().length < 2) errs.fullName = "نام الزامی است.";
    setErrors(errs);
    if (Object.keys(errs).length) return;
    try {
      await add.mutateAsync({
        userId: mode === "existing" ? userId : null,
        mobile: mode === "new" ? normalizeMobile(mobile) : null,
        fullName: mode === "new" ? fullName.trim() : null,
        nationalCode: mode === "new" ? nationalCode || null : null,
        roleCode, startDate, employeeCode: employeeCode || null, jobTitle: jobTitle || null, extraPermissions: extra,
      });
      toast.success("عضو جدید اضافه شد.");
      onOpenChange(false);
      setUserId(null); setMobile(""); setFullName(""); setNationalCode(""); setEmployeeCode(""); setJobTitle(""); setExtra([]);
    } catch (e) {
      if (e instanceof ApiError) setErrors(e.fieldErrors());
      toast.error(errorMessage(e));
    }
  }

  return (
    <Dialog open={open} onOpenChange={(o) => !add.isPending && onOpenChange(o)}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>افزودن عضو به شرکت</DialogTitle>
          <DialogDescription>یک کاربر موجود را انتخاب کنید یا با شماره موبایل کاربر جدید بسازید.</DialogDescription>
        </DialogHeader>
        <Tabs value={mode} onValueChange={(v) => setMode(v as "existing" | "new")}>
          <TabsList className="w-full"><TabsTrigger value="existing">کاربر موجود</TabsTrigger><TabsTrigger value="new">کاربر جدید</TabsTrigger></TabsList>
        </Tabs>
        <div className="grid gap-4 sm:grid-cols-2">
          {mode === "existing" ? (
            <FormField id="m-user" label="کاربر" required error={errors.userId} className="sm:col-span-2">
              <LookupSelect id="m-user" endpoint="/admin/lookups/users" value={userId} onChange={setUserId} invalid={!!errors.userId} />
            </FormField>
          ) : (
            <>
              <FormField id="m-mobile" label="موبایل" required error={errors.mobile}>
                <Input id="m-mobile" dir="ltr" type="tel" className="ltr-num" value={mobile} onChange={(e) => setMobile(e.target.value)} aria-invalid={!!errors.mobile} />
              </FormField>
              <FormField id="m-name" label="نام و نام خانوادگی" required error={errors.fullName}>
                <Input id="m-name" value={fullName} onChange={(e) => setFullName(e.target.value)} aria-invalid={!!errors.fullName} />
              </FormField>
              <FormField id="m-nc" label="کد ملی" error={errors.nationalCode}>
                <Input id="m-nc" dir="ltr" className="ltr-num" maxLength={10} value={nationalCode} onChange={(e) => setNationalCode(e.target.value)} />
              </FormField>
            </>
          )}
          <FormField id="m-role" label="نقش" required error={errors.roleCode}><RoleSelect id="m-role" value={roleCode} onChange={setRoleCode} /></FormField>
          <FormField id="m-start" label="تاریخ شروع"><JalaliDateInput id="m-start" value={startDate} onChange={setStartDate} /></FormField>
          <FormField id="m-emp" label="کد پرسنلی"><Input id="m-emp" value={employeeCode} onChange={(e) => setEmployeeCode(e.target.value)} /></FormField>
          <FormField id="m-job" label="سمت"><Input id="m-job" value={jobTitle} onChange={(e) => setJobTitle(e.target.value)} /></FormField>
          <div className="space-y-2 sm:col-span-2">
            <div className="text-sm font-medium">مجوزهای تکمیلی (اختیاری)</div>
            <ExtraPermissions value={extra} onChange={setExtra} />
          </div>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)} disabled={add.isPending}>انصراف</Button>
          <Button onClick={submit} disabled={add.isPending}>{add.isPending && <Loader2 className="animate-spin" />} افزودن</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

function EditMemberDialog({ companyId, member, onClose }: { companyId: string; member: Membership | null; onClose: () => void }) {
  const { update } = useMemberMutations(companyId);
  const [state, setState] = useState<{ roleCode: string; employeeCode: string; jobTitle: string; endDate: string | null; extra: string[] } | null>(null);
  const [lastId, setLastId] = useState<string | null>(null);
  if (member && member.id !== lastId) {
    setLastId(member.id);
    setState({ roleCode: member.roleCode, employeeCode: member.employeeCode ?? "", jobTitle: member.jobTitle ?? "", endDate: member.endDate ?? null, extra: member.extraPermissions });
  }
  if (!member || !state) return null;

  async function submit() {
    try {
      await update.mutateAsync({ id: member!.id, roleCode: state!.roleCode, employeeCode: state!.employeeCode || null, jobTitle: state!.jobTitle || null, endDate: state!.endDate, extraPermissions: state!.extra, rowVersion: member!.rowVersion });
      toast.success("عضویت به‌روزرسانی شد.");
      onClose();
    } catch (e) { toast.error(errorMessage(e)); }
  }

  return (
    <Dialog open onOpenChange={(o) => !o && !update.isPending && onClose()}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle>ویرایش عضویت {member.userFullName}</DialogTitle>
          <DialogDescription>تغییر نقش و مجوزها در لاگ ممیزی ثبت می‌شود.</DialogDescription>
        </DialogHeader>
        <div className="grid gap-4 sm:grid-cols-2">
          <FormField id="e-role" label="نقش" required><RoleSelect id="e-role" value={state.roleCode} onChange={(v) => setState({ ...state, roleCode: v })} /></FormField>
          <FormField id="e-end" label="تاریخ پایان"><JalaliDateInput id="e-end" value={state.endDate} onChange={(v) => setState({ ...state, endDate: v })} min={member.startDate} /></FormField>
          <FormField id="e-emp" label="کد پرسنلی"><Input id="e-emp" value={state.employeeCode} onChange={(e) => setState({ ...state, employeeCode: e.target.value })} /></FormField>
          <FormField id="e-job" label="سمت"><Input id="e-job" value={state.jobTitle} onChange={(e) => setState({ ...state, jobTitle: e.target.value })} /></FormField>
          <div className="space-y-2 sm:col-span-2">
            <div className="text-sm font-medium">مجوزهای تکمیلی</div>
            <ExtraPermissions value={state.extra} onChange={(extra) => setState({ ...state, extra })} />
          </div>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={update.isPending}>انصراف</Button>
          <Button onClick={submit} disabled={update.isPending}>{update.isPending && <Loader2 className="animate-spin" />} ذخیره</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

export function MembersPanel({ companyId }: { companyId: string }) {
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [active, setActive] = useState<"true" | "false" | null>(null);
  const { data, isLoading, isFetching, error, refetch } = useMembers(companyId, { page, pageSize: 20, search: search || undefined, isActive: active ?? undefined });
  const { status } = useMemberMutations(companyId);
  const [addOpen, setAddOpen] = useState(false);
  const [editing, setEditing] = useState<Membership | null>(null);
  const confirm = useConfirm();
  const canManage = usePermission(P.membershipsManage);

  const columns: Column<Membership>[] = [
    { id: "name", header: "نام", cell: ({ row }) => <Link href={`/admin/users/${row.original.userId}`} className="font-medium hover:text-primary hover:underline">{row.original.userFullName}</Link> },
    { id: "mobile", header: "موبایل", cell: ({ row }) => <Ltr>{row.original.userMobile}</Ltr> },
    { id: "role", header: "نقش", cell: ({ row }) => row.original.roleName },
    { id: "emp", header: "کد پرسنلی", cell: ({ row }) => row.original.employeeCode ?? "—" },
    { id: "cards", header: "کارت", cell: ({ row }) => <span className="tabular">{formatNumber(row.original.cardCount)}</span> },
    { id: "start", header: "شروع", cell: ({ row }) => <span className="tabular">{formatDate(row.original.startDate)}</span> },
    { id: "status", header: "وضعیت", cell: ({ row }) => <ActiveBadge active={row.original.isActive} /> },
    ...(canManage ? [{ id: "actions", header: "", enableHiding: false, cell: ({ row }) => (
      <DropdownMenu>
        <DropdownMenuTrigger asChild><Button variant="ghost" size="icon-sm" aria-label="عملیات"><MoreHorizontal /></Button></DropdownMenuTrigger>
        <DropdownMenuContent align="end">
          <DropdownMenuItem onSelect={() => setEditing(row.original)}>ویرایش نقش و مجوزها</DropdownMenuItem>
          <DropdownMenuItem variant={row.original.isActive ? "destructive" : "default"} onSelect={() => confirm.ask(
            { title: row.original.isActive ? "غیرفعال‌سازی عضویت" : "فعال‌سازی عضویت", description: row.original.isActive ? "کاربر دیگر به اطلاعات این شرکت دسترسی نخواهد داشت. کارت‌های او تغییر نمی‌کنند." : undefined, destructive: row.original.isActive, reason: "optional" },
            async (reason) => {
              try { await status.mutateAsync({ id: row.original.id, isActive: !row.original.isActive, reason }); toast.success("وضعیت عضویت تغییر کرد."); }
              catch (e) { toast.error(errorMessage(e)); throw e; }
            })}>{row.original.isActive ? "غیرفعال‌سازی" : "فعال‌سازی"}</DropdownMenuItem>
        </DropdownMenuContent>
      </DropdownMenu>
    ) } as Column<Membership>] : []),
  ];

  return (
    <>
      <DataTable columns={columns} data={data?.items} getRowId={(r) => r.id} total={data?.totalCount} page={page} pageSize={20}
        onPageChange={setPage} isLoading={isLoading} isFetching={isFetching} error={error} onRetry={() => refetch()}
        search={{ value: search, onChange: (v) => { setSearch(v); setPage(1); }, placeholder: "نام، موبایل یا کد پرسنلی…" }}
        toolbar={<>
          <SimpleSelect className="w-32" allLabel="همه" value={active} onChange={(v) => { setActive(v); setPage(1); }} options={[{ value: "true", label: "فعال" }, { value: "false", label: "غیرفعال" }]} />
          {canManage && <Button size="sm" onClick={() => setAddOpen(true)}><Plus /> افزودن عضو</Button>}
        </>}
        emptyTitle="عضوی ثبت نشده است" storageKey="admin-members"
        mobileRow={(m) => (
          <div className="flex items-center justify-between gap-2">
            <div><div className="font-medium">{m.userFullName}</div><div className="text-xs text-muted-foreground">{m.roleName}</div></div>
            <ActiveBadge active={m.isActive} />
          </div>
        )} />
      <AddMemberDialog companyId={companyId} open={addOpen} onOpenChange={setAddOpen} />
      <EditMemberDialog companyId={companyId} member={editing} onClose={() => setEditing(null)} />
      {confirm.dialog}
    </>
  );
}
