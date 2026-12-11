"use client";

import React, { useCallback, useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { EmptyState, ErrorAlert, LoadingState, StatusBadge } from "@/components/StateViews";
import { apiFetch, ApiClientError } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import {
  EMPLOYEE_STATUS_LABELS,
  formatCurrency,
  formatJalaliDate,
  formatNumber,
  INSTALLMENT_STATUS_LABELS,
  ORDER_STATUS_LABELS,
} from "@/lib/format";
import type { EmployeeDashboardDto } from "@/lib/types";

export default function EmployeePage() {
  const { token } = useAuth();
  const [data, setData] = useState<EmployeeDashboardDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    if (!token) return;
    setLoading(true);
    setError(null);
    try {
      const res = await apiFetch<EmployeeDashboardDto>("/api/v1/employee/dashboard", { token });
      setData(res);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت اطلاعات کارمند.");
    } finally {
      setLoading(false);
    }
  }, [token]);

  useEffect(() => {
    load();
  }, [load]);

  const usagePercent =
    data && data.creditLimit > 0 ? Math.min(100, Math.round((data.committedAmount / data.creditLimit) * 100)) : 0;

  return (
    <AppShell title="پروفایل اعتبار و اقساط من">
      {loading && <LoadingState />}
      {error && <ErrorAlert message={error} onRetry={load} />}

      {data && (
        <div className="space-y-6">
          {data.hasOverdueInstallments && (
            <ErrorAlert message="شما دارای قسط معوق هستید؛ تا زمان تسویه، امکان خرید اقساطی جدید فعال نیست." />
          )}

          {/* Profile & Credit Cards */}
          <section className="grid grid-cols-1 gap-4 lg:grid-cols-4">
            <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
              <p className="text-xs text-slate-500">مشخصات سازمانی</p>
              <p className="mt-1 text-base font-bold text-slate-900">{data.fullName}</p>
              <p className="mt-1 text-xs text-slate-600">
                {data.organizationName} • {data.unitName}
              </p>
              <p className="mt-1 text-xs text-slate-600">
                {data.jobPositionTitle} (کد: {data.employeeCode})
              </p>
              <div className="mt-3">
                <StatusBadge
                  label={EMPLOYEE_STATUS_LABELS[data.status]}
                  tone={data.status === "Active" ? "success" : "danger"}
                />
              </div>
            </div>

            <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
              <p className="text-xs text-slate-500">سقف اعتبار کل</p>
              <p className="mt-2 text-xl font-extrabold text-slate-900">
                {formatCurrency(data.creditLimit, data.currency)}
              </p>
            </div>

            <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
              <p className="text-xs text-slate-500">تعهد اقساط جاری</p>
              <p className="mt-2 text-xl font-extrabold text-amber-700">
                {formatCurrency(data.committedAmount, data.currency)}
              </p>
              <div className="mt-3 h-2 w-full overflow-hidden rounded-full bg-slate-100">
                <div className="h-full bg-amber-500" style={{ width: `${usagePercent}%` }} />
              </div>
            </div>

            <div className="rounded-2xl border border-emerald-200 bg-emerald-50/70 p-5 shadow-sm">
              <p className="text-xs text-emerald-800">اعتبار قابل استفاده (آزاد)</p>
              <p className="mt-2 text-xl font-extrabold text-emerald-800">
                {formatCurrency(data.availableCredit, data.currency)}
              </p>
            </div>
          </section>

          {/* Installments */}
          <section className="space-y-3">
            <h2 className="text-lg font-bold text-slate-900">جدول اقساط من</h2>
            {data.upcomingInstallments.length === 0 ? (
              <EmptyState title="قسطی ثبت نشده است" description="تاکنون قسط فعالی برای شما ثبت نشده است." />
            ) : (
              <>
                {/* Mobile cards */}
                <div className="space-y-3 md:hidden">
                  {data.upcomingInstallments.map((s) => (
                    <div key={s.scheduleId} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
                      <div className="flex items-center justify-between">
                        <span className="text-sm font-bold text-slate-900">{s.merchantName}</span>
                        <StatusBadge
                          label={INSTALLMENT_STATUS_LABELS[s.status]}
                          tone={s.status === "DeductedFromPayroll" || s.status === "Paid" ? "success" : s.status === "Overdue" || s.status === "PayrollDeductionFailed" ? "danger" : "warning"}
                        />
                      </div>
                      <p className="mt-1 text-xs text-slate-500">
                        سفارش {s.orderNumber} • قسط {formatNumber(s.installmentNumber)} از {formatNumber(s.totalInstallments)}
                      </p>
                      <div className="mt-3 flex justify-between text-xs text-slate-700">
                        <span>سررسید: {formatJalaliDate(s.dueDateUtc)}</span>
                        <span className="font-bold">{formatCurrency(s.amount, s.currency)}</span>
                      </div>
                    </div>
                  ))}
                </div>

                {/* Desktop table */}
                <div className="hidden overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm md:block">
                  <table className="w-full text-right text-sm">
                    <thead className="bg-slate-50 text-xs font-semibold text-slate-600">
                      <tr>
                        <th className="px-4 py-3">شماره سفارش</th>
                        <th className="px-4 py-3">فروشگاه</th>
                        <th className="px-4 py-3">شماره قسط</th>
                        <th className="px-4 py-3">تاریخ سررسید</th>
                        <th className="px-4 py-3">مبلغ قسط</th>
                        <th className="px-4 py-3">پرداخت‌شده</th>
                        <th className="px-4 py-3">وضعیت</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {data.upcomingInstallments.map((s) => (
                        <tr key={s.scheduleId} className="hover:bg-slate-50">
                          <td className="px-4 py-3 font-mono text-xs">{s.orderNumber}</td>
                          <td className="px-4 py-3">{s.merchantName}</td>
                          <td className="px-4 py-3">
                            {formatNumber(s.installmentNumber)} از {formatNumber(s.totalInstallments)}
                          </td>
                          <td className="px-4 py-3">{formatJalaliDate(s.dueDateUtc)}</td>
                          <td className="px-4 py-3 font-semibold">{formatCurrency(s.amount, s.currency)}</td>
                          <td className="px-4 py-3">{formatCurrency(s.paidAmount, s.currency)}</td>
                          <td className="px-4 py-3">
                            <StatusBadge
                              label={INSTALLMENT_STATUS_LABELS[s.status]}
                              tone={s.status === "DeductedFromPayroll" || s.status === "Paid" ? "success" : s.status === "Overdue" || s.status === "PayrollDeductionFailed" ? "danger" : "warning"}
                            />
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </section>

          {/* Orders */}
          <section className="space-y-3">
            <h2 className="text-lg font-bold text-slate-900">سفارش‌های خرید من</h2>
            {data.orders.length === 0 ? (
              <EmptyState title="سفارشی وجود ندارد" description="هنوز خرید اقساطی ثبت نکرده‌اید." />
            ) : (
              <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                {data.orders.map((o) => (
                  <div key={o.id} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
                    <div className="flex items-center justify-between">
                      <span className="font-mono text-xs font-bold text-slate-700">{o.orderNumber}</span>
                      <StatusBadge
                        label={ORDER_STATUS_LABELS[o.status]}
                        tone={o.status === "Completed" ? "success" : o.status === "Approved" ? "info" : o.status === "Rejected" || o.status === "Cancelled" ? "danger" : "warning"}
                      />
                    </div>
                    <p className="mt-2 text-sm font-bold text-slate-900">{o.merchantName}</p>
                    <p className="mt-1 text-xs text-slate-500">
                      تاریخ: {formatJalaliDate(o.createdAtUtc)} • تعداد اقساط: {formatNumber(o.installmentCount)}
                    </p>
                    <div className="mt-3 flex justify-between text-xs">
                      <span>مبلغ کل: {formatCurrency(o.principalAmount, o.currency)}</span>
                      <span className="font-semibold text-amber-700">مانده: {formatCurrency(o.remainingAmount, o.currency)}</span>
                    </div>
                  </div>
                ))}
              </div>
            )}
          </section>
        </div>
      )}
    </AppShell>
  );
}
