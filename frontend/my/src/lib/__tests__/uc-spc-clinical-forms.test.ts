/*
 File: frontend/my/src/lib/__tests__/uc-spc-clinical-forms.test.ts
 Description: یونیت UC-SPC-09/11/12 — موتور فرم بالینی
 Parent Dependencies: lib/clinical-form-engine
 */

import { describe, expect, it } from "vitest";
import {
  filterFilledPeerAnswers,
  mergePrefillAnswers,
  sortClinicalFormQueue,
} from "@/lib/clinical-form-engine";

describe("UC-SPC-09", () => {
  it("sortClinicalFormQueue: مخاطب مناسب و رتبه صف", () => {
    const input = [
      { formId: "a", code: "A", title: "ب", priorityRank: 2, audienceMatch: false },
      { formId: "b", code: "B", title: "ا", priorityRank: 1, audienceMatch: true },
      { formId: "c", code: "C", title: "ج", priorityRank: 3, audienceMatch: true },
    ];
    const sorted = sortClinicalFormQueue(input);
    expect(sorted.map((x) => x.formId)).toEqual(["b", "c", "a"]);
  });
});

describe("UC-SPC-11", () => {
  it("mergePrefillAnswers: پاسخ خود پزشک بر prefill مفهومی اولویت دارد", () => {
    const own = [
      {
        itemCode: "Q1",
        valueCode: "yes" as const,
        valueRaw: "",
        notes: "",
      },
    ];
    const prefill = [
      { itemCode: "Q1", valueCode: "no", valueRaw: "", notes: "از مفهوم" },
      { itemCode: "Q2", valueCode: "yes", valueRaw: "", notes: "" },
    ];
    const merged = mergePrefillAnswers(own, prefill);
    const q1 = merged.find((a) => a.itemCode === "Q1");
    const q2 = merged.find((a) => a.itemCode === "Q2");
    expect(q1?.valueCode).toBe("yes");
    expect(q2?.valueCode).toBe("yes");
  });
});

describe("UC-SPC-12", () => {
  it("filterFilledPeerAnswers: فقط سلول‌های پر", () => {
    const rows = [
      { itemCode: "A", valueCode: "yes", skippedByRule: false },
      { itemCode: "B", valueCode: null, valueRaw: "", skippedByRule: false },
      { itemCode: "C", valueCode: "no", skippedByRule: true },
      { itemCode: "D", valueCode: null, valueRaw: "متن", skippedByRule: false },
    ];
    const filled = filterFilledPeerAnswers(rows);
    expect(filled.map((x) => x.itemCode).sort()).toEqual(["A", "D"]);
  });
});