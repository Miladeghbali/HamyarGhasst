"use client";

import React, { useCallback, useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { EmptyState, ErrorAlert, LoadingState, StatusBadge } from "@/components/StateViews";
import { apiFetch, ApiClientError } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import { formatCurrency, formatJalaliDate, formatNumber, ORDER_STATUS_LABELS } from "@/lib/format";
import type { OrderListItemDto, PagedResult } from "@/lib/types";

export default function MerchantPage() {
  const { token } = useAuth();
  const [orders, setOrders] = useState<OrderListItemDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    if (!token) return;
    setLoading(true);
    setError(null);
    try {
      const res = await apiFetch<PagedResult<OrderListItemDto>>("/api/v1/orders?page=1&pageSize=50", { token });
      setOrders(res.items);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت سفارش‌های فروشگاه.");
    } finally {
      setLoading(false);
    }
  }, [token]);

  useEffect(() => {
    load();
  }, [load]);

  return (
    <AppShell title="سفارش‌ها و وضعیت تسویه فروشگاه">
      {loading && <LoadingState />}
      {error && <ErrorAlert message={error} onRetry={load} />}

      {!loading && !error && orders.length === 0 && (
        <EmptyState title="سفارشی ثبت نشده است" description="هنوز هیچ خرید اقساطی برای این فروشگاه ثبت نشده است." />
      )}

      {!loading && orders.length > 0 && (
        <div className="space-y-4">
          {/* Mobile cards */}
          <div className="space-y-3 md:hidden">
            {orders.map((o) => (
              <div key={o.id} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
                <div className="flex items-center justify-between">
                  <span className="font-mono text-xs font-bold">{o.orderNumber}</span>
                  <StatusBadge
                    label={ORDER_STATUS_LABELS[o.status]}
                    tone={o.status === "Completed" ? "success" : o.status === "Approved" ? "info" : o.status === "Rejected" || o.status === "Cancelled" ? "danger" : "warning"}
                  />
                </div>
                <p className="mt-2 text-sm font-bold text-slate-900">{o.employeeFullName}</p>
                <p className="text-xs text-slate-500">
                  {o.organizationName} • فاکتور: {o.invoiceReference}
                </p>
                <div className="mt-3 flex justify-between text-xs">
                  <span>کل: {formatCurrency(o.principalAmount, o.currency)}</span>
                  <span className="text-emerald-700">وصول‌شده: {formatCurrency(o.paidAmount, o.currency)}</span>
                </div>
                <p className="mt-1 text-xs text-slate-500">تاریخ: {formatJalaliDate(o.createdAtUtc)}</p>
              </div>
            ))}
          </div>

          {/* Desktop table */}
          <div className="hidden overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm md:block">
            <table className="w-full text-right text-sm">
              <thead className="bg-slate-50 text-xs font-semibold text-slate-600">
                <tr>
                  <th className="px-4 py-3">شماره سفارش</th>
                  <th className="px-4 py-3">فاکتور</th>
                  <th className="px-4 py-3">سازمان</th>
                  <th className="px-4 py-3">خریدار (کارمند)</th>
                  <th className="px-4 py-3">مبلغ سفارش</th>
                  <th className="px-4 py-3">اقساط</th>
                  <th className="px-4 py-3">کسر/تسویه‌شده</th>
                  <th className="px-4 py-3">تاریخ ثبت</th>
                  <th className="px-4 py-3">وضعیت</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {orders.map((o) => (
                  <tr key={o.id} className="hover:bg-slate-50">
                    <td className="px-4 py-3 font-mono text-xs">{o.orderNumber}</td>
                    <td className="px-4 py-3 font-mono text-xs">{o.invoiceReference}</td>
                    <td className="px-4 py-3">{o.organizationName}</td>
                    <td className="px-4 py-3">{o.employeeFullName}</td>
                    <td className="px-4 py-3 font-semibold">{formatCurrency(o.principalAmount, o.currency)}</td>
                    <td className="px-4 py-3">{formatNumber(o.installmentCount)}</td>
                    <td className="px-4 py-3 text-emerald-700">{formatCurrency(o.paidAmount, o.currency)}</td>
                    <td className="px-4 py-3">{formatJalaliDate(o.createdAtUtc)}</td>
                    <td className="px-4 py-3">
                      <StatusBadge
                        label={ORDER_STATUS_LABELS[o.status]}
                        tone={o.status === "Completed" ? "success" : o.status === "Approved" ? "info" : o.status === "Rejected" || o.status === "Cancelled" ? "danger" : "warning"}
                      />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </AppShell>
  );
}
