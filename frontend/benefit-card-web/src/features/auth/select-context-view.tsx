"use client";

import { Building2, ChevronLeft, Loader2, WalletCards } from "lucide-react";
import { useRouter } from "next/navigation";
import { toast } from "sonner";
import { ErrorState, PageSkeleton } from "@/components/common/states";
import { errorMessage } from "@/lib/api/errors";
import { useCurrentUser, useSelectContext } from "./api";

export function SelectContextView() {
  const { data: user, isLoading, error, refetch } = useCurrentUser();
  const select = useSelectContext();
  const router = useRouter();

  if (isLoading) return <PageSkeleton />;
  if (error || !user) return <ErrorState error={error} onRetry={() => refetch()} />;

  async function choose(companyId: string) {
    try {
      await select.mutateAsync(companyId);
      router.replace("/company/dashboard");
    } catch (e) {
      toast.error(errorMessage(e));
    }
  }

  return (
    <div className="mx-auto max-w-lg space-y-6 py-10">
      <div className="space-y-1">
        <h1 className="text-2xl font-bold">انتخاب شرکت</h1>
        <p className="text-sm text-muted-foreground">{user.fullName} عزیز، شما در چند شرکت عضویت دارید. پنل مورد نظر را انتخاب کنید.</p>
      </div>
      <div className="space-y-2">
        {user.availableCompanies.map((c) => (
          <button key={c.companyId} type="button" disabled={select.isPending} onClick={() => choose(c.companyId)}
            className="flex w-full items-center gap-3 rounded-xl border bg-card p-4 text-start shadow-card transition hover:border-primary/40 hover:shadow-raised disabled:opacity-60">
            <div className="flex size-10 items-center justify-center rounded-lg bg-teal-50 text-teal-700"><Building2 className="size-5" /></div>
            <div className="min-w-0 flex-1">
              <div className="truncate font-semibold">{c.companyName}</div>
              <div className="text-xs text-muted-foreground">{c.roleName}</div>
            </div>
            {select.isPending && select.variables === c.companyId ? <Loader2 className="size-4 animate-spin" /> : <ChevronLeft className="size-4 text-muted-foreground" />}
          </button>
        ))}
        <button type="button" onClick={() => router.push("/me/dashboard")}
          className="flex w-full items-center gap-3 rounded-xl border border-dashed bg-card/60 p-4 text-start transition hover:bg-card">
          <div className="flex size-10 items-center justify-center rounded-lg bg-violet-50 text-violet-700"><WalletCards className="size-5" /></div>
          <div className="flex-1 font-medium">پنل شخصی (کارت‌های من)</div>
          <ChevronLeft className="size-4 text-muted-foreground" />
        </button>
      </div>
    </div>
  );
}
