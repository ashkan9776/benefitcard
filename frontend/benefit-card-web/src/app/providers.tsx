"use client";

import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { useRouter } from "next/navigation";
import { useEffect, useState, type ReactNode } from "react";
import { DirectionProvider } from "@/components/ui/direction";
import { Toaster } from "@/components/ui/sonner";
import { TooltipProvider } from "@/components/ui/tooltip";
import { setAuthFailureHandler } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

function makeClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        staleTime: 30_000,
        refetchOnWindowFocus: false,
        // The API client already retries transient GET failures; never retry 4xx.
        retry: (count, err) => !(err instanceof ApiError && err.status >= 400 && err.status < 500) && count < 1,
      },
      mutations: { retry: false },
    },
  });
}

export function Providers({ children }: { children: ReactNode }) {
  const [client] = useState(makeClient);
  const router = useRouter();

  useEffect(() => {
    setAuthFailureHandler(() => {
      client.clear();
      const next = window.location.pathname + window.location.search;
      if (!window.location.pathname.startsWith("/login")) router.replace(`/login?next=${encodeURIComponent(next)}`);
    });
  }, [client, router]);

  return (
    <QueryClientProvider client={client}>
      <DirectionProvider dir="rtl">
        <TooltipProvider delayDuration={200}>
          {children}
          <Toaster position="top-center" richColors closeButton />
        </TooltipProvider>
      </DirectionProvider>
    </QueryClientProvider>
  );
}
