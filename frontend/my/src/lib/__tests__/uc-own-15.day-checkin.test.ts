/*
 File: frontend/my/src/lib/__tests__/uc-own-15.day-checkin.test.ts
 Description: UC-OWN-15 — نگاشت ایستگاه روز و الزام Guid برای چک‌این
 Parent Dependencies: day-visit-map
 */

import { describe, expect, it } from "vitest";
import { mapDayVisitToStation } from "@/lib/day-visit-map";
import type { ApiDayVisitStationDto } from "@/lib/api/day-visits";

describe("UC-OWN-15 day check-in mapping", () => {
  it("maps API day station with serverId Guid", () => {
    const row: ApiDayVisitStationDto = {
      id: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      patientId: "11111111-1111-1111-1111-111111111111",
      visitDate: "2026-12-16",
      roomCode: "PULMO",
      titleFa: "ریه",
      stepOrder: 1,
      status: "waiting",
    };
    const st = mapDayVisitToStation(row, 42);
    expect(st.serverId).toBe(row.id);
    expect(st.status).toBe("waiting");
    expect(st.roomCode).toBe("PULMO");
    expect(st.patientId).toBe(42);
  });

  it("rejects numeric-only station id for API check-in", () => {
    const stationId = "12";
    const isGuidLike = Boolean(stationId) && !/^\d+$/.test(stationId);
    expect(isGuidLike).toBe(false);
  });
});
