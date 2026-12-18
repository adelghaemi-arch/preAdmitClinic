/*
 File: frontend/my/src/lib/clinical-form-engine.ts
 Description: منطق خالص فرم بالینی — صف تخصص‌نرم، ادغام prefill، قفل هویت پرونده، پنل هم‌تیم
 Parent Dependencies: types/clinic
 */

import type {
  FormAnswer,
  FormAnswerValue,
  FormDefinition,
  FormItemDefinition,
  PatientFullDto,
} from "@/types/clinic";
import {
  buildContext,
  getAnswer,
  isItemComplete,
  isItemVisible,
} from "@/lib/form-engine";
import { toFaDigits } from "@/lib/persian";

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

/** GUID سیستم (شناسه پرونده) — با کد پرسنلی سازمانی اشتباه نشود */
export function looksLikeGuid(value: string | null | undefined): boolean {
  const v = (value ?? "").trim();
  return /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(v);
}

/** شماره/کد پرسنلی — ورودی دستی پزشک؛ concept مشترک با شناسه پرونده ندارد */
export function isPersonnelNumberField(
  item: Pick<FormItemDefinition, "code" | "labelFa" | "coding">
): boolean {
  const code = item.code.toLowerCase();
  if (/personnel|perscode|employee.?code|emp.?no|emp.?code/.test(code)) return true;
  const label = item.labelFa.replace(/\s+/g, " ").trim();
  if (/شماره\s*پرسنلی|کد\s*پرسنلی|کدپرسنلی/.test(label)) return true;
  const tags = item.coding?.aiTags ?? [];
  return tags.some((t) => /personnelcode|personnel|employeecode/i.test(t));
}

/**
 * UC-SPC-11 — اگر coding قدیمی umls مشترک داشت، GUID شناسه پرونده روی «شماره پرسنلی» نماند.
 */
export function stripSpuriousGuidFromPersonnelAnswers(
  answers: FormAnswer[],
  items: Array<Pick<FormItemDefinition, "code" | "labelFa" | "coding">>
): FormAnswer[] {
  const personnel = new Set(items.filter(isPersonnelNumberField).map((i) => i.code));
  if (personnel.size === 0) return answers;
  return answers.map((a) => {
    if (!personnel.has(a.itemCode)) return a;
    const rawGuid = looksLikeGuid(a.valueRaw);
    const codeGuid = looksLikeGuid(a.valueCode != null ? String(a.valueCode) : null);
    if (!rawGuid && !codeGuid) return a;
    return { ...a, valueRaw: "", valueCode: null };
  });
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
    // ردیف پاسخ خود پزشک (حتی خالی عمدی) بر prefill مفهومی غلبه می‌کند
    if (own) {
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
    // خالی عمدی هم نگه داشته شود تا بعد از پاک‌سازی دوباره از prefill پر نشود
    out.push(own);
  }
  return out;
}

/** UC-SPC-12 — پنل هم‌تیم فقط سلول‌های پر‌شده (نه skipped و نه خالی) */
export function filterFilledPeerAnswers(rows: ClinicalPeerAnswerRow[]): ClinicalPeerAnswerRow[] {
  return (rows ?? []).filter((a) => !a.skippedByRule && hasAnswerValue(a));
}

const IDENTITY_PREFILL_KEYS = new Set([
  "fullname",
  "full_name",
  "firstname",
  "first_name",
  "lastname",
  "last_name",
  "nationalid",
  "national_id",
  "phone",
  "mobile",
  "patientid",
  "id",
  "birthdate",
  "birth_date",
  "gender",
  "age",
  "maritalstatus",
  "marital_status",
]);

/** فیلدهایی که از پرونده می‌آیند — پزشک نباید دوباره تایپ کند */
export function isClinicalIdentityPrefill(prefillKey: string | null | undefined): boolean {
  return IDENTITY_PREFILL_KEYS.has((prefillKey ?? "").trim().toLowerCase());
}

/** مقدار نمایشی هویت از Patient فعال (حتی اگر سرور هنوز prefill نکرده باشد) */
export function clinicalPrefillFromPatient(
  prefillKey: string | null | undefined,
  patient: Pick<
    PatientFullDto,
    "fullName" | "nationalId" | "phone" | "gender" | "age" | "maritalStatus" | "serverId" | "birthDate"
  >
): string {
  const key = (prefillKey ?? "").trim().toLowerCase();
  switch (key) {
    case "fullname":
    case "full_name":
      return patient.fullName?.trim() || "";
    case "nationalid":
    case "national_id":
      return patient.nationalId?.trim() || "";
    case "phone":
    case "mobile":
      return patient.phone?.trim() || "";
    case "gender":
      return patient.gender?.trim() || "";
    case "age":
      return patient.age != null ? String(patient.age) : "";
    case "maritalstatus":
    case "marital_status":
      return patient.maritalStatus?.trim() || "";
    case "birthdate":
    case "birth_date":
      return patient.birthDate?.trim() || "";
    case "patientid":
    case "id":
      return patient.serverId?.trim() || "";
    default:
      return "";
  }
}

