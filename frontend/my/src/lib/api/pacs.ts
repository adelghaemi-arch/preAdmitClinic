/*
 File: frontend/my/src/lib/api/pacs.ts
 Description: UC-ADM-44 — مطالعات تصویر فقط‌خواندنی
 Parent Dependencies: api/http
 */

import { apiFetch } from "@/lib/api/http";

export interface ApiPacsStudyDto {
  id: string;
  clinicId: string;
  patientId?: string | null;
  externalStudyId: string;
  modality: string;
  titleFa: string;
  studyDate?: string | null;
  status: string;
  sourceSystem: string;
  lastSyncedAt?: string | null;
}

export async function fetchPatientPacsStudies(patientId: string): Promise<ApiPacsStudyDto[]> {
  return apiFetch(`/api/pacs/studies/patients/${encodeURIComponent(patientId)}`);
}
