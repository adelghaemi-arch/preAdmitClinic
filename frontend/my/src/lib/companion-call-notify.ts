/*
 File: frontend/my/src/lib/companion-call-notify.ts
 Description: UC-CMP-01 — نوتیف درون‌برنامه‌ای فراخوان از وضعیت DayVisitStation
 Parent Dependencies: api/day-visits
 */

import type { ApiDayVisitStationDto } from "@/lib/api/day-visits";

export interface CompanionCallNotice {
  stationId: string;
  roomCode: string;
  titleFa: string;
  messageFa: string;
}

/** فقط وضعیت in_progress (= فراخوان‌شده) نوتیف می‌سازد — بدون SMS آزاد. */
export function buildCompanionCallNotices(
  stations: ApiDayVisitStationDto[]
): CompanionCallNotice[] {
  return stations
    .filter((s) => (s.status || "").toLowerCase() === "in_progress")
    .map((s) => ({
      stationId: s.id,
      roomCode: s.roomCode,
      titleFa: s.titleFa || s.roomCode,
      messageFa: `نوبت شما در «${s.titleFa || s.roomCode}» فراخوان شده است.`,
    }));
}
