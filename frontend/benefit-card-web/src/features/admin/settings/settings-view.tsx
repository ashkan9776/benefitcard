"use client";

import { Loader2, Save } from "lucide-react";
import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Switch } from "@/components/ui/switch";
import { PageHeader, Section } from "@/components/common/page-header";
import { ErrorState, PageSkeleton } from "@/components/common/states";
import { ApiError, errorMessage } from "@/lib/api/errors";
import type { Setting } from "@/types/api";
import { useSettings, useUpdateSettings } from "../api";

const GROUPS: Record<string, string> = { general: "عمومی", cards: "کارت‌ها", notifications: "اطلاع‌رسانی" };

function SettingsForm({ settings }: { settings: Setting[] }) {
  const update = useUpdateSettings();
  const [values, setValues] = useState<Record<string, string>>(() => Object.fromEntries(settings.map((s) => [s.key, s.value])));
  const [errors, setErrors] = useState<Record<string, string>>({});
  const dirty = settings.filter((s) => values[s.key] !== s.value);

  async function save() {
    setErrors({});
    try {
      await update.mutateAsync(Object.fromEntries(dirty.map((s) => [s.key, values[s.key]])));
      toast.success("تنظیمات ذخیره شد.");
    } catch (e) {
      if (e instanceof ApiError) setErrors(e.fieldErrors());
      toast.error(errorMessage(e));
    }
  }

  const groups = Array.from(new Set(settings.map((s) => s.group)));
  return (
    <div className="space-y-6">
      {groups.map((g) => (
        <Section key={g} title={GROUPS[g] ?? g}>
          <div className="divide-y">
            {settings.filter((s) => s.group === g).map((s) => (
              <div key={s.key} className="flex flex-col gap-3 px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
                <div className="min-w-0">
                  <label htmlFor={s.key} className="text-sm font-medium">{s.label}</label>
                  <p className="text-xs text-muted-foreground">{s.description}</p>
                  {errors[s.key] && <p className="text-xs text-danger">{errors[s.key]}</p>}
                </div>
                {s.type === "bool" ? (
                  <Switch id={s.key} checked={values[s.key] === "true"} onCheckedChange={(c) => setValues({ ...values, [s.key]: c ? "true" : "false" })} />
                ) : (
                  <Input id={s.key} className="sm:w-64" dir={s.type === "int" ? "ltr" : undefined} inputMode={s.type === "int" ? "numeric" : undefined}
                    value={values[s.key]} onChange={(e) => setValues({ ...values, [s.key]: e.target.value })} aria-invalid={!!errors[s.key]} />
                )}
              </div>
            ))}
          </div>
        </Section>
      ))}
      <div className="flex justify-end">
        <Button onClick={save} disabled={dirty.length === 0 || update.isPending}>{update.isPending ? <Loader2 className="animate-spin" /> : <Save />} ذخیره تغییرات</Button>
      </div>
    </div>
  );
}

export function SettingsView() {
  const { data, isLoading, error, refetch } = useSettings();
  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title="تنظیمات سامانه" description="تنظیمات غیرمحرمانه کسب‌وکار. کلیدها و اطلاعات محرمانه فقط در پیکربندی سرور نگهداری می‌شوند." />
      {isLoading ? <PageSkeleton /> : error || !data ? <ErrorState error={error} onRetry={() => refetch()} /> : <SettingsForm key={data.map((s) => s.value).join("|")} settings={data} />}
    </div>
  );
}
