/*
 File: frontend/my/src/lib/specialist-risk-brief.ts
 Description: UC-SPC-25 — خلاصه ریسک کل پرونده (intake + فرم‌ها؛ بدون ادعای تشخیص)
 Parent Dependencies: types/clinic, form-engine, specialist-chart-brief
 */

import type { FormDefinition, PatientFullDto } from "@/types/clinic";
import {
  resolveFormFromResponse,
  specialCaseAnswers,
  submittedResponse,
} from "@/lib/form-engine";
import { clinicalChartAnswerIsSpecial } from "@/lib/specialist-chart-brief";
import type { ChartBriefTabId } from "@/lib/specialist-chart-brief";

/** مقصد پرش چیپ ریسک روی همان صفحهٔ پرونده */
export type RiskBriefJump =
  | { type: "dom"; id: string }
  | { type: "preadmit"; sectionId: string; itemCode: string }
  | { type: "clinical"; responseId: string; sectionCode: string; itemCode: string }
  | { type: "tab"; tab: ChartBriefTabId; id?: string };

export interface SpecialistRiskBriefItem {
  id: string;
  severity: "high" | "medium" | "low";
  labelFa: string;
  jump?: RiskBriefJump;
}

/** بیش از این تعداد → ردیف جمع‌شونده (مثل فرم جلسه) */
export const RISK_BRIEF_COLLAPSE_AT = 5;

export const CHART_ANCHOR = {
  allergies: "chart-allergies",
  medications: "chart-medications",
  surgeries: "chart-surgeries",
  family: "chart-family",
  preadmit: "chart-preadmit",
  briefTabs: "chart-brief-tabs",
  glance: "specialist-chart-glance",
} as const;

export function buildSpecialistRiskBrief(
  patient: PatientFullDto,
  forms: FormDefinition[] = []
): SpecialistRiskBriefItem[] {
  const items: SpecialistRiskBriefItem[] = [];

  if ((patient.allergies?.length ?? 0) > 0) {
    items.push({
      id: "allergies",
      severity: "high",
      labelFa: `${patient.allergies.length} مورد حساسیت ثبت‌شده`,
      jump: { type: "dom", id: CHART_ANCHOR.allergies },
    });
  } else {
    items.push({
      id: "nka",
      severity: "low",
      labelFa: "حساسیت ثبت‌نشده / NKA در پرونده",
      jump: { type: "dom", id: CHART_ANCHOR.allergies },
    });
  }

  if ((patient.medications?.length ?? 0) > 0) {
    items.push({
      id: "medications",
      severity: "medium",
      labelFa: `${patient.medications.length} داروی جاری در پرونده`,
      jump: { type: "dom", id: CHART_ANCHOR.medications },
    });
  }

  if ((patient.surgeries?.length ?? 0) > 0) {
    items.push({
      id: "surgeries",
      severity: "medium",
      labelFa: `${patient.surgeries.length} سابقه جراحی`,
      jump: { type: "dom", id: CHART_ANCHOR.surgeries },
    });
  }

  if ((patient.familyHistory?.length ?? 0) > 0) {
    items.push({
      id: "family",
      severity: "low",
      labelFa: `${patient.familyHistory.length} مورد سابقه خانوادگی`,
      jump: { type: "dom", id: CHART_ANCHOR.family },
    });
  }

  if (!patient.intakeCompleted) {
    items.push({
      id: "intake",
      severity: "medium",
      labelFa: "پیش‌پذیرش ناقص — intake تکمیل نشده",
      jump: { type: "dom", id: CHART_ANCHOR.preadmit },
    });
  }

  const pendingStations = (patient.stations ?? []).filter(
    (s) => s.status === "waiting" || s.status === "checked_in" || s.status === "pending"
  ).length;
  if (pendingStations > 0) {
    items.push({
      id: "stations",
      severity: "low",
      labelFa: `${pendingStations} ایستگاه روزمراجعه باز`,
      jump: { type: "dom", id: CHART_ANCHOR.glance },
    });
  }

  if (!patient.gender || (patient.gender !== "مرد" && patient.gender !== "زن")) {
    items.push({
      id: "gender",
      severity: "medium",
      labelFa: "ناسازگاری/خالی بودن جنسیت در پرونده",
      jump: { type: "dom", id: CHART_ANCHOR.glance },
    });
  }

  const unreadAlerts = (patient.alerts ?? []).filter((a) => !a.isRead).length;
  if (unreadAlerts > 0) {
    items.push({
      id: "alerts",
      severity: "high",
      labelFa: `${unreadAlerts} هشدار خوانده‌نشده`,
      jump: { type: "dom", id: CHART_ANCHOR.glance },
    });
  }

  const abnormalPara = (patient.paraclinicResults ?? []).filter(
    (r) =>
      r.summaryStatus !== "نرمال" ||
      (r.metrics ?? []).some((m) => m.abnormal)
  ).length;
  if (abnormalPara > 0) {
    items.push({
      id: "para",
      severity: "medium",
      labelFa: `${abnormalPara} نتیجه پاراکلینیک نیازمند توجه`,
      jump: { type: "tab", tab: "para", id: CHART_ANCHOR.briefTabs },
    });
  }

  // موضوعات فرم پیش‌پذیرش (مورد خاص / هشدار)
  const response = submittedResponse(patient);
  const form = resolveFormFromResponse(forms, response);
  if (form && response) {
    for (const row of specialCaseAnswers(form, response)) {
      const note = row.answer.notes?.trim();
      items.push({
        id: `preadmit-${row.item.code}`,
        severity: row.isRedFlag ? "high" : "medium",
        labelFa: note ? `${row.item.labelFa}: ${note}` : row.item.labelFa,
        jump: {
          type: "preadmit",
          sectionId: row.item.sectionId,
          itemCode: row.item.code,
        },
      });
    }
  }

  // موضوعات فرم‌های بالینی جلسه (از خلاصه chart)
  for (const summary of patient.clinicalChartSummaries ?? []) {
    for (const sec of summary.filledSections ?? []) {
      for (const a of sec.answers) {
        if (!clinicalChartAnswerIsSpecial(a)) continue;
        items.push({
          id: `clinical-${summary.responseId}-${a.itemCode}`,
          severity: a.isRedFlag ? "high" : "medium",
          labelFa: a.labelFa,
          jump: {
            type: "clinical",
            responseId: summary.responseId,
            sectionCode: sec.sectionCode,
            itemCode: a.itemCode,
          },
        });
      }
    }
  }

  return items;
}

export function riskBriefShouldCollapse(count: number): boolean {
  return count > RISK_BRIEF_COLLAPSE_AT;
}

/** اسکرول به لنگر پرونده + نبض کهربایی روی مقصد */
export function scrollChartAnchor(id: string, highlight = true): void {
  const el = document.getElementById(id);
  if (!el) return;
  el.scrollIntoView({ behavior: "smooth", block: "center" });
  if (!highlight) return;
  el.classList.remove("chart-anchor-pulse");
  // reflow تا animation دوباره اجرا شود
  void el.offsetWidth;
  el.classList.add("chart-anchor-pulse");
  window.setTimeout(() => el.classList.remove("chart-anchor-pulse"), 1800);
}
