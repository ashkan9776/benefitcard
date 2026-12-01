import { Suspense } from "react";
import { VerifyView } from "@/features/auth/verify-view";

export const metadata = { title: "تأیید کد" };

export default function Page() {
  return <Suspense><VerifyView /></Suspense>;
}
