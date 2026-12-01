"use client";

import { PageHeader } from "@/components/common/page-header";
import { TransactionsView } from "@/features/shared/transactions-view";
import { P } from "@/lib/permissions";
import { usePermission } from "@/lib/permissions/guard";
import { exportAdminReport } from "../api";

export function AdminTransactionsView() {
  const canExport = usePermission(P.reportsExport);
  return (
    <div>
      <PageHeader title="تراکنش‌ها" description="همه تراکنش‌های دریافت‌شده از منبع کارت/پرداخت" />
      <TransactionsView area="admin" onExport={canExport ? (format, filters) => exportAdminReport({ reportCode: "transactions", format, filters }) : undefined} />
    </div>
  );
}
