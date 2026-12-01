/**
 * TypeScript mirror of BenefitCard.Contracts (backend/src/BenefitCard.Contracts).
 * JSON is camelCase; enums serialize as strings; DateOnly = "yyyy-MM-dd"; DateTimeOffset = ISO string.
 */

export type Guid = string;
export type DateOnly = string;
export type DateTimeString = string;

// ---------- envelopes ----------
export interface ApiSuccess<T> {
  success: true;
  data: T;
  requestId?: string | null;
}
export interface ApiErrorDetail {
  field?: string | null;
  message: string;
}
export interface ApiErrorBody {
  code: string;
  message: string;
  details: ApiErrorDetail[];
}
export interface ApiFailure {
  success: false;
  error: ApiErrorBody;
  requestId?: string | null;
}
export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
export interface PageQuery {
  page?: number;
  pageSize?: number;
  search?: string;
  sort?: string;
  order?: "asc" | "desc";
}
export interface SetStatusRequest {
  isActive: boolean;
  reason?: string | null;
}
export interface LookupItem {
  id: string;
  label: string;
  hint?: string | null;
}
export interface SystemInfo {
  name: string;
  version: string;
  demoMode: boolean;
  smsMock: boolean;
  balanceSource: "none" | "simulated" | "external";
  transactionSource: "none" | "simulated" | "external";
}

// ---------- enums ----------
export type CompanyType = "Individual" | "Legal";
export type CardStatus = "Created" | "Active" | "Suspended" | "Expired" | "Cancelled";
export type TransactionType = "Purchase" | "Refund" | "Charge" | "Adjustment";
export type TransactionStatus = "Pending" | "Completed" | "Failed" | "Reversed";
export type SmsStatus = "Queued" | "Sent" | "Delivered" | "Failed" | "Undeliverable";
export type SmsCategory =
  | "Otp" | "CardAssignment" | "CardActivation" | "CardInfo" | "Expiration" | "Transaction" | "Balance" | "Manual" | "Bulk";
export type ImportJobStatus = "Validated" | "Queued" | "Processing" | "Completed" | "Failed" | "Cancelled";
export type ImportRowStatus = "Valid" | "Invalid" | "Imported" | "Skipped" | "Failed";
export type AssignmentAction = "AssignedToCompany" | "AssignedToUser" | "UnassignedFromUser" | "UnassignedFromCompany";
export type AuditResult = "Success" | "Failure" | "Denied";
export type RoleScope = "System" | "Company";

// ---------- auth ----------
export interface RequestOtpResponse {
  message: string;
  expiresInSeconds: number;
  resendAfterSeconds: number;
}
export interface CompanyContext {
  companyId: Guid;
  companyName: string;
  roleCode: string;
  roleName: string;
}
export interface CurrentUser {
  id: Guid;
  mobile: string;
  fullName: string;
  nationalCode?: string | null;
  email?: string | null;
  isSystemAdmin: boolean;
  systemRoles: string[];
  permissions: string[];
  currentCompany?: CompanyContext | null;
  availableCompanies: CompanyContext[];
  requiresContextSelection: boolean;
  accessTokenExpiresAt: DateTimeString;
}

// ---------- companies ----------
export interface CompanyListItem {
  id: Guid;
  companyType: CompanyType;
  name: string;
  nationalId: string;
  registrationNumber?: string | null;
  ownerUserId?: Guid | null;
  ownerName?: string | null;
  ownerMobile?: string | null;
  mobile: string;
  cardCount: number;
  memberCount: number;
  isActive: boolean;
  createdAt: DateTimeString;
}
export interface CompanyDetail {
  id: Guid;
  companyType: CompanyType;
  name: string;
  nationalId: string;
  registrationNumber?: string | null;
  ownerUserId?: Guid | null;
  ownerName?: string | null;
  ownerMobile?: string | null;
  mobile: string;
  address?: string | null;
  isActive: boolean;
  cardCount: number;
  activeCardCount: number;
  memberCount: number;
  activeMemberCount: number;
  createdAt: DateTimeString;
  updatedAt?: DateTimeString | null;
  rowVersion: string;
}
export interface CreateCompanyRequest {
  companyType: CompanyType;
  name: string;
  nationalId: string;
  registrationNumber?: string | null;
  mobile: string;
  address?: string | null;
  owner: { mobile: string; fullName: string; nationalCode?: string | null };
  ownerRoleCode?: string | null;
}
export interface UpdateCompanyRequest {
  companyType: CompanyType;
  name: string;
  nationalId: string;
  registrationNumber?: string | null;
  mobile: string;
  address?: string | null;
  rowVersion: string;
}

