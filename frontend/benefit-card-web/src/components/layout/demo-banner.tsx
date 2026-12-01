"use client";

import { FlaskConical } from "lucide-react";
import { useSystemInfo } from "@/features/auth/api";

export function DemoBanner() {
  const { data } = useSystemInfo();
  if (!data?.demoMode && data?.transactionSource !== "simulated") return null;
  return (
    <div className="no-print flex items-center justify-center gap-2 bg-amber-50 px-4 py-1.5 text-center text-xs font-medium text-amber-800 ring-1 ring-amber-200">
      <FlaskConical className="size-3.5 shrink-0" />
      <span>محیط نمایشی — اطلاعات شرکت‌ها، تراکنش‌ها و مانده‌ها ساختگی است و ارزش مالی واقعی ندارد.</span>
    </div>
  );
}
