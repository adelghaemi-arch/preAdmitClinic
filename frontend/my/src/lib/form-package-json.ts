/*
 File: frontend/my/src/lib/form-package-json.ts
 Description: اعتبارسنجی و نگاشت سند JSON تک‌فرم (schema v3 / FormPackageFormDto)
 Parent Dependencies: types/clinic
 */

import type { FormDefinition } from "@/types/clinic";

/** اشکال API برای apply structure-from-json (camelCase). */
export interface FormPackageFormDocument {
  code: string;
  title: string;
  version: number;
  status: string;
  sortOrder: number;
  warningText?: string | null;
  targetAudienceJson: string;
  sections: Array<{
    code: string;
    title: string;
    sortOrder: number;
    timeWindowHint?: string | null;
    guideText?: string | null;
  }>;
  items: Array<{
    sectionCode: string;
    code: string;
    labelFa: string;
    inputType: string;
    required: boolean;
    sortOrder: number;
    visibilityRulesJson: string;
    helpText?: string | null;
    notesPolicy?: string;
    prefillFromPatient?: string | null;
    readOnlyIfPrefill?: boolean;
    selectOptionsJson?: string | null;
    codingJson: string;
  }>;
  specialtyTagsJson?: string | null;
  channel?: { activeVersion?: number | null; previewVersion?: number | null } | null;
}

