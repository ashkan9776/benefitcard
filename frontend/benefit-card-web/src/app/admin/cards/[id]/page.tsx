import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { AdminCardDetailView } from "@/features/admin/cards/card-detail-view";

export const metadata = { title: "جزئیات کارت" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AdminCardDetailView />
    </Suspense>
  );
}
