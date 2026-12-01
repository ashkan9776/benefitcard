"use client";

import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { toast } from "sonner";
import { ApiError, errorMessage } from "@/lib/api/errors";
import { useRequestOtp } from "./api";
import { LoginForm } from "./login-form";

export const LOGIN_STORAGE_KEY = "bc_login";

export function LoginView() {
  const router = useRouter();
  const sp = useSearchParams();
  const request = useRequestOtp();
  const [error, setError] = useState<string | null>(null);

  async function submit(mobile: string) {
    setError(null);
    try {
      const res = await request.mutateAsync(mobile);
      // Mobile is kept in sessionStorage (not the URL) to keep it out of history/logs.
      sessionStorage.setItem(LOGIN_STORAGE_KEY, JSON.stringify({ mobile, sentAt: Date.now(), resendAfter: res.resendAfterSeconds, expiresIn: res.expiresInSeconds }));
      toast.success(res.message);
      const next = sp.get("next");
      router.push(`/verify-otp${next ? `?next=${encodeURIComponent(next)}` : ""}`);
    } catch (e) {
      if (e instanceof ApiError && e.code === "RATE_LIMITED") {
        // A recent code may still be valid: allow continuing to the code screen.
        sessionStorage.setItem(LOGIN_STORAGE_KEY, JSON.stringify({ mobile, sentAt: Date.now(), resendAfter: 60, expiresIn: 120 }));
      }
      setError(errorMessage(e));
    }
  }

  let saved = "";
  if (typeof window !== "undefined") {
    try { saved = JSON.parse(sessionStorage.getItem(LOGIN_STORAGE_KEY) ?? "{}").mobile ?? ""; } catch { /* ignore */ }
  }

  return (
    <div className="space-y-8">
      <div className="space-y-2">
        <h1 className="text-2xl font-bold">ورود به سامانه</h1>
        <p className="text-sm text-muted-foreground">شماره موبایل ثبت‌شده در سامانه را وارد کنید تا کد تأیید برایتان ارسال شود.</p>
      </div>
      <LoginForm onSubmit={submit} defaultMobile={saved} serverError={error} />
    </div>
  );
}
