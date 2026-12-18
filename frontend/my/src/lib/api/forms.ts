/*
 File: frontend/my/src/lib/api/forms.ts
 Description: نگاشت ساختار فرم API + draft/submit + خواندن responses (مالک و پزشک)
 Parent Dependencies: api/http, types/clinic
 */

import { apiFetch, ApiError, getApiBaseUrl, readApiToken } from "@/lib/api/http";
import type { FormPackageFormDocument } from "@/lib/form-package-json";
import type {
  FormAnswer,
  FormAnswerValue,
  FormDefinition,
  FormItemDefinition,
  FormPublishStatus,
  FormResponseStatus,
  FormSectionDefinition,
  FormVisibilityRule,
} from "@/types/clinic";

export interface ApiFormStructure {
  id: string;
  code: string;
  title: string;
  status: string;
  version: number;
  isActive?: boolean;
  isPreview?: boolean;
  targetAudienceJson: string;
  warningText?: string | null;
  sections: Array<{ id: string; code: string; title: string; sortOrder: number; guideText?: string | null }>;
  items: Array<{
    id: string;
    sectionId: string;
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
}

function parseJson<T>(raw: string | null | undefined, fallback: T): T {
  try {
    if (!raw) return fallback;
    return JSON.parse(raw) as T;
  } catch {
    return fallback;
  }
}

export function mapApiFormStructure(s: ApiFormStructure, sortOrder = 0): FormDefinition {
  const audience = parseJson<{
    gender?: string;
    ageMin?: number | null;
    ageMax?: number | null;
    maritalStatuses?: string[];
  }>(s.targetAudienceJson, {});
  const gender =
    audience.gender === "مرد" || audience.gender === "زن" || audience.gender === "همه"
      ? audience.gender
      : "همه";
  const statusRaw = (s.status ?? "draft").toLowerCase();
  const status: FormPublishStatus =
    statusRaw === "published" ? "published" : statusRaw === "archived" ? "archived" : "draft";

  const sections: FormSectionDefinition[] = (s.sections ?? []).map((sec) => ({
    id: sec.id,
    formId: s.id,
    code: sec.code,
    title: sec.title,
    sortOrder: sec.sortOrder,
    timeWindowHint: "",
    guideText: sec.guideText ?? "",
  }));

  const items: FormItemDefinition[] = (s.items ?? []).map((it) => {
    const coding = parseJson<FormItemDefinition["coding"]>(it.codingJson, {
      snomed: [],
      loinc: [],
      icd10: [],
      umls: [],
      conceptKind: "symptom",
      aiTags: [],
    });
    return {
      id: it.id,
      sectionId: it.sectionId,
      code: it.code,
      labelFa: it.labelFa,
      inputType: (it.inputType as FormItemDefinition["inputType"]) || "yn_unk",
      required: it.required,
      sortOrder: it.sortOrder,
      visibilityRules: parseJson<FormVisibilityRule[]>(it.visibilityRulesJson, []),
      helpText: it.helpText ?? "",
      notesPolicy: (it.notesPolicy as FormItemDefinition["notesPolicy"]) || "never",
      prefillFromPatient: it.prefillFromPatient ?? null,
      readOnlyIfPrefill: Boolean(it.readOnlyIfPrefill),
      selectOptions: parseJson<string[] | null>(it.selectOptionsJson, null),
      coding: {
        snomed: coding.snomed ?? [],
        loinc: coding.loinc ?? [],
        icd10: coding.icd10 ?? [],
        umls: coding.umls ?? [],
        conceptKind: coding.conceptKind ?? "symptom",
        aiTags: coding.aiTags ?? [],
        redFlagOnYes: coding.redFlagOnYes,
      },
    };
  });

  return {
    id: s.id,
    code: s.code,
    title: s.title,
    version: s.version,
    status,
    sortOrder,
    isActive: Boolean(s.isActive),
    isPreview: Boolean(s.isPreview),
    warningText: s.warningText ?? "",
    targetAudience: {
      gender,
      ageMin: audience.ageMin ?? null,
      ageMax: audience.ageMax ?? null,
      maritalStatuses: audience.maritalStatuses ?? [],
    },
    sections,
    items,
  };
}

/** api/forms فقط Kind=PreAdmit برمی‌گرداند؛ اگر kind به payload اضافه شد، فیلتر دفاع دوم است */
export function filterPreAdmitWorkspaceForms(forms: FormDefinition[]): FormDefinition[] {
  return forms.filter((f) => {
    const kind = (f as FormDefinition & { kind?: string }).kind;
    return !kind || kind.toLowerCase() === "preadmit";
  });
}

const GUID_RE = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function isApiGuid(id: string): boolean {
  return GUID_RE.test(id);
}

export interface ApiFormSummary {
  id: string;
  code: string;
  title: string;
  status: string;
  version: number;
  isActive?: boolean;
  isPreview?: boolean;
}

export interface FormChannelState {
  code: string;
  activeFormId: string | null;
  activeVersion: number | null;
  previewFormId: string | null;
  previewVersion: number | null;
}

export async function fetchClinicForms(
  clinicId: string,
  channel: "active" | "preview" = "active"
): Promise<FormDefinition[]> {
  const structures = await apiFetch<ApiFormStructure[]>(
    `/api/forms/structures?clinicId=${encodeURIComponent(clinicId)}&channel=${channel}`,
  );
  return filterPreAdmitWorkspaceForms(
    structures
      .map((s, idx) => mapApiFormStructure(s, idx + 1))
      .filter((f) => f.status !== "archived")
      .sort((a, b) => a.sortOrder - b.sortOrder || a.code.localeCompare(b.code))
  );
}

export async function downloadFormPackageJson(clinicId: string): Promise<void> {
  const data = await apiFetch<unknown>(`/api/forms/package?clinicId=${encodeURIComponent(clinicId)}`);
  const blob = new Blob([JSON.stringify(data, null, 2)], { type: "application/json" });
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = "form-package.json";
  a.click();
  URL.revokeObjectURL(url);
}

export async function downloadFormPackageExcel(clinicId: string): Promise<void> {
  const token = readApiToken();
  const res = await fetch(
    `${getApiBaseUrl()}/api/forms/package.xlsx?clinicId=${encodeURIComponent(clinicId)}`,
    {
      headers: token ? { Authorization: `Bearer ${token}` } : {},
    },
  );
  if (!res.ok) throw new Error("دانلود Excel انجام نشد.");
  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = "form-package.xlsx";
  a.click();
  URL.revokeObjectURL(url);
}

export async function uploadFormPackageJson(clinicId: string, file: File): Promise<{ importedForms: number }> {
  const text = await file.text();
  const body = JSON.parse(text) as unknown;
  return apiFetch(`/api/forms/package?clinicId=${encodeURIComponent(clinicId)}`, {
    method: "POST",
    body,
  });
}

export async function upsertForm(
  clinicId: string,
  body: {
    formId?: string | null;
    code: string;
    title: string;
    warningText?: string | null;
    targetAudienceJson: string;
  }
): Promise<ApiFormSummary> {
  return apiFetch<ApiFormSummary>(`/api/forms?clinicId=${encodeURIComponent(clinicId)}`, {
    method: "POST",
    body: {
      formId: body.formId && isApiGuid(body.formId) ? body.formId : null,
      code: body.code,
      title: body.title,
      warningText: body.warningText ?? null,
      targetAudienceJson: body.targetAudienceJson,
    },
  });
}

export function formDefinitionToStructurePayload(form: FormDefinition) {
  const sectionCodeById = new Map(form.sections.map((s) => [s.id, s.code]));
  const sections = form.sections.map((s) => ({
    id: isApiGuid(s.id) ? s.id : null,
    code: s.code,
    title: s.title,
    sortOrder: s.sortOrder,
    guideText: s.guideText || null,
  }));
  const items = form.items.map((it) => {
    const sectionCode = sectionCodeById.get(it.sectionId) ?? form.sections[0]?.code ?? "";
    return {
      id: isApiGuid(it.id) ? it.id : null,
      sectionCode,
      code: it.code,
      labelFa: it.labelFa,
      inputType: it.inputType,
      required: it.required,
      sortOrder: it.sortOrder,
      visibilityRulesJson: JSON.stringify(it.visibilityRules ?? []),
      helpText: it.helpText || null,
      selectOptionsJson: it.selectOptions != null ? JSON.stringify(it.selectOptions) : null,
      codingJson: JSON.stringify(it.coding ?? {}),
    };
  });
  return { sections, items };
}

export async function upsertFormStructure(formId: string, form: FormDefinition): Promise<void> {
  const { sections, items } = formDefinitionToStructurePayload(form);
  await apiFetch(`/api/forms/${encodeURIComponent(formId)}/structure`, {
    method: "PUT",
    body: { sections, items },
  });
}

export async function publishForm(formId: string, setActive = true): Promise<void> {
  await apiFetch(`/api/forms/${encodeURIComponent(formId)}/publish?setActive=${setActive ? "true" : "false"}`, {
    method: "POST",
  });
}

export async function forkForm(formId: string): Promise<ApiFormSummary> {
  return apiFetch<ApiFormSummary>(`/api/forms/${encodeURIComponent(formId)}/fork`, { method: "POST" });
}

export async function setFormChannel(
  clinicId: string,
  code: string,
  body: { activeFormId?: string | null; previewFormId?: string | null }
): Promise<void> {
  await apiFetch(`/api/forms/channels/${encodeURIComponent(code)}?clinicId=${encodeURIComponent(clinicId)}`, {
    method: "PUT",
    body: {
      activeFormId: body.activeFormId ?? null,
      previewFormId: body.previewFormId ?? null,
    },
  });
}

export async function getFormChannel(clinicId: string, code: string): Promise<FormChannelState | null> {
  try {
    return await apiFetch<FormChannelState>(
      `/api/forms/channels/${encodeURIComponent(code)}?clinicId=${encodeURIComponent(clinicId)}`
    );
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null;
    throw e;
  }
}

export async function applyFormStructureFromJson(
  formId: string,
  packageForm: FormPackageFormDocument
): Promise<void> {
  await apiFetch(`/api/forms/${encodeURIComponent(formId)}/structure-from-json`, {
    method: "POST",
    body: packageForm,
  });
}

export async function listFormVersions(clinicId: string, code: string): Promise<ApiFormSummary[]> {
  return apiFetch<ApiFormSummary[]>(
    `/api/forms/versions?clinicId=${encodeURIComponent(clinicId)}&code=${encodeURIComponent(code)}`
  );
}

export async function reorderFormItems(
  formId: string,
  orders: Array<{ itemId: string; sortOrder: number }>
): Promise<void> {
  await apiFetch(`/api/forms/${encodeURIComponent(formId)}/reorder-items`, {
    method: "POST",
    body: orders.map((o) => ({ itemId: o.itemId, sortOrder: o.sortOrder })),
  });
}

export async function uploadFormPackageExcel(clinicId: string, file: File): Promise<{ importedForms: number }> {
  const token = readApiToken();
  const form = new FormData();
  form.append("file", file);
  const res = await fetch(
    `${getApiBaseUrl()}/api/forms/package.xlsx?clinicId=${encodeURIComponent(clinicId)}`,
    {
      method: "POST",
      headers: token ? { Authorization: `Bearer ${token}` } : {},
      body: form,
    },
  );
  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "آپلود Excel انجام نشد.");
  }
  return (await res.json()) as { importedForms: number };
}

