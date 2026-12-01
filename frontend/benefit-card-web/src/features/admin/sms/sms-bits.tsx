import type { ReactNode } from "react";
export { SmsStatusBadge } from "@/components/common/status-badges";

export function ToneBadgeLabel({ children }: { children: ReactNode }) {
  return <span className="inline-flex rounded-md bg-muted px-1.5 py-0.5 text-xs">{children}</span>;
}
