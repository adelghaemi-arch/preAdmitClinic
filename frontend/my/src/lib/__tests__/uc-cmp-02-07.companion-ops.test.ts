/*
 File: frontend/my/src/lib/__tests__/uc-cmp-02-07.companion-ops.test.ts
 Description: UC-CMP-02/07 — نگاشت لینک API و Guid ایستگاه چک‌این
 Parent Dependencies: companion-links, day-visit-map, workspace
 */

import { describe, expect, it } from "vitest";
import {
  mapApiCompanionLink,
  patientStubFromCompanionLink,
  type ApiCompanionLinkDto,
} from "@/lib/api/companion-links";
import { mapDayVisitToStation } from "@/lib/day-visit-map";
import type { ApiDayVisitStationDto } from "@/lib/api/day-visits";
import { COMPANION_FEATURE_ENABLED } from "@/lib/workspace";

describe("UC-CMP-02/07 companion ops", () => {
  it("keeps companion feature enabled", () => {
    expect(COMPANION_FEATURE_ENABLED).toBe(true);
  });

  it("maps API link to local CompanionLinkDto with server ids", () => {
    const row: ApiCompanionLinkDto = {
      id: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      companionUserId: "11111111-1111-1111-1111-111111111111",
      patientId: "22222222-2222-2222-2222-222222222222",
      relationship: "spouse",
      permission: "manage",
      visibility: {
        journey: true,
        results: false,
        diagnoses: false,
        medications: false,
        allergies: false,
        familyHistory: false,
        reports: false,
        clinicalIntake: false,
      },
      patientFullName: "سارا مالکی",
      patientNationalId: "0012345679",
      patientIntakeCompleted: true,
    };
    const link = mapApiCompanionLink(row, 42);
    expect(link.userId).toBe(42);
    expect(link.permission).toBe("manage");
    expect(link.serverId).toBe(row.id);
    expect(link.patientServerId).toBe(row.patientId);

    const stub = patientStubFromCompanionLink(row);
    expect(stub.serverId).toBe(row.patientId);
    expect(stub.fullName).toBe("سارا مالکی");
    expect(stub.intakeCompleted).toBe(true);
  });

  it("check-in payload prefers Guid serverId over numeric id", () => {
    const row: ApiDayVisitStationDto = {
      id: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      patientId: "11111111-1111-1111-1111-111111111111",
      visitDate: "2026-12-16",
      roomCode: "PULMO",
      titleFa: "ریه",
      stepOrder: 1,
      status: "waiting",
    };
    const st = mapDayVisitToStation(row, 7);
    const stationId = String(st.serverId ?? st.id);
    expect(stationId).toBe(row.id);
    expect(/^\d+$/.test(stationId)).toBe(false);
  });
});
