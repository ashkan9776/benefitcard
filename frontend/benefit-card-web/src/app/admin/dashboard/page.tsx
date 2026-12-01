import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { AdminDashboardView } from "@/features/admin/dashboard/admin-dashboard-view";

export const metadata = { title: "داشبورد سیستم" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AdminDashboardView />
    </Suspense>
  );
}
