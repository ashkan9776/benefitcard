import { Suspense } from "react";
import { PageSkeleton } from "@/components/common/states";
import { AuditView } from "@/features/admin/audit/audit-view";

export const metadata = { title: "لاگ ممیزی" };

export default function Page() {
  return (
    <Suspense fallback={<PageSkeleton />}>
      <AuditView />
    </Suspense>
  );
}
