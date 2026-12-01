"use client";

import { useState, type ReactNode } from "react";
import { Loader2 } from "lucide-react";
import {
  AlertDialog, AlertDialogCancel, AlertDialogContent, AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { Textarea } from "@/components/ui/textarea";

export interface ConfirmOptions {
  title: string;
  description?: ReactNode;
  confirmLabel?: string;
  destructive?: boolean;
  /** Show a reason textarea; when "required" the confirm button stays disabled until filled. */
  reason?: "optional" | "required";
  reasonLabel?: string;
}

/**
 * Controlled confirmation dialog. onConfirm may be async; the dialog stays open (with a spinner) until it resolves,
 * which also prevents duplicate submissions.
 */
export function ConfirmDialog({
  open, onOpenChange, options, onConfirm,
}: { open: boolean; onOpenChange: (o: boolean) => void; options: ConfirmOptions; onConfirm: (reason: string) => Promise<unknown> | void }) {
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const needsReason = options.reason === "required" && reason.trim().length < 3;

  async function handle() {
    setBusy(true);
    try {
      await onConfirm(reason.trim());
      setReason("");
      onOpenChange(false);
    } catch {
      /* caller shows the error toast; keep the dialog open */
    } finally {
      setBusy(false);
    }
  }

  return (
    <AlertDialog open={open} onOpenChange={(o) => !busy && onOpenChange(o)}>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{options.title}</AlertDialogTitle>
          {options.description && <AlertDialogDescription asChild><div>{options.description}</div></AlertDialogDescription>}
        </AlertDialogHeader>
        {options.reason && (
          <div className="space-y-1.5">
            <Label htmlFor="confirm-reason">{options.reasonLabel ?? "علت"}{options.reason === "required" && <span className="text-danger"> *</span>}</Label>
            <Textarea id="confirm-reason" value={reason} onChange={(e) => setReason(e.target.value)} rows={3} maxLength={500} />
          </div>
        )}
        <AlertDialogFooter>
          <AlertDialogCancel disabled={busy}>انصراف</AlertDialogCancel>
          <Button variant={options.destructive ? "destructive" : "default"} disabled={busy || needsReason} onClick={handle}>
            {busy && <Loader2 className="animate-spin" />}
            {options.confirmLabel ?? "تأیید"}
          </Button>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}

/** Hook helper: `const confirm = useConfirm(); confirm.ask({...}, async (reason) => ...)` + render `{confirm.dialog}` */
export function useConfirm() {
  const [state, setState] = useState<{ options: ConfirmOptions; action: (reason: string) => Promise<unknown> | void } | null>(null);
  const [open, setOpen] = useState(false);
  return {
    ask(options: ConfirmOptions, action: (reason: string) => Promise<unknown> | void) {
      setState({ options, action });
      setOpen(true);
    },
    dialog: state ? <ConfirmDialog open={open} onOpenChange={setOpen} options={state.options} onConfirm={state.action} /> : null,
  };
}
