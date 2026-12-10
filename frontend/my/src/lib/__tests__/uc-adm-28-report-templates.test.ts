/*
 File: frontend/my/src/lib/__tests__/uc-adm-28-report-templates.test.ts
 Description: UC-ADM-28 اعتبارسنجی اسکیمای قالب گزارش EMR
 Parent Dependencies: report-engine, types
 */

import { describe, expect, it } from "vitest";
import { emptyDefinition, type ReportTemplateDefinition } from "@/features/report-builder/types";
import { validateDefinition } from "@/features/report-builder/report-engine";

describe("UC-ADM-28", () => {
  it("emptyDefinition معتبر است", () => {
    expect(validateDefinition(emptyDefinition())).toEqual([]);
  });

  it("منبع غیرمجاز را رد می‌کند", () => {
    const doc: ReportTemplateDefinition = {
      ...emptyDefinition(),
      dataSources: [{ key: "x", sourceId: "patient.sql_free" }],
    };
    expect(validateDefinition(doc).some((e) => e.includes("منبع غیرمجاز"))).toBe(true);
  });

  it("منابع clinical در رجیستری مجازند", () => {
    const doc: ReportTemplateDefinition = {
      ...emptyDefinition(),
      dataSources: [
        { key: "clinical", sourceId: "patient.clinical_form_responses" },
        { key: "visitMeta", sourceId: "patient.open_visit_meta" },
      ],
      blocks: [{ id: "t", type: "table", binding: "clinical.answers", columns: [{ key: "value", header: "مقدار" }] }],
    };
    expect(validateDefinition(doc)).toEqual([]);
  });

  it("ai_summary_stub با piiPolicy غیر deny را رد می‌کند", () => {
    const doc = emptyDefinition();
    doc.blocks = [{ id: "ai", type: "ai_summary_stub", piiPolicy: "allow" }];
    expect(validateDefinition(doc).some((e) => e.includes("piiPolicy"))).toBe(true);
  });
});
