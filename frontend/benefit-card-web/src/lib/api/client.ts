import type { ApiSuccess } from "@/types/api";
import { ApiError } from "./errors";

export const API_BASE = "/api/v1";
export const CSRF_COOKIE = "bc_csrf";
export const CSRF_HEADER = "X-CSRF-Token";
const DEFAULT_TIMEOUT_MS = 30_000;
const UNSAFE = new Set(["POST", "PUT", "PATCH", "DELETE"]);

export type QueryValue = string | number | boolean | null | undefined;
export type QueryParams = Record<string, QueryValue | QueryValue[]>;

export interface RequestOptions {
  method?: "GET" | "POST" | "PUT" | "PATCH" | "DELETE";
  query?: QueryParams;
  body?: unknown;
  signal?: AbortSignal;
  timeoutMs?: number;
  headers?: Record<string, string>;
  /** Internal: do not attempt refresh on 401 (used by the refresh call itself). */
  skipRefresh?: boolean;
  /** Retries for idempotent GETs on network/5xx errors. */
  retries?: number;
}

// ---------------------------------------------------------------- auth-failure hook

type AuthFailureHandler = () => void;
let onAuthFailure: AuthFailureHandler = () => {
  if (typeof window === "undefined") return;
  const next = window.location.pathname + window.location.search;
  // Fallback before the app providers register a router-based handler.
  // eslint-disable-next-line @next/next/no-location-assign-relative-destination
  if (!window.location.pathname.startsWith("/login")) window.location.assign(`/login?next=${encodeURIComponent(next)}`);
};
/** Registered by the app providers: clears the query cache and navigates to /login. */
export function setAuthFailureHandler(handler: AuthFailureHandler) {
  onAuthFailure = handler;
}

// ---------------------------------------------------------------- helpers

export function readCookie(name: string): string | null {
  if (typeof document === "undefined") return null;
  const match = document.cookie.split("; ").find((c) => c.startsWith(name + "="));
  return match ? decodeURIComponent(match.slice(name.length + 1)) : null;
}

export function buildQuery(query?: QueryParams): string {
  if (!query) return "";
  const sp = new URLSearchParams();
  for (const [k, v] of Object.entries(query)) {
    const values = Array.isArray(v) ? v : [v];
    for (const item of values) if (item !== undefined && item !== null && item !== "") sp.append(k, String(item));
  }
  const s = sp.toString();
  return s ? `?${s}` : "";
}

function newRequestId() {
  if (typeof crypto !== "undefined" && "randomUUID" in crypto) return crypto.randomUUID().replace(/-/g, "");
  return Math.random().toString(36).slice(2) + Date.now().toString(36);
}

const sleep = (ms: number) => new Promise((r) => setTimeout(r, ms));

// ---------------------------------------------------------------- refresh (single-flight)

let refreshInFlight: Promise<boolean> | null = null;

/** Exactly one refresh request at a time; concurrent 401s await the same promise. */
export function refreshSession(): Promise<boolean> {
  if (!refreshInFlight) {
    refreshInFlight = (async () => {
      try {
        const res = await rawFetch(`${API_BASE}/auth/refresh`, { method: "POST", skipRefresh: true, timeoutMs: 15_000 });
        return res.ok;
      } catch {
        return false;
      } finally {
        // release on next tick so simultaneous waiters share this result
        setTimeout(() => (refreshInFlight = null), 0);
      }
    })();
  }
  return refreshInFlight;
}

/** For tests. */
export function __resetClientState() {
  refreshInFlight = null;
}

// ---------------------------------------------------------------- core fetch

