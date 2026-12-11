const API_BASE = process.env.NEXT_PUBLIC_API_BASE_URL ?? "http://localhost:5145";

export class ApiClientError extends Error {
  code: string;
  status: number;
  correlationId?: string;

  constructor(code: string, message: string, status: number, correlationId?: string) {
    super(message);
    this.code = code;
    this.status = status;
    this.correlationId = correlationId;
  }
}

export async function apiFetch<T>(
  path: string,
  options: {
    method?: "GET" | "POST" | "PUT" | "DELETE";
    token?: string | null;
    body?: unknown;
  } = {}
): Promise<T> {
  const headers: Record<string, string> = {
    "Content-Type": "application/json",
  };
  if (options.token) {
    headers["Authorization"] = `Bearer ${options.token}`;
  }

  const res = await fetch(`${API_BASE}${path}`, {
    method: options.method ?? "GET",
    headers,
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
    cache: "no-store",
  });

  if (!res.ok) {
    let errBody: { error?: string; message?: string; correlationId?: string } = {};
    try {
      errBody = await res.json();
    } catch {
      // ignore non-json error response
    }
    throw new ApiClientError(
      errBody.error ?? "HTTP_ERROR",
      errBody.message ?? `خطای سرور (${res.status})`,
      res.status,
      errBody.correlationId
    );
  }

  return (await res.json()) as T;
}

export async function downloadProtectedFile(path: string, token: string, filename: string): Promise<void> {
  const res = await fetch(`${API_BASE}${path}`, {
    method: "GET",
    headers: {
      Authorization: `Bearer ${token}`,
    },
  });

  if (!res.ok) {
    let errBody: { error?: string; message?: string } = {};
    try {
      errBody = await res.json();
    } catch {
      // ignore
    }
    throw new ApiClientError(
      errBody.error ?? "DOWNLOAD_ERROR",
      errBody.message ?? "دریافت فایل با خطا مواجه شد.",
      res.status
    );
  }

  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}
