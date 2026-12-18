/*
 File: frontend/my/src/lib/api/clinical-forms.ts
 Description: کلاینت API فرم بالینی — تعریف، visit، صف، hydrate، پاسخ و هم‌تیم
 Parent Dependencies: api/http, api/forms
 */

import { apiFetch, ApiError, getApiBaseUrl, readApiToken } from "@/lib/api/http";
import { mapApiFormStructure, mapMyFormResponseAnswers, type ApiFormStructure } from "@/lib/api/forms";
import type { FormPackageFormDocument } from "@/lib/form-package-json";
import type { FormAnswer, FormDefinition, FormPublishStatus, FormResponseStatus } from "@/types/clinic";

const GUID_RE =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i;

export interface ClinicalFormSummaryApi {
  id: string;
  code: string;
  title: string;
  status: string;
  version: number;
  ownerScope: string;
  ownerUserId?: string | null;
  sortOrder: number;
  targetAudienceJson: string;
  specialtyTagsJson?: string | null;
}

export interface ClinicalFormStructureApi extends ApiFormStructure {
  ownerScope?: string;
  ownerUserId?: string | null;
}

export interface ClinicalVisitApi {
  id: string;
  clinicId: string;
  patientId: string;
  openedByUserId: string;
  openedAt: string;
  closedAt?: string | null;
}

export interface ClinicalQueueItemApi {
  formId: string;
  code: string;
  title: string;
  ownerScope: string;
  ownerUserId?: string | null;
  priorityRank: number;
  audienceMatch: boolean;
  audienceRejectReason?: string | null;
  myResponseStatus?: string | null;
  myResponseId?: string | null;
  specialtyMatch?: boolean;
}

export interface ClinicalAnswerApi {
  itemCode: string;
  valueCode?: string | null;
  valueRaw?: string | null;
  notes?: string | null;
  skippedByRule?: boolean;
}

export interface ClinicalResponseApi {
  id: string;
  patientId: string;
  formId: string;
  formCode: string;
  authorUserId: string;
  visitId: string;
  status: string;
  submittedAt?: string | null;
  answers: ClinicalAnswerApi[];
  includeAudienceHidden?: boolean;
}

export interface ClinicalPeerSectionApi {
  sectionCode: string;
  sectionTitle: string;
  filledAnswers: ClinicalAnswerApi[];
}

export interface ClinicalPeerResponseApi {
  responseId: string;
  formId: string;
  formCode: string;
  formTitle: string;
  authorUserId: string;
  status: string;
  submittedAt?: string | null;
  sections: ClinicalPeerSectionApi[];
}

export interface ClinicalHydrateApi {
  form: ClinicalFormStructureApi;
  visit: ClinicalVisitApi;
  myResponse?: ClinicalResponseApi | null;
  visibleItemCodes: string[];
  prefillAnswers: ClinicalAnswerApi[];
  audienceRejectReason?: string | null;
  includeAudienceHidden?: boolean;
}

export function mapClinicalFormStructure(s: ClinicalFormStructureApi, sortOrder = 0): FormDefinition {
  return mapApiFormStructure(s, sortOrder);
}

export interface StructureUpsertBody {
  sections: Array<{
    id?: string | null;
    code: string;
    title: string;
    sortOrder: number;
    guideText?: string | null;
  }>;
  items: Array<{
    id?: string | null;
    sectionCode: string;
    code: string;
    labelFa: string;
    inputType: string;
    required: boolean;
    sortOrder: number;
    visibilityRulesJson?: string | null;
    helpText?: string | null;
    selectOptionsJson?: string | null;
    codingJson?: string | null;
  }>;
}

function audienceJsonFromDefinition(form: FormDefinition): string {
  return JSON.stringify({
    gender: form.targetAudience.gender,
    ageMin: form.targetAudience.ageMin,
    ageMax: form.targetAudience.ageMax,
    maritalStatuses: form.targetAudience.maritalStatuses ?? [],
  });
}

