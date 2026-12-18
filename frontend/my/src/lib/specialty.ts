/*
 File: frontend/my/src/lib/specialty.ts
 Description: برچسب فارسی کد تخصص پزشک (SpecialtyCode)
 Parent Dependencies: —
 */

const SPECIALTY_LABELS: Record<string, string> = {
  gp: "پزشک عمومی",
  cardio: "متخصص قلب و عروق",
  gyn: "متخصص زنان و زایمان",
  pulmo: "فوق‌تخصص ریه",
  derm: "متخصص پوست",
  ortho: "متخصص ارتوپدی",
  neuro: "متخصص مغز و اعصاب",
  ent: "متخصص گوش و حلق و بینی",
  endo: "متخصص غدد",
  gastro: "متخصص گوارش",
  uro: "متخصص ارولوژی",
  psych: "روان‌پزشک",
  radiology: "متخصص رادیولوژی",
  ecg: "نوار قلب",
};

/** برچسب نمایشی تخصص؛ کد ناشناخته → null */
export function specialtyLabel(code: string | null | undefined): string | null {
  if (!code?.trim()) return null;
  return SPECIALTY_LABELS[code.trim().toLowerCase()] ?? null;
}
