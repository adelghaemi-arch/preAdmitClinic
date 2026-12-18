/*
 File: frontend/my/src/lib/__tests__/uc-spc-27.clinical-form-view-mode.test.ts
 Description: UC-SPC-27 — حالت نمایش مرحله‌ای / یکجا برای فرم بالینی
 Parent Dependencies: clinical-form-view-mode
 */

import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  clampClinicalSectionIndex,
  defaultClinicalFormViewMode,
  filterClinicalFillSections,
  parseClinicalFormViewMode,
  readClinicalFormViewMode,
  resolveClinicalFormViewMode,
  writeClinicalFormViewMode,
} from "@/lib/clinical-form-view-mode";

describe("UC-SPC-27 clinical form view mode", () => {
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

  it("پیش‌فرض: چندبخش → wizard؛ تک‌بخش → flat", () => {
    expect(defaultClinicalFormViewMode(3)).toBe("wizard");
    expect(defaultClinicalFormViewMode(1)).toBe("flat");
    expect(defaultClinicalFormViewMode(0)).toBe("flat");
  });

  it("ترجیح محلی پزشک ذخیره و خوانده می‌شود", () => {
    writeClinicalFormViewMode("09120000002", "flat");
    expect(readClinicalFormViewMode("09120000002")).toBe("flat");
    expect(resolveClinicalFormViewMode("09120000002", 5)).toBe("flat");
  });

  it("بدون ذخیره → پیش‌فرض بر اساس تعداد بخش", () => {
    expect(resolveClinicalFormViewMode("u1", 4)).toBe("wizard");
    expect(parseClinicalFormViewMode("nope")).toBeNull();
  });

  it("clamp ایندکس بخش", () => {
    expect(clampClinicalSectionIndex(-1, 3)).toBe(0);
    expect(clampClinicalSectionIndex(9, 3)).toBe(2);
    expect(clampClinicalSectionIndex(1, 0)).toBe(0);
  });

  it("filterClinicalFillSections: بخش خالی حذف", () => {
    const sections = [
      { id: "a", title: "A", sortOrder: 2 },
      { id: "b", title: "B", sortOrder: 1 },
    ];
    const counts = new Map([
      ["a", { total: 0, filled: 0 }],
      ["b", { total: 2, filled: 1 }],
    ]);
    const out = filterClinicalFillSections(sections, counts);
    expect(out).toHaveLength(1);
    expect(out[0]!.id).toBe("b");
    expect(out[0]!.filledCount).toBe(1);
  });
});
