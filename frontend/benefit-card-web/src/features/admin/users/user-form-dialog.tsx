"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { Loader2 } from "lucide-react";
import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { toast } from "sonner";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { FormField } from "@/components/forms/field";
import { ApiError, errorMessage } from "@/lib/api/errors";
import { userSchema } from "@/lib/validation/schemas";
import type { UserDetail } from "@/types/api";
import { useUserMutations } from "../api";

type In = z.input<typeof userSchema>;
type Out = z.output<typeof userSchema>;

export function UserFormDialog({ open, onOpenChange, user, onSaved }: { open: boolean; onOpenChange: (o: boolean) => void; user?: UserDetail | null; onSaved?: (u: UserDetail) => void }) {
  const { create, update } = useUserMutations();
  const form = useForm<In, unknown, Out>({ resolver: zodResolver(userSchema), defaultValues: { mobile: "", fullName: "", nationalCode: "", email: "" } });
  const { errors, isSubmitting, isDirty } = form.formState;

  useEffect(() => {
    if (open) form.reset({ mobile: user?.mobile ?? "", fullName: user?.fullName ?? "", nationalCode: user?.nationalCode ?? "", email: user?.email ?? "" });
  }, [open, user, form]);

  async function submit(v: Out) {
    const body = { mobile: v.mobile, fullName: v.fullName, nationalCode: v.nationalCode || null, email: v.email || null };
    try {
      const saved = user ? await update.mutateAsync({ id: user.id, ...body, rowVersion: user.rowVersion }) : await create.mutateAsync(body);
      toast.success(user ? "اطلاعات کاربر ذخیره شد." : "کاربر ایجاد شد.");
      onSaved?.(saved);
      onOpenChange(false);
    } catch (e) {
      if (e instanceof ApiError) for (const [k, m] of Object.entries(e.fieldErrors())) form.setError(k as keyof In, { message: m });
      toast.error(errorMessage(e));
    }
  }

  return (
    <Dialog open={open} onOpenChange={(o) => !isSubmitting && onOpenChange(o)}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{user ? "ویرایش کاربر" : "کاربر جدید"}</DialogTitle>
          <DialogDescription>{user ? "تغییر شماره موبایل همه نشست‌های فعال کاربر را باطل می‌کند." : "کاربر با شماره موبایل و کد یک‌بارمصرف وارد می‌شود."}</DialogDescription>
        </DialogHeader>
        <form id="user-form" noValidate onSubmit={form.handleSubmit(submit)} className="grid gap-4 sm:grid-cols-2">
          <FormField id="u-mobile" label="موبایل" required error={errors.mobile?.message}>
            <Input id="u-mobile" dir="ltr" type="tel" className="ltr-num" aria-invalid={!!errors.mobile} {...form.register("mobile")} />
          </FormField>
          <FormField id="u-name" label="نام و نام خانوادگی" required error={errors.fullName?.message}>
            <Input id="u-name" aria-invalid={!!errors.fullName} {...form.register("fullName")} />
          </FormField>
          <FormField id="u-nc" label="کد ملی" error={errors.nationalCode?.message}>
            <Input id="u-nc" dir="ltr" className="ltr-num" maxLength={10} aria-invalid={!!errors.nationalCode} {...form.register("nationalCode")} />
          </FormField>
          <FormField id="u-email" label="ایمیل" error={errors.email?.message}>
            <Input id="u-email" dir="ltr" type="email" aria-invalid={!!errors.email} {...form.register("email")} />
          </FormField>
        </form>
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)} disabled={isSubmitting}>انصراف</Button>
          <Button type="submit" form="user-form" disabled={isSubmitting || (!!user && !isDirty)}>{isSubmitting && <Loader2 className="animate-spin" />} ذخیره</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
