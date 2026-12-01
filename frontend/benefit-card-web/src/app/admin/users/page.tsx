import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { UsersView } from "@/features/admin/users/users-view";

export const metadata = { title: "کاربران" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <UsersView />
    </Suspense>
  );
}
