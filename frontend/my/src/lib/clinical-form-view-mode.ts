/*
 File: frontend/my/src/lib/clinical-form-view-mode.ts
 Description: حالت نمایش فرم بالینی — مرحله‌ای (ویزارد) یا یکجا؛ ترجیح محلی پزشک
 Parent Dependencies: none
 */

export type ClinicalFormViewMode = "wizard" | "flat";

const STORAGE_PREFIX = "nabz_clinical_form_view:";

function storageKey(actorKey: string): string {
  return `${STORAGE_PREFIX}${actorKey.trim()}`;
}

export function parseClinicalFormViewMode(raw: string | null | undefined): ClinicalFormViewMode | null {
  if (raw === "wizard" || raw === "flat") return raw;
  return null;
}

export function readClinicalFormViewMode(
  actorKey: string | null | undefined
): ClinicalFormViewMode | null {
  if (!actorKey?.trim() || typeof window === "undefined") return null;
  try {
    return parseClinicalFormViewMode(window.localStorage.getItem(storageKey(actorKey)));
  } catch {
    return null;
  }
}

export function writeClinicalFormViewMode(
  actorKey: string | null | undefined,
  mode: ClinicalFormViewMode
): void {
  if (!actorKey?.trim() || typeof window === "undefined") return;
  try {
    window.localStorage.setItem(storageKey(actorKey), mode);
  } catch {
    /* quota */
  }
}

/** پیش‌فرض: چندبخشی → مرحله‌ای؛ تک‌بخش → یکجا */
export function defaultClinicalFormViewMode(sectionCount: number): ClinicalFormViewMode {
  return sectionCount >= 2 ? "wizard" : "flat";
}

export function resolveClinicalFormViewMode(
  actorKey: string | null | undefined,
  sectionCount: number
): ClinicalFormViewMode {
  const saved = readClinicalFormViewMode(actorKey);
  if (saved) return saved;
  return defaultClinicalFormViewMode(sectionCount);
}

export function clampClinicalSectionIndex(index: number, sectionCount: number): number {
  if (sectionCount <= 0) return 0;
  if (!Number.isFinite(index)) return 0;
  return Math.max(0, Math.min(Math.floor(index), sectionCount - 1));
}

export type ClinicalFillSectionSlice = {
  id: string;
  title: string;
  sortOrder: number;
  itemCount: number;
  filledCount: number;
};

/** فقط بخش‌هایی که حداقل یک آیتم قابل‌نمایش (غیر قفل خودکار) دارند */
export function filterClinicalFillSections<T extends { id: string; title: string; sortOrder: number }>(
  sections: T[],
  itemCounts: Map<string, { total: number; filled: number }>
): Array<T & { itemCount: number; filledCount: number }> {
  return [...sections]
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .map((sec) => {
      const c = itemCounts.get(sec.id) ?? { total: 0, filled: 0 };
      return { ...sec, itemCount: c.total, filledCount: c.filled };
    })
    .filter((sec) => sec.itemCount > 0);
}
