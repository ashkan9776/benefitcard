import { FlaskConical } from "lucide-react";
import { ToneBadge } from "./tone-badge";
import {
  auditResultLabel, auditResultTone, cardStatusLabel, cardStatusTone, importRowLabel, importRowTone, importStatusLabel,
  importStatusTone, smsStatusLabel, smsStatusTone, txStatusLabel, txStatusTone,
} from "@/lib/utils/labels";
import type { AuditResult, CardStatus, ImportJobStatus, ImportRowStatus, SmsStatus, TransactionStatus } from "@/types/api";

export const CardStatusBadge = ({ status }: { status: CardStatus }) => <ToneBadge tone={cardStatusTone[status]}>{cardStatusLabel[status]}</ToneBadge>;
export const TxStatusBadge = ({ status }: { status: TransactionStatus }) => <ToneBadge tone={txStatusTone[status]}>{txStatusLabel[status]}</ToneBadge>;
export const SmsStatusBadge = ({ status }: { status: SmsStatus }) => <ToneBadge tone={smsStatusTone[status]}>{smsStatusLabel[status]}</ToneBadge>;
export const ImportStatusBadge = ({ status }: { status: ImportJobStatus }) => <ToneBadge tone={importStatusTone[status]}>{importStatusLabel[status]}</ToneBadge>;
export const ImportRowBadge = ({ status }: { status: ImportRowStatus }) => <ToneBadge tone={importRowTone[status]}>{importRowLabel[status]}</ToneBadge>;
export const AuditResultBadge = ({ result }: { result: AuditResult }) => <ToneBadge tone={auditResultTone[result]}>{auditResultLabel[result]}</ToneBadge>;
export const ActiveBadge = ({ active }: { active: boolean }) => <ToneBadge tone={active ? "success" : "neutral"}>{active ? "فعال" : "غیرفعال"}</ToneBadge>;

/** Marks figures that come from the dev simulator or demo seed — never real money. */
export function SimulatedBadge({ className }: { className?: string }) {
  return (
    <span title="داده شبیه‌سازی‌شده؛ غیرواقعی" className={`inline-flex items-center gap-1 rounded-md bg-amber-50 px-1.5 py-0.5 text-[11px] font-medium text-amber-700 ring-1 ring-inset ring-amber-200 ${className ?? ""}`}>
      <FlaskConical className="size-3" aria-hidden />
      شبیه‌سازی
    </span>
  );
}
