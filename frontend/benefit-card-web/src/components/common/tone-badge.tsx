import { cn } from "@/lib/utils";
import type { Tone } from "@/lib/utils/labels";

const toneClass: Record<Tone, string> = {
  neutral: "bg-[var(--tone-neutral-bg)] text-[var(--tone-neutral)] ring-slate-200",
  info: "bg-info-bg text-info ring-blue-200",
  success: "bg-success-bg text-success ring-emerald-200",
  warning: "bg-warning-bg text-warning ring-amber-200",
  danger: "bg-danger-bg text-danger ring-red-200",
  violet: "bg-[var(--tone-violet-bg)] text-[var(--tone-violet)] ring-violet-200",
};

const dotClass: Record<Tone, string> = {
  neutral: "bg-slate-400", info: "bg-blue-500", success: "bg-emerald-500", warning: "bg-amber-500", danger: "bg-red-500", violet: "bg-violet-500",
};

export function ToneBadge({ tone, children, dot = true, className }: { tone: Tone; children: React.ReactNode; dot?: boolean; className?: string }) {
  return (
    <span className={cn("inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2 py-0.5 text-xs font-medium ring-1 ring-inset", toneClass[tone], className)}>
      {dot && <span className={cn("size-1.5 rounded-full", dotClass[tone])} aria-hidden />}
      {children}
    </span>
  );
}
