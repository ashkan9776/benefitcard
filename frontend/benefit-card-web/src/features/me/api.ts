"use client";

import { useMutation, useQueryClient } from "@tanstack/react-query";
import { api, type QueryParams } from "@/lib/api/client";
import { authKeys } from "@/features/auth/api";
import { useGet, usePaged } from "@/features/shared/query";
import type { CardDetail, CardListItem, MeBalance, MeDashboard, PersonalTransactionReport, Profile, Transaction } from "@/types/api";

export const meKeys = {
  dashboard: ["me", "dashboard"] as const,
  cards: ["me", "cards"] as const,
  card: (id: string) => ["me", "cards", id] as const,
  transactions: ["me", "transactions"] as const,
  transaction: (id: string) => ["me", "transactions", id] as const,
  balance: ["me", "balance"] as const,
  report: ["me", "report"] as const,
  profile: ["me", "profile"] as const,
};

export const useMeDashboard = () => useGet<MeDashboard>(meKeys.dashboard, "/me/dashboard");
export const useMyCards = () => usePaged<CardListItem>(meKeys.cards, "/me/cards", { pageSize: 50 });
export const useMyCard = (id: string) => useGet<CardDetail>(meKeys.card(id), `/me/cards/${id}`);
export const useMyTransactions = (q: QueryParams) => usePaged<Transaction>(meKeys.transactions, "/me/transactions", q);
export const useMyTransaction = (id: string | null) => useGet<Transaction>(meKeys.transaction(id ?? ""), `/me/transactions/${id}`, undefined, !!id);
export const useMyBalance = () => useGet<MeBalance>(meKeys.balance, "/me/balance");
export const useMyReport = (q: QueryParams) => useGet<PersonalTransactionReport>(meKeys.report, "/me/reports/transactions", q);
export const useProfile = () => useGet<Profile>(meKeys.profile, "/me/profile");

export function useUpdateProfile() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (req: { fullName: string; email?: string | null }) => api.put<Profile>("/me/profile", req),
    onSuccess: (p) => { qc.setQueryData(meKeys.profile, p); qc.invalidateQueries({ queryKey: authKeys.me }); },
  });
}
