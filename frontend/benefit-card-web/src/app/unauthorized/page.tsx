import { ShieldX } from "lucide-react";
import Link from "next/link";
import { Button } from "@/components/ui/button";

export const metadata = { title: "عدم دسترسی" };

export default function Page() {
  return (
    <div className="flex min-h-screen flex-col items-center justify-center gap-4 px-6 text-center">
      <div className="flex size-14 items-center justify-center rounded-2xl bg-danger-bg text-danger"><ShieldX className="size-7" /></div>
      <h1 className="text-xl font-bold">دسترسی به این بخش ندارید</h1>
      <p className="max-w-md text-sm text-muted-foreground">حساب شما مجوز مشاهده این صفحه را ندارد. اگر فکر می‌کنید اشتباهی رخ داده، با مدیر سامانه تماس بگیرید.</p>
      <div className="flex gap-2">
        <Button asChild><Link href="/">بازگشت به پنل</Link></Button>
        <Button asChild variant="outline"><Link href="/login">ورود با حساب دیگر</Link></Button>
      </div>
    </div>
  );
}
