"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { AppShell } from "@/components/AppShell";
import { ErrorAlert, LoadingState } from "@/components/StateViews";
import { apiFetch, ApiClientError } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import { formatCurrency, formatNumber, ROLE_LABELS } from "@/lib/format";
import type { OverviewStats } from "@/lib/types";

export default function DashboardPage() {
  const { token, user } = useAuth();
  const [stats, setStats] = useState<OverviewStats | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    if (!token) return;
    setLoading(true);
    setError(null);
    try {
      const data = await apiFetch<OverviewStats>("/api/v1/dashboard/overview", { token });
      setStats(data);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت آمار داشبورد.");
    } finally {
      setLoading(false);
    }
  }, [token]);

  useEffect(() => {
    load();
  }, [load]);

  return (
    <AppShell title="داشبورد نمای کلی">
      {loading && <LoadingState />}
      {error && <ErrorAlert message={error} onRetry={load} />}

      {stats && user && (
        <div className="space-y-6">
          <div className="rounded-2xl border border-brand-100 bg-brand-50/70 p-4 text-sm text-brand-900">
            خوش آمدید <span className="font-bold">{user.fullName}</span> — سطح دسترسی:{" "}
            <span className="font-bold">{ROLE_LABELS[user.role]}</span>
          </div>

          <section className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <KpiCard label="سفارش‌های اقساطی فعال" value={formatNumber(stats.activeOrdersCount)} />
            <KpiCard label="اقساط در انتظار کسر" value={formatNumber(stats.pendingInstallmentsCount)} />
            <KpiCard
              label="اقساط معوق"
              value={formatNumber(stats.overdueInstallmentsCount)}
              highlight={stats.overdueInstallmentsCount > 0 ? "danger" : "default"}
            />
            <KpiCard label="تعداد کارکنان در محدوده" value={formatNumber(stats.employeesCount)} />
          </section>

          <section className="grid grid-cols-1 gap-4 md:grid-cols-3">
            <KpiCard
              label="کل حجم اعتبار مصرف‌شده"
              value={formatCurrency(stats.totalPrincipalVolume, stats.currency)}
            />
            <KpiCard
              label="مبلغ وصول / کسرشده"
              value={formatCurrency(stats.totalCollectedVolume, stats.currency)}
              highlight="success"
            />
            <KpiCard
              label="مانده تعهدات جاری"
              value={formatCurrency(stats.totalOutstandingVolume, stats.currency)}
            />
          </section>

          <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
            <h2 className="text-base font-bold text-slate-900">دسترسی سریع</h2>
            <div className="mt-4 flex flex-wrap gap-3">
              {(user.role === "SystemAdmin" || user.role === "OrganizationAdmin" || user.role === "OrganizationFinance") && (
                <>
                  <Link
                    href="/installments"
                    className="rounded-xl bg-brand-600 px-4 py-2 text-sm font-semibold text-white hover:bg-brand-700"
                  >
                    گزارش اقساط و ثبت کسر از حقوق
                  </Link>
                  <Link
                    href="/organizations"
                    className="rounded-xl border border-slate-300 px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50"
                  >
                    مدیریت سازمان و کارکنان
                  </Link>
                </>
              )}
              {(user.role === "Merchant" || user.role === "SystemAdmin") && (
                <Link
                  href="/merchant"
                  className="rounded-xl bg-brand-600 px-4 py-2 text-sm font-semibold text-white hover:bg-brand-700"
                >
                  مشاهده سفارش‌های فروشگاه
                </Link>
              )}
              {user.role === "Employee" && (
                <Link
                  href="/employee"
                  className="rounded-xl bg-brand-600 px-4 py-2 text-sm font-semibold text-white hover:bg-brand-700"
                >
                  مشاهده اعتبار آزاد و اقساط من
                </Link>
              )}
              {(user.role === "SystemAdmin" || user.role === "OrganizationAdmin" || user.role === "Merchant") && (
                <Link
                  href="/api-keys"
                  className="rounded-xl border border-slate-300 px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50"
                >
                  مدیریت کلیدهای API
                </Link>
              )}
            </div>
          </section>
        </div>
      )}
    </AppShell>
  );
}

function KpiCard({
  label,
  value,
  highlight = "default",
}: {
  label: string;
  value: string;
  highlight?: "default" | "success" | "danger";
}) {
  const colorClass =
    highlight === "success"
      ? "text-emerald-700"
      : highlight === "danger"
      ? "text-rose-700"
      : "text-slate-900";

  return (
    <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
      <p className="text-xs font-medium text-slate-500">{label}</p>
      <p className={`mt-2 text-xl font-extrabold ${colorClass}`}>{value}</p>
    </div>
  );
}
