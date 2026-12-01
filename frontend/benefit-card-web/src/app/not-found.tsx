import Link from "next/link";
import { Button } from "@/components/ui/button";

export default function NotFound() {
  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-4 px-6 text-center">
      <div className="text-5xl font-bold text-muted-foreground/40 tabular">۴۰۴</div>
      <h1 className="text-xl font-bold">صفحه مورد نظر یافت نشد</h1>
      <Button asChild><Link href="/">بازگشت</Link></Button>
    </div>
  );
}