/**
 * قفل ویرایش: هویت پرونده همیشه؛ یا readOnlyIfPrefill وقتی مقدار داریم.
 */
export function isClinicalFieldLocked(
  item: Pick<FormItemDefinition, "prefillFromPatient" | "readOnlyIfPrefill">,
  displayValue: string
): boolean {
  if (isClinicalIdentityPrefill(item.prefillFromPatient)) return true;
  if (item.readOnlyIfPrefill && displayValue.trim()) return true;
  return false;
}

/** زمینهٔ نشست پزشک/کلینیک برای پر کردن خودکار متا فرم بالینی */
export interface ClinicalSessionContext {
  actorFullName: string;
  clinicName: string;
  /** روز مدنی ایران YYYY-MM-DD */
  todayIso: string;
  /** برچسب شمسی خوانا برای نمایش */
  todayFa: string;
}

export type ClinicalAutoFill = {
  valueRaw: string;
  locked: boolean;
  sourceLabel: string;
};

/**
 * نویز UI در نوار «اطلاعات خودکار» — در پاسخ همچنان autofill می‌شود، فقط نشان داده نمی‌شود.
 * سن جدا از «تاریخ تولد (… ساله)» تکراری است.
 */
export function isClinicalSilentAutoMeta(
  item: Pick<FormItemDefinition, "labelFa" | "code" | "prefillFromPatient" | "coding">
): boolean {
  const key = (item.prefillFromPatient ?? "").trim().toLowerCase();
  if (key === "serverid" || key === "patientid" || key === "recordid") return true;
  // سن جداگانه؛ همان عدد کنار تاریخ تولد آمده
  if (key === "age") return true;
  const label = item.labelFa.replace(/\s+/g, " ").trim();
  if (/شناسه\s*پرونده|شماره\s*پرونده|کد\s*پرونده/.test(label)) return true;
  if (/^سن(\s*\(سال\))?$/.test(label)) return true;
  if (/record.?id|patient.?guid|server.?id/i.test(item.code)) return true;
  if (/(^|_)age$/i.test(item.code) || /_age_/i.test(item.code)) return true;
  const tags = item.coding?.aiTags ?? [];
  if (tags.some((t) => /recordid|serverid|patientid/i.test(t))) return true;
  if (tags.some((t) => /^age$/i.test(t))) return true;
  return false;
}

/**
 * مقدار خودکار برای فیلدهای تکراری همهٔ پرونده‌ها:
 * تاریخ امروز، پزشک لاگین، مرکز، نوع مطالعه از helpText، هویت پرونده.
 */
export function resolveClinicalAutoFill(
  item: FormItemDefinition,
  patient: Pick<
    PatientFullDto,
    "fullName" | "nationalId" | "phone" | "gender" | "age" | "maritalStatus" | "serverId" | "birthDate"
  >,
  session: ClinicalSessionContext
): ClinicalAutoFill | null {
  // شماره پرسنلی سازمانی است؛ GUID/شناسه پرونده را اینجا قفل نکن
  if (isPersonnelNumberField(item)) return null;

  const fromKey = clinicalPrefillFromPatient(item.prefillFromPatient, patient);
  if (fromKey) {
    return { valueRaw: fromKey, locked: true, sourceLabel: "از پرونده" };
  }

  const key = (item.prefillFromPatient ?? "").trim().toLowerCase();
  if (key === "today" || key === "todayiso" || key === "formdate") {
    return { valueRaw: session.todayIso, locked: true, sourceLabel: "امروز" };
  }
  if (key === "doctor" || key === "doctorname" || key === "actinguser" || key === "reporter") {
    if (session.actorFullName.trim()) {
      return { valueRaw: session.actorFullName.trim(), locked: true, sourceLabel: "پزشک لاگین" };
    }
  }
  if (key === "clinic" || key === "clinicname" || key === "center") {
    if (session.clinicName.trim()) {
      return { valueRaw: session.clinicName.trim(), locked: true, sourceLabel: "مرکز جاری" };
    }
  }

  const label = item.labelFa.replace(/\s+/g, " ").trim();
  const code = item.code.toLowerCase();
  const tags = (item.coding?.aiTags ?? []).map((t) => t.toLowerCase());

  if (tags.includes("formdate") || /تاریخ\s*(انجام|مراجعه|گزارش|ثبت)/.test(label)) {
    return { valueRaw: session.todayIso, locked: true, sourceLabel: "امروز" };
  }
  if (/پزشک\s*(گزارش|معالج|انجام)|گزارش‌?کننده/.test(label) || /reporter|physician|doctor/.test(code)) {
    if (session.actorFullName.trim()) {
      return { valueRaw: session.actorFullName.trim(), locked: true, sourceLabel: "پزشک لاگین" };
    }
  }
  if (/مرکز\s*(انجام|گزارش)|نام\s*مرکز|کلینیک/.test(label) || /center|facility|clinic/.test(code)) {
    if (session.clinicName.trim()) {
      return { valueRaw: session.clinicName.trim(), locked: true, sourceLabel: "مرکز جاری" };
    }
  }
  if (/شناسه\s*پرونده|شماره\s*پرونده|کد\s*پرونده/.test(label)) {
    const id = patient.serverId?.trim();
    if (id) return { valueRaw: id, locked: true, sourceLabel: "از پرونده" };
  }
  if ((/^سن$/.test(label) || label === "سن (سال)") && patient.age != null) {
    return { valueRaw: String(patient.age), locked: true, sourceLabel: "از پرونده" };
  }
  if (/نوع\s*(مطالعه|آزمون|تست|بررسی)/.test(label) && item.helpText.trim()) {
    return { valueRaw: item.helpText.trim(), locked: true, sourceLabel: "قالب فرم" };
  }
  if (/نام\s*(و\s*)?نام\s*خانوادگی|نام کامل/.test(label) && patient.fullName?.trim()) {
    return { valueRaw: patient.fullName.trim(), locked: true, sourceLabel: "از پرونده" };
  }

  return null;
}

