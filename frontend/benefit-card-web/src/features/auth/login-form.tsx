"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { ArrowLeft, Loader2 } from "lucide-react";
import { useForm } from "react-hook-form";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { FormField } from "@/components/forms/field";
import { loginSchema } from "@/lib/validation/schemas";

type LoginInput = z.input<typeof loginSchema>;
type LoginOutput = z.output<typeof loginSchema>;

export function LoginForm({ onSubmit, defaultMobile = "", serverError }: { onSubmit: (mobile: string) => Promise<void> | void; defaultMobile?: string; serverError?: string | null }) {
  const form = useForm<LoginInput, unknown, LoginOutput>({ resolver: zodResolver(loginSchema), defaultValues: { mobile: defaultMobile } });
  const { errors, isSubmitting } = form.formState;

  return (
    <form noValidate onSubmit={form.handleSubmit((v) => onSubmit(v.mobile))} className="space-y-5">
      <FormField id="mobile" label="شماره موبایل" error={errors.mobile?.message ?? serverError ?? undefined}>
        <Input id="mobile" type="tel" inputMode="tel" autoComplete="tel" dir="ltr" className="h-11 text-center text-lg tracking-wider ltr-num"
          placeholder="0912 345 6789" aria-invalid={!!errors.mobile || !!serverError} aria-describedby={errors.mobile ? "mobile-error" : undefined}
          autoFocus {...form.register("mobile")} />
      </FormField>
      <Button type="submit" className="h-11 w-full text-base" disabled={isSubmitting}>
        {isSubmitting ? <Loader2 className="animate-spin" /> : null}
        دریافت کد تأیید
        {!isSubmitting && <ArrowLeft />}
      </Button>
    </form>
  );
}
