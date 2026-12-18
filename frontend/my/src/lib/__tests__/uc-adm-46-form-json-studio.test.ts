/*
 File: frontend/my/src/lib/__tests__/uc-adm-46-form-json-studio.test.ts
 Description: UC-ADM-46 — اعتبارسنجی و نگاشت form-package-json
 Parent Dependencies: vitest, lib/form-package-json
 */

import { describe, expect, it } from "vitest";
import {
  extractFormPackageDocument,
  formDefinitionToPackageDocument,
  validateFormPackageJsonText,
} from "@/lib/form-package-json";
import type { FormDefinition } from "@/types/clinic";

function miniForm(): FormDefinition {
  const secId = "sec-1";
  return {
    id: "00000000-0000-0000-0000-000000000101",
    code: "TEST_FORM",
    title: "فرم تست",
    version: 1,
    status: "draft",
    sortOrder: 1,
    warningText: "",
    targetAudience: { gender: "همه", ageMin: null, ageMax: null, maritalStatuses: [] },
    sections: [
      {
        id: secId,
        formId: "00000000-0000-0000-0000-000000000101",
        code: "SEC1",
        title: "بخش",
        sortOrder: 1,
        timeWindowHint: "",
        guideText: "",
      },
    ],
    items: [
      {
        id: "item-1",
        sectionId: secId,
        code: "Q1",
        labelFa: "سوال",
        inputType: "yn_unk",
        required: true,
        sortOrder: 1,
        visibilityRules: [],
        helpText: "",
        notesPolicy: "never",
        prefillFromPatient: null,
        readOnlyIfPrefill: false,
        selectOptions: null,
        coding: {
          snomed: [],
          loinc: [],
          icd10: [],
          umls: [],
          conceptKind: "symptom",
          aiTags: [],
        },
      },
    ],
  };
}

describe("UC-ADM-46", () => {
  it("validateFormPackageJsonText: سند معتبر", () => {
    const doc = formDefinitionToPackageDocument(miniForm());
    const raw = JSON.stringify(doc);
    const result = validateFormPackageJsonText(raw);
    expect(result.ok).toBe(true);
    expect(result.document?.code).toBe("TEST_FORM");
    expect(result.document?.items).toHaveLength(1);
  });

  it("extractFormPackageDocument: بسته با یک فرم", () => {
    const doc = formDefinitionToPackageDocument(miniForm());
    const wrapped = { schemaVersion: 3, forms: [doc] };
    const inner = extractFormPackageDocument(wrapped);
    expect((inner as { code: string }).code).toBe("TEST_FORM");
  });

  it("validateFormPackageJsonText: section گم‌شده برای item", () => {
    const bad = {
      code: "X",
      title: "Y",
      sections: [{ code: "S1", title: "ب", sortOrder: 1 }],
      items: [{ sectionCode: "MISSING", code: "I1", labelFa: "ل", inputType: "text", required: false, sortOrder: 1 }],
    };
    const result = validateFormPackageJsonText(JSON.stringify(bad));
    expect(result.ok).toBe(false);
    expect(result.errors.some((e) => e.includes("ناشناخته"))).toBe(true);
  });
});