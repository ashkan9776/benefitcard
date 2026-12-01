"use client";

import { ErrorState } from "@/components/common/states";

export default function Error({ error, reset }: { error: Error & { digest?: string }; reset: () => void }) {
  return <div className="flex min-h-[60vh] items-center justify-center"><ErrorState error={error} onRetry={reset} title="خطای غیرمنتظره" /></div>;
}
