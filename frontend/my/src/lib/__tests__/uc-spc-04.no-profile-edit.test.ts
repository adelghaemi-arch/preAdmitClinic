/*
 File: frontend/my/src/lib/__tests__/uc-spc-04.no-profile-edit.test.ts
 Description: UC-SPC-04 Na3 — پزشک دکمه ویرایش هویت بیمار ندارد
 Parent Dependencies: patient-profile-gates
 */

import { describe, expect, it } from "vitest";
import { canEditClinicPatientProfile } from "@/lib/patient-profile-gates";

describe("UC-SPC-04 Na3 — بدون ویرایش/سوابق پروفایل برای پزشک", () => {
  it("specialist حتی با JWT ادمین false (UI پزشک)", () => {
    expect(canEditClinicPatientProfile("specialist", true)).toBe(false);
    expect(canEditClinicPatientProfile("reception", true)).toBe(false);
    expect(canEditClinicPatientProfile("supervisor", true)).toBe(false);
  });

  it("بدون JWT ادمین حتی UI ادمین false", () => {
    expect(canEditClinicPatientProfile("admin", false)).toBe(false);
    expect(canEditClinicPatientProfile("platform")).toBe(false);
  });

  it("admin/platform با JWT مجاز true — شامل سوابق تغییرات", () => {
    expect(canEditClinicPatientProfile("admin", true)).toBe(true);
    expect(canEditClinicPatientProfile("platform", true)).toBe(true);
  });
});
