"use client";

import React, { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { apiFetch, ApiClientError, getApiBaseUrl, setRuntimeApiBaseUrl } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import { isValidIranianMobile } from "@/lib/format";
import type {
  ApplySetupResponse,
  SetupStatusDto,
  TestDatabaseConnectionResponse,
} from "@/lib/types";
import { ErrorAlert, LoadingState, StatusBadge, SuccessBanner } from "@/components/StateViews";

function generateRandomString(len: number): string {
  const chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
  const arr = new Uint8Array(len);
  window.crypto.getRandomValues(arr);
  return Array.from(arr, (b) => chars[b % chars.length]).join("");
}

const INSTANCE_PRESETS = [".\\MILAD", ".\\SQLEXPRESS", "(localdb)\\mssqllocaldb", "localhost,1433"];
const HOST_PRESETS = [
  { label: "localhost (محلی)", value: "localhost" },
  { label: "127.0.0.1", value: "127.0.0.1" },
  { label: "0.0.0.0 (همه IPها / شبکه)", value: "0.0.0.0" },
];

export default function SetupPage() {
  const { token, user, login, logout } = useAuth();

  const [backendTargetUrl, setBackendTargetUrl] = useState("http://localhost:5145");
  const [status, setStatus] = useState<SetupStatusDto | null>(null);
  const [loadingStatus, setLoadingStatus] = useState(true);

  // Inline SystemAdmin unlock form when already initialized
  const [unlockUsername, setUnlockUsername] = useState("sysadmin");
  const [unlockPassword, setUnlockPassword] = useState("");
  const [unlocking, setUnlocking] = useState(false);

  // Database settings
  const [serverInstance, setServerInstance] = useState(".\\MILAD");
  const [databaseName, setDatabaseName] = useState("HamyarGhasstDb");
  const [useIntegratedSecurity, setUseIntegratedSecurity] = useState(true);
  const [sqlUsername, setSqlUsername] = useState("");
  const [sqlPassword, setSqlPassword] = useState("");
  const [trustServerCertificate, setTrustServerCertificate] = useState(true);
  const [customDatabaseDirectory, setCustomDatabaseDirectory] = useState("");

  // Network & Ports
  const [backendHost, setBackendHost] = useState("localhost");
  const [backendPort, setBackendPort] = useState("5145");
  const [frontendHost, setFrontendHost] = useState("localhost");
  const [frontendPort, setFrontendPort] = useState("3000");

  // Security Keys
  const [jwtSigningKey, setJwtSigningKey] = useState("");
  const [otpPepper, setOtpPepper] = useState("");

  // Primary SystemAdmin
  const [adminUsername, setAdminUsername] = useState("sysadmin");
  const [adminFullName, setAdminFullName] = useState("مدیر کل سامانه");
  const [adminEmail, setAdminEmail] = useState("admin@hamyarghasst.local");
  const [adminMobile, setAdminMobile] = useState("09120000001");
  const [adminPassword, setAdminPassword] = useState("");
  const [includeDemoData, setIncludeDemoData] = useState(true);

  const [testingDb, setTestingDb] = useState(false);
  const [dbTestResult, setDbTestResult] = useState<TestDatabaseConnectionResponse | null>(null);
  const [applying, setApplying] = useState(false);
  const [applyResult, setApplyResult] = useState<ApplySetupResponse | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [infoMsg, setInfoMsg] = useState<string | null>(null);

  const loadInitial = useCallback(async (overrideUrl?: string) => {
    setLoadingStatus(true);
    setError(null);
    try {
      const runtimeRes = await fetch("/api/runtime-config", { cache: "no-store" });
      let currentBackend = overrideUrl ?? getApiBaseUrl();
      if (!overrideUrl && runtimeRes.ok) {
        const rc = (await runtimeRes.json()) as {
          apiBaseUrl?: string;
          frontendHost?: string;
          frontendPort?: number;
        };
        if (rc.apiBaseUrl) currentBackend = rc.apiBaseUrl;
        if (rc.frontendHost) setFrontendHost(rc.frontendHost);
        if (rc.frontendPort) setFrontendPort(String(rc.frontendPort));
      }

      setBackendTargetUrl(currentBackend);
      try {
        const parsed = new URL(currentBackend);
        setBackendHost(parsed.hostname);
        if (parsed.port) setBackendPort(parsed.port);
      } catch {
        // ignore URL parse error
      }

      const st = await apiFetch<SetupStatusDto>("/api/v1/setup/status", {
        baseUrlOverride: currentBackend,
      });
      setStatus(st);
      if (st.currentServer) setServerInstance(st.currentServer);
      if (st.currentDatabase) setDatabaseName(st.currentDatabase);
    } catch (err) {
      setStatus(null);
      setError(
        err instanceof ApiClientError
          ? err.message
          : "ارتباط با سرویس Backend برقرار نشد. آدرس یا پورت API را بررسی کنید و مطمئن شوید سرور API در حال اجراست."
      );
    } finally {
      setLoadingStatus(false);
    }
  }, []);

  useEffect(() => {
    loadInitial();
  }, [loadInitial]);

  const isLockedForAnon = Boolean(status?.isInitialized && user?.role !== "SystemAdmin");

  async function handleUnlockAdmin(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setInfoMsg(null);
    if (!unlockUsername.trim() || !unlockPassword) {
      setError("نام کاربری و رمز عبور مدیر اصلی را وارد کنید.");
      return;
    }
    setUnlocking(true);
    try {
      setRuntimeApiBaseUrl(backendTargetUrl);
      const profile = await login(unlockUsername.trim(), unlockPassword);
      if (profile.role !== "SystemAdmin") {
        logout();
        setError("فقط حساب مدیر اصلی سامانه (SystemAdmin) مجاز به تغییر تنظیمات سیستم است.");
      } else {
        setUnlockPassword("");
        setInfoMsg("دسترسی مدیر اصلی با موفقیت تأیید شد. اکنون می‌توانید تنظیمات را ویرایش و ذخیره کنید.");
      }
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "نام کاربری یا رمز عبور نادرست است.");
    } finally {
      setUnlocking(false);
    }
  }

  async function handleTestDb() {
    setError(null);
    setDbTestResult(null);
    setTestingDb(true);
    try {
      const res = await apiFetch<TestDatabaseConnectionResponse>("/api/v1/setup/test-db", {
        method: "POST",
        token,
        baseUrlOverride: backendTargetUrl,
        body: {
          serverInstance: serverInstance.trim(),
          databaseName: databaseName.trim(),
          useIntegratedSecurity,
          sqlUsername: useIntegratedSecurity ? null : sqlUsername.trim(),
          sqlPassword: useIntegratedSecurity ? null : sqlPassword,
          trustServerCertificate,
        },
      });
      setDbTestResult(res);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در تست اتصال دیتابیس.");
    } finally {
      setTestingDb(false);
    }
  }

  async function handleApply(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setApplyResult(null);

    if (!serverInstance.trim() || !databaseName.trim()) {
      setError("اینستنس SQL Server و نام دیتابیس الزامی است.");
      return;
    }

    if (!status?.isInitialized) {
      if (!adminUsername.trim() || !adminFullName.trim() || adminPassword.length < 8) {
        setError("مشخصات کامل مدیر اصلی و رمز عبور حداقل ۸ کاراکتری الزامی است.");
        return;
      }
      if (!isValidIranianMobile(adminMobile)) {
        setError("شماره موبایل مدیر اصلی معتبر نیست (مثال: 09120000001).");
        return;
      }
    }

    const bPort = Number(backendPort);
    const fPort = Number(frontendPort);
    if (!Number.isInteger(bPort) || bPort < 1024 || bPort > 65535 || !Number.isInteger(fPort) || fPort < 1024 || fPort > 65535) {
      setError("پورت بک‌اند و فرانت‌اند باید بین ۱۰۲۴ تا ۶۵۵۳۵ باشد.");
      return;
    }

    setApplying(true);
    try {
      const res = await apiFetch<ApplySetupResponse>("/api/v1/setup/apply", {
        method: "POST",
        token,
        baseUrlOverride: backendTargetUrl,
        body: {
          serverInstance: serverInstance.trim(),
          databaseName: databaseName.trim(),
          useIntegratedSecurity,
          sqlUsername: useIntegratedSecurity ? null : sqlUsername.trim(),
          sqlPassword: useIntegratedSecurity ? null : sqlPassword,
          trustServerCertificate,
          customDatabaseDirectory: customDatabaseDirectory.trim() || null,
          backendHost: backendHost.trim() || "localhost",
          backendPort: bPort,
          frontendHost: frontendHost.trim() || "localhost",
          frontendPort: fPort,
          jwtSigningKey: jwtSigningKey.trim() || null,
          otpPepper: otpPepper.trim() || null,
          adminUsername: adminUsername.trim(),
          adminFullName: adminFullName.trim(),
          adminEmail: adminEmail.trim(),
          adminMobile: adminMobile.trim(),
          adminPassword: adminPassword || null,
          includeDemoData,
        },
      });

      const nextApiUrl = res.backendUrl;
      setRuntimeApiBaseUrl(nextApiUrl);

      let authToken = token;
      if (!authToken && adminUsername.trim() && adminPassword) {
        try {
          const loginRes = await apiFetch<{ accessToken?: string }>("/api/v1/auth/login", {
            method: "POST",
            baseUrlOverride: backendTargetUrl,
            body: { username: adminUsername.trim(), password: adminPassword },
          });
          if (loginRes.accessToken) authToken = loginRes.accessToken;
        } catch {
          // ignore if admin already existed with a different password
        }
      }

      const rcSaveRes = await fetch("/api/runtime-config", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          apiBaseUrl: nextApiUrl,
          frontendHost: frontendHost.trim() || "localhost",
          frontendPort: fPort,
          token: authToken,
        }),
      });
      if (!rcSaveRes.ok) {
        const rcErr = (await rcSaveRes.json().catch(() => ({}))) as { message?: string };
        throw new Error(rcErr.message ?? "تنظیمات بک‌اند ذخیره شد اما ذخیره تنظیمات فرانت‌اند در .env.local ناموفق بود.");
      }

      setApplyResult(res);
      setBackendTargetUrl(nextApiUrl);
      await loadInitial(backendTargetUrl);
    } catch (err) {
      setError(err instanceof ApiClientError ? err.message : "خطا در اعمال تنظیمات راه‌اندازی.");
    } finally {
      setApplying(false);
    }
  }

  const normalizedCustomDir = customDatabaseDirectory.trim().replace(/[\\/]+$/, "");
  const cleanDbName = databaseName.trim() || "HamyarGhasstDb";

  return (
    <main className="min-h-screen bg-slate-100 px-4 py-8 sm:px-6 lg:px-8">
      <div className="mx-auto max-w-4xl space-y-6">
        {/* Header */}
        <div className="flex flex-col justify-between gap-4 rounded-2xl border border-slate-200 bg-white p-6 shadow-sm sm:flex-row sm:items-center">
          <div>
            <h1 className="text-2xl font-extrabold text-brand-900">راه‌اندازی گرافیکی و پیکربندی همیارقسط</h1>
            <p className="mt-1 text-sm text-slate-600">
              تنظیم اینستنس و مسیر دیتابیس SQL Server، IP و پورت بک‌اند/فرانت‌اند و ساخت مدیر اصلی سامانه
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            {user && (
              <Link
                href="/"
                className="rounded-xl bg-brand-600 px-4 py-2 text-sm font-semibold text-white hover:bg-brand-700"
              >
                ورود به داشبورد
              </Link>
            )}
            <Link
              href="/login"
              className="rounded-xl border border-slate-300 px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50"
            >
              صفحه ورود
            </Link>
          </div>
        </div>

        {/* Visual Stepper */}
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
          {[
            { num: "۱", title: "اتصال به API" },
            { num: "۲", title: "مسیر و اینستنس دیتابیس" },
            { num: "۳", title: "IP و پورت شبکه" },
            { num: "۴", title: "مدیر اصلی و راه‌اندازی" },
          ].map((step) => (
            <div key={step.num} className="flex items-center gap-2 rounded-xl border border-slate-200 bg-white px-3 py-2.5 text-xs font-bold text-slate-800 shadow-sm">
              <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-brand-600 text-white">
                {step.num}
              </span>
              <span>{step.title}</span>
            </div>
          ))}
        </div>

        {/* Backend endpoint probe */}
        <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
          <h2 className="text-base font-bold text-slate-900">۱. آدرس فعلی سرویس Backend API</h2>
          <div className="mt-3 flex flex-col gap-3 sm:flex-row">
            <input
              type="url"
              dir="ltr"
              value={backendTargetUrl}
              onChange={(e) => setBackendTargetUrl(e.target.value)}
              aria-label="آدرس Backend API"
              className="flex-1 rounded-xl border border-slate-300 px-3.5 py-2 text-sm font-mono"
            />
            <button
              type="button"
              onClick={() => {
                setRuntimeApiBaseUrl(backendTargetUrl);
                loadInitial(backendTargetUrl);
              }}
              className="rounded-xl bg-slate-800 px-4 py-2 text-sm font-semibold text-white hover:bg-slate-900"
            >
              بررسی اتصال به API
            </button>
          </div>

          {loadingStatus ? (
            <div className="mt-4">
              <LoadingState message="در حال بررسی وضعیت فعلی سرور..." />
            </div>
          ) : (
            status && (
              <div className="mt-4 space-y-2">
                <div className="flex flex-wrap gap-2 text-xs">
                  <StatusBadge
                    label={status.isDatabaseConfigured ? "رشته اتصال تنظیم شده" : "دیتابیس تنظیم نشده"}
                    tone={status.isDatabaseConfigured ? "info" : "warning"}
                  />
                  <StatusBadge
                    label={status.canConnectDatabase ? "اتصال SQL Server برقرار" : "عدم اتصال به دیتابیس"}
                    tone={status.canConnectDatabase ? "success" : "danger"}
                  />
                  <StatusBadge
                    label={status.isInitialized ? "مدیر اصلی ایجاد شده (حالت محافظت‌شده)" : "آماده راه‌اندازی اولیه"}
                    tone={status.isInitialized ? "success" : "warning"}
                  />
                </div>
                {status.currentServer && (
                  <p className="text-xs text-slate-600">
                    پیکربندی فعال فعلی: <span className="font-mono font-semibold" dir="ltr">{status.currentServer} / {status.currentDatabase}</span> — API: <span className="font-mono font-semibold" dir="ltr">{status.currentBackendUrl}</span>
                  </p>
                )}
              </div>
            )
          )}
        </section>

        {error && <ErrorAlert message={error} />}
        {infoMsg && <SuccessBanner message={infoMsg} onDismiss={() => setInfoMsg(null)} />}

        {/* Inline SystemAdmin unlock form when already initialized */}
        {isLockedForAnon && (
          <section className="rounded-2xl border-2 border-amber-300 bg-amber-50 p-5 text-amber-950 shadow-sm">
            <h2 className="text-base font-extrabold">باز کردن قفل تنظیمات (ورود مدیر اصلی سامانه)</h2>
            <p className="mt-1 text-xs">
              این سامانه قبلاً راه‌اندازی شده است. برای تغییر مسیر دیتابیس، اینستنس یا پورت‌ها، رمز مدیر اصلی (<code className="font-mono">SystemAdmin</code>) را همین‌جا وارد کنید:
            </p>
            <form onSubmit={handleUnlockAdmin} className="mt-3 flex flex-col gap-3 sm:flex-row sm:items-end">
              <div className="flex-1">
                <label htmlFor="unlockUser" className="mb-1 block text-xs font-semibold">نام کاربری مدیر</label>
                <input
                  id="unlockUser"
                  dir="ltr"
                  value={unlockUsername}
                  onChange={(e) => setUnlockUsername(e.target.value)}
                  className="w-full rounded-xl border border-amber-300 bg-white px-3 py-2 text-sm font-mono"
                />
              </div>
              <div className="flex-1">
                <label htmlFor="unlockPass" className="mb-1 block text-xs font-semibold">رمز عبور مدیر اصلی</label>
                <input
                  id="unlockPass"
                  type="password"
                  value={unlockPassword}
                  onChange={(e) => setUnlockPassword(e.target.value)}
                  className="w-full rounded-xl border border-amber-300 bg-white px-3 py-2 text-sm"
                />
              </div>
              <button
                type="submit"
                disabled={unlocking}
                className="rounded-xl bg-amber-800 px-5 py-2 text-sm font-bold text-white hover:bg-amber-900 disabled:opacity-60"
              >
                {unlocking ? "در حال بررسی..." : "تأیید و باز کردن قفل"}
              </button>
            </form>
          </section>
        )}

        {applyResult && (
          <section className="space-y-3 rounded-2xl border-2 border-emerald-400 bg-emerald-50 p-5 text-emerald-950">
            <h2 className="text-lg font-extrabold">{applyResult.message}</h2>
            <div className="space-y-1 text-sm">
              <p>پایگاه داده: <span className="font-mono font-bold" dir="ltr">{applyResult.connectionSummary}</span></p>
              <p>آدرس بک‌اند تنظیم‌شده: <span className="font-mono font-bold" dir="ltr">{applyResult.backendUrl}</span></p>
              <p>آدرس فرانت‌اند تنظیم‌شده: <span className="font-mono font-bold" dir="ltr">{applyResult.frontendUrl}</span></p>
              <p className="text-xs text-emerald-800">
                فایل‌های محلی <code className="font-mono">appsettings.Local.json</code> و <code className="font-mono">frontend/.env.local</code> ذخیره شدند.
                اگر IP یا پورت‌ها را تغییر داده‌اید، سرویس‌ها را با <code className="font-mono">.\scripts\run-api.ps1</code> و <code className="font-mono">.\scripts\run-frontend.ps1</code> مجدداً اجرا کنید.
              </p>
            </div>
            <Link
              href="/login"
              className="inline-block rounded-xl bg-emerald-700 px-5 py-2 text-sm font-bold text-white hover:bg-emerald-800"
            >
              رفتن به صفحه ورود
            </Link>
          </section>
        )}

        <form onSubmit={handleApply} className="space-y-6">
          {/* Section 2: SQL Server */}
          <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
            <h2 className="text-base font-bold text-slate-900">۲. تنظیمات اینستنس و مسیر پایگاه داده (SQL Server)</h2>
            <div className="mt-3 flex flex-wrap gap-2">
              <span className="self-center text-xs text-slate-500">اینستنس‌های رایج:</span>
              {INSTANCE_PRESETS.map((preset) => (
                <button
                  key={preset}
                  type="button"
                  onClick={() => setServerInstance(preset)}
                  dir="ltr"
                  className={`rounded-lg border px-2.5 py-1 font-mono text-xs transition ${
                    serverInstance === preset
                      ? "border-brand-600 bg-brand-50 font-bold text-brand-800"
                      : "border-slate-300 text-slate-700 hover:bg-slate-50"
                  }`}
                >
                  {preset}
                </button>
              ))}
            </div>

            <div className="mt-4 grid grid-cols-1 gap-4 sm:grid-cols-2">
              <div>
                <label htmlFor="serverInstance" className="mb-1 block text-xs font-semibold text-slate-700">
                  نام اینستنس یا سرور SQL Server
                </label>
                <input
                  id="serverInstance"
                  dir="ltr"
                  value={serverInstance}
                  onChange={(e) => setServerInstance(e.target.value)}
                  placeholder=".\MILAD یا localhost,1433"
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                  required
                />
              </div>
              <div>
                <label htmlFor="databaseName" className="mb-1 block text-xs font-semibold text-slate-700">
                  نام دیتابیس
                </label>
                <input
                  id="databaseName"
                  dir="ltr"
                  value={databaseName}
                  onChange={(e) => setDatabaseName(e.target.value)}
                  placeholder="HamyarGhasstDb"
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                  required
                />
              </div>

              <div className="sm:col-span-2">
                <label htmlFor="customDbDir" className="mb-1 block text-xs font-semibold text-slate-700">
                  مسیر دلخواه پوشه فایل‌های دیتابیس MDF/LDF (اختیاری — برای دیتابیس جدید)
                </label>
                <input
                  id="customDbDir"
                  dir="ltr"
                  value={customDatabaseDirectory}
                  onChange={(e) => setCustomDatabaseDirectory(e.target.value)}
                  placeholder="مثلاً C:\SqlData\HamyarGhasst (در صورت خالی بودن از مسیر پیش‌فرض SQL Server استفاده می‌شود)"
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                />
                {normalizedCustomDir && (
                  <div className="mt-2 rounded-xl bg-slate-50 p-2.5 font-mono text-xs text-slate-600" dir="ltr">
                    <div>Data: {normalizedCustomDir}\{cleanDbName}.mdf</div>
                    <div>Log: {normalizedCustomDir}\{cleanDbName}_log.ldf</div>
                  </div>
                )}
              </div>

              <div className="flex flex-wrap items-center gap-6 sm:col-span-2">
                <label className="flex items-center gap-2 text-sm font-medium text-slate-800">
                  <input
                    type="checkbox"
                    checked={useIntegratedSecurity}
                    onChange={(e) => setUseIntegratedSecurity(e.target.checked)}
                    className="h-4 w-4 rounded border-slate-300"
                  />
                  احراز هویت ویندوزی (Windows Integrated Security)
                </label>
                <label className="flex items-center gap-2 text-sm font-medium text-slate-800">
                  <input
                    type="checkbox"
                    checked={trustServerCertificate}
                    onChange={(e) => setTrustServerCertificate(e.target.checked)}
                    className="h-4 w-4 rounded border-slate-300"
                  />
                  TrustServerCertificate
                </label>
              </div>

              {!useIntegratedSecurity && (
                <>
                  <div>
                    <label htmlFor="sqlUser" className="mb-1 block text-xs font-semibold text-slate-700">نام کاربری SQL</label>
                    <input
                      id="sqlUser"
                      dir="ltr"
                      value={sqlUsername}
                      onChange={(e) => setSqlUsername(e.target.value)}
                      className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                    />
                  </div>
                  <div>
                    <label htmlFor="sqlPass" className="mb-1 block text-xs font-semibold text-slate-700">رمز عبور SQL</label>
                    <input
                      id="sqlPass"
                      type="password"
                      dir="ltr"
                      value={sqlPassword}
                      onChange={(e) => setSqlPassword(e.target.value)}
                      className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                    />
                  </div>
                </>
              )}
            </div>

            <div className="mt-4 flex flex-wrap items-center gap-3">
              <button
                type="button"
                disabled={testingDb || isLockedForAnon}
                onClick={handleTestDb}
                className="rounded-xl border border-brand-600 px-4 py-2 text-sm font-semibold text-brand-700 hover:bg-brand-50 disabled:opacity-50"
              >
                {testingDb ? "در حال تست اتصال..." : "تست اتصال SQL Server"}
              </button>
              {dbTestResult && (
                <span className={`text-xs font-semibold ${dbTestResult.success ? "text-emerald-700" : "text-rose-700"}`}>
                  {dbTestResult.message} {dbTestResult.serverVersion ? `(نسخه: ${dbTestResult.serverVersion})` : ""}
                </span>
              )}
            </div>
          </section>

          {/* Section 3: Network & Ports */}
          <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
            <h2 className="text-base font-bold text-slate-900">۳. تنظیمات IP و پورت‌های بک‌اند و فرانت‌اند</h2>
            <div className="mt-3 flex flex-wrap gap-2">
              <span className="self-center text-xs text-slate-500">تنظیم سریع IP هر دو سرویس:</span>
              {HOST_PRESETS.map((hp) => (
                <button
                  key={hp.value}
                  type="button"
                  onClick={() => {
                    setBackendHost(hp.value);
                    setFrontendHost(hp.value);
                  }}
                  className="rounded-lg border border-slate-300 px-2.5 py-1 text-xs text-slate-700 hover:bg-slate-50"
                >
                  {hp.label}
                </button>
              ))}
            </div>

            <div className="mt-4 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <div>
                <label htmlFor="beHost" className="mb-1 block text-xs font-semibold text-slate-700">IP / Host بک‌اند</label>
                <input
                  id="beHost"
                  dir="ltr"
                  value={backendHost}
                  onChange={(e) => setBackendHost(e.target.value)}
                  placeholder="localhost یا 0.0.0.0"
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                />
              </div>
              <div>
                <label htmlFor="bePort" className="mb-1 block text-xs font-semibold text-slate-700">پورت بک‌اند</label>
                <input
                  id="bePort"
                  type="number"
                  min={1024}
                  max={65535}
                  dir="ltr"
                  value={backendPort}
                  onChange={(e) => setBackendPort(e.target.value)}
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                />
              </div>
              <div>
                <label htmlFor="feHost" className="mb-1 block text-xs font-semibold text-slate-700">IP / Host فرانت‌اند</label>
                <input
                  id="feHost"
                  dir="ltr"
                  value={frontendHost}
                  onChange={(e) => setFrontendHost(e.target.value)}
                  placeholder="localhost یا 0.0.0.0"
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                />
              </div>
              <div>
                <label htmlFor="fePort" className="mb-1 block text-xs font-semibold text-slate-700">پورت فرانت‌اند</label>
                <input
                  id="fePort"
                  type="number"
                  min={1024}
                  max={65535}
                  dir="ltr"
                  value={frontendPort}
                  onChange={(e) => setFrontendPort(e.target.value)}
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                />
              </div>
            </div>

            <div className="mt-4 grid grid-cols-1 gap-4 border-t border-slate-100 pt-4 sm:grid-cols-2">
              <div>
                <label htmlFor="jwtKey" className="mb-1 block text-xs font-semibold text-slate-700">
                  کلید امضای JWT (اختیاری — در صورت خالی بودن خودکار تولید می‌شود)
                </label>
                <input
                  id="jwtKey"
                  dir="ltr"
                  value={jwtSigningKey}
                  onChange={(e) => setJwtSigningKey(e.target.value)}
                  placeholder="حداقل ۳۲ کاراکتر"
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                />
              </div>
              <div>
                <label htmlFor="otpPep" className="mb-1 block text-xs font-semibold text-slate-700">
                  Otp Pepper (اختیاری — در صورت خالی بودن خودکار تولید می‌شود)
                </label>
                <input
                  id="otpPep"
                  dir="ltr"
                  value={otpPepper}
                  onChange={(e) => setOtpPepper(e.target.value)}
                  className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                />
              </div>
              <div className="sm:col-span-2">
                <button
                  type="button"
                  onClick={() => {
                    setJwtSigningKey(generateRandomString(48));
                    setOtpPepper(generateRandomString(32));
                  }}
                  className="rounded-xl border border-slate-300 px-3.5 py-1.5 text-xs font-semibold text-slate-700 hover:bg-slate-50"
                >
                  تولید خودکار کلیدهای امن تصادفی
                </button>
              </div>
            </div>
          </section>

          {/* Section 4: Primary Admin & Seed */}
          <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
            <h2 className="text-base font-bold text-slate-900">۴. تنظیم مدیر اصلی سامانه و داده‌های اولیه</h2>
            {status?.isInitialized ? (
              <SuccessBanner message="کاربر مدیر اصلی (SystemAdmin) قبلاً در این پایگاه داده ایجاد شده است." />
            ) : (
              <div className="mt-4 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3">
                <div>
                  <label htmlFor="admUser" className="mb-1 block text-xs font-semibold text-slate-700">نام کاربری مدیر اصلی</label>
                  <input
                    id="admUser"
                    dir="ltr"
                    value={adminUsername}
                    onChange={(e) => setAdminUsername(e.target.value)}
                    className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                    required
                  />
                </div>
                <div>
                  <label htmlFor="admName" className="mb-1 block text-xs font-semibold text-slate-700">نام و نام خانوادگی</label>
                  <input
                    id="admName"
                    value={adminFullName}
                    onChange={(e) => setAdminFullName(e.target.value)}
                    className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm"
                    required
                  />
                </div>
                <div>
                  <label htmlFor="admEmail" className="mb-1 block text-xs font-semibold text-slate-700">ایمیل</label>
                  <input
                    id="admEmail"
                    type="email"
                    dir="ltr"
                    value={adminEmail}
                    onChange={(e) => setAdminEmail(e.target.value)}
                    className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                  />
                </div>
                <div>
                  <label htmlFor="admMob" className="mb-1 block text-xs font-semibold text-slate-700">موبایل</label>
                  <input
                    id="admMob"
                    dir="ltr"
                    value={adminMobile}
                    onChange={(e) => setAdminMobile(e.target.value)}
                    className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm font-mono"
                    required
                  />
                </div>
                <div className="sm:col-span-2">
                  <label htmlFor="admPass" className="mb-1 block text-xs font-semibold text-slate-700">رمز عبور مدیر اصلی (حداقل ۸ کاراکتر)</label>
                  <input
                    id="admPass"
                    type="password"
                    value={adminPassword}
                    onChange={(e) => setAdminPassword(e.target.value)}
                    className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm"
                    required
                  />
                </div>
              </div>
            )}

            <label className="mt-4 flex items-center gap-2 text-sm font-medium text-slate-800">
              <input
                type="checkbox"
                checked={includeDemoData}
                onChange={(e) => setIncludeDemoData(e.target.checked)}
                className="h-4 w-4 rounded border-slate-300"
              />
              ایجاد داده‌های آزمایشی (سازمان‌ها، فروشگاه‌ها، کارکنان، سفارش نمونه و کاربران تست)
            </label>
          </section>

          <button
            type="submit"
            disabled={applying || isLockedForAnon}
            className="w-full rounded-2xl bg-brand-600 px-6 py-3.5 text-base font-extrabold text-white shadow-sm hover:bg-brand-700 disabled:opacity-50"
          >
            {applying ? "در حال ساخت دیتابیس، اجرای Migration و ذخیره تنظیمات..." : "ذخیره تنظیمات، اجرای Migration و راه‌اندازی سامانه"}
          </button>
        </form>
      </div>
    </main>
  );
}
