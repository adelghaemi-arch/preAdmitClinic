/*
 File: frontend/my/src/lib/api/http.ts
 Description: کلاینت HTTP با Bearer برای Nabz.Api؛ بدون وابستگی به mock
 Parent Dependencies: session-token
 */

const TOKEN_KEY = "nabz_api_token";
const SESSION_ID_KEY = "nabz_api_session_id";
const ROLES_KEY = "nabz_api_roles";

export function getApiBaseUrl(): string {
  const raw = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.trim();
  return (raw && raw.length > 0 ? raw : "http://localhost:5233").replace(/\/$/, "");
}

export function readApiToken(): string | null {
  if (typeof window === "undefined") return null;
  try {
    return window.localStorage.getItem(TOKEN_KEY);
  } catch {
    return null;
  }
}

export function readApiSessionId(): string | null {
  if (typeof window === "undefined") return null;
  try {
    return window.localStorage.getItem(SESSION_ID_KEY);
  } catch {
    return null;
  }
}

export function writeApiSession(token: string, sessionId: string, roles?: string[]): void {
  if (typeof window === "undefined") return;
  window.localStorage.setItem(TOKEN_KEY, token);
  window.localStorage.setItem(SESSION_ID_KEY, sessionId);
  if (roles) window.localStorage.setItem(ROLES_KEY, JSON.stringify(roles));
}

export function clearApiSession(): void {
  if (typeof window === "undefined") return;
  try {
    window.localStorage.removeItem(TOKEN_KEY);
    window.localStorage.removeItem(SESSION_ID_KEY);
    window.localStorage.removeItem(ROLES_KEY);
  } catch {
    /* ignore */
  }
}

export class ApiError extends Error {
  constructor(
    message: string,
    public status: number,
    public body?: unknown,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

export interface ApiFetchOptions extends Omit<RequestInit, "body"> {
  body?: unknown;
  auth?: boolean;
}

const SERVER_ERROR_FA = "مشکل موقت در سرور؛ دوباره تلاش کنید. اگر تکرار شد با پشتیبانی بگویید.";

/** آیا متن شبیه stack / exception خام است؟ */
export function looksLikeRawException(text: string): boolean {
  const t = text.trim();
  if (!t) return false;
  if (t.startsWith("<")) return true;
  if (/^System\.\w+Exception/i.test(t)) return true;
  if (/\bat\s+\S+\.\S+\(/.test(t)) return true;
  if (t.length > 280 && (t.includes("\n") || t.includes("Exception"))) return true;
  return false;
}

export function truncateUserMessage(text: string, max = 180): string {
  const t = text.trim().replace(/\s+/g, " ");
  if (t.length <= max) return t;
  return `${t.slice(0, max - 1)}…`;
}

/** پیام قابل‌فهم برای کاربر — نه فقط «خطای سرور (۵۰۰)» */
export function resolveApiErrorMessage(status: number, parsed: unknown): string {
  if (status === 429) {
    if (typeof parsed === "object" && parsed && "error" in parsed) {
      return truncateUserMessage(String((parsed as { error: unknown }).error));
    }
    return "درخواست‌های تکراری زیاد است؛ کمی بعد تلاش کنید.";
  }
  if (typeof parsed === "object" && parsed) {
    const o = parsed as Record<string, unknown>;
    const candidates = [o.error, o.detail, status < 500 ? o.title : null, o.message];
    for (const c of candidates) {
      if (typeof c !== "string" || !c.trim()) continue;
      if (status >= 500 && looksLikeRawException(c)) continue;
      if (looksLikeRawException(c)) continue;
      return truncateUserMessage(c);
    }
  }
  if (typeof parsed === "string" && parsed.trim() && !looksLikeRawException(parsed)) {
    return truncateUserMessage(parsed);
  }
  if (status === 400) return "درخواست نامعتبر است؛ موارد اجباری را بررسی کنید.";
  if (status === 403) return "اجازهٔ این کار را ندارید.";
  if (status === 404) return "مورد درخواستی یافت نشد.";
  if (status >= 500) return SERVER_ERROR_FA;
  return `خطا در ارتباط با سرور (${status}).`;
}

export async function apiFetch<T = unknown>(path: string, options: ApiFetchOptions = {}): Promise<T> {
  const { body, auth = true, headers: initHeaders, ...rest } = options;
  const headers = new Headers(initHeaders);
  if (body !== undefined && !(body instanceof FormData) && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }
  if (auth) {
    const token = readApiToken();
    if (token) headers.set("Authorization", `Bearer ${token}`);
  }

  const res = await fetch(`${getApiBaseUrl()}${path.startsWith("/") ? path : `/${path}`}`, {
    ...rest,
    headers,
    body: body === undefined ? undefined : body instanceof FormData ? body : JSON.stringify(body),
  });

  if (res.status === 401 && auth) {
    clearApiSession();
  }

  const text = await res.text();
  let parsed: unknown = null;
  if (text) {
    try {
      parsed = JSON.parse(text) as unknown;
    } catch {
      parsed = text;
    }
  }

  if (!res.ok) {
    // ۴۲۹: بدون retry خودکار — حلقهٔ خودزنی با گارد سرور نساز
    const errMsg = resolveApiErrorMessage(res.status, parsed);
    throw new ApiError(errMsg, res.status, parsed);
  }

  return parsed as T;
}
