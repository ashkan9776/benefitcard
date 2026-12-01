import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyCardDetailView } from "@/features/company/company-views";

export const metadata = { title: "جزئیات کارت" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyCardDetailView />
    </Suspense>
  );
}
