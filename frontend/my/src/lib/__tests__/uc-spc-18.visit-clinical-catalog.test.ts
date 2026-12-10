/*
 File: frontend/my/src/lib/__tests__/uc-spc-18.visit-clinical-catalog.test.ts
 Description: UC-SPC-18 — بارگذاری کاتالوگ ویزیت Clinical و visibility جنس
 Parent Dependencies: clinical-form-catalog.seed.json, form-engine
 */

import { describe, expect, it } from "vitest";
import catalog from "@/lib/clinical-form-catalog.seed.json";
import { buildContext, isItemVisible, stripSignatureParts } from "@/lib/form-engine";
import type { FormDefinition, FormItemDefinition } from "@/types/clinic";

describe("UC-SPC-18 visit clinical catalog", () => {
  it("seed شامل چهار فرم visit_* با CodingJson است", () => {
    const forms = (catalog as { forms: FormDefinition[] }).forms;
    expect(forms.map((f) => f.code).sort()).toEqual([
      "visit_ecg_v1",
      "visit_echo_v1",
      "visit_exercise_v1",
      "visit_health_v1",
    ]);
    const health = forms.find((f) => f.code === "visit_health_v1")!;
    expect(health.items.length).toBeGreaterThan(50);
    const withLoinc = health.items.filter((i) => (i.coding?.loinc?.length ?? 0) > 0);
    expect(withLoinc.length).toBeGreaterThan(5);
    const withSnomed = health.items.filter((i) => (i.coding?.snomed?.length ?? 0) > 0);
    expect(withSnomed.length).toBeGreaterThan(20);
  });

  it("بخش زنان برای مرد مخفی و برای زن نمایان است", () => {
    const raw = (catalog as { forms: FormDefinition[] }).forms.find((f) => f.code === "visit_health_v1")!;
    const form = stripSignatureParts(raw);
    const gyn = form.items.find((i) => i.code.includes("gyn") && i.visibilityRules?.length) as FormItemDefinition;
    expect(gyn).toBeTruthy();

    const maleCtx = buildContext(
      { gender: "مرد", age: 40, maritalStatus: "مجرد", birthDate: "1985-01-01" },
      [],
      form
    );
    const femaleCtx = buildContext(
      { gender: "زن", age: 40, maritalStatus: "مجرد", birthDate: "1985-01-01" },
      [],
      form
    );

    expect(isItemVisible(gyn, maleCtx)).toBe(false);
    expect(isItemVisible(gyn, femaleCtx)).toBe(true);
  });
});
