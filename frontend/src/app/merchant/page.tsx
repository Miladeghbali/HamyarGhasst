"use client";

import React, { useCallback, useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import { EmptyState, ErrorAlert, LoadingState, StatusBadge } from "@/components/StateViews";
import { apiFetch, ApiClientError } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import { formatCurrency, formatJalaliDate, formatNumber, ORDER_STATUS_LABELS } from "@/lib/format";
import type {
  MerchantOrganizationBalanceDto,
  OrderListItemDto,
  PagedResult,
} from "@/lib/types";

export default function MerchantPage() {
  const { token } = useAuth();
  const [balances, setBalances] = useState<MerchantOrganizationBalanceDto[]>([]);
  const [orders, setOrders] = useState<OrderListItemDto[]>([]);
  const [selectedOrgId, setSelectedOrgId] = useState<string>("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    if (!token) return;
    setLoading(true);
    setError(null);
    try {
      const ordersQs = new URLSearchParams({ page: "1", pageSize: "100" });
      if (selectedOrgId) ordersQs.set("organizationId", selectedOrgId);

      const [balList, ordRes] = await Promise.all([
        apiFetch<MerchantOrganizationBalanceDto[]>("/api/v1/merchant/organization-balances", { token }),
        apiFetch<PagedResult<OrderListItemDto>>(`/api/v1/orders?${ordersQs.toString()}`, { token }),
      ]);
      setBalances(balList);
      setOrders(ordRes.items);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت اطلاعات فروشگاه.");
    } finally {
      setLoading(false);
    }
  }, [token, selectedOrgId]);

  useEffect(() => {
    load();
  }, [load]);

  const totalSales = balances.reduce((acc, b) => acc + b.totalSalesAmount, 0);
  const totalSettled = balances.reduce((acc, b) => acc + b.settledAmount, 0);
  const totalRemaining = balances.reduce((acc, b) => acc + b.remainingBalance, 0);
  const currency = balances[0]?.currency ?? orders[0]?.currency ?? "IRR";

  return (
    <AppShell title="فروش، تسویه و مانده بدهی به تفکیک هر شرکت">
      {loading && <LoadingState />}
      {error && <ErrorAlert message={error} onRetry={load} />}

      {!loading && !error && (
        <div className="space-y-6">
          {/* Summary KPIs */}
          <section className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
              <p className="text-xs font-medium text-slate-500">جمع کل فروش اقساطی</p>
              <p className="mt-2 text-xl font-extrabold text-slate-900">
                {formatCurrency(totalSales, currency)}
              </p>
            </div>
            <div className="rounded-2xl border border-emerald-200 bg-emerald-50/70 p-5 shadow-sm">
              <p className="text-xs font-medium text-emerald-800">جمع مبالغ تسویه / کسرشده</p>
              <p className="mt-2 text-xl font-extrabold text-emerald-800">
                {formatCurrency(totalSettled, currency)}
              </p>
            </div>
            <div className="rounded-2xl border border-amber-200 bg-amber-50/70 p-5 shadow-sm">
              <p className="text-xs font-medium text-amber-900">مانده حساب / بدهی باز با شرکت‌ها</p>
              <p className="mt-2 text-xl font-extrabold text-amber-900">
                {formatCurrency(totalRemaining, currency)}
              </p>
            </div>
          </section>

          {/* Per-Organization Balance Breakdown */}
          <section className="space-y-3">
            <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
              <h2 className="text-lg font-bold text-slate-900">بدهی و وضعیت تسویه به تفکیک هر شرکت / سازمان</h2>
              {selectedOrgId && (
                <button
                  type="button"
                  onClick={() => setSelectedOrgId("")}
                  className="self-start rounded-xl border border-slate-300 px-3 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-100"
                >
                  نمایش همه شرکت‌ها
                </button>
              )}
            </div>

            {balances.length === 0 ? (
              <EmptyState title="سابقهٔ تسویه‌ای ثبت نشده است" description="هنوز سفارش تأییدشده‌ای با شرکت‌ها برای این فروشگاه ثبت نشده است." />
            ) : (
              <>
                {/* Mobile cards */}
                <div className="space-y-3 md:hidden">
                  {balances.map((b) => (
                    <div key={`${b.merchantId}-${b.organizationId}`} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
                      <div className="flex items-center justify-between gap-2">
                        <span className="font-bold text-slate-900">{b.organizationName}</span>
                        <span className="font-mono text-xs text-slate-500">{b.organizationCode}</span>
                      </div>
                      <p className="mt-1 text-xs text-slate-500">تعداد سفارش: {formatNumber(b.ordersCount)}</p>
                      <div className="mt-3 space-y-1 text-xs">
                        <div className="flex justify-between">
                          <span>کل فروش:</span>
                          <span className="font-semibold">{formatCurrency(b.totalSalesAmount, b.currency)}</span>
                        </div>
                        <div className="flex justify-between text-emerald-700">
                          <span>تسویه‌شده:</span>
                          <span className="font-semibold">{formatCurrency(b.settledAmount, b.currency)}</span>
                        </div>
                        <div className="flex justify-between text-amber-800">
                          <span>مانده تسویه‌نشده:</span>
                          <span className="font-extrabold">{formatCurrency(b.remainingBalance, b.currency)}</span>
                        </div>
                        {b.overdueAmount > 0 && (
                          <div className="flex justify-between text-rose-700">
                            <span>مبلغ معوق:</span>
                            <span className="font-bold">{formatCurrency(b.overdueAmount, b.currency)}</span>
                          </div>
                        )}
                      </div>
                      <button
                        type="button"
                        onClick={() => setSelectedOrgId(b.organizationId)}
                        className="mt-3 w-full rounded-xl border border-brand-600 py-1.5 text-xs font-semibold text-brand-700"
                      >
                        مشاهده سفارش‌های این شرکت
                      </button>
                    </div>
                  ))}
                </div>

                {/* Desktop table */}
                <div className="hidden overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm md:block">
                  <table className="w-full text-right text-sm">
                    <thead className="bg-slate-50 text-xs font-semibold text-slate-600">
                      <tr>
                        <th className="px-4 py-3">کد شرکت</th>
                        <th className="px-4 py-3">نام شرکت / سازمان</th>
                        <th className="px-4 py-3">تعداد سفارش</th>
                        <th className="px-4 py-3">کل خرید اقساطی</th>
                        <th className="px-4 py-3">مبلغ تسویه‌شده</th>
                        <th className="px-4 py-3">مانده تسویه‌نشده</th>
                        <th className="px-4 py-3">معوق</th>
                        <th className="px-4 py-3">فیلتر</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {balances.map((b) => (
                        <tr key={`${b.merchantId}-${b.organizationId}`} className="hover:bg-slate-50">
                          <td className="px-4 py-3 font-mono text-xs">{b.organizationCode}</td>
                          <td className="px-4 py-3 font-semibold">{b.organizationName}</td>
                          <td className="px-4 py-3">{formatNumber(b.ordersCount)}</td>
                          <td className="px-4 py-3">{formatCurrency(b.totalSalesAmount, b.currency)}</td>
                          <td className="px-4 py-3 text-emerald-700">{formatCurrency(b.settledAmount, b.currency)}</td>
                          <td className="px-4 py-3 font-extrabold text-amber-800">{formatCurrency(b.remainingBalance, b.currency)}</td>
                          <td className="px-4 py-3 text-rose-700">{formatCurrency(b.overdueAmount, b.currency)}</td>
                          <td className="px-4 py-3">
                            <button
                              type="button"
                              onClick={() => setSelectedOrgId(b.organizationId === selectedOrgId ? "" : b.organizationId)}
                              className={`rounded-lg px-3 py-1 text-xs font-semibold ${
                                selectedOrgId === b.organizationId
                                  ? "bg-brand-600 text-white"
                                  : "border border-slate-300 text-slate-700 hover:bg-slate-100"
                              }`}
                            >
                              {selectedOrgId === b.organizationId ? "حذف فیلتر" : "سفارش‌ها"}
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </>
            )}
          </section>

          {/* Orders List */}
          <section className="space-y-3">
            <h2 className="text-lg font-bold text-slate-900">فهرست سفارش‌های اقساطی</h2>
            {orders.length === 0 ? (
              <EmptyState title="سفارشی ثبت نشده است" description="سفارشی مطابق فیلتر انتخاب‌شده وجود ندارد." />
            ) : (
              <>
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

                <div className="hidden overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm md:block">
                  <table className="w-full text-right text-sm">
                    <thead className="bg-slate-50 text-xs font-semibold text-slate-600">
                      <tr>
                        <th className="px-4 py-3">شماره سفارش</th>
                        <th className="px-4 py-3">فاکتور</th>
                        <th className="px-4 py-3">شرکت / سازمان</th>
                        <th className="px-4 py-3">خریدار (کارمند)</th>
                        <th className="px-4 py-3">مبلغ سفارش</th>
                        <th className="px-4 py-3">اقساط</th>
                        <th className="px-4 py-3">وصول‌شده</th>
                        <th className="px-4 py-3">مانده</th>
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
                          <td className="px-4 py-3 font-semibold text-amber-800">{formatCurrency(o.remainingAmount, o.currency)}</td>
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
              </>
            )}
          </section>
        </div>
      )}
    </AppShell>
  );
}
