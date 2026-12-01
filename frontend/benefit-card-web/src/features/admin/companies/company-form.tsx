"use client";

import { zodResolver } from "@hookform/resolvers/zod";
import { Building, Check, ChevronLeft, ChevronRight, Loader2, User } from "lucide-react";
import { useState } from "react";
import { Controller, useForm } from "react-hook-form";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { FormField } from "@/components/forms/field";
import { companyTypeLabel, roleLabel } from "@/lib/utils/labels";
import { companyInfoSchema, ownerSchema, type CompanyInfoInput, type CompanyInfoOutput } from "@/lib/validation/schemas";
import { cn } from "@/lib/utils";
import { ApiError } from "@/lib/api/errors";
import type { CompanyDetail, CompanyType, CreateCompanyRequest } from "@/types/api";

type OwnerIn = z.input<typeof ownerSchema>;
type OwnerOut = z.output<typeof ownerSchema>;

function CompanyInfoFields({ form }: { form: ReturnType<typeof useForm<CompanyInfoInput, unknown, CompanyInfoOutput>> }) {
  const { register, control, formState: { errors }, watch } = form;
  const type = watch("companyType");
  return (
    <div className="grid gap-4 sm:grid-cols-2">
      <div className="sm:col-span-2">
        <span className="mb-1.5 block text-sm font-medium">نوع شخص</span>
        <Controller control={control} name="companyType" render={({ field }) => (
          <div role="radiogroup" className="grid grid-cols-2 gap-2">
            {(["Legal", "Individual"] as CompanyType[]).map((t) => (
              <button key={t} type="button" role="radio" aria-checked={field.value === t} onClick={() => field.onChange(t)}
                className={cn("flex items-center gap-2 rounded-lg border p-3 text-sm transition", field.value === t ? "border-primary bg-accent text-accent-foreground ring-1 ring-primary" : "hover:bg-muted")}>
                {t === "Legal" ? <Building className="size-4" /> : <User className="size-4" />}
                {companyTypeLabel[t]}
                <span className="ms-auto text-xs text-muted-foreground">{t === "Legal" ? "شناسه ملی ۱۱ رقمی" : "کد ملی ۱۰ رقمی"}</span>
              </button>
            ))}
          </div>
        )} />
      </div>
      <FormField id="name" label={type === "Individual" ? "نام کسب‌وکار / شخص" : "نام شرکت"} required error={errors.name?.message} className="sm:col-span-2">
        <Input id="name" aria-invalid={!!errors.name} {...register("name")} />
      </FormField>
      <FormField id="nationalId" label={type === "Individual" ? "کد ملی" : "شناسه ملی"} required error={errors.nationalId?.message}>
        <Input id="nationalId" dir="ltr" inputMode="numeric" className="ltr-num" maxLength={11} aria-invalid={!!errors.nationalId} {...register("nationalId")} />
      </FormField>
      {type === "Legal" && (
        <FormField id="registrationNumber" label="شماره ثبت" required error={errors.registrationNumber?.message}>
          <Input id="registrationNumber" dir="ltr" className="ltr-num" aria-invalid={!!errors.registrationNumber} {...register("registrationNumber")} />
        </FormField>
      )}
      <FormField id="mobile" label="موبایل تماس" required error={errors.mobile?.message}>
        <Input id="mobile" dir="ltr" type="tel" className="ltr-num" aria-invalid={!!errors.mobile} {...register("mobile")} />
      </FormField>
      <FormField id="address" label="نشانی" error={errors.address?.message} className="sm:col-span-2">
        <Textarea id="address" rows={2} {...register("address")} />
      </FormField>
    </div>
  );
}

function applyServerErrors(err: unknown, setError: (f: never, e: { message: string }) => void) {
  if (err instanceof ApiError) for (const [k, v] of Object.entries(err.fieldErrors())) setError(k.replace(/^owner\./, "") as never, { message: v });
}

const STEPS = ["اطلاعات شرکت", "مدیر / مالک", "بازبینی و ثبت"];

