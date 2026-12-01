"use client";

import { Menu } from "lucide-react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { Suspense, useEffect, useState, type ReactNode } from "react";
import { Button } from "@/components/ui/button";
import { Sheet, SheetContent, SheetTitle } from "@/components/ui/sheet";
import { ErrorState, PageSkeleton } from "@/components/common/states";
import { AREA_META, NAV, activeHref, type Area } from "@/components/navigation/nav-config";
import { useCurrentUser } from "@/features/auth/api";
import { ApiError } from "@/lib/api/errors";
import { hasPermission } from "@/lib/permissions";
import { cn } from "@/lib/utils";
import { ContextSwitcher } from "./context-switcher";
import { DemoBanner } from "./demo-banner";
import { UserMenu } from "./user-menu";

function NavLinks({ items, onNavigate, active }: { items: typeof NAV.admin; onNavigate?: () => void; active?: string }) {
  return (
    <>
      {items.map((item) => {
        const isActive = item.href === active;
        return (
          <Link key={item.href} href={item.href} onClick={onNavigate} aria-current={isActive ? "page" : undefined}
            className={cn(
              "group flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium transition-colors",
              isActive ? "bg-area-soft text-area" : "text-slate-600 hover:bg-muted hover:text-foreground",
            )}>
            <item.icon className={cn("size-[18px] shrink-0", isActive ? "text-area" : "text-slate-400 group-hover:text-slate-600")} />
            {item.label}
            {isActive && <span className="ms-auto h-5 w-1 rounded-full bg-area" aria-hidden />}
          </Link>
        );
      })}
    </>
  );
}

/** usePathname is runtime URL data: it lives behind Suspense so the shell can prerender. */
function ActiveNavLinks({ items, onNavigate }: { items: typeof NAV.admin; onNavigate?: () => void }) {
  const pathname = usePathname();
  return <NavLinks items={items} onNavigate={onNavigate} active={activeHref(pathname, items)} />;
}

function SidebarNav({ area, permissions, onNavigate }: { area: Area; permissions: string[]; onNavigate?: () => void }) {
  const items = NAV[area].filter((i) => !i.permission || hasPermission(permissions, i.permission));
  const meta = AREA_META[area];
  return (
    <div className="flex h-full flex-col">
      <div className="flex items-center gap-3 px-5 py-5">
        <div className="flex size-10 items-center justify-center rounded-xl bg-area text-white shadow-raised"><meta.icon className="size-5" /></div>
        <div>
          <div className="text-sm font-bold">{meta.title}</div>
          <div className="text-xs text-muted-foreground">{meta.subtitle}</div>
        </div>
      </div>
      <nav className="flex-1 space-y-0.5 overflow-y-auto px-3 pb-4" aria-label="ناوبری اصلی">
        <Suspense fallback={<NavLinks items={items} onNavigate={onNavigate} />}>
          <ActiveNavLinks items={items} onNavigate={onNavigate} />
        </Suspense>
      </nav>
      <div className="border-t px-5 py-3 text-[11px] text-muted-foreground">سامانه مدیریت کارت رفاهی</div>
    </div>
  );
}

/** Client-side area gate (UX only). The backend enforces the same rules on every request. */
function useAreaAccess(area: Area) {
  const { data: user, isLoading, error, refetch } = useCurrentUser();
  const router = useRouter();
  const denied =
    !!user &&
    ((area === "admin" && user.systemRoles.length === 0) || (area === "company" && !user.currentCompany));

  useEffect(() => {
    if (!user || !denied) return;
    if (area === "company" && user.availableCompanies.length > 0) router.replace("/select-context");
    else router.replace("/unauthorized");
  }, [user, denied, area, router]);

  return { user, isLoading, error, refetch, denied };
}

export function AppShell({ area, children }: { area: Area; children: ReactNode }) {
  const [mobileOpen, setMobileOpen] = useState(false);
  const { user, isLoading, error, refetch, denied } = useAreaAccess(area);
  const permissions = user?.permissions ?? [];
  const personal = area === "personal";

  let body: ReactNode = children;
  if (isLoading || denied) body = <PageSkeleton />;
  else if (error && !(error instanceof ApiError && error.status === 401)) body = <ErrorState error={error} onRetry={() => refetch()} />;
  else if (!user) body = <PageSkeleton />;

  return (
    <div data-area={area} className="min-h-screen">
      <DemoBanner />
      <div className="flex">
        <aside className={cn("no-print sticky top-0 hidden h-screen w-64 shrink-0 border-e bg-sidebar lg:block", personal && "lg:w-60")}>
          <SidebarNav area={area} permissions={permissions} />
        </aside>

        <div className="flex min-w-0 flex-1 flex-col">
          <header className="no-print sticky top-0 z-30 flex h-14 items-center gap-2 border-b bg-card/95 px-3 backdrop-blur sm:px-6">
            {!personal && (
              <Button variant="ghost" size="icon" className="lg:hidden" aria-label="باز کردن منو" onClick={() => setMobileOpen(true)}>
                <Menu />
              </Button>
            )}
            {personal && (
              <div className="flex items-center gap-2 lg:hidden">
                <div className="flex size-8 items-center justify-center rounded-lg bg-area text-white"><AREA_META.personal.icon className="size-4" /></div>
                <span className="text-sm font-bold">کارت من</span>
              </div>
            )}
            <div className="ms-auto flex items-center gap-2">
              <ContextSwitcher area={area} />
              <UserMenu />
            </div>
          </header>

          <main className={cn("mx-auto w-full flex-1 px-4 py-6 sm:px-6 lg:px-8", personal ? "max-w-4xl pb-24 lg:pb-8" : "max-w-[1440px]")}>{body}</main>
        </div>
      </div>

      {!personal && (
        <Sheet open={mobileOpen} onOpenChange={setMobileOpen}>
          {/* RTL: the navigation drawer opens from the start (right) edge */}
          <SheetContent side="right" className="w-72 p-0">
            <SheetTitle className="sr-only">منو</SheetTitle>
            <SidebarNav area={area} permissions={permissions} onNavigate={() => setMobileOpen(false)} />
          </SheetContent>
        </Sheet>
      )}

      {personal && (
        <nav className="no-print fixed inset-x-0 bottom-0 z-30 grid grid-cols-4 border-t bg-card/95 pb-[env(safe-area-inset-bottom)] backdrop-blur lg:hidden" aria-label="ناوبری پایین">
          <Suspense fallback={<BottomNavLinks />}><ActiveBottomNav /></Suspense>
        </nav>
      )}
    </div>
  );
}

function BottomNavLinks({ active }: { active?: string }) {
  return (
    <>
      {NAV.personal.map((item) => (
        <Link key={item.href} href={item.href} aria-current={active === item.href ? "page" : undefined}
          className={cn("flex flex-col items-center gap-1 py-2.5 text-[11px] font-medium", active === item.href ? "text-area" : "text-muted-foreground")}>
          <item.icon className="size-5" />
          {item.label}
        </Link>
      ))}
    </>
  );
}

function ActiveBottomNav() {
  const pathname = usePathname();
  return <BottomNavLinks active={activeHref(pathname, NAV.personal)} />;
}
