import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { MeDashboardView } from "@/features/me/me-views";

export const metadata = { title: "کارت من" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MeDashboardView />
    </Suspense>
  );
}
