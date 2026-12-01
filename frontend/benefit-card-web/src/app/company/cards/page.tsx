import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyCardsView } from "@/features/company/company-views";

export const metadata = { title: "کارت‌های شرکت" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyCardsView />
    </Suspense>
  );
}
