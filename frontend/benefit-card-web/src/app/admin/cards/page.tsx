import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { CardsView } from "@/features/admin/cards/cards-view";

export const metadata = { title: "کارت‌ها" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <CardsView />
    </Suspense>
  );
}
