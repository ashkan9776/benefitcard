import type { Metadata, Viewport } from "next";
import "@fontsource-variable/vazirmatn";
import "./globals.css";
import { Providers } from "./providers";

export const metadata: Metadata = {
  title: { default: "سامانه مدیریت کارت رفاهی", template: "%s | کارت رفاهی" },
  description: "مدیریت شرکت‌ها، کارکنان، کارت‌های رفاهی و تراکنش‌ها",
  robots: { index: false, follow: false },
};

export const viewport: Viewport = { themeColor: "#1E3A8A", width: "device-width", initialScale: 1 };

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="fa" dir="rtl" className="h-full">
      <body className="min-h-full">
        <Providers>{children}</Providers>
      </body>
    </html>
  );
}
