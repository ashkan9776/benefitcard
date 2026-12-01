"use client";

import { ArrowRight } from "lucide-react";
import Link from "next/link";
import { useParams, usePathname, useRouter, useSearchParams } from "next/navigation";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { DetailGrid, Ltr, PageHeader, Section } from "@/components/common/page-header";
import { ErrorState, PageSkeleton } from "@/components/common/states";
import { ActiveBadge } from "@/components/common/status-badges";
import { StatCard } from "@/components/dashboard/stat-card";
import { useConfirm } from "@/components/forms/confirm-dialog";
import { errorMessage } from "@/lib/api/errors";
import { P } from "@/lib/permissions";
import { usePermission } from "@/lib/permissions/guard";
import { formatDateTime, formatNumber } from "@/lib/utils/format";
import { companyTypeLabel } from "@/lib/utils/labels";
import { useCompany, useCompanyStatus, useUpdateCompany } from "../api";
import { CardsTable } from "../cards/cards-view";
import { EditCompanyForm } from "./company-form";
import { MembersPanel } from "./members-panel";

export function CompanyDetailView() {
  const { id } = useParams<{ id: string }>();
  const sp = useSearchParams();
  const router = useRouter();
  const pathname = usePathname();
  const tab = sp.get("tab") ?? "overview";
  const { data: c, isLoading, error, refetch } = useCompany(id);
  const update = useUpdateCompany(id);
  const status = useCompanyStatus();
  const confirm = useConfirm();
  const canUpdate = usePermission(P.companiesUpdate);
  const canCards = usePermission(P.cardsRead);

  if (isLoading) return <PageSkeleton />;
  if (error || !c) return <ErrorState error={error} onRetry={() => refetch()} />;

  const setTab = (t: string) => router.replace(`${pathname}?tab=${t}`, { scroll: false });

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow={<Link href="/admin/companies" className="inline-flex items-center gap-1 hover:underline"><ArrowRight className="size-3.5" /> شرکت‌ها</Link>}
        title={c.name}
        description={`${companyTypeLabel[c.companyType]} · ثبت ${formatDateTime(c.createdAt)}`}
        actions={<>
          <ActiveBadge active={c.isActive} />
          {canUpdate && (
            <Button size="sm" variant={c.isActive ? "destructive" : "default"} onClick={() => confirm.ask(
              { title: c.isActive ? "غیرفعال‌سازی شرکت" : "فعال‌سازی شرکت", description: c.isActive ? "دسترسی همه اعضای شرکت به پنل شرکت قطع می‌شود." : undefined, destructive: c.isActive, reason: c.isActive ? "required" : "optional" },
              async (reason) => {
                try { await status.mutateAsync({ id, isActive: !c.isActive, reason }); await refetch(); toast.success("وضعیت شرکت تغییر کرد."); }
                catch (e) { toast.error(errorMessage(e)); throw e; }
              })}>{c.isActive ? "غیرفعال‌سازی" : "فعال‌سازی"}</Button>
          )}
        </>}
      />

      <Tabs value={tab} onValueChange={setTab}>
        <TabsList>
          <TabsTrigger value="overview">نمای کلی</TabsTrigger>
          <TabsTrigger value="members">اعضا</TabsTrigger>
          {canCards && <TabsTrigger value="cards">کارت‌ها</TabsTrigger>}
          {canUpdate && <TabsTrigger value="edit">ویرایش</TabsTrigger>}
        </TabsList>

        <TabsContent value="overview" className="space-y-6 pt-4">
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <StatCard label="کل کارت‌ها" value={formatNumber(c.cardCount)} accent="violet" />
            <StatCard label="کارت‌های فعال" value={formatNumber(c.activeCardCount)} accent="teal" />
            <StatCard label="اعضا" value={formatNumber(c.memberCount)} accent="primary" />
            <StatCard label="اعضای فعال" value={formatNumber(c.activeMemberCount)} accent="deep" />
          </div>
          <Section title="اطلاعات شرکت">
            <DetailGrid items={[
              { label: "نوع", value: companyTypeLabel[c.companyType] },
              { label: c.companyType === "Legal" ? "شناسه ملی" : "کد ملی", value: <Ltr>{c.nationalId}</Ltr> },
              { label: "شماره ثبت", value: c.registrationNumber ? <Ltr>{c.registrationNumber}</Ltr> : "—" },
              { label: "موبایل", value: <Ltr>{c.mobile}</Ltr> },
              { label: "مدیر", value: c.ownerUserId ? <Link className="text-primary hover:underline" href={`/admin/users/${c.ownerUserId}`}>{c.ownerName}</Link> : "—" },
              { label: "موبایل مدیر", value: c.ownerMobile ? <Ltr>{c.ownerMobile}</Ltr> : "—" },
              { label: "نشانی", value: c.address ?? "—" },
              { label: "آخرین ویرایش", value: formatDateTime(c.updatedAt) },
            ]} />
          </Section>
        </TabsContent>

        <TabsContent value="members" className="pt-4"><MembersPanel companyId={id} /></TabsContent>
        {canCards && <TabsContent value="cards" className="pt-4"><CardsTable fixed={{ companyId: id }} title={false} /></TabsContent>}
        {canUpdate && (
          <TabsContent value="edit" className="pt-4">
            <Section title="ویرایش اطلاعات">
              <div className="p-5">
                <EditCompanyForm key={c.rowVersion} company={c} pending={update.isPending} onSubmit={async (v) => {
                  try {
                    await update.mutateAsync({ ...v, registrationNumber: v.companyType === "Legal" ? v.registrationNumber || null : null, address: v.address || null, rowVersion: c.rowVersion });
                    toast.success("اطلاعات شرکت ذخیره شد.");
                    setTab("overview");
                  } catch (e) { toast.error(errorMessage(e)); throw e; }
                }} />
              </div>
            </Section>
          </TabsContent>
        )}
      </Tabs>
      {confirm.dialog}
    </div>
  );
}
