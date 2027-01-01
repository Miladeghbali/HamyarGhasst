"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useAuth } from "@/lib/auth-context";
import { apiFetch, ApiClientError } from "@/lib/api";
import type { SetupStatusDto } from "@/lib/types";
import { ErrorAlert } from "@/components/StateViews";

export default function LoginPage() {
  const { login } = useAuth();
  const router = useRouter();
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [setupStatus, setSetupStatus] = useState<SetupStatusDto | null>(null);

  useEffect(() => {
    apiFetch<SetupStatusDto>("/api/v1/setup/status")
      .then((st) => {
        setSetupStatus(st);
        if (!st.isInitialized) {
          router.replace("/setup");
        }
      })
      .catch(() => setSetupStatus(null));
  }, [router]);

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);

    if (!username.trim() || !password) {
      setError("نام کاربری و رمز عبور را وارد کنید.");
      return;
    }

    setLoading(true);
    try {
      const profile = await login(username.trim(), password);
      if (profile.role === "Employee") {
        router.push("/employee");
      } else if (profile.role === "Merchant") {
        router.push("/merchant");
      } else {
        router.push("/");
      }
    } catch (err) {
      if (err instanceof ApiClientError) {
        setError(err.message);
      } else {
        setError("ارتباط با سرور برقرار نشد. از فعال بودن سرویس API یا تنظیم آدرس آن در صفحه راه‌اندازی اطمینان حاصل کنید.");
      }
    } finally {
      setLoading(false);
    }
  }

  return (
    <main className="flex min-h-screen items-center justify-center bg-slate-100 px-4 py-10">
      <div className="w-full max-w-md rounded-2xl border border-slate-200 bg-white p-6 shadow-sm sm:p-8">
        <div className="mb-6 text-center">
          <h1 className="text-2xl font-extrabold text-brand-900">همیارقسط</h1>
          <p className="mt-1 text-sm text-slate-600">ورود به سامانه خرید اقساطی کارکنان</p>
        </div>

        {setupStatus && !setupStatus.isInitialized && (
          <div className="mb-4 rounded-xl border border-amber-300 bg-amber-50 p-4 text-xs text-amber-950">
            <p className="font-bold">سامانه هنوز راه‌اندازی اولیه نشده است (دیتابیس یا مدیر اصلی تنظیم نشده).</p>
            <Link
              href="/setup"
              className="mt-2 inline-block rounded-lg bg-amber-700 px-3 py-1.5 font-semibold text-white hover:bg-amber-800"
            >
              رفتن به صفحه راه‌اندازی گرافیکی (/setup)
            </Link>
          </div>
        )}

        {error && (
          <div className="mb-4">
            <ErrorAlert message={error} />
          </div>
        )}

        <form onSubmit={handleSubmit} className="space-y-4" noValidate>
          <div>
            <label htmlFor="username" className="mb-1.5 block text-sm font-semibold text-slate-800">
              نام کاربری
            </label>
            <input
              id="username"
              name="username"
              type="text"
              autoComplete="username"
              required
              value={username}
              onChange={(e) => setUsername(e.target.value)}
              placeholder="مثلاً sysadmin، merchant1 یا emp1"
              className="w-full rounded-xl border border-slate-300 px-3.5 py-2.5 text-sm text-slate-900 focus:border-brand-600"
            />
          </div>

          <div>
            <label htmlFor="password" className="mb-1.5 block text-sm font-semibold text-slate-800">
              رمز عبور
            </label>
            <input
              id="password"
              name="password"
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              className="w-full rounded-xl border border-slate-300 px-3.5 py-2.5 text-sm text-slate-900 focus:border-brand-600"
            />
          </div>

          <button
            type="submit"
            disabled={loading}
            className="w-full rounded-xl bg-brand-600 px-4 py-2.5 text-sm font-bold text-white transition hover:bg-brand-700 disabled:opacity-60"
          >
            {loading ? "در حال ورود..." : "ورود به سامانه"}
          </button>
        </form>

        <div className="mt-5 border-t border-slate-100 pt-4">
          <Link
            href="/setup"
            className="flex w-full items-center justify-center rounded-xl border border-brand-600 bg-brand-50/70 px-4 py-2.5 text-xs font-bold text-brand-800 transition hover:bg-brand-100"
          >
            صفحه گرافیکی تنظیم مسیر دیتابیس، پورت و راه‌اندازی (/setup)
          </Link>
        </div>

        <div className="mt-4 rounded-xl border border-slate-200 bg-slate-50 p-3.5 text-xs text-slate-600">
          <p className="font-semibold text-slate-800">حساب‌های نمونهٔ محیط توسعه (غیرواقعی):</p>
          <p className="mt-1 leading-6">
            مدیر: <code className="font-mono">sysadmin</code> • نماینده سازمان: <code className="font-mono">orgadmin1</code> • امور مالی: <code className="font-mono">finance1</code> • فروشگاه/کارمند فروشگاه: <code className="font-mono">merchant1</code> / <code className="font-mono">merchant1_staff</code> / <code className="font-mono">merchant2</code> • کارمندان: <code className="font-mono">emp1</code> / <code className="font-mono">emp2</code> / <code className="font-mono">emp3</code>
          </p>
        </div>
      </div>
    </main>
  );
}