export interface SaveFormAnswerPayload {
  itemCode: string;
  valueCode?: string | null;
  valueRaw?: string | null;
  notes?: string | null;
  skippedByRule?: boolean;
}

/** draft/submit پاسخ پرسشنامه — مالک پرونده */
export async function saveFormResponse(body: {
  patientId: string;
  formId: string;
  submit: boolean;
  answers: SaveFormAnswerPayload[];
}) {
  return apiFetch(`/api/forms/responses`, {
    method: "POST",
    body: {
      patientId: body.patientId,
      formId: body.formId,
      submit: body.submit,
      answers: body.answers.map((a) => ({
        itemCode: a.itemCode,
        valueCode: a.valueCode ?? null,
        valueRaw: a.valueRaw ?? null,
        notes: a.notes ?? null,
        skippedByRule: Boolean(a.skippedByRule),
      })),
    },
  });
}

/** پاسخ draft/submitted مالک از API (camelCase). */
export interface MyFormResponseApi {
  id: string;
  patientId: string;
  formId: string;
  formCode: string;
  status: string;
  submittedAt?: string | null;
  answers: Array<{
    itemCode: string;
    valueCode?: string | null;
    valueRaw?: string | null;
    notes?: string | null;
    skippedByRule?: boolean;
  }>;
}

