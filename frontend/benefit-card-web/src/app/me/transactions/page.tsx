import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { MyTransactionsView } from "@/features/me/me-views";

export const metadata = { title: "تراکنش‌های من" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <MyTransactionsView />
    </Suspense>
  );
}
