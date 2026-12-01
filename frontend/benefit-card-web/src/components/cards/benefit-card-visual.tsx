import { Nfc } from "lucide-react";
import { CardStatusBadge, SimulatedBadge } from "@/components/common/status-badges";
import { cn } from "@/lib/utils";
import { formatDate, formatMoney } from "@/lib/utils/format";
import type { CardStatus } from "@/types/api";

/** Physical-card style tile. Shows only the MASKED serial. */
export function BenefitCardVisual({
  serialMasked, holderName, companyName, expirationDate, status, balance, isBalanceSimulated, label, className, compact,
}: {
  serialMasked: string; holderName?: string | null; companyName?: string | null; expirationDate: string; status: CardStatus;
  balance?: number | null; isBalanceSimulated?: boolean; label?: string | null; className?: string; compact?: boolean;
}) {
  const live = status === "Active";
  return (
    <div className={cn(
      "relative isolate flex aspect-[1.586] w-full flex-col justify-between overflow-hidden rounded-2xl p-5 text-white shadow-raised",
      live ? "bg-[#312e81]" : "bg-slate-600",
      className,
    )}>
      {/* subtle geometric texture, no heavy gradients */}
      <svg className="absolute inset-0 -z-10 size-full opacity-[0.14]" aria-hidden>
        <defs><pattern id="p" width="24" height="24" patternUnits="userSpaceOnUse"><path d="M0 24 24 0" stroke="white" strokeWidth="0.6" /></pattern></defs>
        <rect width="100%" height="100%" fill="url(#p)" />
      </svg>
      <div className="absolute -end-10 -top-10 -z-10 size-40 rounded-full bg-violet-400/25" aria-hidden />
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <div className="truncate text-xs text-white/70">{companyName ?? "کارت رفاهی"}</div>
          <div className="truncate text-sm font-semibold">{label ?? "کارت رفاهی"}</div>
        </div>
        <div className="rounded-full bg-white/95 px-0.5"><CardStatusBadge status={status} /></div>
      </div>
      <div className="flex items-center gap-3">
        <div className="h-7 w-10 rounded-md bg-amber-200/90 ring-1 ring-amber-100/50" aria-hidden />
        <Nfc className="size-5 text-white/70" aria-hidden />
      </div>
      <div dir="ltr" className={cn("ltr-num font-mono tracking-[0.18em] text-white", compact ? "text-base" : "text-lg sm:text-xl")}>{serialMasked}</div>
      <div className="flex items-end justify-between gap-3 text-xs">
        <div className="min-w-0">
          <div className="text-white/60">دارنده</div>
          <div className="truncate text-sm font-medium">{holderName ?? "—"}</div>
        </div>
        <div className="text-center">
          <div className="text-white/60">انقضا</div>
          <div className="tabular font-medium">{formatDate(expirationDate)}</div>
        </div>
        <div className="text-end">
          <div className="flex items-center justify-end gap-1 text-white/60">مانده {isBalanceSimulated && balance != null && <span className="rounded bg-amber-300/90 px-1 text-[10px] text-amber-950">شبیه‌سازی</span>}</div>
          <div className="tabular text-sm font-semibold">{balance == null ? "نامشخص" : formatMoney(balance)}</div>
        </div>
      </div>
      {isBalanceSimulated && <span className="sr-only"><SimulatedBadge /></span>}
    </div>
  );
}
