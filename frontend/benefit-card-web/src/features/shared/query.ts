"use client";

import { keepPreviousData, useQuery, type QueryKey } from "@tanstack/react-query";
import { api, type QueryParams } from "@/lib/api/client";
import type { PagedResult } from "@/types/api";

/** Server-paginated list. Keeps the previous page on screen while the next one loads. */
export function usePaged<T>(key: QueryKey, path: string, query: QueryParams, enabled = true) {
  return useQuery({
    queryKey: [...key, query],
    queryFn: ({ signal }) => api.get<PagedResult<T>>(path, query, signal),
    placeholderData: keepPreviousData,
    enabled,
  });
}

export function useGet<T>(key: QueryKey, path: string, query?: QueryParams, enabled = true) {
  return useQuery({
    queryKey: query ? [...key, query] : key,
    queryFn: ({ signal }) => api.get<T>(path, query, signal),
    enabled,
  });
}
