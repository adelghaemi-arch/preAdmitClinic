/*
 File: frontend/my/src/lib/ui-prefs.ts
 Description: مقیاس فونت UI — بازهٔ پیوسته ۹۰٪…۲۰۰٪، اعمال روی محتوای اصلی (نه هدر)
 Parent Dependencies: persian.toFaDigits
 */

import { toFaDigits } from "@/lib/persian";

/** حداقل / حداکثر مقیاس (۹۰٪ … ۲۰۰٪) */
export const UI_FONT_SCALE_MIN = 0.9;
export const UI_FONT_SCALE_MAX = 2.0;
/** گام اسلایدر / دکمه‌ها */
export const UI_FONT_SCALE_STEP = 0.05;

const CACHE_PREFIX = "nabz_ui_font_scale:";

function cacheKey(userId: string): string {
  return `${CACHE_PREFIX}${userId}`;
}

/** گرد کردن به نزدیک‌ترین گام و محدود به بازه */
export function clampFontScale(raw: number | null | undefined): number {
  const n = typeof raw === "number" && Number.isFinite(raw) ? raw : 1;
  const stepped = Math.round(n / UI_FONT_SCALE_STEP) * UI_FONT_SCALE_STEP;
  const clamped = Math.min(UI_FONT_SCALE_MAX, Math.max(UI_FONT_SCALE_MIN, stepped));
  return Math.round(clamped * 100) / 100;
}

export function nextFontScale(current: number, direction: 1 | -1): number {
  return clampFontScale(current + direction * UI_FONT_SCALE_STEP * 2);
}

export function fontScalePercentLabel(scale: number): string {
  return `${toFaDigits(Math.round(clampFontScale(scale) * 100))}٪`;
}

/** فقط متغیر CSS — font-size روی main اعمال می‌شود تا هدر نپرد */
export function applyUiFontScale(scale: number): number {
  const next = clampFontScale(scale);
  if (typeof document !== "undefined") {
    document.documentElement.style.setProperty("--nabz-ui-scale", String(next));
    document.documentElement.dataset.uiScale = String(next);
  }
  return next;
}

export function readCachedFontScale(userId: string | null | undefined): number | null {
  if (!userId || typeof window === "undefined") return null;
  try {
    const raw = window.localStorage.getItem(cacheKey(userId));
    if (raw == null) return null;
    const n = Number(raw);
    return Number.isFinite(n) ? clampFontScale(n) : null;
  } catch {
    return null;
  }
}

export function writeCachedFontScale(userId: string, scale: number): void {
  if (typeof window === "undefined") return;
  try {
    window.localStorage.setItem(cacheKey(userId), String(clampFontScale(scale)));
  } catch {
    /* ignore quota */
  }
}
