import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyDashboardView } from "@/features/company/company-views";

export const metadata = { title: "داشبورد شرکت" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyDashboardView />
    </Suspense>
  );
}