// ---------- memberships ----------
export interface Membership {
  id: Guid;
  userId: Guid;
  userFullName: string;
  userMobile: string;
  userIsActive: boolean;
  companyId: Guid;
  companyName: string;
  roleCode: string;
  roleName: string;
  isActive: boolean;
  startDate: DateOnly;
  endDate?: DateOnly | null;
  employeeCode?: string | null;
  jobTitle?: string | null;
  extraPermissions: string[];
  cardCount: number;
  createdAt: DateTimeString;
  rowVersion: string;
}
export interface AddMemberRequest {
  userId?: Guid | null;
  mobile?: string | null;
  fullName?: string | null;
  nationalCode?: string | null;
  roleCode: string;
  startDate?: DateOnly | null;
  employeeCode?: string | null;
  jobTitle?: string | null;
  extraPermissions?: string[] | null;
}
export interface UpdateMemberRequest {
  roleCode: string;
  employeeCode?: string | null;
  jobTitle?: string | null;
  endDate?: DateOnly | null;
  extraPermissions?: string[] | null;
  rowVersion: string;
}

// ---------- users ----------
export interface UserListItem {
  id: Guid;
  mobile: string;
  fullName: string;
  nationalCode?: string | null;
  isActive: boolean;
  isSystemAdmin: boolean;
  membershipCount: number;
  cardCount: number;
  lastLoginAt?: DateTimeString | null;
  createdAt: DateTimeString;
}
export interface UserDetail {
  id: Guid;
  mobile: string;
  fullName: string;
  nationalCode?: string | null;
  email?: string | null;
  isActive: boolean;
  systemRoles: string[];
  memberships: Membership[];
  cards: CardListItem[];
  lastLoginAt?: DateTimeString | null;
  createdAt: DateTimeString;
  updatedAt?: DateTimeString | null;
  rowVersion: string;
}
export interface CreateUserRequest {
  mobile: string;
  fullName: string;
  nationalCode?: string | null;
  email?: string | null;
}
export interface UpdateUserRequest extends CreateUserRequest {
  rowVersion: string;
}
export interface ImportRow {
  row: number;
  mobile?: string | null;
  fullName?: string | null;
  nationalCode?: string | null;
  employeeCode?: string | null;
  status: ImportRowStatus;
  reason?: string | null;
}
export interface ImportJob {
  id: Guid;
  fileName: string;
  status: ImportJobStatus;
  companyId?: Guid | null;
  companyName?: string | null;
  roleCode?: string | null;
  totalRows: number;
  validRows: number;
  invalidRows: number;
  successCount: number;
  failedCount: number;
  skippedCount: number;
  error?: string | null;
  createdAt: DateTimeString;
  completedAt?: DateTimeString | null;
  previewRows: ImportRow[];
}

