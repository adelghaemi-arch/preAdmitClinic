/*
 File: frontend/my/src/lib/__tests__/uc-spc-26.clinical-field-ux.test.ts
 Description: UC-SPC-26 — لغو انتخاب گزینه‌ای + حافظهٔ محلی فیلد متنی بالینی
 Parent Dependencies: clinical-field-memory
 */

import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  clinicalFieldMemoryConceptKey,
  listClinicalFieldSuggestions,
  rememberClinicalFieldValue,
  toggleClinicalSelectValue,
  toggleClinicalYnCode,
} from "@/lib/clinical-field-memory";

describe("UC-SPC-26 clinical field UX", () => {
  beforeEach(() => {
    const store = new Map<string, string>();
    vi.stubGlobal("localStorage", {
      getItem: (k: string) => store.get(k) ?? null,
      setItem: (k: string, v: string) => {
        store.set(k, v);
      },
      removeItem: (k: string) => {
        store.delete(k);
      },
      clear: () => store.clear(),
    });
  });

  it("toggleClinicalSelectValue: کلیک دوباره خالی می‌کند", () => {
    expect(toggleClinicalSelectValue("سابقه دارد", "سابقه دارد")).toBe("");
    expect(toggleClinicalSelectValue("", "سابقه دارد")).toBe("سابقه دارد");
    expect(toggleClinicalSelectValue("ندارد", "سابقه دارد")).toBe("سابقه دارد");
  });

  it("toggleClinicalYnCode: کلیک دوباره null (نه ?? به مقدار قبلی)", () => {
    expect(toggleClinicalYnCode("yes", "yes")).toBeNull();
    expect(toggleClinicalYnCode("yes", "no")).toBe("no");
    // شبیه‌سازی merge درست: null عمدی باید بماند
    const patch: { valueCode: string | null } = { valueCode: null };
    const existing = { valueCode: "yes" as string | null };
    const merged = Object.prototype.hasOwnProperty.call(patch, "valueCode")
      ? (patch.valueCode ?? null)
      : (existing.valueCode ?? null);
    expect(merged).toBeNull();
  });

  it("conceptKey: aiTag سپس snomed سپس code", () => {
    expect(
      clinicalFieldMemoryConceptKey({
        code: "VH_chiefComplaint",
        coding: { aiTags: ["chief_complaint"], snomed: ["42385007"] },
      })
    ).toBe("tag:chief_complaint");
    expect(
      clinicalFieldMemoryConceptKey({
        code: "VH_visitPurpose",
        coding: { aiTags: [], snomed: ["308335008"] },
      })
    ).toBe("snomed:308335008");
    expect(clinicalFieldMemoryConceptKey({ code: "X_only" })).toBe("code:x_only");
  });

  it("remember + suggestions: پرتکرار بالاتر؛ مقدار فعلی حذف از لیست", () => {
    const key = "snomed:308335008";
    rememberClinicalFieldValue("09120000002", key, "چکاپ سالانه");
    rememberClinicalFieldValue("09120000002", key, "درد قفسه سینه");
    rememberClinicalFieldValue("09120000002", key, "چکاپ سالانه");
    const suggestions = listClinicalFieldSuggestions("09120000002", key, "چکاپ سالانه");
    expect(suggestions[0]).toBe("درد قفسه سینه");
    expect(suggestions).not.toContain("چکاپ سالانه");
  });

  it("یادآوری کوتاه‌تر از ۲ حرف نادیده", () => {
    rememberClinicalFieldValue("u1", "code:a", "ا");
    expect(listClinicalFieldSuggestions("u1", "code:a")).toEqual([]);
  });
});
