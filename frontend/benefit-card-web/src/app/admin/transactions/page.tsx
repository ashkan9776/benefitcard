import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { AdminTransactionsView } from "@/features/admin/transactions/admin-transactions-view";

export const metadata = { title: "تراکنش‌ها" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AdminTransactionsView />
    </Suspense>
  );
}
