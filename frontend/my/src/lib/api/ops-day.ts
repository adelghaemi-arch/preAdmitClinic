/*
 File: frontend/my/src/lib/api/ops-day.ts
 Description: UC-RCP-03/05/07 — پذیرش روز، reorder، ارجاع مطب (موج ۸)
 Parent Dependencies: api/http, api/day-visits
 */

import { apiFetch } from "@/lib/api/http";
import type { ApiDayVisitStationDto } from "@/lib/api/day-visits";

export interface ApiOpsCheckInNewResult {
  patientId: string;
  qrToken: string;
  fullName: string;
  stations: ApiDayVisitStationDto[];
}

export async function opsCheckInNew(body: {
  clinicId: string;
  nationalId: string;
  gender: string;
  stationCodes: string[];
  firstName?: string;
  lastName?: string;
  phone?: string;
  pathwayTitle?: string;
}): Promise<ApiOpsCheckInNewResult> {
  return apiFetch("/api/ops/checkin-new", { method: "POST", body });
}

export async function opsReorderPatientStations(
  patientId: string,
  orderedStationIds: string[]
): Promise<ApiDayVisitStationDto[]> {
  return apiFetch(`/api/ops/patients/${encodeURIComponent(patientId)}/reorder-stations`, {
    method: "POST",
    body: { orderedStationIds },
  });
}

export async function opsAssignDoctorRoom(
  patientId: string,
  roomCode: string,
  titleFa?: string | null
): Promise<ApiDayVisitStationDto> {
  return apiFetch(`/api/ops/patients/${encodeURIComponent(patientId)}/assign-doctor-room`, {
    method: "POST",
    body: { roomCode, titleFa: titleFa ?? null },
  });
}

/** پذیرش — ایستگاه را انجام‌شده می‌زند و فهرست به‌روز ایستگاه‌های روز را برمی‌گرداند. */
export async function opsCompleteStation(stationId: string): Promise<ApiDayVisitStationDto[]> {
  return apiFetch(`/api/ops/stations/${encodeURIComponent(stationId)}/complete`, {
    method: "POST",
  });
}
