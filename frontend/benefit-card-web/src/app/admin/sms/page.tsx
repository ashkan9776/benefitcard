import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { SmsView } from "@/features/admin/sms/sms-view";

export const metadata = { title: "پیامک" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <SmsView />
    </Suspense>
  );
}
