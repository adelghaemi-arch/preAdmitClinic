/*
 File: frontend/my/src/lib/__tests__/uc-spc-10.clinical-submit-validate.test.ts
 Description: UC-SPC-10 — اعتبارسنجی ارسال نهایی فرم بالینی قبل از سرور
 Parent Dependencies: clinical-form-engine, api/http
 */

import { describe, expect, it } from "vitest";
import { validateClinicalFormSubmit } from "@/lib/clinical-form-engine";
import { resolveApiErrorMessage } from "@/lib/api/http";
import type { FormDefinition } from "@/types/clinic";

function minimalForm(): FormDefinition {
  return {
    id: "f1",
    code: "visit_health_v1",
    title: "ویزیت",
    version: 1,
    status: "published",
    warningText: "",
    targetAudience: { gender: null, ageMin: null, ageMax: null, maritalStatuses: [] },
    sections: [{ id: "s1", code: "S1", title: "دمو", sortOrder: 1 }],
    items: [
      {
        id: "i1",
        sectionId: "s1",
        code: "VH_chiefComplaint",
        labelFa: "شکایت اصلی",
        inputType: "textarea",
        required: true,
        sortOrder: 1,
        visibilityRules: [],
        helpText: "",
        notesPolicy: "optional",
        prefillFromPatient: null,
        readOnlyIfPrefill: false,
        selectOptions: null,
        coding: null,
      },
      {
        id: "i2",
        sectionId: "s1",
        code: "VH_visitPurpose",
        labelFa: "هدف مراجعه",
        inputType: "text",
        required: false,
        sortOrder: 2,
        visibilityRules: [],
        helpText: "",
        notesPolicy: "optional",
        prefillFromPatient: null,
        readOnlyIfPrefill: false,
        selectOptions: null,
        coding: null,
      },
    ],
  } as FormDefinition;
}

describe("UC-SPC-10 clinical submit gate", () => {
  const patient = { gender: "مرد", age: 40, maritalStatus: "مجرد", birthDate: "1985-01-01" };

  it("ارسال با فیلد اجباری خالی رد می‌شود و نام فیلد را می‌گوید", () => {
    const form = minimalForm();
    const r = validateClinicalFormSubmit(form, [], patient, {
      visibleCodes: new Set(["VH_chiefComplaint", "VH_visitPurpose"]),
      includeAudienceHidden: false,
    });
    expect(r.ok).toBe(false);
    expect(r.missingCodes).toContain("VH_chiefComplaint");
    expect(r.message).toMatch(/شکایت اصلی.*خالی/);
  });

  it("پس از پر کردن اجباری ok است", () => {
    const form = minimalForm();
    const r = validateClinicalFormSubmit(
      form,
      [{ itemCode: "VH_chiefComplaint", valueCode: null, valueRaw: "درد سینه", notes: "" }],
      patient,
      {
        visibleCodes: new Set(["VH_chiefComplaint", "VH_visitPurpose"]),
        includeAudienceHidden: false,
      }
    );
    expect(r.ok).toBe(true);
  });

  it("resolveApiErrorMessage: بدنه error را برمی‌گرداند نه فقط ۵۰۰", () => {
    expect(resolveApiErrorMessage(400, { error: "فیلد الزامی «شکایت اصلی» تکمیل نشده است." })).toMatch(
      /شکایت اصلی/
    );
    expect(resolveApiErrorMessage(500, {})).toMatch(/مشکل موقت/);
  });
});
