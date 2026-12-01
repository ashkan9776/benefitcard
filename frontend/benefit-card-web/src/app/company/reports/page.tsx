import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyReportsView } from "@/features/company/company-views";

export const metadata = { title: "گزارش‌ها" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyReportsView />
    </Suspense>
  );
}
