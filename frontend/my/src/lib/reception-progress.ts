/*
 File: frontend/my/src/lib/reception-progress.ts
 Description: برچسب فرم چکاپ و پیشرفت ایستگاه‌های روز برای جدول پذیرش
 Parent Dependencies: types/clinic
 */

import type { ClinicSnapshot, ContractMember, PatientFullDto, VisitStationDto } from "@/types/clinic";

export const RECEPTION_TODAY_ONLY_KEY = "nabz.reception.todayOnly.v1";

export function loadReceptionTodayOnly(): boolean {
  try {
    return sessionStorage.getItem(RECEPTION_TODAY_ONLY_KEY) === "1";
  } catch {
    return false;
  }
}

export function saveReceptionTodayOnly(value: boolean): void {
  try {
    sessionStorage.setItem(RECEPTION_TODAY_ONLY_KEY, value ? "1" : "0");
  } catch {
    /* private mode */
  }
}

export function findContractMemberForPatient(
  patient: PatientFullDto,
  contracts: ClinicSnapshot["contracts"]
): ContractMember | null {
  for (const c of contracts) {
    const m = c.members.find(
      (row) =>
        (patient.nationalId && row.nationalId === patient.nationalId) ||
        (patient.serverId && row.linkedPatientServerId === patient.serverId) ||
        (patient.id != null && row.linkedPatientId === patient.id)
    );
    if (m) return m;
  }
  return null;
}

/** وضعیت پرسشنامه چکاپ / پیش‌پذیرش برای ردیف پذیرش */
export function checkupFormLabel(
  patient: PatientFullDto,
  contracts: ClinicSnapshot["contracts"]
): "انجام‌شده" | "ناتمام" | "بدون پرونده" {
  const member = findContractMemberForPatient(patient, contracts);
  if (patient.intakeCompleted || member?.intakeCompleted || member?.formStatus === "submitted") {
    return "انجام‌شده";
  }
  if (member?.formStatus === "draft") return "ناتمام";
  if (!patient.serverId && !member) return "بدون پرونده";
  if (member || patient.serverId) return "ناتمام";
  return "بدون پرونده";
}

const DONE_STATUSES = new Set(["completed", "sample_taken"]);

export function stationProgress(stations: VisitStationDto[]): {
  done: number;
  total: number;
  current: VisitStationDto | null;
  next: VisitStationDto | null;
} {
  const total = stations.length;
  const done = stations.filter((s) => DONE_STATUSES.has(s.status)).length;
  const current =
    stations.find(
      (s) =>
        s.status === "in_progress" ||
        s.status === "checked_in" ||
        s.status === "waiting"
    ) ?? null;
  const next =
    current ??
    stations.find((s) => s.status === "pending") ??
    null;
  return { done, total, current, next };
}

export function nextStageLabel(stations: VisitStationDto[]): string {
  if (stations.length === 0) return "مسیر امروز ندارد";
  const { done, total, current, next } = stationProgress(stations);
  if (done >= total && total > 0) return "تمام شد";
  if (current) return current.roomName;
  if (next) return next.roomName;
  return "تمام شد";
}
