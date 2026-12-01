"use client";

import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useCallback, useMemo } from "react";

export interface ListParams {
  page: number;
  pageSize: number;
  search: string;
  sort?: string;
  order?: "asc" | "desc";
  /** Every other query-string key (filters). */
  filters: Record<string, string | undefined>;
}

const RESERVED = new Set(["page", "pageSize", "search", "sort", "order"]);

/**
 * Server-side list state persisted in the URL (shareable, survives reload/back).
 * Any change other than `page` resets to page 1. `prefix` ("c_") lets two tables share one page without clashing;
 * unprefixed tables ignore keys that look prefixed (lowercase word + "_").
 */
export function useListParams(defaultPageSize = 20, prefix = "") {
  const sp = useSearchParams();
  const router = useRouter();
  const pathname = usePathname();

  const params: ListParams = useMemo(() => {
    const g = (k: string) => sp.get(prefix + k);
    const filters: Record<string, string | undefined> = {};
    sp.forEach((v, k) => {
      if (prefix ? !k.startsWith(prefix) : /^[a-z]+_/.test(k)) return; // other tables' keys
      const key = k.slice(prefix.length);
      if (!RESERVED.has(key)) filters[key] = v;
    });
    const order = g("order");
    return {
      page: Math.max(1, Number(g("page")) || 1),
      pageSize: Math.min(100, Math.max(1, Number(g("pageSize")) || defaultPageSize)),
      search: g("search") ?? "",
      sort: g("sort") ?? undefined,
      order: order === "asc" || order === "desc" ? order : undefined,
      filters,
    };
  }, [sp, defaultPageSize, prefix]);

  const set = useCallback(
    (patch: Partial<Omit<ListParams, "filters">> & { filters?: Record<string, string | null | undefined> }) => {
      const next = new URLSearchParams(sp.toString());
      const apply = (key: string, v: string | number | null | undefined) => {
        const k = prefix + key;
        if (v === undefined) return;
        if (v === null || v === "") next.delete(k);
        else next.set(k, String(v));
      };
      apply("pageSize", patch.pageSize);
      apply("search", patch.search);
      apply("sort", patch.sort);
      apply("order", patch.order);
      if (patch.filters) for (const [k, v] of Object.entries(patch.filters)) apply(k, v ?? null);
      if (patch.page !== undefined) apply("page", patch.page === 1 ? null : patch.page);
      else next.delete(prefix + "page");
      const qs = next.toString();
      router.replace(qs ? `${pathname}?${qs}` : pathname, { scroll: false });
    },
    [sp, router, pathname, prefix],
  );

  /** Query object for the API (filters merged in). */
  const query = useMemo(
    () => ({ page: params.page, pageSize: params.pageSize, search: params.search || undefined, sort: params.sort, order: params.order, ...params.filters }),
    [params],
  );

  return { params, set, query };
}
