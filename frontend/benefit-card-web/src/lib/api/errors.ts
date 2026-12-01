import type { ApiErrorDetail, ApiFailure } from "@/types/api";

/** Typed error for every failed API call (HTTP error, network failure, timeout). */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly details: ApiErrorDetail[];
  readonly requestId?: string | null;

  constructor(status: number, code: string, message: string, details: ApiErrorDetail[] = [], requestId?: string | null) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
    this.details = details;
    this.requestId = requestId;
  }

  get isNetwork() {
    return this.status === 0;
  }

  /** Field → message map for server-side validation errors (VALIDATION_ERROR / 400). */
  fieldErrors(): Record<string, string> {
    const map: Record<string, string> = {};
    for (const d of this.details) if (d.field) map[d.field] = d.message;
    return map;
  }

  static async fromResponse(res: Response): Promise<ApiError> {
    const requestId = res.headers.get("x-request-id");
    try {
      const body = (await res.json()) as Partial<ApiFailure>;
      if (body && body.error && typeof body.error.code === "string") {
        return new ApiError(res.status, body.error.code, body.error.message || defaultMessage(res.status), body.error.details ?? [], body.requestId ?? requestId);
      }
    } catch {
      /* non-JSON body */
    }
    return new ApiError(res.status, statusCode(res.status), defaultMessage(res.status), [], requestId);
  }
}

function statusCode(status: number) {
  if (status === 401) return "UNAUTHORIZED";
  if (status === 403) return "FORBIDDEN";
  if (status === 404) return "NOT_FOUND";
  if (status === 409) return "CONFLICT";
  if (status === 429) return "RATE_LIMITED";
  return status >= 500 ? "SERVER_ERROR" : "HTTP_ERROR";
}

export function defaultMessage(status: number) {
  if (status === 0) return "ارتباط با سرور برقرار نشد. اتصال اینترنت را بررسی کنید.";
  if (status === 401) return "نشست شما به پایان رسیده است. لطفاً دوباره وارد شوید.";
  if (status === 403) return "شما به این بخش دسترسی ندارید.";
  if (status === 404) return "مورد درخواستی یافت نشد.";
  if (status === 429) return "تعداد درخواست‌ها زیاد است. کمی بعد تلاش کنید.";
  if (status >= 500) return "خطای داخلی سرور. لطفاً بعداً تلاش کنید.";
  return "درخواست با خطا مواجه شد.";
}

export function errorMessage(err: unknown): string {
  if (err instanceof ApiError) return err.message;
  if (err instanceof Error && err.message) return err.message;
  return "خطای ناشناخته";
}
