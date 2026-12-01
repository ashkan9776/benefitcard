"use client";

import { ArrowRight, Loader2, Pencil } from "lucide-react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { DetailGrid, Ltr, PageHeader, Section } from "@/components/common/page-header";
import { EmptyState, ErrorState, PageSkeleton } from "@/components/common/states";
import { ActiveBadge, AuditResultBadge, CardStatusBadge } from "@/components/common/status-badges";
import { useConfirm } from "@/components/forms/confirm-dialog";
import { errorMessage } from "@/lib/api/errors";
import { P } from "@/lib/permissions";
import { usePermission } from "@/lib/permissions/guard";
import { formatDate, formatDateTime, formatMoney } from "@/lib/utils/format";
import { roleLabel } from "@/lib/utils/labels";
import { useRoles, useUser, useUserActivity, useUserMutations } from "../api";
import { UserFormDialog } from "./user-form-dialog";

function SystemRolesEditor({ userId, current }: { userId: string; current: string[] }) {
  const { data: roles } = useRoles();
  const { roles: mutate } = useUserMutations();
  const [value, setValue] = useState(current);
  const confirm = useConfirm();
  const changed = value.slice().sort().join() !== current.slice().sort().join();
  const systemRoles = (roles ?? []).filter((r) => r.scope === "System");
  return (
    <div className="space-y-3 p-5">
      {systemRoles.map((r) => (
        <label key={r.code} className="flex items-start gap-3 rounded-lg border p-3">
          <Checkbox checked={value.includes(r.code)} onCheckedChange={(c) => setValue(c ? [...value, r.code] : value.filter((x) => x !== r.code))} />
          <div><div className="text-sm font-medium">{r.name}</div><div className="text-xs text-muted-foreground">{r.description}</div></div>
        </label>
      ))}
      <div className="flex justify-end">
        <Button size="sm" disabled={!changed || mutate.isPending} onClick={() => confirm.ask(
          { title: "تغییر نقش‌های سیستمی", description: "نقش مدیر سیستم دسترسی کامل به همه شرکت‌ها و داده‌ها می‌دهد. این تغییر در لاگ ممیزی ثبت می‌شود.", destructive: true, confirmLabel: "اعمال" },
          async () => {
            try { await mutate.mutateAsync({ id: userId, roleCodes: value }); toast.success("نقش‌ها به‌روزرسانی شد."); }
            catch (e) { toast.error(errorMessage(e)); setValue(current); throw e; }
          })}>{mutate.isPending && <Loader2 className="animate-spin" />} ذخیره نقش‌ها</Button>
      </div>
      {confirm.dialog}
    </div>
  );
}

function ActivityTab({ userId }: { userId: string }) {
  const { data, isLoading, error, refetch } = useUserActivity(userId, { pageSize: 30 });
  if (isLoading) return <p className="p-5 text-sm text-muted-foreground">در حال بارگذاری…</p>;
  if (error) return <ErrorState error={error} onRetry={() => refetch()} />;
  if (!data?.items.length) return <EmptyState title="فعالیتی ثبت نشده است" />;
  return (
    <ul className="divide-y">
      {data.items.map((a) => (
        <li key={a.id} className="flex flex-wrap items-center gap-3 px-5 py-2.5 text-sm">
          <span dir="ltr" className="ltr-num rounded bg-muted px-1.5 py-0.5 font-mono text-xs">{a.action}</span>
          {a.companyName && <span className="text-muted-foreground">{a.companyName}</span>}
          <span className="ms-auto flex items-center gap-2 text-xs text-muted-foreground"><AuditResultBadge result={a.result} />{formatDateTime(a.createdAt)}</span>
        </li>
      ))}
    </ul>
  );
}

