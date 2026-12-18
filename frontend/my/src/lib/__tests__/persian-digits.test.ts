/*
 File: frontend/my/src/lib/__tests__/persian-digits.test.ts
 Description: واحد تبدیل ارقام فارسی↔لاتین و نرمال‌سازی ورودی
 Parent Dependencies: lib/persian.ts
 */
import { describe, expect, it } from "vitest";
import { formatFaPastDayLabel, normalizePersianInput, toFaDigits, toLatinDigits } from "@/lib/persian";
import { iranLocalDayOffset } from "@/lib/date-iso";

describe("persian digits", () => {
  it("toFaDigits converts ASCII digits to Persian", () => {
    expect(toFaDigits("09120000002")).toBe("۰۹۱۲۰۰۰۰۰۰۲");
    expect(toFaDigits(123)).toBe("۱۲۳");
  });

  it("toFaDigits leaves nullish as empty", () => {
    expect(toFaDigits(null)).toBe("");
    expect(toFaDigits(undefined)).toBe("");
  });

  it("toLatinDigits converts Persian and Arabic-Indic digits", () => {
    expect(toLatinDigits("۰۹۱۲۰۰۰۰۰۰۲")).toBe("09120000002");
    expect(toLatinDigits("٠١٢")).toBe("012");
  });

  it("normalizePersianInput stores Latin digits for API state", () => {
    expect(normalizePersianInput("۰۹۱۲۳۴۵۶۷۸۹")).toBe("09123456789");
  });
});

describe("formatFaPastDayLabel", () => {
  it("امروز / دیروز / پریروز / N روز پیش / تاریخ", () => {
    expect(formatFaPastDayLabel(null)).toBe("پیش‌نویس");
    expect(formatFaPastDayLabel(`${iranLocalDayOffset(0)}T16:50:00+03:30`)).toBe("امروز");
    expect(formatFaPastDayLabel(`${iranLocalDayOffset(-1)}T10:00:00+03:30`)).toBe("دیروز");
    expect(formatFaPastDayLabel(`${iranLocalDayOffset(-2)}T10:00:00+03:30`)).toBe("پریروز");
    expect(formatFaPastDayLabel(`${iranLocalDayOffset(-5)}T10:00:00+03:30`)).toBe("۵ روز پیش");
    const old = formatFaPastDayLabel(`${iranLocalDayOffset(-15)}T10:00:00+03:30`);
    expect(old).not.toMatch(/روز پیش/);
    expect(old).not.toBe("امروز");
  });
});
