/** Mirror of backend Domain/Authorization/Permissions. UI-only: the backend enforces everything independently. */
export const P = {
  companiesRead: "companies.read",
  companiesCreate: "companies.create",
  companiesUpdate: "companies.update",
  usersRead: "users.read",
  usersCreate: "users.create",
  usersUpdate: "users.update",
  usersImport: "users.import",
  membershipsManage: "memberships.manage",
  rolesAssign: "roles.assign",
  cardsRead: "cards.read",
  cardsCreate: "cards.create",
  cardsAssign: "cards.assign",
  cardsStatusUpdate: "cards.status.update",
  transactionsRead: "transactions.read",
  reportsRead: "reports.read",
  reportsExport: "reports.export",
  smsSend: "sms.send",
  smsRead: "sms.read",
  auditRead: "audit.read",
  settingsManage: "settings.manage",
  dashboardRead: "dashboard.read",
  companyDashboardRead: "company.dashboard.read",
  companyCardsRead: "company.cards.read",
  companyMembersRead: "company.members.read",
  companyTransactionsRead: "company.transactions.read",
  companyReportsRead: "company.reports.read",
  companyReportsExport: "company.reports.export",
  companyMembersManage: "company.members.manage",
  meDashboardRead: "me.dashboard.read",
  meCardsRead: "me.cards.read",
  meTransactionsRead: "me.transactions.read",
  meProfileUpdate: "me.profile.update",
} as const;

export type Permission = (typeof P)[keyof typeof P];

export const COMPANY_PERMISSIONS: Permission[] = [
  P.companyDashboardRead, P.companyCardsRead, P.companyMembersRead, P.companyTransactionsRead,
  P.companyReportsRead, P.companyReportsExport, P.companyMembersManage,
];

export function hasPermission(granted: readonly string[] | undefined, required: Permission | Permission[], mode: "all" | "any" = "all") {
  if (!granted) return false;
  const list = Array.isArray(required) ? required : [required];
  return mode === "all" ? list.every((p) => granted.includes(p)) : list.some((p) => granted.includes(p));
}