// ---------- cards ----------
export interface CardListItem {
  id: Guid;
  serial?: string | null;
  serialMasked: string;
  status: CardStatus;
  companyId?: Guid | null;
  companyName?: string | null;
  assignedUserId?: Guid | null;
  holderName?: string | null;
  holderMobile?: string | null;
  expirationDate: DateOnly;
  balance?: number | null;
  balanceUpdatedAt?: DateTimeString | null;
  isBalanceSimulated: boolean;
  label?: string | null;
  createdAt: DateTimeString;
}
export interface CardAssignment {
  id: Guid;
  action: AssignmentAction;
  companyId?: Guid | null;
  companyName?: string | null;
  userId?: Guid | null;
  userName?: string | null;
  actorName?: string | null;
  reason?: string | null;
  createdAt: DateTimeString;
}
export interface CardDetail {
  id: Guid;
  serial?: string | null;
  serialMasked: string;
  cardNumberMasked?: string | null;
  status: CardStatus;
  allowedTransitions: CardStatus[];
  companyId?: Guid | null;
  companyName?: string | null;
  assignedUserId?: Guid | null;
  holderName?: string | null;
  holderMobile?: string | null;
  expirationDate: DateOnly;
  balance?: number | null;
  balanceUpdatedAt?: DateTimeString | null;
  balanceSource?: string | null;
  isBalanceSimulated: boolean;
  label?: string | null;
  batchId?: Guid | null;
  activatedAt?: DateTimeString | null;
  createdAt: DateTimeString;
  updatedAt?: DateTimeString | null;
  assignmentHistory: CardAssignment[];
  rowVersion?: string | null;
}
export interface BulkCreateCardsRequest {
  quantity: number;
  expirationDate?: DateOnly | null;
  companyId?: Guid | null;
  label?: string | null;
  idempotencyKey: string;
}
export interface BulkCreateCardsResult {
  batchId: Guid;
  quantity: number;
  replayed: boolean;
  expirationDate: DateOnly;
  companyId?: Guid | null;
  cards: { id: Guid; serial: string }[];
}
export interface CardBatch {
  id: Guid;
  quantity: number;
  expirationDate: DateOnly;
  companyId?: Guid | null;
  companyName?: string | null;
  label?: string | null;
  createdBy: string;
  createdAt: DateTimeString;
}
export interface AssignCardsRequest {
  cardIds: Guid[];
  companyId: Guid;
  userId?: Guid | null;
  reason?: string | null;
}
export interface UnassignCardsRequest {
  cardIds: Guid[];
  scope: "user" | "company";
  reason?: string | null;
}
export interface BulkCardOperationResult {
  affected: number;
  cardIds: Guid[];
}
export interface ChangeCardStatusRequest {
  status: CardStatus;
  reason?: string | null;
  rowVersion?: string | null;
}

// ---------- transactions ----------
export interface Transaction {
  id: Guid;
  cardId: Guid;
  cardSerialMasked: string;
  companyId?: Guid | null;
  companyName?: string | null;
  userId?: Guid | null;
  userFullName?: string | null;
  amount: number;
  transactionType: TransactionType;
  status: TransactionStatus;
  transactionDate: DateTimeString;
  merchantName?: string | null;
  referenceNumber: string;
  source: string;
  isSimulated: boolean;
  correctsTransactionId?: Guid | null;
  createdAt: DateTimeString;
}

// ---------- dashboards ----------
export interface CountPair { total: number; active: number }
export interface CardStats { total: number; created: number; active: number; suspended: number; expired: number; cancelled: number; unassigned: number }
export interface TransactionStats { count: number; volume: number; hasData: boolean; includesSimulated: boolean }
export interface PeriodPoint { period: string; year: number; month: number; count: number; volume: number }
export interface StatusCount { status: CardStatus; count: number }
export interface CompanyRank { companyId: Guid; name: string; cardCount: number; activeCardCount: number; memberCount: number }
export interface BalanceStats { total: number; knownCount: number; unknownCount: number; includesSimulated: boolean }
export interface AdminDashboard {
  companies: CountPair;
  users: CountPair;
  cards: CardStats;
  transactions: TransactionStats;
  cardIssuance: PeriodPoint[];
  transactionTrend: PeriodPoint[];
  topCompanies: CompanyRank[];
  recentActivity: AuditLog[];
}
export interface CompanyDashboard {
  companyId: Guid;
  companyName: string;
  employees: CountPair;
  cards: CardStats;
  balance: BalanceStats;
  transactionsThisMonth: TransactionStats;
  cardDistribution: StatusCount[];
  monthlyTransactions: PeriodPoint[];
  recentTransactions: Transaction[];
}
export interface PersonalSummary {
  spentThisMonth: number;
  spentLastMonth: number;
  transactionsThisMonth: number;
  balance: BalanceStats;
  hasTransactionData: boolean;
}
export interface MeDashboard {
  fullName: string;
  cards: CardListItem[];
  summary: PersonalSummary;
  monthlySpending: PeriodPoint[];
  recentTransactions: Transaction[];
}
export interface CardBalance { cardId: Guid; serialMasked: string; status: CardStatus; balance?: number | null; asOf?: DateTimeString | null; source?: string | null; isSimulated: boolean }
export interface MeBalance { total: BalanceStats; cards: CardBalance[] }
export interface TypeBreakdown { type: TransactionType; count: number; volume: number }
export interface PersonalTransactionReport { from: DateOnly; to: DateOnly; count: number; spent: number; refunded: number; byType: TypeBreakdown[]; monthly: PeriodPoint[] }

