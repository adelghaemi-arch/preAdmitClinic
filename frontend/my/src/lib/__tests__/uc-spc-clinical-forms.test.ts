/*
 File: frontend/my/src/lib/__tests__/uc-spc-clinical-forms.test.ts
 Description: یونیت UC-SPC-09/11/12 — موتور فرم بالینی
 Parent Dependencies: lib/clinical-form-engine
 */

import { describe, expect, it } from "vitest";
import {
  clinicalNumberQuickTips,
  clinicalPrefillFromPatient,
  filterFilledPeerAnswers,
  isClinicalFieldLocked,
  isClinicalIdentityPrefill,
  isClinicalSilentAutoMeta,
  mergePrefillAnswers,
  resolveClinicalAutoFill,
  sortClinicalFormQueue,
  stripSpuriousGuidFromPersonnelAnswers,
} from "@/lib/clinical-form-engine";
import type { FormItemDefinition } from "@/types/clinic";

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

  it("mergePrefillAnswers: پاک‌سازی عمدی خالی بر prefill مفهومی غلبه می‌کند", () => {
    const own = [
      {
        itemCode: "ECG_findings_pick",
        valueCode: null,
        valueRaw: "",
        notes: "",
      },
    ];
    const prefill = [
      {
        itemCode: "ECG_findings_pick",
        valueCode: null,
        valueRaw: "Not performed",
        notes: "از مفهوم",
      },
    ];
    const merged = mergePrefillAnswers(own, prefill);
    const row = merged.find((a) => a.itemCode === "ECG_findings_pick");
    expect(row?.valueRaw).toBe("");
  });

  it("شماره پرسنلی GUID شناسه پرونده را نگه نمی‌دارد و autofill نمی‌شود", () => {
    const guid = "a1b2c3d4-e5f6-7890-abcd-ef1234567890";
    const personnel = item({ code: "VH_personnel", labelFa: "شماره پرسنلی" });
    const stripped = stripSpuriousGuidFromPersonnelAnswers(
      [{ itemCode: "VH_personnel", valueCode: null, valueRaw: guid, notes: "" }],
      [personnel]
    );
    expect(stripped[0]?.valueRaw).toBe("");
    expect(resolveClinicalAutoFill(personnel, patientBase, session)).toBeNull();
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

const patientBase = {
  fullName: "علی رضایی",
  nationalId: "001",
  phone: "0912",
  gender: "مرد",
  age: 40,
  maritalStatus: null as string | null,
  serverId: "guid-p",
  birthDate: null as string | null,
};

const session = {
  actorFullName: "دکتر مریم",
  clinicName: "کلینیک نمونه",
  todayIso: "2026-12-12",
  todayFa: "جمعه ۲۱ آذر ۱۴۰۵",
};

function item(partial: Partial<FormItemDefinition> & Pick<FormItemDefinition, "code" | "labelFa">): FormItemDefinition {
  return {
    id: partial.id ?? partial.code,
    sectionId: "s1",
    code: partial.code,
    labelFa: partial.labelFa,
    inputType: partial.inputType ?? "text",
    required: false,
    sortOrder: 1,
    visibilityRules: [],
    helpText: partial.helpText ?? "",
    notesPolicy: "optional",
    prefillFromPatient: partial.prefillFromPatient ?? null,
    readOnlyIfPrefill: partial.readOnlyIfPrefill ?? false,
    selectOptions: partial.selectOptions ?? null,
    coding: {
      snomed: [],
      loinc: [],
      icd10: [],
      umls: [],
      conceptKind: "clinical",
      aiTags: partial.coding?.aiTags ?? [],
    },
  };
}

describe("UC-SPC-18 identity lock", () => {
  it("fullName از پرونده قفل است و دوباره تایپ نمی‌شود", () => {
    expect(isClinicalIdentityPrefill("fullName")).toBe(true);
    expect(
      isClinicalFieldLocked({ prefillFromPatient: "fullName", readOnlyIfPrefill: false }, "علی رضایی")
    ).toBe(true);
    expect(clinicalPrefillFromPatient("fullName", patientBase)).toBe("علی رضایی");
  });
});

describe("UC-SPC-21 session autofill", () => {
  it("تاریخ انجام / پزشک لاگین / مرکز / نوع مطالعه را قفل می‌کند", () => {
    expect(
      resolveClinicalAutoFill(item({ code: "d", labelFa: "تاریخ انجام (شمسی)" }), patientBase, session)
    ).toEqual({ valueRaw: "2026-12-12", locked: true, sourceLabel: "امروز" });
    expect(
      resolveClinicalAutoFill(item({ code: "doc", labelFa: "پزشک گزارش‌کننده" }), patientBase, session)
    ).toEqual({ valueRaw: "دکتر مریم", locked: true, sourceLabel: "پزشک لاگین" });
    expect(
      resolveClinicalAutoFill(item({ code: "c", labelFa: "مرکز انجام" }), patientBase, session)
    ).toEqual({ valueRaw: "کلینیک نمونه", locked: true, sourceLabel: "مرکز جاری" });
    expect(
      resolveClinicalAutoFill(
        item({ code: "p", labelFa: "نوع مطالعه", helpText: "نوار قلب دوازده‌اشتقاقی" }),
        patientBase,
        session
      )
    ).toEqual({
      valueRaw: "نوار قلب دوازده‌اشتقاقی",
      locked: true,
      sourceLabel: "قالب فرم",
    });
    expect(
      resolveClinicalAutoFill(item({ code: "id", labelFa: "شناسه پرونده" }), patientBase, session)
    ).toEqual({ valueRaw: "guid-p", locked: true, sourceLabel: "از پرونده" });
  });

  it("شناسه پرونده و سن جدا در نوار UI ساکت‌اند (سن کنار تولد هست)", () => {
    expect(isClinicalSilentAutoMeta(item({ code: "VH_recordId", labelFa: "شناسه پرونده" }))).toBe(
      true
    );
    expect(
      isClinicalSilentAutoMeta(item({ code: "VH_age", labelFa: "سن", prefillFromPatient: "age" }))
    ).toBe(true);
    expect(isClinicalSilentAutoMeta(item({ code: "date", labelFa: "تاریخ انجام" }))).toBe(false);
  });

  it("میان‌بر فشار و ضربان برای تبلت", () => {
    expect(clinicalNumberQuickTips(item({ code: "sbp", labelFa: "فشار سیستول (mmHg)", inputType: "number" }))).toContain(
      "120"
    );
    expect(clinicalNumberQuickTips(item({ code: "ECG_hr_vent", labelFa: "ضربان بطنی", inputType: "number" }))).toContain(
      "72"
    );
  });
});