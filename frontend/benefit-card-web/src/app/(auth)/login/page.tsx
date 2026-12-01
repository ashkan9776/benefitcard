import { Suspense } from "react";
import { LoginView } from "@/features/auth/login-view";

export const metadata = { title: "ورود" };

export default function Page() {
  return <Suspense><LoginView /></Suspense>;
}
