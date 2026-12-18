/*
 File: frontend/my/src/lib/clinical-field-memory.ts
 Description: حافظهٔ محلی مقادیر پرتکرار فیلدهای متنی بالینی — per پزشک + مفهوم
 Parent Dependencies: none
 */

export type ClinicalFieldMemoryEntry = {
  value: string;
  count: number;
  lastUsed: number;
};

const STORAGE_PREFIX = "nabz_clinical_field_mem:";
const MAX_STORED = 12;
const MAX_SUGGESTIONS = 5;
const MIN_VALUE_LEN = 2;

type ItemMemoryMeta = {
  code?: string | null;
  coding?: {
    aiTags?: string[] | null;
    snomed?: string[] | null;
  } | null;
};

function storageKey(actorKey: string, fieldKey: string): string {
  return `${STORAGE_PREFIX}${actorKey.trim()}:${fieldKey.trim()}`;
}

/** کلید پایدار مفهوم — اولویت: aiTag → snomed → code آیتم */
export function clinicalFieldMemoryConceptKey(item: ItemMemoryMeta): string {
  const tag = (item.coding?.aiTags ?? []).map((t) => t.trim()).find(Boolean);
  if (tag) return `tag:${tag.toLowerCase()}`;
  const snomed = (item.coding?.snomed ?? []).map((t) => t.trim()).find(Boolean);
  if (snomed) return `snomed:${snomed}`;
  return `code:${(item.code ?? "").trim().toLowerCase() || "unknown"}`;
}

function normalizeValue(raw: string): string {
  return raw.replace(/\s+/g, " ").trim();
}

function sortEntries(entries: ClinicalFieldMemoryEntry[]): ClinicalFieldMemoryEntry[] {
  return [...entries].sort((a, b) => {
    if (b.count !== a.count) return b.count - a.count;
    return b.lastUsed - a.lastUsed;
  });
}

export function readClinicalFieldMemory(
  actorKey: string | null | undefined,
  fieldKey: string
): ClinicalFieldMemoryEntry[] {
  if (!actorKey?.trim() || !fieldKey.trim() || typeof window === "undefined") return [];
  try {
    const raw = window.localStorage.getItem(storageKey(actorKey, fieldKey));
    if (!raw) return [];
    const parsed = JSON.parse(raw) as unknown;
    if (!Array.isArray(parsed)) return [];
    const out: ClinicalFieldMemoryEntry[] = [];
    for (const row of parsed) {
      if (!row || typeof row !== "object") continue;
      const value = normalizeValue(String((row as ClinicalFieldMemoryEntry).value ?? ""));
      const count = Number((row as ClinicalFieldMemoryEntry).count);
      const lastUsed = Number((row as ClinicalFieldMemoryEntry).lastUsed);
      if (!value || !Number.isFinite(count) || !Number.isFinite(lastUsed)) continue;
      out.push({ value, count: Math.max(1, Math.floor(count)), lastUsed });
    }
    return sortEntries(out).slice(0, MAX_STORED);
  } catch {
    return [];
  }
}

function writeClinicalFieldMemory(
  actorKey: string,
  fieldKey: string,
  entries: ClinicalFieldMemoryEntry[]
): void {
  if (typeof window === "undefined") return;
  try {
    window.localStorage.setItem(
      storageKey(actorKey, fieldKey),
      JSON.stringify(sortEntries(entries).slice(0, MAX_STORED))
    );
  } catch {
    /* quota / private mode */
  }
}

/** ثبت مقدار پس از blur/ذخیره؛ خالی یا خیلی کوتاه نادیده */
export function rememberClinicalFieldValue(
  actorKey: string | null | undefined,
  fieldKey: string,
  rawValue: string,
  now = Date.now()
): ClinicalFieldMemoryEntry[] {
  if (!actorKey?.trim() || !fieldKey.trim()) return [];
  const value = normalizeValue(rawValue);
  if (value.length < MIN_VALUE_LEN) return readClinicalFieldMemory(actorKey, fieldKey);

  const prev = readClinicalFieldMemory(actorKey, fieldKey);
  const idx = prev.findIndex((e) => e.value === value);
  let next: ClinicalFieldMemoryEntry[];
  if (idx >= 0) {
    next = prev.map((e, i) =>
      i === idx ? { ...e, count: e.count + 1, lastUsed: now } : e
    );
  } else {
    next = [...prev, { value, count: 1, lastUsed: now }];
  }
  next = sortEntries(next).slice(0, MAX_STORED);
  writeClinicalFieldMemory(actorKey, fieldKey, next);
  return next;
}

/** پیشنهادهای UI — بدون تکرار مقدار فعلی */
export function listClinicalFieldSuggestions(
  actorKey: string | null | undefined,
  fieldKey: string,
  excludeCurrent?: string | null
): string[] {
  const exclude = normalizeValue(excludeCurrent ?? "");
  return readClinicalFieldMemory(actorKey, fieldKey)
    .map((e) => e.value)
    .filter((v) => v !== exclude)
    .slice(0, MAX_SUGGESTIONS);
}

/** کلیک دوباره روی گزینهٔ انتخاب‌شده → پاک؛ وگرنه همان گزینه */
export function toggleClinicalSelectValue(current: string | null | undefined, next: string): string {
  return (current ?? "") === next ? "" : next;
}

/** yn_unk: کلیک دوباره همان گزینه → بدون پاسخ */
export function toggleClinicalYnCode(
  current: string | null | undefined,
  next: "yes" | "no" | "unknown"
): string | null {
  return current === next ? null : next;
}
