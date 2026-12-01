import type { ReactNode } from "react";
import { cn } from "@/lib/utils";

export function StatCard({
  label, value, hint, icon, accent = "primary", className, footer,
}: { label: string; value: ReactNode; hint?: ReactNode; icon?: ReactNode; accent?: "primary" | "teal" | "violet" | "deep" | "amber" | "slate" | "red"; className?: string; footer?: ReactNode }) {
  const accents = {
    primary: "bg-blue-50 text-blue-600", teal: "bg-teal-50 text-teal-600", violet: "bg-violet-50 text-violet-600",
    deep: "bg-indigo-50 text-indigo-800", amber: "bg-amber-50 text-amber-600", slate: "bg-slate-100 text-slate-600", red: "bg-red-50 text-red-600",
  } as const;
  return (
    <div className={cn("flex flex-col gap-3 rounded-xl border bg-card p-4 shadow-card", className)}>
      <div className="flex items-start justify-between gap-3">
        <p className="text-sm text-muted-foreground">{label}</p>
        {icon && <div className={cn("flex size-9 shrink-0 items-center justify-center rounded-lg [&_svg]:size-[18px]", accents[accent])}>{icon}</div>}
      </div>
      <div className="text-2xl font-bold tracking-tight tabular">{value}</div>
      {hint && <div className="text-xs text-muted-foreground">{hint}</div>}
      {footer}
    </div>
  );
}
