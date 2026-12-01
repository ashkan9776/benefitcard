import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render } from "@testing-library/react";
import type { ReactElement } from "react";
import { authKeys } from "@/features/auth/api";
import type { CurrentUser } from "@/types/api";

export function makeUser(over: Partial<CurrentUser> = {}): CurrentUser {
  return {
    id: "u1", mobile: "09120000000", fullName: "کاربر آزمایشی", isSystemAdmin: false, systemRoles: [], permissions: [],
    availableCompanies: [], requiresContextSelection: false, accessTokenExpiresAt: new Date().toISOString(), ...over,
  };
}

export function renderWithClient(ui: ReactElement, user?: CurrentUser) {
  const client = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: Infinity } } });
  if (user) client.setQueryData(authKeys.me, user);
  return { client, ...render(<QueryClientProvider client={client}>{ui}</QueryClientProvider>) };
}
