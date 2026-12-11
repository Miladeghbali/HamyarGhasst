"use client";

import React, { useCallback, useEffect, useState } from "react";
import { AppShell } from "@/components/AppShell";
import {
  EmptyState,
  ErrorAlert,
  LoadingState,
  StatusBadge,
  SuccessBanner,
} from "@/components/StateViews";
import { apiFetch, ApiClientError, downloadProtectedFile } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import {
  formatCurrency,
  formatJalaliDate,
  formatNumber,
  INSTALLMENT_STATUS_LABELS,
} from "@/lib/format";
import type {
  InstallmentReportItemDto,
  InstallmentStatus,
  OrganizationDto,
  OrganizationUnitDto,
  PagedResult,
  PayrollDeductionResult,
} from "@/lib/types";

export default function InstallmentsPage() {
  const { token, user } = useAuth();
  const [items, setItems] = useState<InstallmentReportItemDto[]>([]);
  const [orgs, setOrgs] = useState<OrganizationDto[]>([]);
  const [units, setUnits] = useState<OrganizationUnitDto[]>([]);
  const [orgId, setOrgId] = useState("");
  const [unitId, setUnitId] = useState("");
  const [status, setStatus] = useState<string>("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  // Payroll action modal/inline state
  const [activeSchedule, setActiveSchedule] = useState<InstallmentReportItemDto | null>(null);
  const [payResult, setPayResult] = useState<PayrollDeductionResult>("Succeeded");
  const [payAmount, setPayAmount] = useState("");
  const [payRef, setPayRef] = useState("");
  const [payNotes, setPayNotes] = useState("");
  const [saving, setSaving] = useState(false);

  const canRecordPayroll =
    user?.role === "SystemAdmin" ||
    user?.role === "OrganizationAdmin" ||
    user?.role === "OrganizationFinance";

  const loadFilters = useCallback(async () => {
    if (!token) return;
    try {
      const [orgList, unitList] = await Promise.all([
        apiFetch<OrganizationDto[]>("/api/v1/organizations", { token }),
        apiFetch<OrganizationUnitDto[]>(
          `/api/v1/organizations/units${orgId ? `?organizationId=${encodeURIComponent(orgId)}` : ""}`,
          { token }
        ),
      ]);
      setOrgs(orgList);
      setUnits(unitList);
    } catch {
      // handled in main load
    }
  }, [token, orgId]);

  const loadInstallments = useCallback(async () => {
    if (!token) return;
    setLoading(true);
    setError(null);
    try {
      const qs = new URLSearchParams({ page: "1", pageSize: "100" });
      if (orgId) qs.set("organizationId", orgId);
      if (unitId) qs.set("unitId", unitId);
      if (status) qs.set("status", status);

      const res = await apiFetch<PagedResult<InstallmentReportItemDto>>(
        `/api/v1/installments?${qs.toString()}`,
        { token }
      );
      setItems(res.items);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت گزارش اقساط.");
    } finally {
      setLoading(false);
    }
  }, [token, orgId, unitId, status]);

  useEffect(() => {
    loadFilters();
  }, [loadFilters]);

  useEffect(() => {
    loadInstallments();
  }, [loadInstallments]);

  async function handleExportCsv() {
    if (!token) return;
    setError(null);
    try {
      const qs = new URLSearchParams();
      if (orgId) qs.set("organizationId", orgId);
      if (unitId) qs.set("unitId", unitId);
      if (status) qs.set("status", status);
      await downloadProtectedFile(
        `/api/v1/installments/export-csv?${qs.toString()}`,
        token,
        "hamyarghasst-installments.csv"
      );
      setSuccess("فایل CSV با موفقیت دریافت شد.");
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت خروجی CSV.");
    }
  }

  async function handleSubmitPayroll(e: React.FormEvent) {
    e.preventDefault();
    if (!token || !activeSchedule) return;
    setError(null);
    setSuccess(null);
    setSaving(true);

    try {
      const amount =
        payResult === "Succeeded"
          ? activeSchedule.remainingAmount
          : payResult === "Failed"
          ? 0
          : Number(payAmount);

      await apiFetch<InstallmentReportItemDto>("/api/v1/installments/payroll-deduction", {
        method: "POST",
        token,
        body: {
          scheduleId: activeSchedule.scheduleId,
          result: payResult,
          deductedAmount: amount,
          payrollReference: payRef.trim() || null,
          notes: payNotes.trim() || null,
        },
      });
      setSuccess(`نتیجه کسر حقوق قسط ${activeSchedule.orderNumber} ثبت شد.`);
      setActiveSchedule(null);
      setPayRef("");
      setPayNotes("");
      await loadInstallments();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در ثبت نتیجه کسر از حقوق.");
    } finally {
      setSaving(false);
    }
  }

  const toneForStatus = (st: InstallmentStatus) =>
    st === "DeductedFromPayroll" || st === "Paid"
      ? "success"
      : st === "Overdue" || st === "PayrollDeductionFailed"
      ? "danger"
      : "warning";

  return (
    <AppShell title="اقساط ماهانه و ثبت کسر از حقوق">
      {error && (
        <div className="mb-4">
          <ErrorAlert message={error} onRetry={loadInstallments} />
        </div>
      )}
      {success && (
        <div className="mb-4">
          <SuccessBanner message={success} onDismiss={() => setSuccess(null)} />
        </div>
      )}

      {/* Filters & Export */}
      <section className="mb-6 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          {user?.role === "SystemAdmin" && (
            <select
              value={orgId}
              onChange={(e) => {
                setOrgId(e.target.value);
                setUnitId("");
              }}
              aria-label="فیلتر سازمان"
              className="rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
            >
              <option value="">همه سازمان‌ها</option>
              {orgs.map((o) => (
                <option key={o.id} value={o.id}>{o.name}</option>
              ))}
            </select>
          )}
          <select
            value={unitId}
            onChange={(e) => setUnitId(e.target.value)}
            aria-label="فیلتر واحد سازمانی"
            className="rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
          >
            <option value="">همه واحدها</option>
            {units.map((u) => (
              <option key={u.id} value={u.id}>{u.name}</option>
            ))}
          </select>
          <select
            value={status}
            onChange={(e) => setStatus(e.target.value)}
            aria-label="فیلتر وضعیت قسط"
            className="rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
          >
            <option value="">همه وضعیت‌ها</option>
            <option value="Pending">در انتظار سررسید</option>
            <option value="DeductedFromPayroll">کسر از حقوق</option>
            <option value="PayrollDeductionFailed">عدم کسر از حقوق</option>
            <option value="Overdue">معوق</option>
          </select>

          {canRecordPayroll && (
            <button
              type="button"
              onClick={handleExportCsv}
              className="rounded-xl border border-brand-600 px-4 py-2 text-sm font-semibold text-brand-700 hover:bg-brand-50"
            >
              خروجی CSV برای اکسل
            </button>
          )}
        </div>
      </section>

      {/* Payroll Deduction Modal/Card */}
      {activeSchedule && (
        <section className="mb-6 rounded-2xl border-2 border-brand-500 bg-white p-5 shadow-md">
          <h2 className="text-base font-bold text-slate-900">
            ثبت نتیجه کسر از حقوق — {activeSchedule.employeeFullName} ({activeSchedule.orderNumber} / قسط{" "}
            {formatNumber(activeSchedule.installmentNumber)})
          </h2>
          <form onSubmit={handleSubmitPayroll} className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <div>
              <label htmlFor="payResult" className="mb-1 block text-xs font-semibold text-slate-700">نتیجه کسر</label>
              <select
                id="payResult"
                value={payResult}
                onChange={(e) => setPayResult(e.target.value as PayrollDeductionResult)}
                className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
              >
                <option value="Succeeded">کسر کامل موفق</option>
                <option value="Partial">کسر جزئی</option>
                <option value="Failed">عدم امکان کسر</option>
              </select>
            </div>
            {payResult === "Partial" && (
              <div>
                <label htmlFor="payAmount" className="mb-1 block text-xs font-semibold text-slate-700">مبلغ کسرشده ({activeSchedule.currency})</label>
                <input
                  id="payAmount"
                  type="number"
                  min={1}
                  max={activeSchedule.remainingAmount}
                  value={payAmount}
                  onChange={(e) => setPayAmount(e.target.value)}
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm"
                  required
                />
              </div>
            )}
            <div>
              <label htmlFor="payRef" className="mb-1 block text-xs font-semibold text-slate-700">شماره لیست / سند حقوق</label>
              <input
                id="payRef"
                value={payRef}
                onChange={(e) => setPayRef(e.target.value)}
                placeholder="مثلاً PAY-1405-09"
                className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
            <div>
              <label htmlFor="payNotes" className="mb-1 block text-xs font-semibold text-slate-700">توضیحات</label>
              <input
                id="payNotes"
                value={payNotes}
                onChange={(e) => setPayNotes(e.target.value)}
                className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm"
              />
            </div>
            <div className="flex items-end gap-2 sm:col-span-2 lg:col-span-4">
              <button
                type="submit"
                disabled={saving}
                className="rounded-xl bg-brand-600 px-5 py-2 text-sm font-bold text-white hover:bg-brand-700 disabled:opacity-60"
              >
                {saving ? "در حال ثبت..." : "تأیید و ثبت نهایی"}
              </button>
              <button
                type="button"
                onClick={() => setActiveSchedule(null)}
                className="rounded-xl border border-slate-300 px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50"
              >
                انصراف
              </button>
            </div>
          </form>
        </section>
      )}

      {loading ? (
        <LoadingState />
      ) : items.length === 0 ? (
        <EmptyState title="قسطی یافت نشد" description="موردی مطابق فیلترهای انتخاب‌شده وجود ندارد." />
      ) : (
        <>
          {/* Mobile cards */}
          <div className="space-y-3 md:hidden">
            {items.map((r) => (
              <div key={r.scheduleId} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
                <div className="flex items-center justify-between">
                  <span className="font-bold text-slate-900">{r.employeeFullName}</span>
                  <StatusBadge label={INSTALLMENT_STATUS_LABELS[r.status]} tone={toneForStatus(r.status)} />
                </div>
                <p className="mt-1 text-xs text-slate-500">
                  {r.organizationName} • {r.unitName} • قسط {formatNumber(r.installmentNumber)}/{formatNumber(r.totalInstallments)}
                </p>
                <div className="mt-3 flex justify-between text-xs">
                  <span>سررسید: {formatJalaliDate(r.dueDateUtc)}</span>
                  <span className="font-bold">{formatCurrency(r.amount, r.currency)}</span>
                </div>
                {canRecordPayroll && r.status !== "DeductedFromPayroll" && r.status !== "Paid" && (
                  <button
                    type="button"
                    onClick={() => {
                      setActiveSchedule(r);
                      setPayResult("Succeeded");
                      setPayAmount(String(r.remainingAmount));
                    }}
                    className="mt-3 w-full rounded-xl bg-brand-600 px-3 py-2 text-xs font-semibold text-white"
                  >
                    ثبت کسر از حقوق
                  </button>
                )}
              </div>
            ))}
          </div>

          {/* Desktop table */}
          <div className="hidden overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm md:block">
            <table className="w-full text-right text-sm">
              <thead className="bg-slate-50 text-xs font-semibold text-slate-600">
                <tr>
                  <th className="px-4 py-3">سفارش</th>
                  <th className="px-4 py-3">کارمند</th>
                  <th className="px-4 py-3">واحد / سمت</th>
                  <th className="px-4 py-3">قسط</th>
                  <th className="px-4 py-3">سررسید</th>
                  <th className="px-4 py-3">مبلغ</th>
                  <th className="px-4 py-3">مانده</th>
                  <th className="px-4 py-3">وضعیت</th>
                  {canRecordPayroll && <th className="px-4 py-3">عملیات</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {items.map((r) => (
                  <tr key={r.scheduleId} className="hover:bg-slate-50">
                    <td className="px-4 py-3 font-mono text-xs">{r.orderNumber}</td>
                    <td className="px-4 py-3">
                      <div className="font-semibold">{r.employeeFullName}</div>
                      <div className="text-xs text-slate-500">{r.employeeCode}</div>
                    </td>
                    <td className="px-4 py-3 text-xs text-slate-600">
                      {r.unitName} / {r.jobPositionTitle}
                    </td>
                    <td className="px-4 py-3">
                      {formatNumber(r.installmentNumber)} از {formatNumber(r.totalInstallments)}
                    </td>
                    <td className="px-4 py-3">{formatJalaliDate(r.dueDateUtc)}</td>
                    <td className="px-4 py-3 font-semibold">{formatCurrency(r.amount, r.currency)}</td>
                    <td className="px-4 py-3">{formatCurrency(r.remainingAmount, r.currency)}</td>
                    <td className="px-4 py-3">
                      <StatusBadge label={INSTALLMENT_STATUS_LABELS[r.status]} tone={toneForStatus(r.status)} />
                    </td>
                    {canRecordPayroll && (
                      <td className="px-4 py-3">
                        {r.status !== "DeductedFromPayroll" && r.status !== "Paid" && (
                          <button
                            type="button"
                            onClick={() => {
                              setActiveSchedule(r);
                              setPayResult("Succeeded");
                              setPayAmount(String(r.remainingAmount));
                            }}
                            className="rounded-lg bg-brand-600 px-3 py-1.5 text-xs font-semibold text-white hover:bg-brand-700"
                          >
                            ثبت کسر حقوق
                          </button>
                        )}
                      </td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </AppShell>
  );
}
