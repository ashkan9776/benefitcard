"use client";

import { ArrowRight, MessageSquareText, UserMinus, UserPlus } from "lucide-react";
import Link from "next/link";
import { useParams } from "next/navigation";
import { useState } from "react";
import { Button } from "@/components/ui/button";
import { BenefitCardVisual } from "@/components/cards/benefit-card-visual";
import { DetailGrid, Ltr, PageHeader, Section } from "@/components/common/page-header";
import { ErrorState, PageSkeleton } from "@/components/common/states";
import { CardStatusBadge, SimulatedBadge } from "@/components/common/status-badges";
import { TransactionsView } from "@/features/shared/transactions-view";
import { P } from "@/lib/permissions";
import { usePermissions } from "@/lib/permissions/guard";
import { formatDate, formatDateTime, formatMoney, formatSerial } from "@/lib/utils/format";
import { assignmentLabel, cardStatusAction } from "@/lib/utils/labels";
import { useAdminCard } from "../api";
import { AssignCardsDialog, SendCardSmsDialog, useCardCommands } from "./card-actions";

export function AdminCardDetailView() {
  const { id } = useParams<{ id: string }>();
  const { data: c, isLoading, error, refetch } = useAdminCard(id);
  const can = usePermissions();
  const cmd = useCardCommands(() => refetch());
  const [assign, setAssign] = useState(false);
  const [sms, setSms] = useState(false);

  if (isLoading) return <PageSkeleton />;
  if (error || !c) return <ErrorState error={error} onRetry={() => refetch()} />;

  return (
    <div className="space-y-6">
      <PageHeader
        eyebrow={<Link href="/admin/cards" className="inline-flex items-center gap-1 hover:underline"><ArrowRight className="size-3.5" /> کارت‌ها</Link>}
        title={`کارت ${c.serialMasked}`}
        actions={<>
          {can(P.cardsStatusUpdate) && c.allowedTransitions.map((s) => (
            <Button key={s} size="sm" variant={s === "Cancelled" ? "destructive" : s === "Active" ? "default" : "outline"}
              disabled={s === "Active" && !c.assignedUserId} title={s === "Active" && !c.assignedUserId ? "ابتدا کارت را به یک دارنده تخصیص دهید" : undefined}
              onClick={() => cmd.changeStatus(c.id, s, c.rowVersion)}>{cardStatusAction[s]}</Button>
          ))}
          {can(P.cardsAssign) && <Button size="sm" variant="outline" onClick={() => setAssign(true)}><UserPlus /> تخصیص</Button>}
          {can(P.cardsAssign) && c.assignedUserId && <Button size="sm" variant="outline" onClick={() => cmd.unassign([c.id], "user")}><UserMinus /> آزادسازی</Button>}
          {can(P.smsSend) && c.assignedUserId && <Button size="sm" variant="outline" onClick={() => setSms(true)}><MessageSquareText /> پیامک</Button>}
        </>}
      />

      <div className="grid gap-6 lg:grid-cols-[minmax(0,360px)_1fr]">
        <BenefitCardVisual serialMasked={c.serialMasked} holderName={c.holderName} companyName={c.companyName} expirationDate={c.expirationDate}
          status={c.status} balance={c.balance} isBalanceSimulated={c.isBalanceSimulated} label={c.label} />
        <Section title="مشخصات کارت">
          <DetailGrid items={[
            { label: "شماره سریال (داخلی)", value: <Ltr className="font-mono">{c.serial ? formatSerial(c.serial) : c.serialMasked}</Ltr> },
            { label: "شماره کارت بانکی", value: c.cardNumberMasked ? <Ltr>{c.cardNumberMasked}</Ltr> : <span className="text-muted-foreground">صادر نشده (عدم اتصال صادرکننده)</span> },
            { label: "وضعیت", value: <CardStatusBadge status={c.status} /> },
            { label: "شرکت", value: c.companyId ? <Link className="text-primary hover:underline" href={`/admin/companies/${c.companyId}`}>{c.companyName}</Link> : "تخصیص‌نیافته" },
            { label: "دارنده", value: c.assignedUserId ? <Link className="text-primary hover:underline" href={`/admin/users/${c.assignedUserId}`}>{c.holderName}</Link> : "—" },
            { label: "موبایل دارنده", value: c.holderMobile ? <Ltr>{c.holderMobile}</Ltr> : "—" },
            { label: "تاریخ انقضا", value: formatDate(c.expirationDate) },
            { label: "مانده", value: c.balance == null ? "نامشخص" : <span className="flex items-center gap-1">{formatMoney(c.balance)} {c.isBalanceSimulated && <SimulatedBadge />}</span> },
            { label: "به‌روزرسانی مانده", value: formatDateTime(c.balanceUpdatedAt) },
            { label: "منبع مانده", value: c.balanceSource ?? "—" },
            { label: "فعال‌سازی", value: formatDateTime(c.activatedAt) },
            { label: "تاریخ صدور", value: formatDateTime(c.createdAt) },
          ]} />
        </Section>
      </div>

      <Section title="تاریخچه تخصیص">
        {c.assignmentHistory.length === 0 ? (
          <p className="p-5 text-sm text-muted-foreground">تاریخچه‌ای ثبت نشده است.</p>
        ) : (
          <ol className="relative space-y-4 p-5 ps-8">
            <span className="absolute inset-y-6 start-[1.2rem] w-px bg-border" aria-hidden />
            {c.assignmentHistory.map((h) => (
              <li key={h.id} className="relative">
                <span className="absolute -start-[1.05rem] top-1.5 size-2.5 rounded-full bg-area ring-4 ring-card" aria-hidden />
                <div className="flex flex-wrap items-center gap-2 text-sm">
                  <span className="font-medium">{assignmentLabel[h.action]}</span>
                  {h.companyName && <span className="text-muted-foreground">· {h.companyName}</span>}
                  {h.userName && <span className="text-muted-foreground">· {h.userName}</span>}
                  <span className="ms-auto text-xs text-muted-foreground tabular">{formatDateTime(h.createdAt)}</span>
                </div>
                <div className="text-xs text-muted-foreground">توسط {h.actorName ?? "—"}{h.reason ? ` — ${h.reason}` : ""}</div>
              </li>
            ))}
          </ol>
        )}
      </Section>

      {can(P.transactionsRead) && (
        <div className="space-y-3">
          <h2 className="text-sm font-semibold">تراکنش‌های کارت</h2>
          <TransactionsView area="admin" fixed={{ cardId: c.id }} />
        </div>
      )}

      <AssignCardsDialog open={assign} onOpenChange={setAssign} cardIds={[c.id]} defaultCompanyId={c.companyId} defaultCompanyName={c.companyName} onDone={() => refetch()} />
      <SendCardSmsDialog cardId={sms ? c.id : null} onClose={() => setSms(false)} />
      {cmd.dialog}
    </div>
  );
}