export function CreateCompanyWizard({ onSubmit, pending }: { onSubmit: (req: CreateCompanyRequest) => Promise<unknown>; pending: boolean }) {
  const [step, setStep] = useState(0);
  const info = useForm<CompanyInfoInput, unknown, CompanyInfoOutput>({ resolver: zodResolver(companyInfoSchema), defaultValues: { companyType: "Legal", name: "", nationalId: "", registrationNumber: "", mobile: "", address: "" } });
  const owner = useForm<OwnerIn, unknown, OwnerOut>({ resolver: zodResolver(ownerSchema), defaultValues: { mobile: "", fullName: "", nationalCode: "" } });
  const [infoData, setInfoData] = useState<CompanyInfoOutput | null>(null);
  const [ownerData, setOwnerData] = useState<OwnerOut | null>(null);
  const [ownerRole, setOwnerRole] = useState("COMPANY_OWNER");

  async function submit() {
    if (!infoData || !ownerData) return;
    try {
      await onSubmit({
        ...infoData,
        registrationNumber: infoData.companyType === "Legal" ? infoData.registrationNumber || null : null,
        address: infoData.address || null,
        owner: { mobile: ownerData.mobile, fullName: ownerData.fullName, nationalCode: ownerData.nationalCode || null },
        ownerRoleCode: ownerRole,
      });
    } catch (e) {
      if (e instanceof ApiError) {
        const fe = e.fieldErrors();
        if (Object.keys(fe).some((k) => k.startsWith("owner"))) { setStep(1); applyServerErrors(e, owner.setError as never); }
        else if (Object.keys(fe).length) { setStep(0); applyServerErrors(e, info.setError as never); }
      }
      throw e;
    }
  }

  return (
    <div className="space-y-6">
      <ol className="flex items-center gap-2" aria-label="مراحل">
        {STEPS.map((s, i) => (
          <li key={s} className="flex flex-1 items-center gap-2">
            <span className={cn("flex size-7 shrink-0 items-center justify-center rounded-full text-xs font-semibold",
              i < step ? "bg-success text-white" : i === step ? "bg-primary text-white" : "bg-muted text-muted-foreground")}
              aria-current={i === step ? "step" : undefined}>
              {i < step ? <Check className="size-3.5" /> : i + 1}
            </span>
            <span className={cn("hidden text-sm sm:inline", i === step ? "font-semibold" : "text-muted-foreground")}>{s}</span>
            {i < STEPS.length - 1 && <span className="h-px flex-1 bg-border" />}
          </li>
        ))}
      </ol>

      {step === 0 && (
        <form noValidate onSubmit={info.handleSubmit((v) => { setInfoData(v); setStep(1); })} className="space-y-6">
          <CompanyInfoFields form={info} />
          <div className="flex justify-end"><Button type="submit">مرحله بعد <ChevronLeft /></Button></div>
        </form>
      )}

      {step === 1 && (
        <form noValidate onSubmit={owner.handleSubmit((v) => { setOwnerData(v); setStep(2); })} className="space-y-6">
          <p className="text-sm text-muted-foreground">اگر کاربری با این موبایل وجود داشته باشد، همان کاربر به عنوان مدیر شرکت ثبت می‌شود؛ در غیر این صورت کاربر جدید ساخته می‌شود.</p>
          <div className="grid gap-4 sm:grid-cols-2">
            <FormField id="o-mobile" label="موبایل مدیر" required error={owner.formState.errors.mobile?.message}>
              <Input id="o-mobile" dir="ltr" type="tel" className="ltr-num" aria-invalid={!!owner.formState.errors.mobile} {...owner.register("mobile")} />
            </FormField>
            <FormField id="o-name" label="نام و نام خانوادگی" required error={owner.formState.errors.fullName?.message}>
              <Input id="o-name" aria-invalid={!!owner.formState.errors.fullName} {...owner.register("fullName")} />
            </FormField>
            <FormField id="o-nc" label="کد ملی" error={owner.formState.errors.nationalCode?.message}>
              <Input id="o-nc" dir="ltr" className="ltr-num" maxLength={10} {...owner.register("nationalCode")} />
            </FormField>
            <div className="space-y-1.5">
              <span className="text-sm font-medium">نقش در شرکت</span>
              <div className="grid grid-cols-2 gap-2">
                {["COMPANY_OWNER", "COMPANY_MANAGER"].map((r) => (
                  <button key={r} type="button" aria-pressed={ownerRole === r} onClick={() => setOwnerRole(r)}
                    className={cn("rounded-lg border p-2 text-sm", ownerRole === r ? "border-primary bg-accent ring-1 ring-primary" : "hover:bg-muted")}>{roleLabel[r]}</button>
                ))}
              </div>
            </div>
          </div>
          <div className="flex justify-between">
            <Button type="button" variant="outline" onClick={() => setStep(0)}><ChevronRight /> قبلی</Button>
            <Button type="submit">مرحله بعد <ChevronLeft /></Button>
          </div>
        </form>
      )}

      {step === 2 && infoData && ownerData && (
        <div className="space-y-6">
          <div className="grid gap-4 sm:grid-cols-2">
            <ReviewBlock title="اطلاعات شرکت" rows={[
              ["نوع", companyTypeLabel[infoData.companyType]], ["نام", infoData.name], [infoData.companyType === "Legal" ? "شناسه ملی" : "کد ملی", infoData.nationalId],
              ...(infoData.companyType === "Legal" ? [["شماره ثبت", infoData.registrationNumber ?? "—"] as [string, string]] : []),
              ["موبایل", infoData.mobile], ["نشانی", infoData.address || "—"],
            ]} />
            <ReviewBlock title="مدیر شرکت" rows={[["نام", ownerData.fullName], ["موبایل", ownerData.mobile], ["کد ملی", ownerData.nationalCode || "—"], ["نقش", roleLabel[ownerRole]]]} />
          </div>
          <div className="flex justify-between">
            <Button type="button" variant="outline" onClick={() => setStep(1)} disabled={pending}><ChevronRight /> قبلی</Button>
            <Button type="button" onClick={() => submit().catch(() => undefined)} disabled={pending}>{pending && <Loader2 className="animate-spin" />} ثبت شرکت</Button>
          </div>
        </div>
      )}
    </div>
  );
}