export function UserDetailView() {
  const { id } = useParams<{ id: string }>();
  const { data: u, isLoading, error, refetch } = useUser(id);
  const [edit, setEdit] = useState(false);
  const canUpdate = usePermission(P.usersUpdate);
  const canRoles = usePermission(P.rolesAssign);
  const canAudit = usePermission(P.auditRead);

  if (isLoading) return <PageSkeleton />;
  if (error || !u) return <ErrorState error={error} onRetry={() => refetch()} />;

  return (
    <div className="space-y-6">
      <PageHeader eyebrow={<Link href="/admin/users" className="inline-flex items-center gap-1 hover:underline"><ArrowRight className="size-3.5" /> کاربران</Link>}
        title={u.fullName} description={u.systemRoles.map((r) => roleLabel[r] ?? r).join("، ") || "کاربر"}
        actions={<><ActiveBadge active={u.isActive} />{canUpdate && <Button size="sm" variant="outline" onClick={() => setEdit(true)}><Pencil /> ویرایش</Button>}</>} />

      <Section title="اطلاعات کاربر">
        <DetailGrid items={[
          { label: "موبایل", value: <Ltr>{u.mobile}</Ltr> },
          { label: "کد ملی", value: u.nationalCode ? <Ltr>{u.nationalCode}</Ltr> : "—" },
          { label: "ایمیل", value: u.email ? <Ltr>{u.email}</Ltr> : "—" },
          { label: "آخرین ورود", value: formatDateTime(u.lastLoginAt) },
          { label: "تاریخ ثبت", value: formatDateTime(u.createdAt) },
          { label: "آخرین ویرایش", value: formatDateTime(u.updatedAt) },
        ]} />
      </Section>

      <Tabs defaultValue="memberships">
        <TabsList>
          <TabsTrigger value="memberships">عضویت‌ها ({u.memberships.length})</TabsTrigger>
          <TabsTrigger value="cards">کارت‌ها ({u.cards.length})</TabsTrigger>
          {canAudit && <TabsTrigger value="activity">فعالیت</TabsTrigger>}
          {canRoles && <TabsTrigger value="roles">نقش‌های سیستمی</TabsTrigger>}
        </TabsList>
        <TabsContent value="memberships" className="pt-4">
          <Section>
            {u.memberships.length === 0 ? <EmptyState title="عضو هیچ شرکتی نیست" /> : (
              <ul className="divide-y">
                {u.memberships.map((m) => (
                  <li key={m.id} className="flex flex-wrap items-center gap-3 px-5 py-3 text-sm">
                    <Link href={`/admin/companies/${m.companyId}?tab=members`} className="font-medium hover:text-primary hover:underline">{m.companyName}</Link>
                    <span className="text-muted-foreground">{m.roleName}</span>
                    {m.employeeCode && <span className="text-xs text-muted-foreground">کد {m.employeeCode}</span>}
                    <span className="ms-auto flex items-center gap-2 text-xs text-muted-foreground">از {formatDate(m.startDate)}{m.endDate ? ` تا ${formatDate(m.endDate)}` : ""} <ActiveBadge active={m.isActive} /></span>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </TabsContent>
        <TabsContent value="cards" className="pt-4">
          <Section>
            {u.cards.length === 0 ? <EmptyState title="کارتی به این کاربر تخصیص داده نشده است" /> : (
              <ul className="divide-y">
                {u.cards.map((c) => (
                  <li key={c.id}>
                    <Link href={`/admin/cards/${c.id}`} className="flex flex-wrap items-center gap-3 px-5 py-3 text-sm hover:bg-muted/40">
                      <Ltr className="font-mono">{c.serialMasked}</Ltr>
                      <CardStatusBadge status={c.status} />
                      <span className="text-muted-foreground">{c.companyName}</span>
                      <span className="ms-auto text-xs text-muted-foreground">انقضا {formatDate(c.expirationDate)} · {c.balance == null ? "مانده نامشخص" : formatMoney(c.balance)}</span>
                    </Link>
                  </li>
                ))}
              </ul>
            )}
          </Section>
        </TabsContent>
        {canAudit && <TabsContent value="activity" className="pt-4"><Section><ActivityTab userId={u.id} /></Section></TabsContent>}
        {canRoles && <TabsContent value="roles" className="pt-4"><Section><SystemRolesEditor key={u.rowVersion} userId={u.id} current={u.systemRoles} /></Section></TabsContent>}
      </Tabs>

      <UserFormDialog open={edit} onOpenChange={setEdit} user={u} />
    </div>
  );
}
