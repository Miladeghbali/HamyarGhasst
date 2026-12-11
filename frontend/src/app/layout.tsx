import type { Metadata } from "next";
import "./globals.css";
import { AuthProvider } from "@/lib/auth-context";

export const metadata: Metadata = {
  title: "همیارقسط | سامانه خرید اقساطی کارکنان",
  description: "سامانه چندسازمانی مدیریت اعتبار، خرید اقساطی با تأیید پیامکی و کسر از حقوق",
};

export default function RootLayout({
  children,
}: Readonly<{
  children: React.ReactNode;
}>) {
  return (
    <html lang="fa" dir="rtl">
      <body className="min-h-screen antialiased">
        <AuthProvider>{children}</AuthProvider>
      </body>
    </html>
  );
}
