import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyEmployeeDetailView } from "@/features/company/company-views";

export const metadata = { title: "جزئیات کارمند" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyEmployeeDetailView />
    </Suspense>
  );
}
