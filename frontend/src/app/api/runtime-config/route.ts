import { NextRequest, NextResponse } from "next/server";
import fs from "node:fs/promises";
import path from "node:path";

const ENV_LOCAL_PATH = path.join(process.cwd(), ".env.local");

function parseEnvFile(raw: string): Record<string, string> {
  const map: Record<string, string> = {};
  for (const line of raw.split(/\r?\n/)) {
    const trimmed = line.trim();
    if (!trimmed || trimmed.startsWith("#")) continue;
    const eq = trimmed.indexOf("=");
    if (eq > 0) {
      map[trimmed.slice(0, eq).trim()] = trimmed.slice(eq + 1).trim();
    }
  }
  return map;
}

export async function GET() {
  let apiBaseUrl = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5145";
  let frontendHost = process.env.FRONTEND_HOST ?? "localhost";
  let frontendPort = Number(process.env.FRONTEND_PORT ?? "3000");

  try {
    const raw = await fs.readFile(ENV_LOCAL_PATH, "utf8");
    const parsed = parseEnvFile(raw);
    if (parsed.NEXT_PUBLIC_API_BASE_URL) apiBaseUrl = parsed.NEXT_PUBLIC_API_BASE_URL;
    if (parsed.FRONTEND_HOST) frontendHost = parsed.FRONTEND_HOST;
    if (parsed.FRONTEND_PORT) frontendPort = Number(parsed.FRONTEND_PORT) || 3000;
  } catch {
    // .env.local may not exist yet on first launch
  }

  return NextResponse.json({ apiBaseUrl, frontendHost, frontendPort });
}

export async function POST(req: NextRequest) {
  try {
    const body = (await req.json()) as {
      apiBaseUrl?: string;
      frontendHost?: string;
      frontendPort?: number;
      token?: string | null;
    };

    const apiBaseUrl = (body.apiBaseUrl ?? "").trim().replace(/\/+$/, "");
    const frontendHost = (body.frontendHost ?? "localhost").trim();
    const frontendPort = Number(body.frontendPort ?? 3000);

    if (!/^https?:\/\/[^\s]+$/i.test(apiBaseUrl)) {
      return NextResponse.json({ message: "آدرس Backend API نامعتبر است." }, { status: 400 });
    }
    if (!/^[A-Za-z0-9.\-:]+$/.test(frontendHost)) {
      return NextResponse.json({ message: "نام میزبان یا IP فرانت‌اند نامعتبر است." }, { status: 400 });
    }
    if (!Number.isInteger(frontendPort) || frontendPort < 1024 || frontendPort > 65535) {
      return NextResponse.json({ message: "پورت فرانت‌اند باید بین ۱۰۲۴ تا ۶۵۵۳۵ باشد." }, { status: 400 });
    }

    // Security check: if backend already has a SystemAdmin, require valid SystemAdmin JWT
    try {
      const statusRes = await fetch(`${apiBaseUrl}/api/v1/setup/status`, { cache: "no-store" });
      if (statusRes.ok) {
        const status = (await statusRes.json()) as { isInitialized?: boolean };
        if (status.isInitialized) {
          if (!body.token) {
            return NextResponse.json({ message: "برای تغییر تنظیمات پس از راه‌اندازی، ورود مدیر اصلی الزامی است." }, { status: 403 });
          }
          const meRes = await fetch(`${apiBaseUrl}/api/v1/auth/me`, {
            headers: { Authorization: `Bearer ${body.token}` },
            cache: "no-store",
          });
          if (!meRes.ok) {
            return NextResponse.json({ message: "نشست مدیر اصلی معتبر نیست." }, { status: 403 });
          }
          const me = (await meRes.json()) as { role?: string };
          if (me.role !== "SystemAdmin") {
            return NextResponse.json({ message: "فقط مدیر اصلی سامانه مجاز به تغییر تنظیمات است." }, { status: 403 });
          }
        }
      }
    } catch {
      // Allow writing local runtime config when backend is being reconfigured/restarted
    }

    const content = [
      `NEXT_PUBLIC_API_BASE_URL=${apiBaseUrl}`,
      `FRONTEND_HOST=${frontendHost}`,
      `FRONTEND_PORT=${frontendPort}`,
      "",
    ].join("\n");

    await fs.writeFile(ENV_LOCAL_PATH, content, "utf8");
    return NextResponse.json({ saved: true, apiBaseUrl, frontendHost, frontendPort });
  } catch (err) {
    const message = err instanceof Error ? err.message : "خطا در ذخیره تنظیمات فرانت‌اند.";
    return NextResponse.json({ message }, { status: 500 });
  }
}
