/*
 File: frontend/my/src/lib/api/companion-links.ts
 Description: UC-CMP-02/10 · UC-OWN-17 — API لینک همراه
 Parent Dependencies: api/http, api/roles, types/clinic
 */

import { apiFetch } from "@/lib/api/http";
import { guidToNumericId } from "@/lib/api/roles";
import {
  defaultCompanionVisibility,
  type CompanionLinkDto,
  type CompanionVisibility,
  type PatientFullDto,
} from "@/types/clinic";

export interface ApiCompanionVisibility {
  journey: boolean;
  results: boolean;
  diagnoses: boolean;
  medications: boolean;
  allergies: boolean;
  familyHistory: boolean;
  reports: boolean;
  clinicalIntake: boolean;
}

export interface ApiCompanionLinkDto {
  id: string;
  companionUserId: string;
  patientId: string;
  relationship: string;
  permission: string;
  visibility: ApiCompanionVisibility;
  patientFullName?: string | null;
  patientNationalId?: string | null;
  patientIntakeCompleted?: boolean;
}

export async function fetchMyCompanionLinks(): Promise<ApiCompanionLinkDto[]> {
  return apiFetch("/api/companion-links/mine");
}

export async function linkCompanion(body: {
  qrToken: string;
  nationalId: string;
  relationship: string;
  permission: string;
}): Promise<ApiCompanionLinkDto> {
  return apiFetch("/api/companion-links", { method: "POST", body });
}

export async function unlinkCompanion(patientServerId: string): Promise<void> {
  await apiFetch(`/api/companion-links/patients/${encodeURIComponent(patientServerId)}`, {
    method: "DELETE",
  });
}

export function mapApiCompanionLink(
  row: ApiCompanionLinkDto,
  localUserId: number
): CompanionLinkDto {
  const vis = row.visibility ?? ({} as ApiCompanionVisibility);
  const visibility: CompanionVisibility = {
    journey: vis.journey ?? defaultCompanionVisibility.journey,
    results: vis.results ?? false,
    diagnoses: vis.diagnoses ?? false,
    medications: vis.medications ?? false,
    allergies: vis.allergies ?? false,
    familyHistory: vis.familyHistory ?? false,
    reports: vis.reports ?? false,
    clinicalIntake: vis.clinicalIntake ?? false,
  };
  return {
    id: guidToNumericId(row.id),
    userId: localUserId,
    patientId: guidToNumericId(row.patientId),
    relationship: row.relationship,
    permission: row.permission,
    visibility,
    serverId: row.id,
    patientServerId: row.patientId,
  };
}

/** بیمار حداقلی از لینک — برای نقش همراه بدون chart کامل. */
export function patientStubFromCompanionLink(
  row: ApiCompanionLinkDto
): PatientFullDto {
  const id = guidToNumericId(row.patientId);
  return {
    id,
    serverId: row.patientId,
    qrToken: "",
    fullName: row.patientFullName?.trim() || "سلامتجو",
    firstName: "",
    lastName: "",
    fatherName: null,
    nationalId: row.patientNationalId ?? "",
    age: 0,
    birthDate: null,
    gender: "",
    maritalStatus: null,
    phone: "",
    pathwayTitle: "",
    scheduledVisitDate: null,
    checkInTime: new Date().toISOString(),
    completedAt: null,
    intakeCompleted: Boolean(row.patientIntakeCompleted),
    intakeGate: null,
    formProgressPct: row.patientIntakeCompleted ? 100 : 0,
    hasPortrait: false,
    portraitStorageKey: null,
    profileComplete: true,
    hospitalIntroStatus: null,
    hospitalName: null,
    introducedMobileMasked: null,
    medications: [],
    surgeries: [],
    familyHistory: [],
    allergies: [],
    recentConditions: [],
    intakeAnswers: {},
    formResponses: [],
    autoOpenWayfinding: false,
    journeyIntroSeen: true,
    homeLat: null,
    homeLon: null,
    homeAddress: null,
    homePlaque: null,
    homeUnit: null,
    homePostalCode: null,
    stations: [],
    pathwayItinerary: [],
    clinicalNotes: [],
    paraclinicResults: [],
    alerts: [],
  };
}
