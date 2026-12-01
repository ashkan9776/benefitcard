import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { MyCardDetailView } from "@/features/me/me-views";

export const metadata = { title: "جزئیات کارت" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MyCardDetailView />
    </Suspense>
  );
}
