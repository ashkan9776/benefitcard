"use client";

import { ArrowRight, KeyRound, Loader2 } from "lucide-react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { errorMessage } from "@/lib/api/errors";
import { landingPath, safeNext } from "@/lib/auth/session";
import { toPersianDigits } from "@/lib/utils/format";
import { otpCodeSchema } from "@/lib/validation/schemas";
import { fetchDevOtp, useRequestOtp, useSystemInfo, useVerifyOtp } from "./api";
import { LOGIN_STORAGE_KEY } from "./login-view";

interface Pending { mobile: string; sentAt: number; resendAfter: number; expiresIn: number }

function readPending(): Pending | null {
  try { const v = JSON.parse(sessionStorage.getItem(LOGIN_STORAGE_KEY) ?? "null"); return v?.mobile ? v : null; } catch { return null; }
}

const fmt = (s: number) => toPersianDigits(`${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")}`);

export function VerifyView() {
  const router = useRouter();
  const sp = useSearchParams();
  const [pending, setPending] = useState<Pending | null>(null);
  const [code, setCode] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [now, setNow] = useState(() => Date.now());
  const verify = useVerifyOtp();
  const resend = useRequestOtp();
  const { data: info } = useSystemInfo();
  const [devCode, setDevCode] = useState<string | null>(null);
  const submitted = useRef(false);

  useEffect(() => {
    const p = readPending();
    if (!p) router.replace("/login");
    // eslint-disable-next-line react-hooks/set-state-in-effect -- sessionStorage is only readable after mount
    else setPending(p);
  }, [router]);

  useEffect(() => {
    const t = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(t);
  }, []);

  useEffect(() => {
    if (info?.smsMock && pending) fetchDevOtp(pending.mobile).then(setDevCode);
  }, [info?.smsMock, pending]);

  if (!pending) return null;
  const elapsed = Math.floor((now - pending.sentAt) / 1000);
  const resendIn = Math.max(0, pending.resendAfter - elapsed);
  const expiresIn = Math.max(0, pending.expiresIn - elapsed);

  async function submit(value: string) {
    const parsed = otpCodeSchema.safeParse(value);
    if (!parsed.success) { setError(parsed.error.issues[0]?.message ?? "کد نامعتبر است."); return; }
    if (submitted.current) return;
    submitted.current = true;
    setError(null);
    try {
      const user = await verify.mutateAsync({ mobile: pending!.mobile, code: parsed.data });
      sessionStorage.removeItem(LOGIN_STORAGE_KEY);
      router.replace(safeNext(sp.get("next")) ?? landingPath(user));
    } catch (e) {
      setError(errorMessage(e));
      setCode("");
    } finally {
      submitted.current = false;
    }
  }

  async function doResend() {
    try {
      const res = await resend.mutateAsync(pending!.mobile);
      const p = { mobile: pending!.mobile, sentAt: Date.now(), resendAfter: res.resendAfterSeconds, expiresIn: res.expiresInSeconds };
      sessionStorage.setItem(LOGIN_STORAGE_KEY, JSON.stringify(p));
      setPending(p);
      setError(null);
      toast.success("کد جدید ارسال شد.");
      if (info?.smsMock) fetchDevOtp(p.mobile).then(setDevCode);
    } catch (e) {
      toast.error(errorMessage(e));
    }
  }

  return (
    <div className="space-y-8">
      <div className="space-y-2">
        <div className="flex size-11 items-center justify-center rounded-xl bg-accent text-primary"><KeyRound className="size-5" /></div>
        <h1 className="text-2xl font-bold">کد تأیید را وارد کنید</h1>
        <p className="text-sm text-muted-foreground">
          کد ۶ رقمی ارسال‌شده به <span dir="ltr" className="ltr-num font-medium text-foreground">{pending.mobile}</span> را وارد کنید.
        </p>
      </div>

      <form noValidate onSubmit={(e) => { e.preventDefault(); submit(code); }} className="space-y-4">
        <div className="space-y-1.5">
          <label htmlFor="otp" className="sr-only">کد تأیید</label>
          <Input id="otp" value={code} autoFocus inputMode="numeric" autoComplete="one-time-code" dir="ltr" maxLength={8}
            aria-invalid={!!error} aria-describedby={error ? "otp-error" : undefined}
            className="h-12 text-center text-2xl font-semibold tracking-[0.6em] ltr-num"
            onChange={(e) => {
              const v = e.target.value.replace(/[^\d۰-۹٠-٩]/g, "").slice(0, 6);
              setCode(v);
              if (v.length === 6) submit(v);
            }} />
          {error && <p id="otp-error" role="alert" className="text-xs text-danger">{error}</p>}
        </div>
        <Button type="submit" className="h-11 w-full text-base" disabled={verify.isPending || code.length < 6}>
          {verify.isPending && <Loader2 className="animate-spin" />} ورود
        </Button>
      </form>

      <div className="flex items-center justify-between text-sm">
        <span className="text-muted-foreground">{expiresIn > 0 ? `اعتبار کد: ${fmt(expiresIn)}` : "کد منقضی شده است"}</span>
        {resendIn > 0 ? (
          <span className="text-muted-foreground">ارسال مجدد تا {fmt(resendIn)}</span>
        ) : (
          <Button variant="link" size="sm" className="px-0" onClick={doResend} disabled={resend.isPending}>ارسال مجدد کد</Button>
        )}
      </div>

      {info?.smsMock && devCode && (
        <div className="rounded-lg border border-dashed border-amber-300 bg-amber-50 p-3 text-xs text-amber-800">
          محیط توسعه (پیامک آزمایشی): کد <button type="button" className="ltr-num font-bold underline" onClick={() => { setCode(devCode); submit(devCode); }}>{devCode}</button>
        </div>
      )}

      <Link href="/login" className="inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground">
        <ArrowRight className="size-4" /> تغییر شماره موبایل
      </Link>
    </div>
  );
}
