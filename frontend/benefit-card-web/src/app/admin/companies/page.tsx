import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompaniesView } from "@/features/admin/companies/companies-view";

export const metadata = { title: "شرکت‌ها" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompaniesView />
    </Suspense>
  );
}
