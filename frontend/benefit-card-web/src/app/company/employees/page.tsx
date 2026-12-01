import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyEmployeesView } from "@/features/company/company-views";

export const metadata = { title: "کارکنان" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyEmployeesView />
    </Suspense>
  );
}
