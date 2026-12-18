/*
 File: frontend/my/src/lib/__tests__/uc-spc-04.chart-brief-density.test.ts
 Description: UC-SPC-04/15 — شمارنده تب‌های نگاه سریع + بج پر/ناقص فرم جلسه
 Parent Dependencies: specialist-chart-brief, test-fixtures
 */

import { describe, expect, it } from "vitest";
import {
  CHART_BRIEF_TABS,
  chartBriefTabCounts,
  clinicalChartAnswerIsSpecial,
  clinicalChartIncompleteCount,
  clinicalChartProgressBadge,
  clinicalChartSectionsToBundles,
  filterClinicalChartSectionsForGlance,
  formatClinicalChartAnswerValue,
  isAffirmativeSelectRaw,
} from "@/lib/specialist-chart-brief";
import { minimalPatient } from "./test-fixtures";

describe("UC-SPC-04 chart brief density", () => {
  it("CHART_BRIEF_TABS: پنج تب ثانویه با پیش‌فرض forms (شامل بیمارستان)", () => {
    expect(CHART_BRIEF_TABS.map((t) => t.id)).toEqual(["forms", "para", "docs", "his", "report"]);
  });

  it("chartBriefTabCounts: summaries را بر clinicalNotes ترجیح می‌دهد", () => {
    const patient = minimalPatient({
      clinicalNotes: [
        {
          id: 1,
          patientId: 1,
          stationId: null,
          roomCode: "PULMO",
          doctorName: "د",
          specialty: "قلب",
          chiefComplaint: "",
          examFindings: "—",
          diagnosis: "—",
          referralNote: null,
          prescriptions: [],
          createdAt: new Date().toISOString(),
        },
      ],
      clinicalChartSummaries: [
        {
          responseId: "r1",
          formId: "f1",
          formCode: "visit_health_v1",
          formTitle: "ویزیت",
          authorUserId: "u1",
          status: "draft",
          filledCount: 2,
          itemCount: 5,
          submittedAt: null,
          filledSections: [],
        },
      ],
    });
    expect(chartBriefTabCounts(patient)).toEqual({ forms: 1, para: 0, docs: 0 });
  });

  it("UC-SPC-15: بج تکمیل/ناقص و مقدار پاسخ پر", () => {
    expect(clinicalChartIncompleteCount({ filledCount: 11, itemCount: 16 })).toBe(5);
    expect(clinicalChartProgressBadge({ filledCount: 11, itemCount: 16 }, "ارسال‌شده")).toBe(
      "ارسال‌شده · ۱۱ تکمیل · ۵ ناقص"
    );
    expect(
      clinicalChartProgressBadge({ filledCount: 11, itemCount: 16 }, "ارسال‌شده", { specialCount: 2 })
    ).toBe("ارسال‌شده · ۱۱ تکمیل · ۵ ناقص · ۲ مورد خاص");
    expect(clinicalChartProgressBadge({ filledCount: 11, itemCount: 11 }, "ارسال‌شده")).toBe(
      "ارسال‌شده · ۱۱ تکمیل"
    );
    expect(
      formatClinicalChartAnswerValue({
        itemCode: "x",
        labelFa: "درد",
        valueCode: "yes",
        valueRaw: null,
      })
    ).toMatch(/بله/);
  });

  it("UC-SPC-15: مود اولویت فقط مورددار را نگه می‌دارد", () => {
    const sections = [
      {
        sectionCode: "HX",
        sectionTitle: "سوابق",
        answers: [
          {
            itemCode: "a",
            labelFa: "دیابت",
            valueCode: "yes",
            isSpecial: true,
            isRedFlag: true,
          },
          {
            itemCode: "b",
            labelFa: "آسم",
            valueCode: "no",
            isSpecial: false,
          },
        ],
      },
    ];
    const flags = filterClinicalChartSectionsForGlance(sections, "flags");
    expect(flags).toHaveLength(1);
    expect(flags[0]!.answers.map((x) => x.itemCode)).toEqual(["a"]);
    expect(filterClinicalChartSectionsForGlance(sections, "full")[0]!.answers).toHaveLength(2);
  });

  it("UC-SPC-15: select مثبت فارسی (سابقه دارد) special است؛ ندارد نه", () => {
    expect(isAffirmativeSelectRaw("سابقه دارد")).toBe(true);
    expect(isAffirmativeSelectRaw("مصرف دارد")).toBe(true);
    expect(isAffirmativeSelectRaw("سابقه ندارد")).toBe(false);
    expect(isAffirmativeSelectRaw("مصرف ندارد")).toBe(false);
    expect(
      clinicalChartAnswerIsSpecial({
        itemCode: "VH_hx_flag",
        labelFa: "سابقه بیماری",
        valueRaw: "سابقه دارد",
        isSpecial: false,
      }),
    ).toBe(true);
    const sections = [
      {
        sectionCode: "HX",
        sectionTitle: "سوابق پزشکی و جراحی",
        answers: [
          {
            itemCode: "hx",
            labelFa: "سابقه بیماری",
            valueRaw: "سابقه دارد",
            isSpecial: false,
          },
          {
            itemCode: "adm",
            labelFa: "سابقه بستری",
            valueRaw: "سابقه ندارد",
            isSpecial: false,
          },
          {
            itemCode: "med",
            labelFa: "داروهای فعلی",
            valueRaw: "مصرف ندارد",
            isSpecial: false,
          },
        ],
      },
    ];
    const flags = filterClinicalChartSectionsForGlance(sections, "flags");
    expect(flags[0]!.answers.map((x) => x.itemCode)).toEqual(["hx"]);
    const bundles = clinicalChartSectionsToBundles(flags);
    expect(bundles).toHaveLength(1);
    expect(bundles[0]!.section.title).toBe("سوابق پزشکی و جراحی");
    expect(bundles[0]!.specialCount).toBe(1);
    expect(bundles[0]!.rows[0]!.isSpecial).toBe(true);
  });

  it("chartBriefTabCounts: بدون summary از clinicalNotes می‌شمارد و فایل مدارک را جمع می‌زند", () => {
    const patient = minimalPatient({
      id: 2,
      clinicalNotes: [
        {
          id: 1,
          patientId: 2,
          stationId: null,
          roomCode: "PULMO",
          doctorName: "د",
          specialty: "قلب",
          chiefComplaint: "",
          examFindings: "—",
          diagnosis: "—",
          referralNote: null,
          prescriptions: [],
          createdAt: new Date().toISOString(),
        },
      ],
      clinicalChartSummaries: [],
      paraclinicResults: [
        {
          id: 1,
          patientId: 2,
          stationId: null,
          roomCode: "LAB",
          title: "ECG",
          resultType: "ecg",
          operatorName: "تکنسین",
          summaryStatus: "نرمال",
          interpretation: "",
          metrics: [],
          attachmentUrl: null,
          fileName: null,
          createdAt: new Date().toISOString(),
        },
      ],
      intakeDocuments: [
        {
          id: "g1",
          documentType: "other",
          typeLabelFa: "سایر",
          documentDate: null,
          uploadedAt: new Date().toISOString(),
          files: [
            {
              id: "a",
              fileName: "a.jpg",
              mimeType: "image/jpeg",
              dataUrl: "",
              storageKey: "k1",
            },
            {
              id: "b",
              fileName: "b.jpg",
              mimeType: "image/jpeg",
              dataUrl: "",
              storageKey: "k2",
            },
          ],
        },
      ],
    });
    expect(chartBriefTabCounts(patient)).toEqual({ forms: 1, para: 1, docs: 2 });
  });
});
