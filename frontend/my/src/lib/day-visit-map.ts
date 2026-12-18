/*
 File: frontend/my/src/lib/day-visit-map.ts
 Description: نگاشت DayVisitStation API → VisitStationDto (UC-OWN-15 / SPC-24)
 Parent Dependencies: types/clinic, api/day-visits
 */

import type { ApiDayVisitStationDto } from "@/lib/api/day-visits";
import type { StationStatus, VisitStationDto } from "@/types/clinic";

function hashGuid(id: string): number {
  let h = 0;
  for (let i = 0; i < id.length; i++) h = (h * 31 + id.charCodeAt(i)) | 0;
  return Math.abs(h) || 1;
}

const STATUS_SET = new Set<StationStatus>([
  "pending",
  "waiting",
  "checked_in",
  "in_progress",
  "completed",
  "sample_taken",
]);

export function mapDayVisitToStation(
  row: ApiDayVisitStationDto,
  localPatientId: number
): VisitStationDto {
  const raw = (row.status || "pending").toLowerCase();
  const status = (STATUS_SET.has(raw as StationStatus) ? raw : "pending") as StationStatus;
  return {
    id: hashGuid(row.id),
    serverId: row.id,
    patientId: localPatientId,
    roomCode: row.roomCode,
    roomName: row.titleFa || row.roomCode,
    category: "day",
    stepOrder: row.stepOrder,
    status,
    enteredQueueAt: null,
    checkedInAt: row.checkedInAt ?? null,
    startedAt: row.calledAt ?? null,
    completedAt: null,
    spentMinutes: 0,
    addedByDoctor: null,
    queueRank: row.stepOrder,
    queueAhead: 0,
    estimatedWaitMinutes: 0,
  };
}
