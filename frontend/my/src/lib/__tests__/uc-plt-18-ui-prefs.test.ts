/*
 File: frontend/my/src/lib/__tests__/uc-plt-18-ui-prefs.test.ts
 Description: UC-PLT-18 — clamp بازه ۹۰٪…۲۰۰٪ و برچسب فارسی
 Parent Dependencies: ui-prefs
 */

import { describe, expect, it } from "vitest";
import {
  clampFontScale,
  fontScalePercentLabel,
  nextFontScale,
  UI_FONT_SCALE_MAX,
  UI_FONT_SCALE_MIN,
} from "@/lib/ui-prefs";

describe("UC-PLT-18", () => {
  it("clampFontScale بازه و گام ۰٫۰۵ را رعایت می‌کند", () => {
    expect(clampFontScale(0.88)).toBe(0.9);
    expect(clampFontScale(1)).toBe(1);
    expect(clampFontScale(1.12)).toBe(1.1);
    expect(clampFontScale(1.27)).toBe(1.25);
    expect(clampFontScale(1.99)).toBe(2);
    expect(clampFontScale(9)).toBe(UI_FONT_SCALE_MAX);
    expect(clampFontScale(0.1)).toBe(UI_FONT_SCALE_MIN);
  });

  it("nextFontScale بالا/پایین می‌رود و در مرز می‌ماند", () => {
    expect(nextFontScale(1, 1)).toBe(1.1);
    expect(nextFontScale(2, 1)).toBe(2);
    expect(nextFontScale(0.9, -1)).toBe(0.9);
    expect(nextFontScale(1.1, -1)).toBe(1);
  });

  it("fontScalePercentLabel ارقام فارسی و سقف ۲۰۰ دارد", () => {
    expect(fontScalePercentLabel(1.25)).toMatch(/۱۲۵/);
    expect(fontScalePercentLabel(2)).toMatch(/۲۰۰/);
  });
});
