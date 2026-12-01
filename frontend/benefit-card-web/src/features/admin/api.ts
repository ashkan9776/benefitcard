"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, type QueryParams } from "@/lib/api/client";
import { useGet, usePaged } from "@/features/shared/query";
import type {
  AddMemberRequest, AdminDashboard, AssignCardsRequest, AuditLog, BulkCardOperationResult, BulkCreateCardsRequest, BulkCreateCardsResult,
  BulkSmsRequest, BulkSmsResult, CardBatch, CardDetail, CardListItem, ChangeCardStatusRequest, CompanyDetail, CompanyListItem,
  CreateCompanyRequest, CreateUserRequest, ExportReportRequest, ImportJob, Membership, PermissionInfo, ReportDefinition, ReportResult,
  RoleInfo, SendSmsRequest, SetStatusRequest, Setting, SmsMessage, SmsTemplate, Transaction, UnassignCardsRequest,
  UpdateCompanyRequest, UpdateMemberRequest, UpdateUserRequest, UpsertSmsTemplateRequest, UserDetail, UserListItem,
} from "@/types/api";

export const adminKeys = {
  all: ["admin"] as const,
  dashboard: ["admin", "dashboard"] as const,
  companies: ["admin", "companies"] as const,
  company: (id: string) => ["admin", "companies", id] as const,
  members: (companyId: string) => ["admin", "companies", companyId, "members"] as const,
  users: ["admin", "users"] as const,
  user: (id: string) => ["admin", "users", id] as const,
  imports: ["admin", "imports"] as const,
  cards: ["admin", "cards"] as const,
  card: (id: string) => ["admin", "cards", id] as const,
  batches: ["admin", "batches"] as const,
  transactions: ["admin", "transactions"] as const,
  reports: ["admin", "reports"] as const,
  sms: ["admin", "sms"] as const,
  templates: ["admin", "sms", "templates"] as const,
  audit: ["admin", "audit"] as const,
  settings: ["admin", "settings"] as const,
  lookups: ["admin", "lookups"] as const,
};

// ---------------- dashboard ----------------
export const useAdminDashboard = () => useGet<AdminDashboard>(adminKeys.dashboard, "/admin/dashboard");

// ---------------- companies ----------------
export const useCompanies = (q: QueryParams) => usePaged<CompanyListItem>(adminKeys.companies, "/admin/companies", q);
export const useCompany = (id: string) => useGet<CompanyDetail>(adminKeys.company(id), `/admin/companies/${id}`);

export function useCreateCompany() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (req: CreateCompanyRequest) => api.post<CompanyDetail>("/admin/companies", req),
    onSuccess: () => qc.invalidateQueries({ queryKey: adminKeys.companies }),
  });
}
export function useUpdateCompany(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (req: UpdateCompanyRequest) => api.put<CompanyDetail>(`/admin/companies/${id}`, req),
    onSuccess: (c) => { qc.setQueryData(adminKeys.company(id), c); qc.invalidateQueries({ queryKey: adminKeys.companies }); },
  });
}
export function useCompanyStatus() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: ({ id, ...req }: SetStatusRequest & { id: string }) => api.patch<CompanyDetail>(`/admin/companies/${id}/status`, req),
    onSuccess: () => qc.invalidateQueries({ queryKey: adminKeys.companies }),
  });
}

// ---------------- members ----------------
export const useMembers = (companyId: string, q: QueryParams) => usePaged<Membership>(adminKeys.members(companyId), `/admin/companies/${companyId}/members`, q);

export function useMemberMutations(companyId: string) {
  const qc = useQueryClient();
  const done = () => { qc.invalidateQueries({ queryKey: adminKeys.members(companyId) }); qc.invalidateQueries({ queryKey: adminKeys.company(companyId) }); qc.invalidateQueries({ queryKey: adminKeys.users }); };
  return {
    add: useMutation({ mutationFn: (req: AddMemberRequest) => api.post<Membership>(`/admin/companies/${companyId}/members`, req), onSuccess: done }),
    update: useMutation({ mutationFn: ({ id, ...req }: UpdateMemberRequest & { id: string }) => api.put<Membership>(`/admin/companies/${companyId}/members/${id}`, req), onSuccess: done }),
    status: useMutation({ mutationFn: ({ id, ...req }: SetStatusRequest & { id: string }) => api.patch<Membership>(`/admin/companies/${companyId}/members/${id}/status`, req), onSuccess: done }),
  };
}

