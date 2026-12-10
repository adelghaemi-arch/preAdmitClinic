/*
 File: frontend/my/src/lib/__tests__/uc-spc-19-20.clinical-ux.test.ts
 Description: UC-SPC-19/20 — sort صف با specialtyMatch؛ کاتالوگ تگ تخصص
 Parent Dependencies: clinical-form-engine, clinical-form-catalog.seed.json
 */

import { describe, expect, it } from "vitest";
import catalog from "@/lib/clinical-form-catalog.seed.json";
import { sortClinicalFormQueue } from "@/lib/clinical-form-engine";

describe("UC-SPC-20 specialty soft queue", () => {
  it("specialtyMatch را بعد از audienceMatch اولویت می‌دهد", () => {
    const sorted = sortClinicalFormQueue([
      {
        formId: "1",
        code: "gp",
        title: "عمومی",
        priorityRank: 2,
        audienceMatch: true,
        specialtyMatch: false,
      },
      {
        formId: "2",
        code: "ecg",
        title: "نوار",
        priorityRank: 1,
        audienceMatch: true,
        specialtyMatch: true,
      },
      {
        formId: "3",
        code: "other",
        title: "دیگر",
        priorityRank: 3,
        audienceMatch: false,
        specialtyMatch: true,
      },
    ]);
    expect(sorted.map((r) => r.code)).toEqual(["ecg", "gp", "other"]);
  });
});

describe("UC-ADM-30 specialty tags on visit seed", () => {
  it("Health=gp و سه‌تایی قلبی=cardio", () => {
    const forms = (catalog as { forms: Array<{ code: string; specialtyTags?: string[] }> }).forms;
    expect(forms.find((f) => f.code === "visit_health_v1")?.specialtyTags).toEqual(["gp"]);
    for (const code of ["visit_ecg_v1", "visit_exercise_v1", "visit_echo_v1"]) {
      expect(forms.find((f) => f.code === code)?.specialtyTags).toEqual(["cardio"]);
    }
  });
});
