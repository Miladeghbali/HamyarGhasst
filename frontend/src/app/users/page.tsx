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
import { formatJalaliDate, isValidIranianMobile, ROLE_LABELS } from "@/lib/format";
import type {
  EmployeeDto,
  MerchantDto,
  OrganizationDto,
  UserListItemDto,
  UserRole,
} from "@/lib/types";

export default function UsersPage() {
  const { token, user } = useAuth();
  const [users, setUsers] = useState<UserListItemDto[]>([]);
  const [orgs, setOrgs] = useState<OrganizationDto[]>([]);
  const [merchants, setMerchants] = useState<MerchantDto[]>([]);
  const [employees, setEmployees] = useState<EmployeeDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  // Form
  const [username, setUsername] = useState("");
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [mobile, setMobile] = useState("");
  const [password, setPassword] = useState("");
  const [role, setRole] = useState<UserRole>("Merchant");
  const [orgId, setOrgId] = useState("");
  const [merchantId, setMerchantId] = useState("");
  const [employeeId, setEmployeeId] = useState("");
  const [submitting, setSubmitting] = useState(false);

  const load = useCallback(async () => {
    if (!token || !user) return;
    setLoading(true);
    setError(null);
    try {
      const uList = await apiFetch<UserListItemDto[]>("/api/v1/users", { token });
      setUsers(uList);

      if (user.role === "SystemAdmin") {
        const [oList, mList] = await Promise.all([
          apiFetch<OrganizationDto[]>("/api/v1/organizations", { token }),
          apiFetch<MerchantDto[]>("/api/v1/merchants", { token }),
        ]);
        setOrgs(oList);
        setMerchants(mList);
        if (oList.length > 0 && !orgId) setOrgId(oList[0].id);
        if (mList.length > 0 && !merchantId) setMerchantId(mList[0].id);
      } else if (user.role === "OrganizationAdmin" && user.organizationId) {
        setRole("Employee");
        setOrgId(user.organizationId);
        const eList = await apiFetch<EmployeeDto[]>(
          `/api/v1/organizations/employees?organizationId=${encodeURIComponent(user.organizationId)}`,
          { token }
        );
        setEmployees(eList);
        if (eList.length > 0 && !employeeId) setEmployeeId(eList[0].id);
      } else if (user.role === "Merchant" && user.merchantId) {
        setRole("Merchant");
        setMerchantId(user.merchantId);
      }
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در دریافت فهرست کاربران.");
    } finally {
      setLoading(false);
    }
  }, [token, user, orgId, merchantId, employeeId]);

  useEffect(() => {
    load();
  }, [load]);

  // Load employees when SystemAdmin selects an organization & Employee role
  useEffect(() => {
    if (!token || user?.role !== "SystemAdmin" || !orgId) return;
    apiFetch<EmployeeDto[]>(`/api/v1/organizations/employees?organizationId=${encodeURIComponent(orgId)}`, { token })
      .then((list) => {
        setEmployees(list);
        if (list.length > 0) setEmployeeId(list[0].id);
      })
      .catch(() => setEmployees([]));
  }, [token, user, orgId]);

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    if (!token) return;
    setError(null);
    setSuccess(null);

    if (!username.trim() || !fullName.trim() || password.length < 8) {
      setError("نام کاربری، نام کامل و رمز عبور حداقل ۸ کاراکتری الزامی است.");
      return;
    }
    if (!isValidIranianMobile(mobile)) {
      setError("شماره موبایل معتبر نیست (مثال: 09123456789).");
      return;
    }

    setSubmitting(true);
    try {
      const created = await apiFetch<UserListItemDto>("/api/v1/users", {
        method: "POST",
        token,
        body: {
          username: username.trim(),
          email: email.trim(),
          fullName: fullName.trim(),
          mobileNumber: mobile.trim(),
          password,
          role,
          organizationId: role === "OrganizationAdmin" || role === "OrganizationFinance" || role === "Employee" ? orgId || null : null,
          merchantId: role === "Merchant" ? merchantId || null : null,
          employeeId: role === "Employee" ? employeeId || null : null,
        },
      });
      setUsername("");
      setFullName("");
      setEmail("");
      setMobile("");
      setPassword("");
      setSuccess(`حساب کاربری «${created.username}» (${ROLE_LABELS[created.role]}) ایجاد شد و آمادهٔ ورود است.`);
      await load();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در ایجاد حساب کاربری.");
    } finally {
      setSubmitting(false);
    }
  }

  async function handleToggleActive(item: UserListItemDto) {
    if (!token) return;
    setError(null);
    try {
      await apiFetch<boolean>(`/api/v1/users/${item.id}/status`, {
        method: "POST",
        token,
        body: { isActive: !item.isActive },
      });
      setSuccess(`وضعیت کاربر «${item.username}» به‌روزرسانی شد.`);
      await load();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در تغییر وضعیت کاربر.");
    }
  }

  const availableRoles: UserRole[] =
    user?.role === "SystemAdmin"
      ? ["Merchant", "Employee", "OrganizationAdmin", "OrganizationFinance", "SystemAdmin"]
      : user?.role === "OrganizationAdmin"
      ? ["Employee", "OrganizationFinance", "OrganizationAdmin"]
      : ["Merchant"];

  return (
    <AppShell title="مدیریت حساب‌های کاربری (فروشندگان، کارمندان فروشگاه و سازمان)">
      {error && (
        <div className="mb-4">
          <ErrorAlert message={error} onRetry={load} />
        </div>
      )}
      {success && (
        <div className="mb-4">
          <SuccessBanner message={success} onDismiss={() => setSuccess(null)} />
        </div>
      )}

      {/* Create User */}
      <section className="mb-6 rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
        <h2 className="text-base font-bold text-slate-900">
          {user?.role === "Merchant" ? "تعریف کارمند / صندوقدار جدید برای فروشگاه" : "ایجاد حساب کاربری جدید"}
        </h2>
        <form onSubmit={handleCreate} className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <div>
            <label htmlFor="uUsername" className="mb-1 block text-xs font-semibold text-slate-700">نام کاربری (انگلیسی)</label>
            <input id="uUsername" dir="ltr" value={username} onChange={(e) => setUsername(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono" required />
          </div>
          <div>
            <label htmlFor="uFullName" className="mb-1 block text-xs font-semibold text-slate-700">نام و نام خانوادگی</label>
            <input id="uFullName" value={fullName} onChange={(e) => setFullName(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm" required />
          </div>
          <div>
            <label htmlFor="uMobile" className="mb-1 block text-xs font-semibold text-slate-700">موبایل</label>
            <input id="uMobile" dir="ltr" value={mobile} onChange={(e) => setMobile(e.target.value)} placeholder="09123456789" className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono" required />
          </div>
          <div>
            <label htmlFor="uPassword" className="mb-1 block text-xs font-semibold text-slate-700">رمز عبور (حداقل ۸ کاراکتر)</label>
            <input id="uPassword" type="password" value={password} onChange={(e) => setPassword(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm" required />
          </div>

          <div>
            <label htmlFor="uEmail" className="mb-1 block text-xs font-semibold text-slate-700">ایمیل (اختیاری)</label>
            <input id="uEmail" type="email" dir="ltr" value={email} onChange={(e) => setEmail(e.target.value)} className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono" />
          </div>

          <div>
            <label htmlFor="uRole" className="mb-1 block text-xs font-semibold text-slate-700">نقش کاربری</label>
            <select
              id="uRole"
              value={role}
              onChange={(e) => setRole(e.target.value as UserRole)}
              className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
            >
              {availableRoles.map((r) => (
                <option key={r} value={r}>
                  {r === "Merchant" ? "کارمند / مدیر فروشگاه" : ROLE_LABELS[r]}
                </option>
              ))}
            </select>
          </div>

          {user?.role === "SystemAdmin" && role === "Merchant" && (
            <div>
              <label htmlFor="uMerchant" className="mb-1 block text-xs font-semibold text-slate-700">فروشگاه</label>
              <select
                id="uMerchant"
                value={merchantId}
                onChange={(e) => setMerchantId(e.target.value)}
                className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
              >
                {merchants.map((m) => (
                  <option key={m.id} value={m.id}>{m.name}</option>
                ))}
              </select>
            </div>
          )}

          {user?.role === "SystemAdmin" && (role === "OrganizationAdmin" || role === "OrganizationFinance" || role === "Employee") && (
            <div>
              <label htmlFor="uOrg" className="mb-1 block text-xs font-semibold text-slate-700">سازمان</label>
              <select
                id="uOrg"
                value={orgId}
                onChange={(e) => setOrgId(e.target.value)}
                className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
              >
                {orgs.map((o) => (
                  <option key={o.id} value={o.id}>{o.name}</option>
                ))}
              </select>
            </div>
          )}

          {role === "Employee" && (
            <div>
              <label htmlFor="uEmp" className="mb-1 block text-xs font-semibold text-slate-700">اتصال به کارمند</label>
              <select
                id="uEmp"
                value={employeeId}
                onChange={(e) => setEmployeeId(e.target.value)}
                className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
              >
                {employees.map((emp) => (
                  <option key={emp.id} value={emp.id}>{emp.fullName} ({emp.employeeCode})</option>
                ))}
              </select>
            </div>
          )}

          <div className="flex items-end">
            <button
              type="submit"
              disabled={submitting}
              className="w-full rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white hover:bg-brand-700 disabled:opacity-60"
            >
              {submitting ? "در حال ثبت..." : "ایجاد حساب کاربری"}
            </button>
          </div>
        </form>
      </section>

      {loading ? (
        <LoadingState />
      ) : users.length === 0 ? (
        <EmptyState title="کاربری یافت نشد" description="هنوز حساب کاربری در محدوده دسترسی شما ثبت نشده است." />
      ) : (
        <div className="overflow-x-auto rounded-2xl border border-slate-200 bg-white shadow-sm">
          <table className="w-full text-right text-sm">
            <thead className="bg-slate-50 text-xs font-semibold text-slate-600">
              <tr>
                <th className="px-4 py-3">نام کاربری</th>
                <th className="px-4 py-3">نام و نام خانوادگی</th>
                <th className="px-4 py-3">نقش</th>
                <th className="px-4 py-3">سازمان / فروشگاه</th>
                <th className="px-4 py-3">موبایل</th>
                <th className="px-4 py-3">آخرین ورود</th>
                <th className="px-4 py-3">وضعیت</th>
                <th className="px-4 py-3">عملیات</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {users.map((u) => (
                <tr key={u.id} className="hover:bg-slate-50">
                  <td className="px-4 py-3 font-mono text-xs font-bold">{u.username}</td>
                  <td className="px-4 py-3">{u.fullName}</td>
                  <td className="px-4 py-3">
                    <StatusBadge label={u.role === "Merchant" ? "کارمند/مدیر فروشگاه" : ROLE_LABELS[u.role]} tone="info" />
                  </td>
                  <td className="px-4 py-3 text-xs text-slate-600">
                    {u.merchantName ?? u.organizationName ?? "کل سامانه"}
                    {u.employeeCode ? ` (${u.employeeCode})` : ""}
                  </td>
                  <td className="px-4 py-3 font-mono text-xs">{u.mobileNumber}</td>
                  <td className="px-4 py-3 text-xs">{formatJalaliDate(u.lastLoginAtUtc)}</td>
                  <td className="px-4 py-3">
                    <StatusBadge label={u.isActive ? "فعال" : "غیرفعال"} tone={u.isActive ? "success" : "danger"} />
                  </td>
                  <td className="px-4 py-3">
                    {u.id !== user?.id && (
                      <button
                        type="button"
                        onClick={() => handleToggleActive(u)}
                        className="rounded-lg border border-slate-300 px-3 py-1 text-xs font-semibold text-slate-700 hover:bg-slate-100"
                      >
                        {u.isActive ? "غیرفعال‌سازی" : "فعال‌سازی"}
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </AppShell>
  );
}
