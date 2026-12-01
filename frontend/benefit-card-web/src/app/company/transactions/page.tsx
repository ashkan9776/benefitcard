import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyTransactionsView } from "@/features/company/company-views";

export const metadata = { title: "تراکنش‌ها" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyTransactionsView />
    </Suspense>
  );
}
