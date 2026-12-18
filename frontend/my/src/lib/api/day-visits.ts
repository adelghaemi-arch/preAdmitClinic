/*
 File: frontend/my/src/lib/api/day-visits.ts
 Description: UC-OWN-15 / SPC-24 — itinerary روز، چک‌این، فراخوان تک‌اتاق
 Parent Dependencies: api/http
 */

import { apiFetch } from "@/lib/api/http";

export interface ApiDayVisitStationDto {
  id: string;
  patientId: string;
  visitDate: string;
  roomCode: string;
  titleFa: string;
  stepOrder: number;
  status: string;
  checkedInAt?: string | null;
  calledAt?: string | null;
  patientFullName?: string | null;
}

export async function fetchPatientDayVisits(
  patientId: string,
  date?: string | null
): Promise<ApiDayVisitStationDto[]> {
  const qs = date ? `?date=${encodeURIComponent(date)}` : "";
  return apiFetch(`/api/day-visits/patients/${encodeURIComponent(patientId)}${qs}`);
}

export async function fetchDayVisitQueue(
  clinicId: string,
  roomCode: string,
  date?: string | null
): Promise<ApiDayVisitStationDto[]> {
  const qs = new URLSearchParams({ clinicId, roomCode });
  if (date) qs.set("date", date);
  return apiFetch(`/api/day-visits/queue?${qs}`);
}

export async function checkInDayStation(stationId: string): Promise<ApiDayVisitStationDto> {
  return apiFetch(`/api/day-visits/stations/${encodeURIComponent(stationId)}/check-in`, {
    method: "POST",
  });
}

export async function callDayStation(stationId: string): Promise<ApiDayVisitStationDto> {
  return apiFetch(`/api/day-visits/stations/${encodeURIComponent(stationId)}/call`, {
    method: "POST",
  });
}
