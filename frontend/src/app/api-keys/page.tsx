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
import { formatJalaliDate, formatNumber } from "@/lib/format";
import type {
  ApiKeyCreatedDto,
  ApiKeyOwnerType,
  ApiKeySummaryDto,
  MerchantDto,
  OrganizationDto,
} from "@/lib/types";

export default function ApiKeysPage() {
  const { token, user } = useAuth();
  const [keys, setKeys] = useState<ApiKeySummaryDto[]>([]);
  const [orgs, setOrgs] = useState<OrganizationDto[]>([]);
  const [merchants, setMerchants] = useState<MerchantDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [revealedKey, setRevealedKey] = useState<ApiKeyCreatedDto | null>(null);

  // Create form
  const [name, setName] = useState("");
  const [ownerType, setOwnerType] = useState<ApiKeyOwnerType>("Merchant");
  const [ownerId, setOwnerId] = useState("");
  const [allowedIps, setAllowedIps] = useState("");
  const [rateLimit, setRateLimit] = useState("60");
  const [submitting, setSubmitting] = useState(false);

  const load = useCallback(async () => {
    if (!token || !user) return;
    setLoading(true);
    setError(null);
    try {
      const list = await apiFetch<ApiKeySummaryDto[]>("/api/v1/api-keys", { token });
      setKeys(list);

      if (user.role === "SystemAdmin") {
        const [oList, mList] = await Promise.all([
          apiFetch<OrganizationDto[]>("/api/v1/organizations", { token }),
          apiFetch<MerchantDto[]>("/api/v1/merchants", { token }),
        ]);
        setOrgs(oList);
        setMerchants(mList);
        if (mList.length > 0 && !ownerId) setOwnerId(mList[0].id);
      } else if (user.role === "OrganizationAdmin" && user.organizationId) {
        setOwnerType("Organization");
        setOwnerId(user.organizationId);
      } else if (user.role === "Merchant" && user.merchantId) {
        setOwnerType("Merchant");
        setOwnerId(user.merchantId);
      }
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در بارگذاری کلیدهای API.");
    } finally {
      setLoading(false);
    }
  }, [token, user, ownerId]);

  useEffect(() => {
    load();
  }, [load]);

  async function handleCreate(e: React.FormEvent) {
    e.preventDefault();
    if (!token) return;
    setError(null);
    setSuccess(null);

    if (!name.trim() || !ownerId) {
      setError("نام کلید و مالک آن الزامی است.");
      return;
    }

    setSubmitting(true);
    try {
      const created = await apiFetch<ApiKeyCreatedDto>("/api/v1/api-keys", {
        method: "POST",
        token,
        body: {
          name: name.trim(),
          ownerType,
          ownerId,
          allowedIpCidrs: allowedIps.trim() || null,
          rateLimitPerMinute: Number(rateLimit) || 60,
        },
      });
      setRevealedKey(created);
      setName("");
      setAllowedIps("");
      setSuccess("کلید API جدید صادر شد. کلید خام فقط همین یک بار نمایش داده می‌شود.");
      await load();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در صدور کلید API.");
    } finally {
      setSubmitting(false);
    }
  }

  async function handleRevoke(id: string) {
    if (!token) return;
    setError(null);
    try {
      await apiFetch<boolean>(`/api/v1/api-keys/${id}/revoke`, { method: "POST", token });
      setSuccess("کلید با موفقیت باطل شد.");
      await load();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در ابطال کلید.");
    }
  }

  async function handleRotate(id: string) {
    if (!token) return;
    setError(null);
    try {
      const rotated = await apiFetch<ApiKeyCreatedDto>(`/api/v1/api-keys/${id}/rotate`, {
        method: "POST",
        token,
      });
      setRevealedKey(rotated);
      setSuccess("کلید جدید جایگزین و کلید قبلی باطل شد.");
      await load();
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در چرخش کلید.");
    }
  }

  return (
    <AppShell title="مدیریت کلیدهای Open API">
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

      {revealedKey && (
        <section className="mb-6 rounded-2xl border-2 border-amber-400 bg-amber-50 p-5 text-amber-950 shadow-sm">
          <h2 className="text-base font-extrabold">اطلاعات محرمانه کلید (نمایش فقط یک بار)</h2>
          <p className="mt-1 text-xs">
            این مقدار در سرور فقط به‌صورت هش نگهداری می‌شود و پس از بستن این بخش قابل بازیابی نیست.
          </p>
          <div className="mt-3 space-y-2 rounded-xl bg-white p-3 font-mono text-xs text-slate-900" dir="ltr">
            <div>X-Client-Id: {revealedKey.key.clientId}</div>
            <div>X-Api-Key: {revealedKey.rawApiKey}</div>
          </div>
          <button
            type="button"
            onClick={() => setRevealedKey(null)}
            className="mt-3 rounded-lg bg-amber-800 px-3 py-1.5 text-xs font-semibold text-white"
          >
            متوجه شدم و ذخیره کردم
          </button>
        </section>
      )}

      {/* Create Key Form */}
      <section className="mb-6 rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
        <h2 className="text-base font-bold text-slate-900">صدور کلید جدید</h2>
        <form onSubmit={handleCreate} className="mt-4 grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-5">
          <div>
            <label htmlFor="keyName" className="mb-1 block text-xs font-semibold text-slate-700">عنوان کلید</label>
            <input
              id="keyName"
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="مثلاً صندوق شعبه مرکزی"
              className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm"
              required
            />
          </div>

          {user?.role === "SystemAdmin" && (
            <>
              <div>
                <label htmlFor="ownerType" className="mb-1 block text-xs font-semibold text-slate-700">نوع مالک</label>
                <select
                  id="ownerType"
                  value={ownerType}
                  onChange={(e) => {
                    const nextType = e.target.value as ApiKeyOwnerType;
                    setOwnerType(nextType);
                    setOwnerId(nextType === "Merchant" ? merchants[0]?.id ?? "" : orgs[0]?.id ?? "");
                  }}
                  className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
                >
                  <option value="Merchant">فروشگاه</option>
                  <option value="Organization">سازمان</option>
                </select>
              </div>
              <div>
                <label htmlFor="ownerId" className="mb-1 block text-xs font-semibold text-slate-700">مالک</label>
                <select
                  id="ownerId"
                  value={ownerId}
                  onChange={(e) => setOwnerId(e.target.value)}
                  className="w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm"
                >
                  {(ownerType === "Merchant" ? merchants : orgs).map((item) => (
                    <option key={item.id} value={item.id}>{item.name}</option>
                  ))}
                </select>
              </div>
            </>
          )}

          <div>
            <label htmlFor="allowedIps" className="mb-1 block text-xs font-semibold text-slate-700">IP مجاز (CIDR اختیاری)</label>
            <input
              id="allowedIps"
              value={allowedIps}
              onChange={(e) => setAllowedIps(e.target.value)}
              placeholder="192.168.1.0/24"
              dir="ltr"
              className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          <div>
            <label htmlFor="rateLimit" className="mb-1 block text-xs font-semibold text-slate-700">محدودیت نرخ (در دقیقه)</label>
            <input
              id="rateLimit"
              type="number"
              min={1}
              value={rateLimit}
              onChange={(e) => setRateLimit(e.target.value)}
              className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm"
            />
          </div>

          <div className="flex items-end">
            <button
              type="submit"
              disabled={submitting}
              className="w-full rounded-xl bg-brand-600 px-4 py-2 text-sm font-bold text-white hover:bg-brand-700 disabled:opacity-60"
            >
              صدور کلید
            </button>
          </div>
        </form>
      </section>

      {loading ? (
        <LoadingState />
      ) : keys.length === 0 ? (
        <EmptyState title="کلیدی ثبت نشده است" description="برای اتصال نرم‌افزار فروشگاه یا سازمان کلید جدید بسازید." />
      ) : (
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          {keys.map((k) => (
            <div key={k.id} className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
              <div className="flex items-start justify-between gap-3">
                <h3 className="min-w-0 break-words font-bold text-slate-900">{k.name}</h3>
                <div className="shrink-0">
                  <StatusBadge
                    label={k.status === "Active" ? "فعال" : k.status === "Revoked" ? "باطل‌شده" : "منقضی"}
                    tone={k.status === "Active" ? "success" : "danger"}
                  />
                </div>
              </div>
              <p className="mt-2 font-mono text-xs text-slate-600" dir="ltr">
                ClientId: {k.clientId} • Prefix: {k.keyPrefix}...
              </p>
              <p className="mt-1 text-xs text-slate-500">
                نرخ مجاز: {formatNumber(k.rateLimitPerMinute)} درخواست/دقیقه • ایجاد: {formatJalaliDate(k.createdAtUtc)}
              </p>
              {k.allowedIpCidrs && (
                <p className="mt-1 font-mono text-xs text-slate-500" dir="ltr">
                  Allowed IPs: {k.allowedIpCidrs}
                </p>
              )}
              {k.status === "Active" && (
                <div className="mt-4 flex gap-2">
                  <button
                    type="button"
                    onClick={() => handleRotate(k.id)}
                    className="rounded-xl border border-brand-600 px-3 py-1.5 text-xs font-semibold text-brand-700 hover:bg-brand-50"
                  >
                    چرخش کلید
                  </button>
                  <button
                    type="button"
                    onClick={() => handleRevoke(k.id)}
                    className="rounded-xl border border-rose-200 px-3 py-1.5 text-xs font-semibold text-rose-700 hover:bg-rose-50"
                  >
                    ابطال کلید
                  </button>
                </div>
              )}
            </div>
          ))}
        </div>
      )}
    </AppShell>
  );
}
