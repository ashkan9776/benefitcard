"use client";

import type { ReactNode } from "react";
import { useCurrentUser } from "@/features/auth/api";
import { hasPermission, type Permission } from "./index";

export function usePermission(required: Permission | Permission[], mode: "all" | "any" = "all"): boolean {
  const { data } = useCurrentUser();
  return hasPermission(data?.permissions, required, mode);
}

export function usePermissions() {
  const { data } = useCurrentUser();
  return (p: Permission | Permission[], mode: "all" | "any" = "all") => hasPermission(data?.permissions, p, mode);
}

/** Hides children unless the current user holds the permission(s). UI-only; the API enforces independently. */
export function RequirePermission({
  permission, mode = "all", fallback = null, children,
}: { permission: Permission | Permission[]; mode?: "all" | "any"; fallback?: ReactNode; children: ReactNode }) {
  return usePermission(permission, mode) ? <>{children}</> : <>{fallback}</>;
}
