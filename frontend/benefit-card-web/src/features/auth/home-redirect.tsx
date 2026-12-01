"use client";

import { Loader2 } from "lucide-react";
import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { landingPath } from "@/lib/auth/session";
import { useCurrentUser } from "./api";

/** "/" → the right panel for the signed-in user (or /login via the API client's 401 handling). */
export function HomeRedirect() {
  const { data, error } = useCurrentUser();
  const router = useRouter();
  useEffect(() => {
    if (data) router.replace(landingPath(data));
    else if (error) router.replace("/login");
  }, [data, error, router]);
  return (
    <div className="flex min-h-screen items-center justify-center text-muted-foreground">
      <Loader2 className="size-6 animate-spin" />
    </div>
  );
}
