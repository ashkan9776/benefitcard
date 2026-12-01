"use client";

import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from "@/components/ui/sheet";
import { SimulatedBadge, TxStatusBadge } from "@/components/common/status-badges";
import { Ltr } from "@/components/common/page-header";
import { formatDateTime, formatMoney } from "@/lib/utils/format";
import { txTypeLabel } from "@/lib/utils/labels";
import type { Transaction } from "@/types/api";

/** Detail drawer. Opens from the end edge (left in RTL). */
export function TransactionDetailSheet({ tx, onClose, showUser = true }: { tx: Transaction | null; onClose: () => void; showUser?: boolean }) {
  return (
    <Sheet open={!!tx} onOpenChange={(o) => !o && onClose()}>
      <SheetContent side="left" className="w-full sm:max-w-md">
        {tx && (
          <>
            <SheetHeader>
              <SheetTitle>جزئیات تراکنش</SheetTitle>
              <SheetDescription>{txTypeLabel[tx.transactionType]} — {formatDateTime(tx.transactionDate)}</SheetDescription>
            </SheetHeader>
            <div className="space-y-5 px-4 pb-6">
              <div className="rounded-xl bg-muted/50 p-4 text-center">
                <div className={`text-2xl font-bold tabular ${tx.transactionType === "Purchase" ? "text-foreground" : "text-success"}`}>
                  {formatMoney(tx.amount)}
                </div>
                <div className="mt-2 flex items-center justify-center gap-2"><TxStatusBadge status={tx.status} />{tx.isSimulated && <SimulatedBadge />}</div>
              </div>
              <dl className="divide-y text-sm">
                {[
                  ["نوع", txTypeLabel[tx.transactionType]],
                  ["پذیرنده", tx.merchantName ?? "—"],
                  ["کارت", <Ltr key="c">{tx.cardSerialMasked}</Ltr>],
                  ["شماره مرجع", <Ltr key="r">{tx.referenceNumber}</Ltr>],
                  ["شرکت", tx.companyName ?? "—"],
                  ...(showUser ? [["دارنده", tx.userFullName ?? "—"]] : []),
                  ["زمان تراکنش", formatDateTime(tx.transactionDate)],
                  ["ثبت در سامانه", formatDateTime(tx.createdAt)],
                  ["منبع داده", tx.isSimulated ? "شبیه‌سازی (غیرواقعی)" : tx.source],
                ].map(([k, v]) => (
                  <div key={String(k)} className="flex items-center justify-between gap-4 py-2.5">
                    <dt className="text-muted-foreground">{k}</dt>
                    <dd className="text-end font-medium">{v}</dd>
                  </div>
                ))}
              </dl>
              {tx.correctsTransactionId && <p className="text-xs text-muted-foreground">این تراکنش اصلاحیه تراکنش دیگری است.</p>}
            </div>
          </>
        )}
      </SheetContent>
    </Sheet>
  );
}
