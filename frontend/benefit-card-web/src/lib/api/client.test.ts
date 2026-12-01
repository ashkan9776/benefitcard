import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { __resetClientState, api, buildQuery, setAuthFailureHandler } from "./client";
import { ApiError } from "./errors";

const ok = (data: unknown, status = 200) => new Response(JSON.stringify({ success: true, data, requestId: "r" }), { status, headers: { "content-type": "application/json" } });
const fail = (status: number, code: string, message = "err", details: unknown[] = []) =>
  new Response(JSON.stringify({ success: false, error: { code, message, details }, requestId: "rq-1" }), { status, headers: { "content-type": "application/json" } });

type Call = { url: string; init: RequestInit };
let calls: Call[];
let fetchMock: ReturnType<typeof vi.fn<(url: string, init: RequestInit) => Promise<Response>>>;

beforeEach(() => {
  calls = [];
  __resetClientState();
  document.cookie = "bc_csrf=CSRF123; path=/";
  fetchMock = vi.fn<(url: string, init: RequestInit) => Promise<Response>>();
  vi.stubGlobal("fetch", (url: string, init: RequestInit) => { calls.push({ url, init }); return fetchMock(url, init); });
});
afterEach(() => { vi.unstubAllGlobals(); vi.useRealTimers(); });

/** Resolves with the rejection reason; fails the test if the promise resolves. */
const rejection = (p: Promise<unknown>) => p.then(() => { throw new Error("expected rejection"); }, (e: unknown) => e as ApiError);

const header = (c: Call, name: string) => (c.init.headers as Record<string, string>)[name];

describe("api client", () => {
  it("sends the CSRF double-submit header on unsafe methods only", async () => {
    fetchMock.mockResolvedValueOnce(ok({ a: 1 })).mockResolvedValueOnce(ok({ b: 2 }));
    await api.get("/x");
    await api.post("/y", { z: 1 });
    expect(header(calls[0], "X-CSRF-Token")).toBeUndefined();
    expect(header(calls[1], "X-CSRF-Token")).toBe("CSRF123");
    expect(calls[1].init.credentials).toBe("include");
    expect(header(calls[1], "X-Request-Id")).toMatch(/^[a-z0-9]+$/i);
    expect(calls[1].init.body).toBe(JSON.stringify({ z: 1 }));
  });

  it("unwraps the success envelope and builds query strings without empty values", async () => {
    fetchMock.mockResolvedValueOnce(ok({ items: [] }));
    const data = await api.get<{ items: unknown[] }>("/list", { page: 2, search: "", status: null, tag: ["a", "b"] });
    expect(data).toEqual({ items: [] });
    expect(calls[0].url).toBe("/api/v1/list?page=2&tag=a&tag=b");
    expect(buildQuery({})).toBe("");
  });

  it("parses the error envelope into a typed ApiError", async () => {
    fetchMock.mockResolvedValueOnce(fail(400, "VALIDATION_ERROR", "نامعتبر", [{ field: "mobile", message: "bad" }]));
    const err = await rejection(api.post("/z"));
    expect(err).toBeInstanceOf(ApiError);
    expect(err.status).toBe(400);
    expect(err.code).toBe("VALIDATION_ERROR");
    expect(err.requestId).toBe("rq-1");
    expect(err.fieldErrors()).toEqual({ mobile: "bad" });
  });

  it("does ONE refresh for concurrent 401s and retries each request once", async () => {
    let refreshes = 0;
    const seen = new Map<string, number>();
    fetchMock.mockImplementation(async (url: string) => {
      if (url.endsWith("/auth/refresh")) { refreshes++; await new Promise((r) => setTimeout(r, 5)); return ok({}); }
      const n = (seen.get(url) ?? 0) + 1;
      seen.set(url, n);
      return n === 1 ? fail(401, "TOKEN_EXPIRED") : ok({ url });
    });
    const [a, b, c] = await Promise.all([api.get("/a"), api.get("/b"), api.get("/c")]);
    expect(refreshes).toBe(1);
    expect([a, b, c]).toEqual([{ url: "/api/v1/a" }, { url: "/api/v1/b" }, { url: "/api/v1/c" }]);
  });

  it("calls the auth-failure handler when refresh fails", async () => {
    const onFail = vi.fn();
    setAuthFailureHandler(onFail);
    fetchMock.mockImplementation(async (url: string) => (url.endsWith("/auth/refresh") ? fail(401, "REFRESH_INVALID") : fail(401, "UNAUTHORIZED")));
    const err = await rejection(api.get("/secure"));
    expect(err).toBeInstanceOf(ApiError);
    expect(err.status).toBe(401);
    expect(onFail).toHaveBeenCalledTimes(1);
    expect(calls.filter((c) => c.url.endsWith("/auth/refresh"))).toHaveLength(1);
  });

  it("retries idempotent GETs on 5xx but never retries POSTs", async () => {
    fetchMock.mockResolvedValueOnce(fail(503, "SERVER_ERROR")).mockResolvedValueOnce(ok({ fine: true }));
    await expect(api.get("/flaky")).resolves.toEqual({ fine: true });
    expect(calls).toHaveLength(2);

    calls = [];
    fetchMock.mockResolvedValueOnce(fail(503, "SERVER_ERROR"));
    await expect(api.post("/write")).rejects.toMatchObject({ status: 503 });
    expect(calls).toHaveLength(1);
  });

  it("maps network failures to a status-0 ApiError", async () => {
    fetchMock.mockRejectedValue(new TypeError("Failed to fetch"));
    const err = await rejection(api.post("/down"));
    expect(err).toBeInstanceOf(ApiError);
    expect(err.isNetwork).toBe(true);
    expect(err.code).toBe("NETWORK_ERROR");
  });
});
