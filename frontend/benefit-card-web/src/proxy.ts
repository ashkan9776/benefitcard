import { NextResponse, type NextRequest } from "next/server";

/**
 * 1) /api/* → backend (runtime BACKEND_URL; same-origin so HttpOnly cookies work). In production Nginx
 *    usually routes /api directly to the backend and this branch is never hit.
 * 2) Protected panels redirect to /login when the browser holds no session cookie at all.
 *    This is only a UX shortcut — every API call is authorized by the backend.
 */
const PROTECTED = ["/admin", "/company", "/me", "/select-context"];

export function proxy(request: NextRequest) {
  const { pathname, search } = request.nextUrl;

  if (pathname.startsWith("/api/")) {
    const backend = process.env.BACKEND_URL ?? "http://localhost:5080";
    return NextResponse.rewrite(new URL(pathname + search, backend));
  }

  if (PROTECTED.some((p) => pathname === p || pathname.startsWith(p + "/"))) {
    // bc_at (HttpOnly) and bc_csrf share path "/" and the session lifetime; bc_rt is path-scoped to /api/v1/auth.
    const hasSession = request.cookies.has("bc_at") || request.cookies.has("bc_csrf");
    if (!hasSession) {
      const url = request.nextUrl.clone();
      url.pathname = "/login";
      url.search = `?next=${encodeURIComponent(pathname + search)}`;
      return NextResponse.redirect(url);
    }
  }
  return NextResponse.next();
}

export const config = {
  matcher: ["/api/:path*", "/admin/:path*", "/company/:path*", "/me/:path*", "/select-context"],
};
