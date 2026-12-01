import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { ImportView } from "@/features/admin/users/import-view";

export const metadata = { title: "ورود کاربران از اکسل" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ImportView />
    </Suspense>
  );
}