/** میان‌بر لمسی مقادیر تیپیک برای فیلدهای عددی (تبلت) */
export function clinicalNumberQuickTips(item: FormItemDefinition): string[] {
  const blob = `${item.labelFa} ${item.code}`.toLowerCase();
  if (/سیستول|systol|sbp/.test(blob)) return ["110", "120", "130", "140", "150", "160"];
  if (/دیاستول|diastol|dbp/.test(blob)) return ["70", "75", "80", "85", "90", "100"];
  if (/ضربان|heart.?rate|\bhr\b|atrial|vent/.test(blob)) return ["60", "70", "72", "80", "90", "100"];
  if (/تنفس|resp|rr\b/.test(blob)) return ["12", "14", "16", "18", "20"];
  if (/دما|temp|°c|سانتی/.test(blob)) return ["36.5", "36.8", "37", "37.5", "38"];
  if (/قد|height|cm/.test(blob) && !/bmi|توده/.test(blob)) return ["155", "160", "165", "170", "175", "180"];
  if (/وزن|weight|kg/.test(blob)) return ["55", "60", "70", "80", "90", "100"];
  if (/\bpr\b|فاصله\s*pr/.test(blob)) return ["120", "140", "160", "180", "200"];
  if (/qrs/.test(blob) && !/axis/.test(blob)) return ["80", "90", "100", "110", "120"];
  if (/qtc/.test(blob)) return ["400", "420", "440", "460", "480"];
  if (/\bqt\b|فاصله\s*qt/.test(blob)) return ["360", "380", "400", "420", "440"];
  if (/axis|محور/.test(blob)) return ["-30", "0", "30", "60", "90"];
  return [];
}

export type ClinicalSubmitValidation = {
  ok: boolean;
  missingCodes: string[];
  missingLabels: string[];
  message: string;
};

/**
 * قبل از ارسال نهایی — فیلدهای اجباریِ دیده‌شده را چک می‌کند (نه پیش‌نویس).
 * autofill قفل‌شده اگر خالی مانده باشد هم در لیست کمبود می‌آید.
 */
export function validateClinicalFormSubmit(
  form: FormDefinition,
  answers: FormAnswer[],
  patient: Pick<PatientFullDto, "gender" | "age" | "maritalStatus" | "birthDate">,
  opts: {
    visibleCodes: Set<string>;
    includeAudienceHidden: boolean;
  }
): ClinicalSubmitValidation {
  const ctx = buildContext(patient, answers, form);
  const missingCodes: string[] = [];
  const missingLabels: string[] = [];

  for (const item of form.items) {
    if (!item.required) continue;
    if (opts.visibleCodes.size > 0 && !opts.visibleCodes.has(item.code) && !opts.includeAudienceHidden) {
      continue;
    }
    const audienceOk = isItemVisible(item, ctx);
    if (!audienceOk && !opts.includeAudienceHidden) continue;

    const ans = getAnswer(answers, item.code);
    if (!isItemComplete(item, ans, true)) {
      missingCodes.push(item.code);
      missingLabels.push(item.labelFa.trim() || item.code);
    }
  }

  if (!missingCodes.length) {
    return { ok: true, missingCodes: [], missingLabels: [], message: "" };
  }

  const first = missingLabels[0] ?? "فیلد اجباری";
  const more =
    missingLabels.length > 1
      ? ` (+${toFaDigits(missingLabels.length - 1)})`
      : "";
  return {
    ok: false,
    missingCodes,
    missingLabels,
    // متن کوتاه؛ UI با اسکرول/تپش به فیلد می‌رود
    message: `«${first}» هنوز خالی است${more}.`,
  };
}