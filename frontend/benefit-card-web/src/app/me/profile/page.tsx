import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { ProfileView } from "@/features/me/me-views";

export const metadata = { title: "پروفایل" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <ProfileView />
    </Suspense>
  );
}
