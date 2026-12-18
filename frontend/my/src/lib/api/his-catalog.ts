/*
 File: frontend/my/src/lib/api/his-catalog.ts
 Description: UC-ADM-38/39 — کاتالوگ HIS و نتایج مراجعه؛ UC-SPC-23 attach visit
 Parent Dependencies: api/http
 */

import { apiFetch } from "@/lib/api/http";
import type { ApiHisReceptionDto } from "@/lib/api/contracts";

export interface ApiHisCatalogItemDto {
  id: string;
  kind: string;
  externalId: string;
  code?: string | null;
  title: string;
  isActive: boolean;
  parentExternalId?: string | null;
  secondaryExternalId?: string | null;
  lastSyncedAt?: string | null;
}

export interface ApiHisCatalogSyncResult {
  upserted: number;
  deactivated: number;
  byKind: Record<string, number>;
}

export interface ApiHisReceptionResultDto {
  id: string;
  externalReceptionId: string;
  externalLineId: string;
  serviceExternalId?: string | null;
  title: string;
  domainRaw?: string | null;
  statusRaw?: string | null;
  valueRaw?: string | null;
  lastSyncedAt?: string | null;
}

export async function syncHisCatalog(clinicId: string): Promise<ApiHisCatalogSyncResult> {
  return apiFetch(`/api/clinics/${encodeURIComponent(clinicId)}/his-catalog/sync`, { method: "POST" });
}

export async function fetchHisCatalog(
  clinicId: string,
  opts?: { kind?: string; activeOnly?: boolean }
): Promise<ApiHisCatalogItemDto[]> {
  const qs = new URLSearchParams();
  if (opts?.kind) qs.set("kind", opts.kind);
  if (opts?.activeOnly === false) qs.set("activeOnly", "false");
  const q = qs.toString();
  return apiFetch(`/api/clinics/${encodeURIComponent(clinicId)}/his-catalog${q ? `?${q}` : ""}`);
}

export async function syncHisReceptionResults(
  clinicId: string,
  externalReceptionId: string
): Promise<{ upserted: number; warning?: string | null }> {
  const qs = new URLSearchParams({ externalReceptionId });
  return apiFetch(
    `/api/clinics/${encodeURIComponent(clinicId)}/his-catalog/reception-results/sync?${qs}`,
    { method: "POST" }
  );
}

export async function fetchPatientHisReceptionResults(
  patientId: string
): Promise<ApiHisReceptionResultDto[]> {
  return apiFetch(`/api/patients/${encodeURIComponent(patientId)}/his-reception-results`);
}

export async function attachVisitHisReception(
  visitId: string,
  externalHisReceptionId: string | null,
  hisInsuranceExternalId?: string | null
): Promise<{ id: string; externalHisReceptionId?: string | null }> {
  return apiFetch(`/api/clinical-forms/visits/${encodeURIComponent(visitId)}/his-reception`, {
    method: "PUT",
    body: {
      externalHisReceptionId,
      hisInsuranceExternalId: hisInsuranceExternalId ?? null,
    },
  });
}

/** برچسب فارسی صادق گونهٔ کاتالوگ */
export function hisCatalogKindLabelFa(kind: string): string {
  switch (kind) {
    case "doctor_specialty":
      return "درجه/مقطع پزشک";
    case "doctor":
      return "پزشک";
    case "paraclinic_child":
      return "حوزه/محل";
    case "service_group":
      return "گروه آزمایش/خدمت";
    case "service":
      return "خدمت";
    case "drug_group":
      return "گروه دارو";
    case "drug":
      return "دارو";
    default:
      return kind;
  }
}

export type { ApiHisReceptionDto };
