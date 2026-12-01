import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CompanyCreateView } from "@/features/admin/companies/company-create-view";

export const metadata = { title: "شرکت جدید" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CompanyCreateView />
    </Suspense>
  );
}
