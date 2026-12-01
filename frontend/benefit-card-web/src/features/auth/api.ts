"use client";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { CurrentUser, RequestOtpResponse, SystemInfo } from "@/types/api";

export const authKeys = {
  me: ["auth", "me"] as const,
  system: ["system", "info"] as const,
};

export function useCurrentUser() {
  return useQuery({
    queryKey: authKeys.me,
    queryFn: ({ signal }) => api.get<CurrentUser>("/auth/me", undefined, signal),
    staleTime: 60_000,
    retry: (count, err) => !(err instanceof ApiError && (err.status === 401 || err.status === 403)) && count < 1,
  });
}

export function useSystemInfo() {
  return useQuery({
    queryKey: authKeys.system,
    queryFn: ({ signal }) => api.get<SystemInfo>("/system/info", undefined, signal),
    staleTime: 10 * 60_000,
  });
}

export function useRequestOtp() {
  return useMutation({ mutationFn: (mobile: string) => api.post<RequestOtpResponse>("/auth/request-otp", { mobile }) });
}

export function useVerifyOtp() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (v: { mobile: string; code: string }) => api.post<CurrentUser>("/auth/verify-otp", v),
    onSuccess: (user) => {
      qc.clear();
      qc.setQueryData(authKeys.me, user);
    },
  });
}

export function useSelectContext() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (companyId: string | null) => api.post<CurrentUser>("/auth/select-context", { companyId }),
    onSuccess: (user) => {
      // Company-scoped data must never leak between contexts.
      qc.removeQueries({ predicate: (q) => q.queryKey[0] === "company" });
      qc.setQueryData(authKeys.me, user);
    },
  });
}

export function useLogout() {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: () => api.post<void>("/auth/logout"),
    onSettled: () => qc.clear(),
  });
}

/** Dev-only helper (backend exposes it only in Development with the mock SMS provider). */
export async function fetchDevOtp(mobile: string): Promise<string | null> {
  try {
    const items = await api.get<{ mobile: string; text: string }[]>("/dev/sms-outbox", { mobile });
    const m = /(\d{6})/.exec(items[0]?.text ?? "");
    return m ? m[1] : null;
  } catch {
    return null;
  }
}
