import {
  BarChart3, Building2, CreditCard, FileClock, Home, LayoutDashboard, MessageSquareText, Receipt, Settings, ShieldCheck,
  Sparkles, UserRound, Users, WalletCards,
} from "lucide-react";
import type { LucideIcon } from "lucide-react";
import { P, type Permission } from "@/lib/permissions";

export type Area = "admin" | "company" | "personal";
export interface NavItem { href: string; label: string; icon: LucideIcon; permission?: Permission }

export const NAV: Record<Area, NavItem[]> = {
  admin: [
    { href: "/admin/dashboard", label: "داشبورد", icon: LayoutDashboard, permission: P.dashboardRead },
    { href: "/admin/companies", label: "شرکت‌ها", icon: Building2, permission: P.companiesRead },
    { href: "/admin/users", label: "کاربران", icon: Users, permission: P.usersRead },
    { href: "/admin/cards", label: "کارت‌ها", icon: CreditCard, permission: P.cardsRead },
    { href: "/admin/cards/generate", label: "صدور سریال", icon: Sparkles, permission: P.cardsCreate },
    { href: "/admin/transactions", label: "تراکنش‌ها", icon: Receipt, permission: P.transactionsRead },
    { href: "/admin/reports", label: "مرکز گزارش", icon: BarChart3, permission: P.reportsRead },
    { href: "/admin/sms", label: "پیامک", icon: MessageSquareText, permission: P.smsRead },
    { href: "/admin/audit-logs", label: "لاگ ممیزی", icon: FileClock, permission: P.auditRead },
    { href: "/admin/settings", label: "تنظیمات", icon: Settings, permission: P.settingsManage },
  ],
  company: [
    { href: "/company/dashboard", label: "داشبورد", icon: LayoutDashboard, permission: P.companyDashboardRead },
    { href: "/company/cards", label: "کارت‌ها", icon: CreditCard, permission: P.companyCardsRead },
    { href: "/company/employees", label: "کارکنان", icon: Users, permission: P.companyMembersRead },
    { href: "/company/transactions", label: "تراکنش‌ها", icon: Receipt, permission: P.companyTransactionsRead },
    { href: "/company/reports", label: "گزارش‌ها", icon: BarChart3, permission: P.companyReportsRead },
  ],
  personal: [
    { href: "/me/dashboard", label: "خانه", icon: Home, permission: P.meDashboardRead },
    { href: "/me/cards", label: "کارت‌ها", icon: WalletCards, permission: P.meCardsRead },
    { href: "/me/transactions", label: "تراکنش‌ها", icon: Receipt, permission: P.meTransactionsRead },
    { href: "/me/profile", label: "پروفایل", icon: UserRound },
  ],
};

export const AREA_META: Record<Area, { title: string; subtitle: string; icon: LucideIcon }> = {
  admin: { title: "مدیریت سیستم", subtitle: "پنل مدیر سامانه", icon: ShieldCheck },
  company: { title: "پنل شرکت", subtitle: "مدیریت کارت‌های کارکنان", icon: Building2 },
  personal: { title: "کارت من", subtitle: "پنل شخصی", icon: WalletCards },
};

/** Longest-prefix match so /admin/cards/generate does not also highlight /admin/cards. */
export function activeHref(pathname: string, items: NavItem[]) {
  return items.filter((i) => pathname === i.href || pathname.startsWith(i.href + "/"))
    .sort((a, b) => b.href.length - a.href.length)[0]?.href;
}