// ---------------- users ----------------
export const useUsers = (q: QueryParams) => usePaged<UserListItem>(adminKeys.users, "/admin/users", q);
export const useUser = (id: string) => useGet<UserDetail>(adminKeys.user(id), `/admin/users/${id}`);
export const useUserActivity = (id: string, q: QueryParams) => usePaged<AuditLog>([...adminKeys.user(id), "activity"], `/admin/users/${id}/activity`, q);

export function useUserMutations() {
  const qc = useQueryClient();
  const done = (u?: UserDetail) => { if (u) qc.setQueryData(adminKeys.user(u.id), u); qc.invalidateQueries({ queryKey: adminKeys.users }); };
  return {
    create: useMutation({ mutationFn: (req: CreateUserRequest) => api.post<UserDetail>("/admin/users", req), onSuccess: done }),
    update: useMutation({ mutationFn: ({ id, ...req }: UpdateUserRequest & { id: string }) => api.put<UserDetail>(`/admin/users/${id}`, req), onSuccess: done }),
    status: useMutation({ mutationFn: ({ id, ...req }: SetStatusRequest & { id: string }) => api.patch<UserDetail>(`/admin/users/${id}/status`, req), onSuccess: done }),
    roles: useMutation({ mutationFn: ({ id, roleCodes }: { id: string; roleCodes: string[] }) => api.put<UserDetail>(`/admin/users/${id}/system-roles`, { roleCodes }), onSuccess: done }),
  };
}

// ---------------- import ----------------
export const useImportHistory = (q: QueryParams) => usePaged<ImportJob>(adminKeys.imports, "/admin/users/import", q);
/** Polls every 2s while the job is queued/processing. */
export function useImportJob(id: string | null) {
  return useQuery({
    queryKey: [...adminKeys.imports, id ?? "none"],
    queryFn: ({ signal }) => api.get<ImportJob>(`/admin/users/import/${id}`, undefined, signal),
    enabled: !!id,
    refetchInterval: (q) => (q.state.data && ["Queued", "Processing"].includes(q.state.data.status) ? 2000 : false),
  });
}
export function useImportMutations() {
  const qc = useQueryClient();
  const done = (j: ImportJob) => { qc.setQueryData([...adminKeys.imports, j.id], j); qc.invalidateQueries({ queryKey: adminKeys.imports }); };
  return {
    upload: useMutation({
      mutationFn: ({ file, companyId, roleCode }: { file: File; companyId?: string | null; roleCode?: string | null }) => {
        const fd = new FormData();
        fd.append("file", file);
        if (companyId) fd.append("companyId", companyId);
        if (roleCode) fd.append("roleCode", roleCode);
        return api.upload<ImportJob>("/admin/users/import", fd);
      },
      onSuccess: done,
    }),
    confirm: useMutation({ mutationFn: (id: string) => api.post<ImportJob>(`/admin/users/import/${id}/confirm`), onSuccess: (j) => { done(j); qc.invalidateQueries({ queryKey: adminKeys.users }); } }),
    cancel: useMutation({ mutationFn: (id: string) => api.post<ImportJob>(`/admin/users/import/${id}/cancel`), onSuccess: done }),
  };
}

// ---------------- cards ----------------
export const useAdminCards = (q: QueryParams) => usePaged<CardListItem>(adminKeys.cards, "/admin/cards", q);
export const useAdminCard = (id: string) => useGet<CardDetail>(adminKeys.card(id), `/admin/cards/${id}`);
export const useCardBatches = (q: QueryParams) => usePaged<CardBatch>(adminKeys.batches, "/admin/cards/batches", q);
export const useAdminCardTransactions = (id: string, q: QueryParams) => usePaged<Transaction>([...adminKeys.card(id), "tx"], `/admin/cards/${id}/transactions`, q);

