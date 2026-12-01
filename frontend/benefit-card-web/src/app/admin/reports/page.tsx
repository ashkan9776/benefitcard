import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { AdminReportsView } from "@/features/admin/reports-page";

export const metadata = { title: "مرکز گزارش" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AdminReportsView />
    </Suspense>
  );
}
