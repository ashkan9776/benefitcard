import { CreditCard, ShieldCheck, Smartphone } from "lucide-react";
import { DemoBanner } from "@/components/layout/demo-banner";

export default function AuthLayout({ children }: { children: React.ReactNode }) {
  return (
    <div className="flex min-h-screen flex-col">
      <DemoBanner />
      <div className="grid flex-1 lg:grid-cols-[1fr_minmax(0,1.1fr)]">
        <div className="flex items-center justify-center px-4 py-10 sm:px-8">
          <div className="w-full max-w-sm">{children}</div>
        </div>
        <aside className="relative hidden overflow-hidden bg-brand-deep text-white lg:flex lg:flex-col lg:justify-between lg:p-12">
          <div className="absolute -top-24 -start-24 size-96 rounded-full bg-white/5" aria-hidden />
          <div className="absolute -bottom-32 end-0 size-[28rem] rounded-full bg-blue-500/10" aria-hidden />
          <div className="relative flex items-center gap-3">
            <div className="flex size-11 items-center justify-center rounded-xl bg-white/10 ring-1 ring-white/20"><CreditCard className="size-5" /></div>
            <div className="text-lg font-bold">سامانه مدیریت کارت رفاهی</div>
          </div>
          <div className="relative max-w-md space-y-6">
            <h2 className="text-3xl font-bold leading-relaxed">مدیریت یکپارچه کارت‌های رفاهی کارکنان</h2>
            <ul className="space-y-4 text-sm text-blue-100">
              <li className="flex gap-3"><ShieldCheck className="size-5 shrink-0 text-teal-300" /> دسترسی مبتنی بر نقش و عضویت شرکت؛ هر کاربر فقط اطلاعات مجاز خود را می‌بیند.</li>
              <li className="flex gap-3"><Smartphone className="size-5 shrink-0 text-teal-300" /> ورود بدون رمز عبور با کد یک‌بارمصرف پیامکی.</li>
              <li className="flex gap-3"><CreditCard className="size-5 shrink-0 text-teal-300" /> صدور، تخصیص و پیگیری وضعیت کارت‌ها و تراکنش‌ها.</li>
            </ul>
          </div>
          <div className="relative text-xs text-blue-200/70">نشست شما با کوکی امن و HttpOnly محافظت می‌شود.</div>
        </aside>
      </div>
    </div>
  );
}