function ReviewBlock({ title, rows }: { title: string; rows: [string, string][] }) {
  return (
    <div className="rounded-xl border p-4">
      <div className="mb-3 text-sm font-semibold">{title}</div>
      <dl className="space-y-2 text-sm">
        {rows.map(([k, v]) => (
          <div key={k} className="flex justify-between gap-4"><dt className="text-muted-foreground">{k}</dt><dd className="text-end font-medium">{v}</dd></div>
        ))}
      </dl>
    </div>
  );
}

export function EditCompanyForm({ company, onSubmit, pending }: { company: CompanyDetail; onSubmit: (v: CompanyInfoOutput) => Promise<unknown>; pending: boolean }) {
  const form = useForm<CompanyInfoInput, unknown, CompanyInfoOutput>({
    resolver: zodResolver(companyInfoSchema),
    defaultValues: {
      companyType: company.companyType, name: company.name, nationalId: company.nationalId, registrationNumber: company.registrationNumber ?? "",
      mobile: company.mobile, address: company.address ?? "",
    },
  });
  return (
    <form noValidate onSubmit={form.handleSubmit(async (v) => {
      try { await onSubmit(v); } catch (e) { applyServerErrors(e, form.setError as never); }
    })} className="space-y-6">
      <CompanyInfoFields form={form} />
      <div className="flex justify-end">
        <Button type="submit" disabled={pending || !form.formState.isDirty}>{pending && <Loader2 className="animate-spin" />} ذخیره تغییرات</Button>
      </div>
    </form>
  );
}
