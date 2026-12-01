import type { CurrentUser } from "@/types/api";

/** Where a freshly authenticated user should land. */
export function landingPath(user: CurrentUser): string {
  if (user.isSystemAdmin) return "/admin/dashboard";
  if (user.requiresContextSelection) return "/select-context";
  if (user.currentCompany) return "/company/dashboard";
  return "/me/dashboard";
}

/** Only allow same-origin, path-absolute "next" targets (no open redirects). */
export function safeNext(next: string | null | undefined): string | null {
  if (!next || !next.startsWith("/") || next.startsWith("//") || next.startsWith("/\\")) return null;
  if (next.startsWith("/login") || next.startsWith("/verify-otp")) return null;
  return next;
}