// ---------- reports ----------
export interface ReportDefinition { code: string; title: string; description: string; filters: string[] }
export interface ReportColumn { key: string; title: string; type: "text" | "number" | "money" | "date" | "datetime" | "status" }
export interface ReportResult {
  code: string;
  title: string;
  columns: ReportColumn[];
  rows: Record<string, unknown>[];
  page: number;
  pageSize: number;
  totalCount: number;
  generatedAt: DateTimeString;
  includesSimulated: boolean;
}
export interface ReportFilters {
  from?: DateOnly | null;
  to?: DateOnly | null;
  companyId?: Guid | null;
  userId?: Guid | null;
  status?: string | null;
  type?: string | null;
  search?: string | null;
}
export interface ExportReportRequest { reportCode: string; format: "xlsx" | "pdf"; filters?: ReportFilters | null }

// ---------- sms ----------
export interface SmsMessage {
  id: Guid;
  mobile: string;
  body: string;
  category: SmsCategory;
  templateCode?: string | null;
  status: SmsStatus;
  provider?: string | null;
  attempts: number;
  lastError?: string | null;
  batchId?: Guid | null;
  userId?: Guid | null;
  userName?: string | null;
  companyId?: Guid | null;
  createdAt: DateTimeString;
  sentAt?: DateTimeString | null;
  deliveredAt?: DateTimeString | null;
}
export interface SmsTemplate { id: Guid; code: string; name: string; body: string; category: SmsCategory; isActive: boolean; isSystem: boolean }
export interface UpsertSmsTemplateRequest { code: string; name: string; body: string; category: SmsCategory; isActive: boolean }
export interface SendSmsRequest { userId?: Guid | null; mobile?: string | null; templateCode?: string | null; body?: string | null }
export interface BulkSmsRequest {
  recipientType: "users" | "company" | "mobiles";
  userIds?: Guid[] | null;
  companyId?: Guid | null;
  mobiles?: string[] | null;
  templateCode?: string | null;
  body?: string | null;
}
export interface SmsPreview { text: string; characters: number; segments: number }
export interface BulkSmsResult { batchId: Guid; recipientCount: number; skippedCount: number }

// ---------- audit / settings / profile ----------
export interface AuditLog {
  id: number;
  actorUserId?: Guid | null;
  actorName?: string | null;
  action: string;
  entityType?: string | null;
  entityId?: string | null;
  companyId?: Guid | null;
  companyName?: string | null;
  requestId?: string | null;
  ipAddress?: string | null;
  userAgent?: string | null;
  oldValues?: string | null;
  newValues?: string | null;
  result: AuditResult;
  details?: string | null;
  createdAt: DateTimeString;
}
export interface Setting { key: string; value: string; type: "string" | "int" | "bool"; group: string; label: string; description: string }
export interface Profile { id: Guid; mobile: string; fullName: string; nationalCode?: string | null; email?: string | null; createdAt: DateTimeString }
export interface RoleInfo { code: string; name: string; description?: string | null; scope: RoleScope; permissions: string[] }
export interface PermissionInfo { code: string; description: string; scope: RoleScope }