async function rawFetch(url: string, opts: RequestOptions & { formData?: FormData }): Promise<Response> {
  const method = opts.method ?? "GET";
  const headers: Record<string, string> = { Accept: "application/json", "X-Request-Id": newRequestId(), ...opts.headers };
  let body: BodyInit | undefined;
  if (opts.formData) body = opts.formData;
  else if (opts.body !== undefined) {
    headers["Content-Type"] = "application/json";
    body = JSON.stringify(opts.body);
  }
  if (UNSAFE.has(method)) {
    const csrf = readCookie(CSRF_COOKIE);
    if (csrf) headers[CSRF_HEADER] = csrf;
  }

  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(new DOMException("timeout", "TimeoutError")), opts.timeoutMs ?? DEFAULT_TIMEOUT_MS);
  const onAbort = () => controller.abort(opts.signal?.reason);
  if (opts.signal) {
    if (opts.signal.aborted) controller.abort(opts.signal.reason);
    else opts.signal.addEventListener("abort", onAbort, { once: true });
  }
  try {
    return await fetch(url, { method, headers, body, credentials: "include", signal: controller.signal });
  } catch (err) {
    if (opts.signal?.aborted) throw err; // caller cancelled: let React Query handle it
    const timedOut = controller.signal.aborted;
    throw new ApiError(0, timedOut ? "TIMEOUT" : "NETWORK_ERROR", timedOut ? "پاسخ سرور بیش از حد طول کشید." : "ارتباط با سرور برقرار نشد. اتصال اینترنت را بررسی کنید.");
  } finally {
    clearTimeout(timeout);
    opts.signal?.removeEventListener("abort", onAbort);
  }
}

/** Fetch with 401 → refresh → single retry, and GET retries for transient failures. Returns the raw Response (ok). */
async function send(path: string, opts: RequestOptions & { formData?: FormData }): Promise<Response> {
  const url = `${API_BASE}${path}${buildQuery(opts.query)}`;
  const method = opts.method ?? "GET";
  const maxRetries = method === "GET" ? (opts.retries ?? 2) : 0;

  for (let attempt = 0; ; attempt++) {
    let res: Response;
    try {
      res = await rawFetch(url, opts);
    } catch (err) {
      if (err instanceof ApiError && err.isNetwork && attempt < maxRetries) {
        await sleep(300 * 2 ** attempt);
        continue;
      }
      throw err;
    }

    if (res.status === 401 && !opts.skipRefresh) {
      const refreshed = await refreshSession();
      if (refreshed) {
        const retry = await rawFetch(url, opts);
        if (retry.ok) return retry;
        if (retry.status === 401) {
          onAuthFailure();
        }
        throw await ApiError.fromResponse(retry);
      }
      onAuthFailure();
      throw await ApiError.fromResponse(res);
    }

    if (res.status >= 500 && attempt < maxRetries) {
      await sleep(300 * 2 ** attempt);
      continue;
    }
    if (!res.ok) throw await ApiError.fromResponse(res);
    return res;
  }
}

async function json<T>(path: string, opts: RequestOptions & { formData?: FormData } = {}): Promise<T> {
  const res = await send(path, opts);
  if (res.status === 204) return undefined as T;
  const body = (await res.json()) as ApiSuccess<T>;
  return body.data;
}

function filenameFrom(res: Response, fallback: string) {
  const cd = res.headers.get("content-disposition") ?? "";
  const star = /filename\*=UTF-8''([^;]+)/i.exec(cd);
  if (star) return decodeURIComponent(star[1]);
  const plain = /filename="?([^";]+)"?/i.exec(cd);
  return plain ? plain[1] : fallback;
}

export function saveBlob(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export const api = {
  get: <T>(path: string, query?: QueryParams, signal?: AbortSignal) => json<T>(path, { query, signal }),
  post: <T>(path: string, body?: unknown, signal?: AbortSignal) => json<T>(path, { method: "POST", body: body ?? {}, signal }),
  put: <T>(path: string, body?: unknown) => json<T>(path, { method: "PUT", body: body ?? {} }),
  patch: <T>(path: string, body?: unknown) => json<T>(path, { method: "PATCH", body: body ?? {} }),
  delete: <T>(path: string) => json<T>(path, { method: "DELETE" }),
  /** multipart/form-data upload (browser sets the boundary). */
  upload: <T>(path: string, form: FormData) => json<T>(path, { method: "POST", formData: form, timeoutMs: 120_000 }),
  /** Fetches a file (GET or POST) and triggers a browser download. Returns the filename. */
  async download(path: string, opts: { method?: "GET" | "POST"; body?: unknown; query?: QueryParams; fallbackName?: string } = {}) {
    const res = await send(path, { method: opts.method ?? "GET", body: opts.body, query: opts.query, timeoutMs: 180_000, retries: 0 });
    const name = filenameFrom(res, opts.fallbackName ?? "download");
    saveBlob(await res.blob(), name);
    return name;
  },
  request: json,
};
