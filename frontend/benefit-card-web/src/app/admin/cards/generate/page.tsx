import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { GenerateCardsView } from "@/features/admin/cards/generate-view";

export const metadata = { title: "صدور سریال" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <GenerateCardsView />
    </Suspense>
  );
}
