"use client";

import { api, type QueryParams } from "@/lib/api/client";
import { useGet, usePaged } from "@/features/shared/query";
import type { CardDetail, CardListItem, CompanyDashboard, ExportReportRequest, Membership, ReportDefinition, ReportResult, Transaction } from "@/types/api";

/** All keys start with "company" so switching company context can drop them in one go. */
export const companyKeys = {
  dashboard: ["company", "dashboard"] as const,
  cards: ["company", "cards"] as const,
  card: (id: string) => ["company", "cards", id] as const,
  members: ["company", "members"] as const,
  member: (id: string) => ["company", "members", id] as const,
  transactions: ["company", "transactions"] as const,
  reports: ["company", "reports"] as const,
};

export const useCompanyDashboard = () => useGet<CompanyDashboard>(companyKeys.dashboard, "/company/dashboard");
export const useCompanyCards = (q: QueryParams, enabled = true) => usePaged<CardListItem>(companyKeys.cards, "/company/cards", q, enabled);
export const useCompanyCard = (id: string) => useGet<CardDetail>(companyKeys.card(id), `/company/cards/${id}`);
export const useCompanyCardTransactions = (id: string, q: QueryParams) => usePaged<Transaction>([...companyKeys.card(id), "tx"], `/company/cards/${id}/transactions`, q);
export const useCompanyMembers = (q: QueryParams) => usePaged<Membership>(companyKeys.members, "/company/members", q);
export const useCompanyMember = (id: string) => useGet<Membership>(companyKeys.member(id), `/company/members/${id}`);
export const useCompanyTransactions = (q: QueryParams, enabled = true) => usePaged<Transaction>(companyKeys.transactions, "/company/transactions", q, enabled);
export const useCompanyReportDefs = (enabled = true) => useGet<ReportDefinition[]>(companyKeys.reports, "/company/reports", undefined, enabled);
export const useCompanyReport = (code: string | null, q: QueryParams) =>
  useGet<ReportResult>([...companyKeys.reports, code ?? ""], `/company/reports/${code}`, q, !!code);
export const exportCompanyReport = (req: ExportReportRequest) =>
  api.download("/company/reports/export", { method: "POST", body: req, fallbackName: `${req.reportCode}.${req.format}` });
