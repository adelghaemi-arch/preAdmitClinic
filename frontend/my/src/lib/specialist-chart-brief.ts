/*
 File: frontend/my/src/lib/specialist-chart-brief.ts
 Description: تب‌ها و شمارنده‌های نگاه سریع خلاصه پرونده پزشک (UX EMR + HIS)
 Parent Dependencies: types/clinic, persian, form-engine
 */

import type {
  ClinicalChartFilledAnswerDto,
  ClinicalChartSectionDto,
  ClinicalChartSummaryDto,
  FormAnswerValue,
  PatientFullDto,
} from "@/types/clinic";
import { ynLabel, type FormAnswerRow, type SectionAnswerBundle } from "@/lib/form-engine";
import { toFaDigits } from "@/lib/persian";

export type ChartBriefTabId = "forms" | "para" | "docs" | "his" | "report";

export const CHART_BRIEF_TABS: ReadonlyArray<{ id: ChartBriefTabId; label: string }> = [
  { id: "forms", label: "فرم‌های جلسه" },
  { id: "para", label: "پاراکلینیک" },
  { id: "docs", label: "مدارک" },
  { id: "his", label: "بیمارستان" },
  { id: "report", label: "گزارش EMR" },
];

/** شمارش برای badge تب‌های ثانویهٔ chart — بدون گزارش و بدون HIS (از API جدا) */
export function chartBriefTabCounts(patient: PatientFullDto): Record<"forms" | "para" | "docs", number> {
  const formCount =
    (patient.clinicalChartSummaries?.length ?? 0) > 0
      ? patient.clinicalChartSummaries!.length
      : patient.clinicalNotes.length;
  const docFiles = (patient.intakeDocuments ?? []).reduce(
    (n, g) => n + (g.files?.length ?? 0),
    0
  );
  return {
    forms: formCount,
    para: patient.paraclinicResults.length,
    docs: docFiles,
  };
}

/** UC-SPC-15 — ناقص = کل − پر (اگر itemCount از API آمده باشد) */
export function clinicalChartIncompleteCount(
  s: Pick<ClinicalChartSummaryDto, "filledCount" | "itemCount">
): number | null {
  if (s.itemCount == null || s.itemCount < 0) return null;
  return Math.max(0, s.itemCount - Math.max(0, s.filledCount));
}

/** شمار مورد خاص در خلاصه chart (isSpecial / بله / نکته / هشدار) */
export function clinicalChartSpecialCount(
  s: Pick<ClinicalChartSummaryDto, "filledSections">
): number {
  return (s.filledSections ?? []).reduce(
    (n, sec) => n + sec.answers.filter((a) => clinicalChartAnswerIsSpecial(a)).length,
    0
  );
}

/** بج وضعیت: «ارسال‌شده · ۱۱ تکمیل · ۵ ناقص · ۲ مورد خاص» */
export function clinicalChartProgressBadge(
  s: Pick<ClinicalChartSummaryDto, "filledCount" | "itemCount">,
  statusFa: string,
  opts?: { specialCount?: number }
): string {
  const filled = toFaDigits(s.filledCount);
  const incomplete = clinicalChartIncompleteCount(s);
  let base: string;
  if (incomplete == null) base = `${statusFa} · ${filled} فیلد`;
  else if (incomplete === 0) base = `${statusFa} · ${filled} تکمیل`;
  else base = `${statusFa} · ${filled} تکمیل · ${toFaDigits(incomplete)} ناقص`;
  const special = opts?.specialCount ?? 0;
  if (special > 0) base += ` · ${toFaDigits(special)} مورد خاص`;
  return base;
}

/** مقدار نمایشی پاسخ پر chart — هم‌سبک خلاصه پیش‌پذیرش */
export function formatClinicalChartAnswerValue(a: ClinicalChartFilledAnswerDto): string {
  const code = (a.valueCode ?? "").trim().toLowerCase();
  if (code === "yes" || code === "no" || code === "unknown") {
    return ynLabel(code as "yes" | "no" | "unknown");
  }
  const raw = (a.valueRaw ?? "").trim();
  return raw ? toFaDigits(raw) : "—";
}

export type ClinicalChartGlanceMode = "flags" | "full";

/** مود اولویت: فقط مورددار؛ full: همهٔ یافتهٔ تخصصی (بدون دموگرافیک — فیلتر سرور) */
export function filterClinicalChartSectionsForGlance(
  sections: ClinicalChartSummaryDto["filledSections"],
  mode: ClinicalChartGlanceMode
): NonNullable<ClinicalChartSummaryDto["filledSections"]> {
  const list = sections ?? [];
  if (mode === "full") return list;
  return list
    .map((sec) => ({
      ...sec,
      answers: sec.answers.filter((a) => clinicalChartAnswerIsSpecial(a)),
    }))
    .filter((sec) => sec.answers.length > 0);
}

/** گزینهٔ مثبت select فارسی (مثل پیش‌پذیرش yes) — «ندارد» منفی است. */
export function isAffirmativeSelectRaw(valueRaw: string | null | undefined): boolean {
  const t = (valueRaw ?? "").trim();
  if (!t) return false;
  if (t.includes("ندارد")) return false;
  return t.includes("دارد");
}

export function clinicalChartAnswerIsSpecial(a: ClinicalChartFilledAnswerDto): boolean {
  if (a.isSpecial || a.isRedFlag) return true;
  if (a.hasNotes) return true;
  const code = (a.valueCode ?? "").trim().toLowerCase();
  if (code === "yes") return true;
  // دفاعی وقتی API قدیمی isSpecial را برای select مثبت ست نکرده
  return isAffirmativeSelectRaw(a.valueRaw);
}

/** تبدیل خلاصه chart → همان bundleهای FormSummarySectionList */
export function clinicalChartSectionsToBundles(
  sections: ClinicalChartSectionDto[] | undefined | null
): SectionAnswerBundle[] {
  return (sections ?? []).map((sec) => {
    const rows: FormAnswerRow[] = sec.answers.map((a) => clinicalAnswerToRow(a, sec.sectionCode));
    return {
      section: {
        id: sec.sectionCode,
        formId: "",
        code: sec.sectionCode,
        title: sec.sectionTitle,
        sortOrder: 0,
        timeWindowHint: "",
        guideText: "",
      },
      rows,
      flagCount: rows.filter((r) => r.isRedFlag).length,
      specialCount: rows.filter((r) => r.isSpecial).length,
    };
  });
}

function clinicalAnswerToRow(a: ClinicalChartFilledAnswerDto, sectionId: string): FormAnswerRow {
  const code = (a.valueCode ?? "").trim().toLowerCase();
  const isYn = code === "yes" || code === "no" || code === "unknown";
  const notes = (a.notes ?? "").trim();
  const isSpecial = clinicalChartAnswerIsSpecial(a);
  return {
    item: {
      id: a.itemCode,
      sectionId,
      code: a.itemCode,
      labelFa: a.labelFa,
      inputType: isYn ? "yn_unk" : "select",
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
        aiTags: a.isRedFlag ? ["red_flag"] : [],
        redFlagOnYes: Boolean(a.isRedFlag),
      },
    },
    answer: {
      itemCode: a.itemCode,
      valueCode: (isYn ? code : null) as FormAnswerValue,
      valueRaw: a.valueRaw ?? "",
      notes,
    },
    isRedFlag: Boolean(a.isRedFlag),
    hasNotes: Boolean(a.hasNotes || notes),
    isSpecial,
  };
}
