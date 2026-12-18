/*
 File: frontend/my/src/lib/specialist-patient-map.ts
 Description: نگاشت Patient/Chart API پزشک به PatientFullDto و ردیف فهرست
 Parent Dependencies: api/patients, api/roles, types/clinic
 */

import type { ApiPatientDto, ClinicalChartSummaryApi, PatientChartApi } from "@/lib/api/patients";
import { guidToNumericId } from "@/lib/api/roles";
import {
  extractFamilyHistoryFromResponse,
  extractSurgeriesFromResponse,
} from "@/lib/form-engine";
import type {
  FormDefinition,
  FormResponse,
  PatientFullDto,
  PatientIntakeDocumentGroup,
} from "@/types/clinic";

export type { ClinicalChartSummaryApi };

export interface SpecialistDirectoryRow {
  serverId: string;
  localId: number;
  fullName: string;
  firstName: string;
  lastName: string;
  nationalId: string;
  phone: string;
  age: number;
  gender: string;
  pathwayTitle: string;
  intakeCompleted: boolean;
}

/** اسکلت پرونده از DTO جستجو — بدون فرم/مدارک تا OPEN_SPECIALIST_CHART */
export function mapApiPatientToDirectoryRow(dto: ApiPatientDto): SpecialistDirectoryRow {
  return {
    serverId: dto.id,
    localId: guidToNumericId(dto.id),
    fullName: dto.fullName || `${dto.firstName} ${dto.lastName}`.trim(),
    firstName: dto.firstName ?? "",
    lastName: dto.lastName ?? "",
    nationalId: dto.nationalId ?? "",
    phone: dto.phone ?? "",
    age: dto.age ?? 0,
    gender: dto.gender ?? "",
    pathwayTitle: dto.assignedPathwayTitle ?? "",
    intakeCompleted: Boolean(dto.intakeCompleted),
  };
}

export function mapDirectoryRowToStub(row: SpecialistDirectoryRow, extras?: { birthDate?: string | null; maritalStatus?: string | null }): PatientFullDto {
  return {
    id: row.localId,
    serverId: row.serverId,
    qrToken: "",
    fullName: row.fullName,
    firstName: row.firstName,
    lastName: row.lastName,
    nationalId: row.nationalId,
    age: row.age,
    birthDate: extras?.birthDate ?? null,
    gender: row.gender,
    maritalStatus: extras?.maritalStatus ?? null,
    phone: row.phone,
    pathwayTitle: row.pathwayTitle,
    checkInTime: new Date().toISOString(),
    completedAt: null,
    intakeCompleted: row.intakeCompleted,
    medications: [],
    surgeries: [],
    familyHistory: [],
    allergies: [],
    recentConditions: [],
    intakeAnswers: {},
    formResponses: [],
    autoOpenWayfinding: false,
    journeyIntroSeen: row.intakeCompleted,
    stations: [],
    clinicalNotes: [],
    clinicalChartSummaries: [],
    openClinicalVisitId: null,
    paraclinicResults: [],
    alerts: [],
    intakeDocuments: [],
  };
}

export function mapApiPatientToStub(dto: ApiPatientDto): PatientFullDto {
  return mapDirectoryRowToStub(mapApiPatientToDirectoryRow(dto), {
    birthDate: dto.birthDate ? String(dto.birthDate).slice(0, 10) : null,
    maritalStatus: dto.maritalStatus ?? null,
  });
}

export interface SpecialistChartMerge {
  patient: PatientFullDto;
  openClinicalVisitId: string | null;
  clinicalSummaries: ClinicalChartSummaryApi[];
}

/** ادغام chart + پاسخ submitted + مدارک + خلاصه بالینی visit باز */
export function mergeSpecialistChart(
  chart: PatientChartApi,
  formResponse: FormResponse | null,
  documents: PatientIntakeDocumentGroup[],
  formDef?: FormDefinition | null
): SpecialistChartMerge {
  const base = mapApiPatientToStub(chart.patient);
  const formStatus = (chart.formStatus ?? "").toLowerCase();
  const intakeCompleted =
    base.intakeCompleted || formStatus === "submitted" || Boolean(formResponse);
  const summaries = chart.clinicalSummaries ?? [];
  // سوابق خانوادگی / جراحی‌بستری از آیتم‌های مثبت فرم — نه ستون جداگانهٔ بیمار
  const familyHistory =
    formDef && formResponse ? extractFamilyHistoryFromResponse(formDef, formResponse) : [];
  const surgeries =
    formDef && formResponse ? extractSurgeriesFromResponse(formDef, formResponse) : [];
  // اگر هنوز لیست کامل مدارک نیامده، از خلاصه chart برای بج تب استفاده کن
  const docsFromChart =
    documents.length > 0
      ? documents
      : (chart.documents ?? []).map((d) => ({
          id: String(d.id),
          documentType: d.documentType,
          typeLabelFa: d.typeLabelFa,
          note: null,
          documentDate: null,
          files: Array.from({ length: Math.max(0, d.fileCount ?? 0) }, (_, i) => ({
            id: `${d.id}-ph-${i}`,
            fileName: "",
            mimeType: "application/octet-stream",
            dataUrl: "",
            storageKey: undefined as string | undefined,
            documentDate: null,
          })),
          uploadedAt: new Date().toISOString(),
        }));
  return {
    patient: {
      ...base,
      intakeCompleted,
      hasPortrait: Boolean(chart.portraitStorageKey),
      portraitStorageKey: chart.portraitStorageKey ?? null,
      formResponses: formResponse ? [formResponse] : [],
      intakeDocuments: docsFromChart,
      familyHistory,
      surgeries,
      // روی patient هم می‌ماند تا brief بدون state جدا نشان دهد
      clinicalChartSummaries: summaries,
      openClinicalVisitId: chart.openClinicalVisitId ?? null,
    },
    openClinicalVisitId: chart.openClinicalVisitId ?? null,
    clinicalSummaries: summaries,
  };
}

/** اولویت بالینی = پرچم قرمز یا مثبت با توضیح یا مورد خاص (flags mode) */
export function isClinicalPriorityAnswer(row: {
  isRedFlag: boolean;
  isSpecial: boolean;
  hasNotes: boolean;
}): boolean {
  return row.isRedFlag || row.isSpecial || row.hasNotes;
}
