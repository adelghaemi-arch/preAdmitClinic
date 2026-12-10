/*
 File: frontend/my/src/lib/clinical-form-engine.ts
 Description: منطق خالص فرم بالینی — صف تخصص‌نرم، ادغام prefill، پنل هم‌تیم
 Parent Dependencies: types/clinic
 */

import type { FormAnswer, FormAnswerValue } from "@/types/clinic";

export interface ClinicalQueueRow {
  formId: string;
  code: string;
  title: string;
  priorityRank: number;
  audienceMatch: boolean;
  specialtyMatch?: boolean;
  myResponseStatus?: string | null;
}

export interface ClinicalPrefillRow {
  itemCode: string;
  valueCode?: string | null;
  valueRaw?: string | null;
  notes?: string | null;
  skippedByRule?: boolean;
}

export interface ClinicalPeerAnswerRow {
  itemCode: string;
  valueCode?: string | null;
  valueRaw?: string | null;
  notes?: string | null;
  skippedByRule?: boolean;
}

/** UC-SPC-09/20 — مخاطب → رتبه سرور (شامل تخصص) → عنوان */
export function sortClinicalFormQueue(rows: ClinicalQueueRow[]): ClinicalQueueRow[] {
  return [...rows].sort((a, b) => {
    const matchDelta = Number(b.audienceMatch) - Number(a.audienceMatch);
    if (matchDelta !== 0) return matchDelta;
    const specDelta = Number(b.specialtyMatch ?? false) - Number(a.specialtyMatch ?? false);
    if (specDelta !== 0) return specDelta;
    if (a.priorityRank !== b.priorityRank) return a.priorityRank - b.priorityRank;
    return a.title.localeCompare(b.title, "fa");
  });
}

function hasAnswerValue(row: { valueCode?: string | null; valueRaw?: string | null }): boolean {
  return Boolean(row.valueCode?.trim() || row.valueRaw?.trim());
}

/** UC-SPC-11 — پاسخ ذخیره‌شدهٔ پزشک بر prefill مفهومی/دموگرافیک غلبه می‌کند */
export function mergePrefillAnswers(
  ownAnswers: FormAnswer[] | null | undefined,
  prefillRows: ClinicalPrefillRow[] | null | undefined
): FormAnswer[] {
  const ownByCode = new Map((ownAnswers ?? []).map((a) => [a.itemCode, a]));
  const out: FormAnswer[] = [];
  const seen = new Set<string>();

  for (const row of prefillRows ?? []) {
    const code = row.itemCode;
    if (!code || seen.has(code)) continue;
    seen.add(code);
    const own = ownByCode.get(code);
    if (own && hasAnswerValue(own)) {
      out.push(own);
      continue;
    }
    const rawCode = row.valueCode != null ? String(row.valueCode) : null;
    const valueCode =
      rawCode === "yes" || rawCode === "no" || rawCode === "unknown" ? (rawCode as FormAnswerValue) : null;
    out.push({
      itemCode: code,
      valueCode,
      valueRaw: row.valueRaw != null ? String(row.valueRaw) : "",
      notes: row.notes != null ? String(row.notes) : "",
      skippedByRule: Boolean(row.skippedByRule),
    });
  }

  for (const own of ownAnswers ?? []) {
    if (seen.has(own.itemCode)) continue;
    if (hasAnswerValue(own)) out.push(own);
  }
  return out;
}

/** UC-SPC-12 — پنل هم‌تیم فقط سلول‌های پر‌شده (نه skipped و نه خالی) */
export function filterFilledPeerAnswers(rows: ClinicalPeerAnswerRow[]): ClinicalPeerAnswerRow[] {
  return (rows ?? []).filter((a) => !a.skippedByRule && hasAnswerValue(a));
}