export function formDefinitionToClinicalStructureBody(form: FormDefinition): StructureUpsertBody {
  const sectionCodeById = new Map(form.sections.map((s) => [s.id, s.code]));
  return {
    sections: form.sections.map((s) => ({
      id: GUID_RE.test(s.id) ? s.id : null,
      code: s.code,
      title: s.title,
      sortOrder: s.sortOrder,
      guideText: s.guideText || null,
    })),
    items: form.items.map((it) => ({
      id: GUID_RE.test(it.id) ? it.id : null,
      sectionCode: sectionCodeById.get(it.sectionId) ?? "",
      code: it.code,
      labelFa: it.labelFa,
      inputType: it.inputType,
      required: it.required,
      sortOrder: it.sortOrder,
      visibilityRulesJson: JSON.stringify(it.visibilityRules ?? []),
      helpText: it.helpText || null,
      selectOptionsJson: it.selectOptions ? JSON.stringify(it.selectOptions) : null,
      codingJson: JSON.stringify(it.coding ?? {}),
    })),
  };
}

export async function listClinicalFormDefinitions(clinicId: string): Promise<ClinicalFormSummaryApi[]> {
  return apiFetch<ClinicalFormSummaryApi[]>(
    `/api/clinical-forms/definitions?clinicId=${encodeURIComponent(clinicId)}`
  );
}

export async function fetchClinicalFormStructure(formId: string): Promise<FormDefinition> {
  const raw = await apiFetch<ClinicalFormStructureApi>(`/api/clinical-forms/definitions/${encodeURIComponent(formId)}`);
  return mapClinicalFormStructure(raw);
}

export async function upsertClinicalFormDefinition(
  clinicId: string,
  body: {
    formId?: string | null;
    code: string;
    title: string;
    warningText?: string | null;
    targetAudienceJson?: string;
    sortOrder?: number | null;
    specialtyTagsJson?: string | null;
  }
): Promise<ClinicalFormSummaryApi> {
  return apiFetch<ClinicalFormSummaryApi>(
    `/api/clinical-forms/definitions?clinicId=${encodeURIComponent(clinicId)}`,
    {
      method: "POST",
      body: {
        formId: body.formId ?? null,
        code: body.code,
        title: body.title,
        warningText: body.warningText ?? null,
        targetAudienceJson: body.targetAudienceJson ?? "{}",
        sortOrder: body.sortOrder ?? null,
        specialtyTagsJson: body.specialtyTagsJson ?? null,
      },
    }
  );
}

export async function upsertClinicalFormStructure(formId: string, form: FormDefinition): Promise<void> {
  await apiFetch(`/api/clinical-forms/definitions/${encodeURIComponent(formId)}/structure`, {
    method: "PUT",
    body: formDefinitionToClinicalStructureBody(form),
  });
}

export async function publishClinicalForm(formId: string, setActive = true): Promise<void> {
  const q = setActive ? "setActive=true" : "setActive=false";
  await apiFetch(`/api/clinical-forms/definitions/${encodeURIComponent(formId)}/publish?${q}`, {
    method: "POST",
  });
}

export async function forkClinicalForm(formId: string): Promise<ClinicalFormSummaryApi> {
  return apiFetch<ClinicalFormSummaryApi>(
    `/api/clinical-forms/definitions/${encodeURIComponent(formId)}/fork`,
    { method: "POST" }
  );
}

export async function applyClinicalStructureFromJson(
  formId: string,
  document: FormPackageFormDocument
): Promise<void> {
  await apiFetch(`/api/clinical-forms/definitions/${encodeURIComponent(formId)}/structure-from-json`, {
    method: "POST",
    body: document,
  });
}

export async function downloadClinicalFormPackageJson(clinicId: string): Promise<Blob> {
  const base = getApiBaseUrl();
  const token = readApiToken();
  const res = await fetch(
    `${base}/api/clinical-forms/package?clinicId=${encodeURIComponent(clinicId)}`,
    { headers: token ? { Authorization: `Bearer ${token}` } : {} }
  );
  if (!res.ok) throw new Error(`خروجی بسته بالینی ناموفق (${res.status})`);
  return res.blob();
}

export async function uploadClinicalFormPackageJson(clinicId: string, file: File): Promise<void> {
  const text = await file.text();
  const body = JSON.parse(text) as unknown;
  await apiFetch(`/api/clinical-forms/package?clinicId=${encodeURIComponent(clinicId)}`, {
    method: "POST",
    body,
  });
}

export async function ensureClinicalVisit(clinicId: string, patientId: string): Promise<ClinicalVisitApi> {
  return apiFetch<ClinicalVisitApi>("/api/clinical-forms/visits", {
    method: "POST",
    body: { clinicId, patientId },
  });
}

export async function fetchCurrentClinicalVisit(
  clinicId: string,
  patientId: string
): Promise<ClinicalVisitApi | null> {
  try {
    return await apiFetch<ClinicalVisitApi>(
      `/api/clinical-forms/visits/current?clinicId=${encodeURIComponent(clinicId)}&patientId=${encodeURIComponent(patientId)}`
    );
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null;
    throw e;
  }
}

