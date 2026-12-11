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
import { apiFetch, ApiClientError } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import {
  EMPLOYEE_STATUS_LABELS,
  formatCurrency,
  isValidCompanyNationalId,
  isValidIranianMobile,
  isValidIranianNationalCode,
} from "@/lib/format";
import type {
  EmployeeDto,
  JobPositionDto,
  OrganizationDto,
  OrganizationUnitDto,
} from "@/lib/types";

export default function OrganizationsPage() {
  const { token, user } = useAuth();
  const [orgs, setOrgs] = useState<OrganizationDto[]>([]);
  const [selectedOrgId, setSelectedOrgId] = useState<string>("");
  const [units, setUnits] = useState<OrganizationUnitDto[]>([]);
  const [positions, setPositions] = useState<JobPositionDto[]>([]);
  const [employees, setEmployees] = useState<EmployeeDto[]>([]);
  const [search, setSearch] = useState("");
  const [filterUnitId, setFilterUnitId] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  // Create Employee Form state
  const [empCode, setEmpCode] = useState("");
  const [empName, setEmpName] = useState("");
  const [empNationalCode, setEmpNationalCode] = useState("");
  const [empMobile, setEmpMobile] = useState("");
  const [empUnitId, setEmpUnitId] = useState("");
  const [empPosId, setEmpPosId] = useState("");
  const [empCredit, setEmpCredit] = useState("");
  const [submitting, setSubmitting] = useState(false);

  // Create Org Form (SystemAdmin)
  const [orgCode, setOrgCode] = useState("");
  const [orgName, setOrgName] = useState("");
  const [orgNatId, setOrgNatId] = useState("");

  const canEdit = user?.role === "SystemAdmin" || user?.role === "OrganizationAdmin";

  const loadOrganizations = useCallback(async () => {
    if (!token) return;
    setLoading(true);
    setError(null);
    try {
      const list = await apiFetch<OrganizationDto[]>("/api/v1/organizations", { token });
      setOrgs(list);
      if (list.length > 0 && !selectedOrgId) {
        setSelectedOrgId(list[0].id);
      }
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت سازمان‌ها.");
    } finally {
      setLoading(false);
    }
  }, [token, selectedOrgId]);

  const loadOrgDetails = useCallback(async () => {
    if (!token || !selectedOrgId) return;
    setError(null);
    try {
      const qsOrg = `?organizationId=${encodeURIComponent(selectedOrgId)}`;
      const empQs = new URLSearchParams({ organizationId: selectedOrgId });
      if (filterUnitId) empQs.set("unitId", filterUnitId);
      if (search.trim()) empQs.set("search", search.trim());

      const [uList, pList, eList] = await Promise.all([
        apiFetch<OrganizationUnitDto[]>(`/api/v1/organizations/units${qsOrg}`, { token }),
        apiFetch<JobPositionDto[]>(`/api/v1/organizations/positions${qsOrg}`, { token }),
        apiFetch<EmployeeDto[]>(`/api/v1/organizations/employees?${empQs.toString()}`, { token }),
      ]);
      setUnits(uList);
      setPositions(pList);
      setEmployees(eList);
      if (uList.length > 0 && !empUnitId) setEmpUnitId(uList[0].id);
      if (pList.length > 0 && !empPosId) setEmpPosId(pList[0].id);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت اطلاعات سازمان.");
    }
  }, [token, selectedOrgId, filterUnitId, search, empUnitId, empPosId]);

  useEffect(() => {
    loadOrganizations();
  }, [loadOrganizations]);

  useEffect(() => {
    loadOrgDetails();
  }, [loadOrgDetails]);

  async function handleCreateOrganization(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setSuccess(null);

    if (!orgCode.trim() || !orgName.trim()) {
      setError("کد و نام سازمان الزامی است.");
      return;
    }
    if (!isValidCompanyNationalId(orgNatId)) {
      setError("شناسه ملی ۱۱ رقمی شرکت معتبر نیست.");
      return;
    }

    setSubmitting(true);
    try {
      const created = await apiFetch<OrganizationDto>("/api/v1/organizations", {
        method: "POST",
        token,
        body: { code: orgCode.trim(), name: orgName.trim(), nationalId: orgNatId.trim() },
      });
      setOrgs((prev) => [...prev, created]);
      setSelectedOrgId(created.id);
      setOrgCode("");
      setOrgName("");
      setOrgNatId("");
      setSuccess(`سازمان «${created.name}» با موفقیت ثبت شد.`);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در ثبت سازمان.");
    } finally {
      setSubmitting(false);
    }
  }

  async function handleCreateEmployee(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setSuccess(null);

    if (!empCode.trim() || !empName.trim() || !empUnitId || !empPosId) {
      setError("تمام فیلدهای الزامی کارمند را تکمیل کنید.");
      return;
    }
    if (!isValidIranianNationalCode(empNationalCode)) {
      setError("شماره ملی ۱۰ رقمی کارمند معتبر نیست.");
      return;
    }
    if (!isValidIranianMobile(empMobile)) {
      setError("شماره موبایل معتبر نیست (مثال: 09123456789).");
      return;
    }

    setSubmitting(true);
    try {
      await apiFetch<EmployeeDto>("/api/v1/organizations/employees", {
        method: "POST",
        token,
        body: {
          organizationId: selectedOrgId,
          organizationUnitId: empUnitId,
          jobPositionId: empPosId,
          employeeCode: empCode.trim(),
          fullName: empName.trim(),
          nationalCode: empNationalCode.trim(),
          mobileNumber: empMobile.trim(),
          creditLimit: empCredit.trim() ? Number(empCredit) : null,
        },
      });
      setEmpCode("");
      setEmpName("");
      setEmpNationalCode("");
      setEmpMobile("");
      setEmpCredit("");
      setSuccess("کارمند جدید با موفقیت ثبت شد.");
      await loadOrgDetails();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در ثبت کارمند.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <AppShell title="سازمان‌ها، واحدها، سمت‌ها و کارکنان">
      {loading && <LoadingState />}
      {error && (
        <div className="mb-4">
          <ErrorAlert message={error} onRetry={loadOrgDetails} />
        </div>
      )}
      {success && (
        <div className="mb-4">
          <SuccessBanner message={success} onDismiss={() => setSuccess(null)} />
        </div>
      )}

      {!loading && (
        <div className="space-y-6">
          {/* Organization Selector + SystemAdmin Quick Add */}
          <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
            <div className="flex flex-col gap-4 md:flex-row md:items-end md:justify-between">
              <div className="w-full md:max-w-sm">
                <label htmlFor="orgSelect" className="mb-1.5 block text-sm font-semibold text-slate-800">
                  سازمان فعال
                </label>
                <select
                  id="orgSelect"
                  value={selectedOrgId}
                  onChange={(e) => {
                    setSelectedOrgId(e.target.value);
                    setFilterUnitId("");
                  }}
                  className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
                >
                  {orgs.map((o) => (
                    <option key={o.id} value={o.id}>
                      {o.name} ({o.code})
                    </option>
                  ))}
                </select>
              </div>
              <div className="flex flex-wrap gap-3 text-xs text-slate-600">
                <span className="rounded-lg bg-slate-100 px-3 py-1.5 font-medium">
                  واحدها: {units.length}
                </span>
                <span className="rounded-lg bg-slate-100 px-3 py-1.5 font-medium">
                  سمت‌ها: {positions.length}
                </span>
                <span className="rounded-lg bg-slate-100 px-3 py-1.5 font-medium">
                  کارکنان: {employees.length}
                </span>
              </div>
            </div>

            {user?.role === "SystemAdmin" && (
              <form onSubmit={handleCreateOrganization} className="mt-5 grid grid-cols-1 gap-3 border-t border-slate-100 pt-4 sm:grid-cols-4">
                <input
                  type="text"
                  value={orgCode}
                  onChange={(e) => setOrgCode(e.target.value)}
                  placeholder="کد سازمان (مثلاً ORG-3)"
                  aria-label="کد سازمان"
                  className="rounded-xl border border-slate-300 px-3 py-2 text-sm"
                />
                <input
                  type="text"
                  value={orgName}
                  onChange={(e) => setOrgName(e.target.value)}
                  placeholder="نام سازمان"
                  aria-label="نام سازمان"
                  className="rounded-xl border border-slate-300 px-3 py-2 text-sm"
                />
                <input
                  type="text"
                  value={orgNatId}
                  onChange={(e) => setOrgNatId(e.target.value)}
                  placeholder="شناسه ملی ۱۱ رقمی"
                  aria-label="شناسه ملی شرکت"
                  className="rounded-xl border border-slate-300 px-3 py-2 text-sm"
                />
                <button
                  type="submit"
                  disabled={submitting}
                  className="rounded-xl bg-brand-600 px-4 py-2 text-sm font-semibold text-white hover:bg-brand-700 disabled:opacity-60"
                >
                  ثبت سازمان جدید
                </button>
              </form>
            )}
          </section>

          {/* Create Employee */}
          {canEdit && selectedOrgId && (
            <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
              <h2 className="text-base font-bold text-slate-900">ثبت کارمند جدید و تخصیص سقف اعتبار</h2>
              <form onSubmit={handleCreateEmployee} className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
                <div>
                  <label htmlFor="empCode" className="mb-1 block text-xs font-semibold text-slate-700">کد پرسنلی</label>
                  <input id="empCode" value={empCode} onChange={(e) => setEmpCode(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm" required />
                </div>
                <div>
                  <label htmlFor="empName" className="mb-1 block text-xs font-semibold text-slate-700">نام و نام خانوادگی</label>
                  <input id="empName" value={empName} onChange={(e) => setEmpName(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm" required />
                </div>
                <div>
                  <label htmlFor="empNat" className="mb-1 block text-xs font-semibold text-slate-700">شماره ملی (۱۰ رقمی)</label>
                  <input id="empNat" value={empNationalCode} onChange={(e) => setEmpNationalCode(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm" required />
                </div>
                <div>
                  <label htmlFor="empMob" className="mb-1 block text-xs font-semibold text-slate-700">شماره موبایل</label>
                  <input id="empMob" value={empMobile} onChange={(e) => setEmpMobile(e.target.value)} placeholder="09123456789" className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm" required />
                </div>
                <div>
                  <label htmlFor="empUnit" className="mb-1 block text-xs font-semibold text-slate-700">واحد / شعبه</label>
                  <select id="empUnit" value={empUnitId} onChange={(e) => setEmpUnitId(e.target.value)} className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm">
                    {units.map((u) => (
                      <option key={u.id} value={u.id}>{u.name}</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label htmlFor="empPos" className="mb-1 block text-xs font-semibold text-slate-700">سمت سازمانی</label>
                  <select id="empPos" value={empPosId} onChange={(e) => setEmpPosId(e.target.value)} className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm">
                    {positions.map((p) => (
                      <option key={p.id} value={p.id}>{p.title}</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label htmlFor="empCredit" className="mb-1 block text-xs font-semibold text-slate-700">سقف اعتبار (ریال - اختیاری)</label>
                  <input id="empCredit" type="number" min={0} value={empCredit} onChange={(e) => setEmpCredit(e.target.value)} placeholder="پیش‌فرض سمت" className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm" />
                </div>
                <div className="flex items-end">
                  <button
                    type="submit"
                    disabled={submitting}
                    className="w-full rounded-xl bg-brand-600 px-4 py-2 text-sm font-semibold text-white hover:bg-brand-700 disabled:opacity-60"
                  >
                    افزودن کارمند
                  </button>
                </div>
              </form>
            </section>
          )}

          {/* Employees Filter & List */}
          <section className="space-y-4">
            <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
              <h2 className="text-lg font-bold text-slate-900">فهرست کارکنان</h2>
              <div className="flex flex-col gap-2 sm:flex-row">
                <input
                  type="search"
                  value={search}
                  onChange={(e) => setSearch(e.target.value)}
                  placeholder="جستجو نام، کد پرسنلی یا کدملی..."
                  aria-label="جستجوی کارمند"
                  className="rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
                />
                <select
                  value={filterUnitId}
                  onChange={(e) => setFilterUnitId(e.target.value)}
                  aria-label="فیلتر واحد سازمانی"
                  className="rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
                >
                  <option value="">همه واحدها</option>
                  {units.map((u) => (
                    <option key={u.id} value={u.id}>{u.name}</option>
                  ))}
                </select>
              </div>
            </div>

            {employees.length === 0 ? (
              <EmptyState title="کارمندی یافت نشد" description="با تغییر فیلترها یا افزودن کارمند جدید شروع کنید." />
            ) : (
              <>
                {/* Mobile cards */}
                <div className="space-y-3 md:hidden">
                  {employees.map((emp) => (
                    <div key={emp.id} className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm">
                      <div className="flex items-center justify-between">
                        <span className="font-bold text-slate-900">{emp.fullName}</span>
                        <StatusBadge
                          label={EMPLOYEE_STATUS_LABELS[emp.status]}
                          tone={emp.status === "Active" ? "success" : "danger"}
                        />
                      </div>
                      <p className="mt-1 text-xs text-slate-500">
                        کد: {emp.employeeCode} • {emp.unitName} • {emp.jobPositionTitle}
                      </p>
                      <div className="mt-3 grid grid-cols-2 gap-2 text-xs">
                        <div>سقف کل: {formatCurrency(emp.creditLimit, emp.currency)}</div>
                        <div className="font-bold text-emerald-700">آزاد: {formatCurrency(emp.availableCredit, emp.currency)}</div>
                      </div>
                    </div>
                  ))}
                </div>

                {/* Desktop table */}
                <div className="hidden overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm md:block">
                  <table className="w-full text-right text-sm">
                    <thead className="bg-slate-50 text-xs font-semibold text-slate-600">
                      <tr>
                        <th className="px-4 py-3">کد پرسنلی</th>
                        <th className="px-4 py-3">نام و نام خانوادگی</th>
                        <th className="px-4 py-3">واحد</th>
                        <th className="px-4 py-3">سمت</th>
                        <th className="px-4 py-3">سقف اعتبار</th>
                        <th className="px-4 py-3">تعهد جاری</th>
                        <th className="px-4 py-3">اعتبار آزاد</th>
                        <th className="px-4 py-3">وضعیت</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {employees.map((emp) => (
                        <tr key={emp.id} className="hover:bg-slate-50">
                          <td className="px-4 py-3 font-mono text-xs">{emp.employeeCode}</td>
                          <td className="px-4 py-3 font-semibold">{emp.fullName}</td>
                          <td className="px-4 py-3">{emp.unitName}</td>
                          <td className="px-4 py-3">{emp.jobPositionTitle}</td>
                          <td className="px-4 py-3">{formatCurrency(emp.creditLimit, emp.currency)}</td>
                          <td className="px-4 py-3 text-amber-700">{formatCurrency(emp.committedAmount, emp.currency)}</td>
                          <td className="px-4 py-3 font-bold text-emerald-700">{formatCurrency(emp.availableCredit, emp.currency)}</td>
                          <td className="px-4 py-3">
                            <StatusBadge
                              label={EMPLOYEE_STATUS_LABELS[emp.status]}
                              tone={emp.status === "Active" ? "success" : "danger"}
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
