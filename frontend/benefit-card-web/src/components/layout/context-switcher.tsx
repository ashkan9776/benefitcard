"use client";

import { Building2, Check, ChevronsUpDown, ShieldCheck, WalletCards } from "lucide-react";
import { useRouter } from "next/navigation";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { useCurrentUser, useSelectContext } from "@/features/auth/api";
import { errorMessage } from "@/lib/api/errors";
import type { Area } from "@/components/navigation/nav-config";

export function ContextSwitcher({ area }: { area: Area }) {
  const { data: user } = useCurrentUser();
  const select = useSelectContext();
  const router = useRouter();
  if (!user) return null;

  const current = area === "admin" ? "مدیریت سیستم" : area === "company" ? user.currentCompany?.companyName ?? "شرکت" : "پنل شخصی";
  const multiple = user.isSystemAdmin || user.availableCompanies.length > 0;
  if (!multiple) return null;

  async function openCompany(companyId: string) {
    try {
      await select.mutateAsync(companyId);
      router.push("/company/dashboard");
    } catch (e) {
      toast.error(errorMessage(e));
    }
  }

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="outline" size="sm" className="max-w-56 gap-2" disabled={select.isPending}>
          <span className="truncate">{current}</span>
          <ChevronsUpDown className="size-3.5 opacity-60" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-64">
        <DropdownMenuLabel className="text-xs text-muted-foreground">تغییر پنل</DropdownMenuLabel>
        {user.isSystemAdmin && (
          <DropdownMenuItem onSelect={() => router.push("/admin/dashboard")}>
            <ShieldCheck /> مدیریت سیستم {area === "admin" && <Check className="ms-auto" />}
          </DropdownMenuItem>
        )}
        {user.availableCompanies.length > 0 && <DropdownMenuSeparator />}
        {user.availableCompanies.map((c) => (
          <DropdownMenuItem key={c.companyId} onSelect={() => openCompany(c.companyId)}>
            <Building2 />
            <span className="min-w-0 flex-1 truncate">{c.companyName}</span>
            <span className="text-[11px] text-muted-foreground">{c.roleName}</span>
            {area === "company" && user.currentCompany?.companyId === c.companyId && <Check />}
          </DropdownMenuItem>
        ))}
        <DropdownMenuSeparator />
        <DropdownMenuItem onSelect={() => router.push("/me/dashboard")}>
          <WalletCards /> پنل شخصی {area === "personal" && <Check className="ms-auto" />}
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}
