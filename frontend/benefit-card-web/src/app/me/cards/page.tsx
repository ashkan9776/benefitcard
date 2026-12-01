import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { MyCardsView } from "@/features/me/me-views";

export const metadata = { title: "کارت‌های من" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MyCardsView />
    </Suspense>
  );
}
