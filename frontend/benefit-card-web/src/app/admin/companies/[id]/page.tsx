import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyDetailView } from "@/features/admin/companies/company-detail-view";

export const metadata = { title: "جزئیات شرکت" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyDetailView />
    </Suspense>
  );
}
