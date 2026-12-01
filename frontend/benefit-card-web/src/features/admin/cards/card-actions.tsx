"use client";

import { Loader2 } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Textarea } from "@/components/ui/textarea";
import { FormField } from "@/components/forms/field";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { useConfirm } from "@/components/forms/confirm-dialog";
import { ApiError, errorMessage } from "@/lib/api/errors";
import { formatNumber } from "@/lib/utils/format";
import { cardStatusAction, cardStatusLabel } from "@/lib/utils/labels";
import type { CardStatus } from "@/types/api";
import { useCardMutations, useSmsTemplates } from "../api";

function showBulkError(e: unknown) {
  const msg = errorMessage(e);
  if (e instanceof ApiError && e.details.length) toast.error(msg, { description: e.details.slice(0, 3).map((d) => d.message).join(" · ") });
  else toast.error(msg);
}

/** Assign selected cards to a company and (optionally) a member of it. All-or-nothing on the server. */
export function AssignCardsDialog({
  open, onOpenChange, cardIds, defaultCompanyId, defaultCompanyName, onDone,
}: {
  open: boolean; onOpenChange: (o: boolean) => void; cardIds: string[];
  defaultCompanyId?: string | null; defaultCompanyName?: string | null; onDone?: () => void;
}) {
  const { assign } = useCardMutations();
  const [companyId, setCompanyId] = useState<string | null>(defaultCompanyId ?? null);
  const [userId, setUserId] = useState<string | null>(null);
  const [reason, setReason] = useState("");

  async function submit() {
    if (!companyId) return;
    try {
      const r = await assign.mutateAsync({ cardIds, companyId, userId, reason: reason || null });
      toast.success(`${formatNumber(r.affected)} کارت تخصیص داده شد.`);
      onDone?.();
      onOpenChange(false);
      setUserId(null); setReason("");
    } catch (e) { showBulkError(e); }
  }

  return (
    <Dialog open={open} onOpenChange={(o) => !assign.isPending && onOpenChange(o)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>تخصیص {formatNumber(cardIds.length)} کارت</DialogTitle>
          <DialogDescription>کارت‌ها به شرکت و در صورت انتخاب، به یکی از اعضای فعال آن تخصیص می‌یابند. اگر هر کارتی قابل تخصیص نباشد، هیچ تغییری اعمال نمی‌شود.</DialogDescription>
        </DialogHeader>
        <div className="space-y-4">
          <FormField id="assign-company" label="شرکت" required>
            <LookupSelect id="assign-company" endpoint="/admin/lookups/companies" value={companyId}
              selectedLabel={companyId && companyId === defaultCompanyId ? defaultCompanyName : undefined} onChange={(v) => { setCompanyId(v); setUserId(null); }} />
          </FormField>
          <FormField id="assign-user" label="دارنده (عضو شرکت)" description="خالی بگذارید تا فقط به شرکت تخصیص یابد.">
            <LookupSelect id="assign-user" endpoint="/admin/lookups/users" extraQuery={{ companyId: companyId ?? undefined }} disabled={!companyId}
              value={userId} onChange={setUserId} placeholder={companyId ? "انتخاب عضو" : "ابتدا شرکت را انتخاب کنید"} />
          </FormField>
          <FormField id="assign-reason" label="توضیح">
            <Textarea id="assign-reason" rows={2} value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} />
          </FormField>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)} disabled={assign.isPending}>انصراف</Button>
          <Button onClick={submit} disabled={!companyId || assign.isPending}>{assign.isPending && <Loader2 className="animate-spin" />} تأیید تخصیص</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/** Confirm-driven unassign / status changes for one or more cards. */
export function useCardCommands(onDone?: () => void) {
  const { unassign, status, sendSms } = useCardMutations();
  const confirm = useConfirm();

  return {
    dialog: confirm.dialog,
    unassign(cardIds: string[], scope: "user" | "company") {
      confirm.ask(
        {
          title: scope === "user" ? `آزادسازی ${formatNumber(cardIds.length)} کارت از دارنده` : `آزادسازی ${formatNumber(cardIds.length)} کارت از شرکت`,
          description: "فقط کارت‌های صادرشده یا مسدود قابل آزادسازی هستند؛ کارت فعال باید ابتدا مسدود شود.",
          destructive: true, confirmLabel: "آزادسازی", reason: "optional",
        },
        async (reason) => {
          try {
            const r = await unassign.mutateAsync({ cardIds, scope, reason: reason || null });
            toast.success(`${formatNumber(r.affected)} کارت آزاد شد.`);
            onDone?.();
          } catch (e) { showBulkError(e); throw e; }
        },
      );
    },
    changeStatus(id: string, target: CardStatus, rowVersion?: string | null) {
      const destructive = target === "Cancelled" || target === "Suspended" || target === "Expired";
      confirm.ask(
        {
          title: `${cardStatusAction[target]} کارت`,
          description: target === "Cancelled" ? "ابطال کارت غیرقابل بازگشت است." : `وضعیت کارت به «${cardStatusLabel[target]}» تغییر می‌کند.`,
          destructive, confirmLabel: cardStatusAction[target], reason: target === "Cancelled" || target === "Suspended" ? "required" : "optional",
        },
        async (reason) => {
          try {
            await status.mutateAsync({ id, status: target, reason: reason || null, rowVersion });
            toast.success("وضعیت کارت به‌روزرسانی شد.");
            onDone?.();
          } catch (e) { toast.error(errorMessage(e)); throw e; }
        },
      );
    },
    sendSms: async (id: string, templateCode?: string | null) => {
      try { await sendSms.mutateAsync({ id, templateCode }); toast.success("پیامک در صف ارسال قرار گرفت."); }
      catch (e) { toast.error(errorMessage(e)); }
    },
  };
}

export function SendCardSmsDialog({ cardId, onClose }: { cardId: string | null; onClose: () => void }) {
  const { data: templates } = useSmsTemplates();
  const [template, setTemplate] = useState<string | null>("CARD_INFO");
  const { sendSms } = useCardMutations();
  return (
    <Dialog open={!!cardId} onOpenChange={(o) => !o && onClose()}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>ارسال پیامک به دارنده کارت</DialogTitle>
          <DialogDescription>پیامک با قالب انتخابی برای دارنده فعلی کارت ارسال می‌شود.</DialogDescription>
        </DialogHeader>
        <FormField id="card-sms-template" label="قالب">
          <SimpleSelect id="card-sms-template" value={template} onChange={setTemplate}
            options={(templates ?? []).filter((t) => t.isActive).map((t) => ({ value: t.code, label: t.name }))} />
        </FormField>
        <DialogFooter>
          <Button variant="outline" onClick={onClose}>انصراف</Button>
          <Button disabled={!template || sendSms.isPending} onClick={async () => {
            try { await sendSms.mutateAsync({ id: cardId!, templateCode: template }); toast.success("پیامک در صف ارسال قرار گرفت."); onClose(); }
            catch (e) { toast.error(errorMessage(e)); }
          }}>{sendSms.isPending && <Loader2 className="animate-spin" />} ارسال</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
