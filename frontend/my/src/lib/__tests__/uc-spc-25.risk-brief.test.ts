/*
 File: frontend/my/src/lib/__tests__/uc-spc-25.risk-brief.test.ts
 Description: UC-SPC-25 — خلاصه ریسک پزشک
 Parent Dependencies: specialist-risk-brief
 */

import { describe, expect, it } from "vitest";
import {
  buildSpecialistRiskBrief,
  riskBriefShouldCollapse,
} from "@/lib/specialist-risk-brief";
import type { FormDefinition, PatientFullDto } from "@/types/clinic";

describe("UC-SPC-25 specialist risk brief", () => {
  it("flags allergies and incomplete intake without diagnosis claim", () => {
    const patient = {
      id: 1,
      fullName: "آزمایش",
      gender: "مرد",
      intakeCompleted: false,
      allergies: [{ id: 1, substance: "پنی‌سیلین" }],
      stations: [],
      medications: [],
      surgeries: [],
      familyHistory: [],
      alerts: [],
      paraclinicResults: [],
      formResponses: [],
    } as unknown as PatientFullDto;
    const brief = buildSpecialistRiskBrief(patient);
    expect(brief.some((x) => x.id === "allergies" && x.severity === "high")).toBe(true);
    expect(brief.some((x) => x.id === "intake")).toBe(true);
    expect(brief.every((x) => !x.labelFa.includes("تشخیص"))).toBe(true);
  });

  it("includes preadmit specials and clinical chart topics from whole chart", () => {
    const form = {
      id: "f1",
      code: "PRE",
      title: "پیش‌پذیرش",
      version: 1,
      sections: [{ id: "s1", formId: "f1", code: "S", title: "سوابق", sortOrder: 0 }],
      items: [
        {
          id: "i1",
          sectionId: "s1",
          code: "diabetes",
          labelFa: "آیا دیابت دارید؟",
          inputType: "yn_unk",
          required: false,
          sortOrder: 0,
          visibilityRules: [],
          helpText: "",
          notesPolicy: "optional",
          coding: {
            snomed: [],
            loinc: [],
            icd10: [],
            umls: [],
            conceptKind: "clinical",
            aiTags: ["red_flag"],
            redFlagOnYes: true,
          },
        },
      ],
    } as unknown as FormDefinition;

    const patient = {
      id: 2,
      fullName: "ب",
      gender: "زن",
      intakeCompleted: true,
      allergies: [],
      stations: [],
      medications: [],
      surgeries: [],
      familyHistory: [],
      alerts: [],
      paraclinicResults: [],
      formResponses: [
        {
          id: "r1",
          patientId: 2,
          formId: "f1",
          formCode: "PRE",
          formVersion: 1,
          formVersionId: "f1",
          status: "submitted",
          startedAt: "2026-01-01T00:00:00Z",
          updatedAt: "2026-01-01T00:00:00Z",
          completedAt: "2026-01-01T00:00:00Z",
          answers: [
            { itemCode: "diabetes", valueCode: "yes", valueRaw: "", notes: "متفورمین" },
          ],
          context: { gender: "زن", age: 40, maritalStatus: "" },
        },
      ],
      clinicalChartSummaries: [
        {
          responseId: "cr1",
          formId: "cf1",
          formTitle: "معاینه",
          status: "submitted",
          filledCount: 1,
          itemCount: 1,
          filledSections: [
            {
              sectionCode: "EX",
              sectionTitle: "معاینه",
              answers: [
                {
                  itemCode: "pain",
                  labelFa: "درد قفسه سینه",
                  valueCode: "yes",
                  isSpecial: true,
                  isRedFlag: true,
                },
              ],
            },
          ],
        },
      ],
    } as unknown as PatientFullDto;

    const brief = buildSpecialistRiskBrief(patient, [form]);
    const pre = brief.find((x) => x.id === "preadmit-diabetes");
    expect(pre?.jump).toEqual({
      type: "preadmit",
      sectionId: "s1",
      itemCode: "diabetes",
    });
    const clin = brief.find((x) => x.id === "clinical-cr1-pain");
    expect(clin?.jump).toEqual({
      type: "clinical",
      responseId: "cr1",
      sectionCode: "EX",
      itemCode: "pain",
    });
    expect(brief.every((x) => !x.labelFa.includes("تشخیص"))).toBe(true);
  });

  it("collapses when more than 5 items", () => {
    expect(riskBriefShouldCollapse(5)).toBe(false);
    expect(riskBriefShouldCollapse(6)).toBe(true);
  });
});
