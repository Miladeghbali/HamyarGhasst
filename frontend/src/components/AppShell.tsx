"use client";

import React, { useEffect, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { apiFetch } from "@/lib/api";
import { useAuth } from "@/lib/auth-context";
import { ROLE_LABELS } from "@/lib/format";
import type { SetupStatusDto, UserRole } from "@/lib/types";
import { LoadingState } from "./StateViews";

interface NavItem {
  href: string;
  label: string;
  roles: UserRole[];
}

const NAV_ITEMS: NavItem[] = [
  {
    href: "/",
    label: "داشبورد نمای کلی",
    roles: ["SystemAdmin", "OrganizationAdmin", "OrganizationFinance", "Merchant", "Employee"],
  },
  {
    href: "/organizations",
    label: "سازمان، واحدها و کارکنان",
    roles: ["SystemAdmin", "OrganizationAdmin", "OrganizationFinance"],
  },
  {
    href: "/installments",
    label: "اقساط و کسر از حقوق",
    roles: ["SystemAdmin", "OrganizationAdmin", "OrganizationFinance"],
  },
  {
    href: "/merchant",
    label: "فروش و تسویه فروشگاه",
    roles: ["SystemAdmin", "Merchant"],
  },
  {
    href: "/employee",
    label: "اعتبار و اقساط من",
    roles: ["Employee"],
  },
  {
    href: "/api-keys",
    label: "مدیریت کلیدهای API",
    roles: ["SystemAdmin", "OrganizationAdmin", "Merchant"],
  },
  {
    href: "/users",
    label: "مدیریت کاربران و کارمندان",
    roles: ["SystemAdmin", "OrganizationAdmin", "Merchant"],
  },
  {
    href: "/setup",
    label: "تنظیمات دیتابیس و شبکه",
    roles: ["SystemAdmin"],
  },
];

export function AppShell({ title, children }: { title: string; children: React.ReactNode }) {
  const { user, ready, logout } = useAuth();
  const pathname = usePathname();
  const router = useRouter();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  useEffect(() => {
    if (!ready || user) return;

    let cancelled = false;
    apiFetch<SetupStatusDto>("/api/v1/setup/status")
      .then((st) => {
        if (cancelled) return;
        router.replace(st.isInitialized ? "/login" : "/setup");
      })
      .catch(() => {
        if (!cancelled) router.replace("/setup");
      });

    return () => {
      cancelled = true;
    };
  }, [ready, user, router]);

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") setMobileMenuOpen(false);
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, []);

  if (!ready || !user) {
    return (
      <main className="mx-auto max-w-md p-6 pt-20">
        <LoadingState message="در حال بررسی نشست کاربری..." />
      </main>
    );
  }

  const allowedNav = NAV_ITEMS.filter((item) => item.roles.includes(user.role));

  return (
    <div className="min-h-screen bg-slate-50 lg:flex">
      {/* Mobile Header */}
      <header className="sticky top-0 z-30 flex items-center justify-between border-b border-slate-200 bg-white px-4 py-3 lg:hidden">
        <button
          type="button"
          onClick={() => setMobileMenuOpen(true)}
          aria-label="باز کردن منوی ناوبری"
          className="rounded-lg border border-slate-300 px-3 py-1.5 text-sm font-semibold text-slate-700 hover:bg-slate-100"
        >
          منو
        </button>
        <span className="text-base font-bold text-brand-900">همیارقسط</span>
        <button
          type="button"
          onClick={() => {
            logout();
            router.push("/login");
          }}
          className="rounded-lg px-2.5 py-1.5 text-xs font-semibold text-rose-700 hover:bg-rose-50"
        >
          خروج
        </button>
      </header>

      {/* Mobile Drawer Backdrop */}
      {mobileMenuOpen && (
        <div
          className="fixed inset-0 z-40 bg-slate-900/40 lg:hidden"
          onClick={() => setMobileMenuOpen(false)}
          aria-hidden="true"
        />
      )}

      {/* Sidebar */}
      <aside
        aria-label="منوی اصلی"
        className={`fixed inset-y-0 right-0 z-50 flex w-72 flex-col border-l border-slate-200 bg-white transition-transform duration-200 lg:static lg:translate-x-0 ${
          mobileMenuOpen ? "translate-x-0" : "translate-x-full"
        }`}
      >
        <div className="flex items-center justify-between border-b border-slate-200 px-5 py-4">
          <div>
            <h2 className="text-lg font-extrabold text-brand-900">همیارقسط</h2>
            <p className="text-xs text-slate-500">خرید اقساطی سازمانی</p>
          </div>
          <button
            type="button"
            onClick={() => setMobileMenuOpen(false)}
            aria-label="بستن منو"
            className="rounded-lg p-1.5 text-slate-500 hover:bg-slate-100 lg:hidden"
          >
            ✕
          </button>
        </div>

        <div className="border-b border-slate-100 bg-slate-50/70 px-5 py-3">
          <p className="text-sm font-bold text-slate-900">{user.fullName}</p>
          <p className="mt-0.5 text-xs font-medium text-brand-700">{ROLE_LABELS[user.role]}</p>
          {user.organizationName && <p className="mt-0.5 text-xs text-slate-500">{user.organizationName}</p>}
          {user.merchantName && <p className="mt-0.5 text-xs text-slate-500">{user.merchantName}</p>}
        </div>

        <nav className="flex-1 space-y-1 p-3">
          {allowedNav.map((item) => {
            const active = pathname === item.href;
            return (
              <Link
                key={item.href}
                href={item.href}
                onClick={() => setMobileMenuOpen(false)}
                className={`block rounded-xl px-3.5 py-2.5 text-sm font-medium transition-colors ${
                  active
                    ? "bg-brand-600 text-white shadow-sm"
                    : "text-slate-700 hover:bg-slate-100 hover:text-slate-900"
                }`}
              >
                {item.label}
              </Link>
            );
          })}
        </nav>

        <div className="border-t border-slate-200 p-3">
          <button
            type="button"
            onClick={() => {
              logout();
              router.push("/login");
            }}
            className="w-full rounded-xl border border-rose-200 px-3 py-2 text-sm font-semibold text-rose-700 hover:bg-rose-50"
          >
            خروج از حساب کاربری
          </button>
        </div>
      </aside>

      {/* Main Content */}
      <div className="flex-1">
        <div className="mx-auto max-w-7xl px-4 py-6 sm:px-6 lg:px-8">
          <div className="mb-6 flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
            <h1 className="text-xl font-extrabold text-slate-900 sm:text-2xl">{title}</h1>
          </div>
          {children}
        </div>
      </div>
    </div>
  );
}