export interface FormPackageJsonValidation {
  ok: boolean;
  errors: string[];
  document?: FormPackageFormDocument;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

/** استخراج سند تک‌فرم از بسته کامل یا سند تکی. */
export function extractFormPackageDocument(parsed: unknown): unknown {
  if (!isRecord(parsed)) return parsed;
  if (Array.isArray(parsed.forms) && parsed.forms.length === 1) return parsed.forms[0];
  if (Array.isArray(parsed.forms) && parsed.forms.length > 1) {
    throw new Error("فقط یک فرم در JSON استودیو مجاز است.");
  }
  return parsed;
}

export function validateFormPackageJsonText(text: string): FormPackageJsonValidation {
  const errors: string[] = [];
  let parsed: unknown;
  try {
    parsed = JSON.parse(text);
  } catch {
    return { ok: false, errors: ["JSON نامعتبر است."] };
  }

  try {
    parsed = extractFormPackageDocument(parsed);
  } catch (e) {
    return { ok: false, errors: [e instanceof Error ? e.message : "ساختار بسته نامعتبر است."] };
  }

  if (!isRecord(parsed)) {
    return { ok: false, errors: ["سند فرم باید شیء JSON باشد."] };
  }

  const code = String(parsed.code ?? "").trim();
  const title = String(parsed.title ?? "").trim();
  if (!code) errors.push("فیلد code الزامی است.");
  if (!title) errors.push("فیلد title الزامی است.");

  const sectionsRaw = parsed.sections;
  const itemsRaw = parsed.items;
  if (!Array.isArray(sectionsRaw) || sectionsRaw.length === 0) errors.push("حداقل یک section لازم است.");
  if (!Array.isArray(itemsRaw)) errors.push("فیلد items باید آرایه باشد.");

  const sections: FormPackageFormDocument["sections"] = [];
  const sectionCodes = new Set<string>();
  if (Array.isArray(sectionsRaw)) {
    sectionsRaw.forEach((sec, idx) => {
      if (!isRecord(sec)) {
        errors.push(`section[${idx}] نامعتبر است.`);
        return;
      }
      const sCode = String(sec.code ?? "").trim();
      if (!sCode) errors.push(`section[${idx}].code خالی است.`);
      sectionCodes.add(sCode);
      sections.push({
        code: sCode,
        title: String(sec.title ?? ""),
        sortOrder: Number(sec.sortOrder ?? idx + 1),
        timeWindowHint: sec.timeWindowHint != null ? String(sec.timeWindowHint) : null,
        guideText: sec.guideText != null ? String(sec.guideText) : null,
      });
    });
  }

  const items: FormPackageFormDocument["items"] = [];
  if (Array.isArray(itemsRaw)) {
    itemsRaw.forEach((it, idx) => {
      if (!isRecord(it)) {
        errors.push(`items[${idx}] نامعتبر است.`);
        return;
      }
      const sectionCode = String(it.sectionCode ?? "").trim();
      const itemCode = String(it.code ?? "").trim();
      if (!sectionCode) errors.push(`items[${idx}].sectionCode خالی است.`);
      if (!itemCode) errors.push(`items[${idx}].code خالی است.`);
      if (sectionCode && !sectionCodes.has(sectionCode)) {
        errors.push(`items[${idx}] به بخش ناشناخته ${sectionCode} اشاره دارد.`);
      }
      const visibilityRulesJson =
        typeof it.visibilityRulesJson === "string"
          ? it.visibilityRulesJson
          : JSON.stringify(it.visibilityRules ?? []);
      const codingJson =
        typeof it.codingJson === "string" ? it.codingJson : JSON.stringify(it.coding ?? {});
      items.push({
        sectionCode,
        code: itemCode,
        labelFa: String(it.labelFa ?? ""),
        inputType: String(it.inputType ?? "yn_unk"),
        required: Boolean(it.required),
        sortOrder: Number(it.sortOrder ?? idx + 1),
        visibilityRulesJson,
        helpText: it.helpText != null ? String(it.helpText) : null,
        notesPolicy: it.notesPolicy != null ? String(it.notesPolicy) : "never",
        prefillFromPatient: it.prefillFromPatient != null ? String(it.prefillFromPatient) : null,
        readOnlyIfPrefill: Boolean(it.readOnlyIfPrefill),
        selectOptionsJson:
          typeof it.selectOptionsJson === "string"
            ? it.selectOptionsJson
            : it.selectOptions != null
              ? JSON.stringify(it.selectOptions)
              : null,
        codingJson,
      });
    });
  }

  if (errors.length) return { ok: false, errors };

  const targetAudienceJson =
    typeof parsed.targetAudienceJson === "string"
      ? parsed.targetAudienceJson
      : JSON.stringify(parsed.targetAudience ?? {});

  const doc: FormPackageFormDocument = {
    code,
    title,
    version: Number(parsed.version ?? 1),
    status: String(parsed.status ?? "draft").toLowerCase(),
    sortOrder: Number(parsed.sortOrder ?? 1),
    warningText: parsed.warningText != null ? String(parsed.warningText) : null,
    targetAudienceJson,
    sections,
    items,
    specialtyTagsJson:
      typeof parsed.specialtyTagsJson === "string"
        ? parsed.specialtyTagsJson
        : parsed.specialtyTags != null
          ? JSON.stringify(parsed.specialtyTags)
          : null,
    channel: isRecord(parsed.channel)
      ? {
          activeVersion: parsed.channel.activeVersion != null ? Number(parsed.channel.activeVersion) : null,
          previewVersion: parsed.channel.previewVersion != null ? Number(parsed.channel.previewVersion) : null,
        }
      : null,
  };

  return { ok: true, errors: [], document: doc };
}

export function formDefinitionToPackageDocument(form: FormDefinition): FormPackageFormDocument {
  const sectionCodeById = new Map(form.sections.map((s) => [s.id, s.code]));
  return {
    code: form.code,
    title: form.title,
    version: form.version,
    status: form.status,
    sortOrder: form.sortOrder,
    warningText: form.warningText || null,
    targetAudienceJson: JSON.stringify({
      gender: form.targetAudience.gender,
      ageMin: form.targetAudience.ageMin,
      ageMax: form.targetAudience.ageMax,
      maritalStatuses: form.targetAudience.maritalStatuses ?? [],
    }),
    sections: form.sections.map((s) => ({
      code: s.code,
      title: s.title,
      sortOrder: s.sortOrder,
      timeWindowHint: s.timeWindowHint || null,
      guideText: s.guideText || null,
    })),
    items: form.items.map((it) => ({
      sectionCode: sectionCodeById.get(it.sectionId) ?? "",
      code: it.code,
      labelFa: it.labelFa,
      inputType: it.inputType,
      required: it.required,
      sortOrder: it.sortOrder,
      visibilityRulesJson: JSON.stringify(it.visibilityRules ?? []),
      helpText: it.helpText || null,
      notesPolicy: it.notesPolicy,
      prefillFromPatient: it.prefillFromPatient,
      readOnlyIfPrefill: it.readOnlyIfPrefill,
      selectOptionsJson: it.selectOptions != null ? JSON.stringify(it.selectOptions) : null,
      codingJson: JSON.stringify(it.coding),
    })),
  };
}

/** پیش‌نمایش ساده بدون رندرر کامل پیش‌پذیرش. */
export function previewLinesFromPackageDocument(doc: FormPackageFormDocument): string[] {
  const secTitle = new Map(doc.sections.map((s) => [s.code, s.title]));
  return doc.items
    .slice()
    .sort((a, b) => a.sortOrder - b.sortOrder)
    .map((it) => {
      const sec = secTitle.get(it.sectionCode) ?? it.sectionCode;
      return `${sec} · ${it.code} — ${it.labelFa} (${it.inputType})`;
    });
}

export function stringifyFormPackageDocument(doc: FormPackageFormDocument, pretty = true): string {
  return JSON.stringify(doc, null, pretty ? 2 : 0);
}