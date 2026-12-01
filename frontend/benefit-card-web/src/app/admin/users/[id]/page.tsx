import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { UserDetailView } from "@/features/admin/users/user-detail-view";

export const metadata = { title: "جزئیات کاربر" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <UserDetailView />
    </Suspense>
  );
}