export interface MyFormResponseMapped {
  id: string;
  formId: string;
  formCode: string;
  status: FormResponseStatus;
  submittedAt: string | null;
  answers: FormAnswer[];
}

/** نگاشت answers سرور به FormAnswer فرانت. */
export function mapMyFormResponseAnswers(
  rows: MyFormResponseApi["answers"] | null | undefined
): FormAnswer[] {
  if (!rows?.length) return [];
  return rows.map((a) => {
    const rawCode = a.valueCode != null ? String(a.valueCode) : null;
    const valueCode =
      rawCode === "yes" || rawCode === "no" || rawCode === "unknown" ? (rawCode as FormAnswerValue) : null;
    return {
      itemCode: String(a.itemCode ?? ""),
      valueCode,
      valueRaw: a.valueRaw != null ? String(a.valueRaw) : "",
      notes: a.notes != null ? String(a.notes) : "",
      skippedByRule: Boolean(a.skippedByRule),
    };
  });
}

export function mapMyFormResponse(dto: MyFormResponseApi): MyFormResponseMapped {
  const statusRaw = (dto.status ?? "draft").toLowerCase();
  const status: FormResponseStatus = statusRaw === "submitted" ? "submitted" : "draft";
  return {
    id: dto.id,
    formId: dto.formId,
    formCode: dto.formCode ?? "",
    status,
    submittedAt: dto.submittedAt ?? null,
    answers: mapMyFormResponseAnswers(dto.answers),
  };
}

/** خواندن draft/submitted مالک؛ 404 → null. */
export async function fetchMyFormResponse(
  patientId: string,
  formId: string
): Promise<MyFormResponseMapped | null> {
  try {
    const dto = await apiFetch<MyFormResponseApi>(
      `/api/forms/responses/mine?patientId=${encodeURIComponent(patientId)}&formId=${encodeURIComponent(formId)}`
    );
    return mapMyFormResponse(dto);
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null;
    throw e;
  }
}

/** UC-SPC-05 — پاسخ submitted برای پزشک؛ draft پنهان است (null). */
export async function fetchSpecialistFormResponse(
  patientId: string,
  formId: string,
  opts?: { flagsOnly?: boolean }
): Promise<MyFormResponseMapped | null> {
  try {
    const qs = new URLSearchParams({
      patientId,
      formId,
    });
    if (opts?.flagsOnly) qs.set("mode", "flags");
    const dto = await apiFetch<MyFormResponseApi>(
      `/api/forms/responses?${qs.toString()}`
    );
    return mapMyFormResponse(dto);
  } catch (e) {
    if (e instanceof ApiError && (e.status === 404 || e.status === 204)) return null;
    throw e;
  }
}
