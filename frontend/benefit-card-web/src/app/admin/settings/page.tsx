import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { SettingsView } from "@/features/admin/settings/settings-view";

export const metadata = { title: "تنظیمات" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <SettingsView />
    </Suspense>
  );
}