/**
 * ویزیت باز را برمی‌گرداند؛ اگر نبود Ensure می‌زند.
 * در مسابقهٔ دو POST هم‌زمان، پس از خطا دوباره current را می‌خواند (UC-SPC-09/16).
 */
export async function resolveOpenClinicalVisit(
  clinicId: string,
  patientId: string
): Promise<ClinicalVisitApi> {
  const existing = await fetchCurrentClinicalVisit(clinicId, patientId);
  if (existing) return existing;
  try {
    return await ensureClinicalVisit(clinicId, patientId);
  } catch (e) {
    const raced = await fetchCurrentClinicalVisit(clinicId, patientId);
    if (raced) return raced;
    throw e;
  }
}

/** UC-SPC-16 — بستن جلسه؛ ویزیت جدید فقط با ensure دستی */
export async function closeClinicalVisit(visitId: string): Promise<ClinicalVisitApi> {
  return apiFetch<ClinicalVisitApi>(`/api/clinical-forms/visits/${encodeURIComponent(visitId)}/close`, {
    method: "POST",
  });
}

export async function fetchClinicalFormQueue(
  clinicId: string,
  patientId: string,
  visitId: string
): Promise<ClinicalQueueItemApi[]> {
  return apiFetch<ClinicalQueueItemApi[]>(
    `/api/clinical-forms/patients/${encodeURIComponent(patientId)}/form-queue?clinicId=${encodeURIComponent(clinicId)}&visitId=${encodeURIComponent(visitId)}`
  );
}

export async function hydrateClinicalForm(
  formId: string,
  patientId: string,
  visitId: string
): Promise<ClinicalHydrateApi> {
  return apiFetch<ClinicalHydrateApi>(
    `/api/clinical-forms/hydrate?formId=${encodeURIComponent(formId)}&patientId=${encodeURIComponent(patientId)}&visitId=${encodeURIComponent(visitId)}`
  );
}

export async function saveClinicalFormResponse(body: {
  patientId: string;
  formId: string;
  visitId: string;
  status: "Draft" | "Submitted";
  answers: ClinicalAnswerApi[];
  includeAudienceHidden?: boolean | null;
}): Promise<ClinicalResponseApi> {
  return apiFetch<ClinicalResponseApi>("/api/clinical-forms/responses", {
    method: "POST",
    body,
  });
}

export async function fetchMyClinicalFormResponse(
  patientId: string,
  formId: string,
  visitId: string
): Promise<{ status: FormResponseStatus; answers: FormAnswer[] } | null> {
  try {
    const dto = await apiFetch<ClinicalResponseApi>(
      `/api/clinical-forms/responses/mine?patientId=${encodeURIComponent(patientId)}&formId=${encodeURIComponent(formId)}&visitId=${encodeURIComponent(visitId)}`
    );
    const statusRaw = (dto.status ?? "draft").toLowerCase();
    const status: FormResponseStatus = statusRaw === "submitted" ? "submitted" : "draft";
    return { status, answers: mapMyFormResponseAnswers(dto.answers) };
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null;
    throw e;
  }
}

export async function fetchClinicalPeerResponses(
  patientId: string,
  visitId?: string | null
): Promise<ClinicalPeerResponseApi[]> {
  const q = visitId
    ? `patientId=${encodeURIComponent(patientId)}&visitId=${encodeURIComponent(visitId)}`
    : `patientId=${encodeURIComponent(patientId)}`;
  return apiFetch<ClinicalPeerResponseApi[]>(`/api/clinical-forms/responses/peers?${q}`);
}

export async function saveClinicalDefinitionFromForm(clinicId: string, form: FormDefinition): Promise<string> {
  const summary = await upsertClinicalFormDefinition(clinicId, {
    formId: GUID_RE.test(form.id) ? form.id : null,
    code: form.code,
    title: form.title,
    warningText: form.warningText || null,
    targetAudienceJson: audienceJsonFromDefinition(form),
    sortOrder: form.sortOrder,
  });
  await upsertClinicalFormStructure(summary.id, { ...form, id: summary.id });
  return summary.id;
}

export function mapClinicalSummaryStatus(status: string): FormPublishStatus {
  const raw = (status ?? "draft").toLowerCase();
  if (raw === "published") return "published";
  if (raw === "archived") return "archived";
  return "draft";
}