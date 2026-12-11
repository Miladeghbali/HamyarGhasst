"use client";

import React, { useState } from "react";
import { useRouter } from "next/navigation";
import { useAuth } from "@/lib/auth-context";
import { ApiClientError } from "@/lib/api";
import { ErrorAlert } from "@/components/StateViews";

export default function LoginPage() {
  const { login } = useAuth();
  const router = useRouter();
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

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
        setError("ارتباط با سرور برقرار نشد. از فعال بودن سرویس API اطمینان حاصل کنید.");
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
              placeholder="مثلاً sysadmin یا finance1"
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

        <div className="mt-6 rounded-xl border border-slate-200 bg-slate-50 p-3.5 text-xs text-slate-600">
          <p className="font-semibold text-slate-800">حساب‌های نمونهٔ محیط توسعه (غیرواقعی):</p>
          <p className="mt-1 leading-6">
            نام‌های کاربری <code className="font-mono">sysadmin</code>،{" "}
            <code className="font-mono">orgadmin1</code>،{" "}
            <code className="font-mono">finance1</code>،{" "}
            <code className="font-mono">merchant1</code> و{" "}
            <code className="font-mono">emp1</code> در صورت فعال بودن seed توسعه ساخته می‌شوند (رمز نمونه در مستندات README آمده است).
          </p>
        </div>
      </div>
    </main>
  );
}