export function useCardMutations() {
  const qc = useQueryClient();
  const done = () => { qc.invalidateQueries({ queryKey: adminKeys.cards }); qc.invalidateQueries({ queryKey: adminKeys.dashboard }); };
  return {
    bulkCreate: useMutation({ mutationFn: (req: BulkCreateCardsRequest) => api.post<BulkCreateCardsResult>("/admin/cards/bulk-create", req), onSuccess: () => { done(); qc.invalidateQueries({ queryKey: adminKeys.batches }); } }),
    assign: useMutation({ mutationFn: (req: AssignCardsRequest) => api.post<BulkCardOperationResult>("/admin/cards/assign", req), onSuccess: done }),
    unassign: useMutation({ mutationFn: (req: UnassignCardsRequest) => api.post<BulkCardOperationResult>("/admin/cards/unassign", req), onSuccess: done }),
    status: useMutation({
      mutationFn: ({ id, ...req }: ChangeCardStatusRequest & { id: string }) => api.patch<CardDetail>(`/admin/cards/${id}/status`, req),
      onSuccess: (c) => { qc.setQueryData(adminKeys.card(c.id), c); done(); },
    }),
    sendSms: useMutation({ mutationFn: ({ id, templateCode }: { id: string; templateCode?: string | null }) => api.post<{ queued: number }>(`/admin/cards/${id}/send-sms`, { templateCode }) }),
  };
}

// ---------------- transactions ----------------
export const useAdminTransactions = (q: QueryParams) => usePaged<Transaction>(adminKeys.transactions, "/admin/transactions", q);

// ---------------- reports ----------------
export const useAdminReportDefs = (enabled = true) => useGet<ReportDefinition[]>(adminKeys.reports, "/admin/reports", undefined, enabled);
export const useAdminReport = (code: string | null, q: QueryParams) =>
  useGet<ReportResult>([...adminKeys.reports, code ?? ""], `/admin/reports/${code}`, q, !!code);
export const exportAdminReport = (req: ExportReportRequest) =>
  api.download("/admin/reports/export", { method: "POST", body: req, fallbackName: `${req.reportCode}.${req.format}` });

// ---------------- sms ----------------
export const useSmsMessages = (q: QueryParams) => usePaged<SmsMessage>(adminKeys.sms, "/admin/sms/messages", q);
export const useSmsTemplates = () => useGet<SmsTemplate[]>(adminKeys.templates, "/admin/sms/templates");
export function useSmsMutations() {
  const qc = useQueryClient();
  const done = () => qc.invalidateQueries({ queryKey: adminKeys.sms });
  return {
    send: useMutation({ mutationFn: (req: SendSmsRequest) => api.post<SmsMessage>("/admin/sms/send", req), onSuccess: done }),
    bulk: useMutation({ mutationFn: (req: BulkSmsRequest) => api.post<BulkSmsResult>("/admin/sms/bulk", req), onSuccess: done }),
    upsertTemplate: useMutation({
      mutationFn: ({ id, ...req }: UpsertSmsTemplateRequest & { id?: string }) =>
        id ? api.put<SmsTemplate>(`/admin/sms/templates/${id}`, req) : api.post<SmsTemplate>("/admin/sms/templates", req),
      onSuccess: () => qc.invalidateQueries({ queryKey: adminKeys.templates }),
    }),
  };
}

// ---------------- audit ----------------
export const useAuditLogs = (q: QueryParams) => usePaged<AuditLog>(adminKeys.audit, "/admin/audit-logs", q);
export const useAuditActions = () => useGet<string[]>([...adminKeys.audit, "actions"], "/admin/audit-logs/actions");

// ---------------- settings ----------------
export const useSettings = () => useGet<Setting[]>(adminKeys.settings, "/admin/settings");
export function useUpdateSettings() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (values: Record<string, string>) => api.put<Setting[]>("/admin/settings", { values }),
    onSuccess: (s) => qc.setQueryData(adminKeys.settings, s),
  });
}

// ---------------- lookups ----------------
export const useRoles = () => useGet<RoleInfo[]>([...adminKeys.lookups, "roles"], "/admin/lookups/roles");
export const usePermissionList = (scope?: "System" | "Company") =>
  useGet<PermissionInfo[]>([...adminKeys.lookups, "permissions", scope ?? "all"], "/admin/lookups/permissions", scope ? { scope } : undefined);

export const downloadImportTemplate = () => api.download("/admin/users/import-template", { fallbackName: "users-import-template.xlsx" });
export const downloadImportErrors = (id: string) => api.download(`/admin/users/import/${id}/errors`, { fallbackName: "import-errors.xlsx" });
export const downloadBatch = (id: string, format: "xlsx" | "pdf") => api.download(`/admin/cards/batches/${id}/export`, { query: { format }, fallbackName: `batch.${format}` });
