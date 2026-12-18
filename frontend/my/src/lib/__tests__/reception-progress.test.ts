/*
 File: frontend/my/src/lib/__tests__/reception-progress.test.ts
 Description: برچسب فرم و پیشرفت ایستگاه جدول پذیرش
 */

import { describe, expect, it } from "vitest";
import {
  checkupFormLabel,
  nextStageLabel,
  stationProgress,
} from "@/lib/reception-progress";
import type { PatientFullDto, VisitStationDto } from "@/types/clinic";

function stubPatient(partial: Partial<PatientFullDto> = {}): PatientFullDto {
  return {
    id: 1,
    serverId: "p1",
    qrToken: "",
    fullName: "آزمایشی",
    nationalId: "001",
    age: 40,
    gender: "مرد",
    phone: "09120000000",
    pathwayTitle: "",
    checkInTime: new Date().toISOString(),
    completedAt: null,
    intakeCompleted: false,
    medications: [],
    surgeries: [],
    familyHistory: [],
    allergies: [],
    recentConditions: [],
    intakeAnswers: {},
    formResponses: [],
    autoOpenWayfinding: false,
    journeyIntroSeen: false,
    stations: [],
    clinicalNotes: [],
    paraclinicResults: [],
    alerts: [],
    ...partial,
  };
}

function st(partial: Partial<VisitStationDto> & { id: number; status: VisitStationDto["status"] }): VisitStationDto {
  return {
    patientId: 1,
    roomCode: "A",
    roomName: partial.roomName ?? "اتاق",
    category: "day",
    stepOrder: 1,
    enteredQueueAt: null,
    checkedInAt: null,
    startedAt: null,
    completedAt: null,
    spentMinutes: 0,
    addedByDoctor: null,
    queueRank: 1,
    queueAhead: 0,
    estimatedWaitMinutes: 0,
    ...partial,
  };
}

describe("reception-progress", () => {
  it("checkupFormLabel از intakeCompleted", () => {
    expect(checkupFormLabel(stubPatient({ intakeCompleted: true }), [])).toBe("انجام‌شده");
    expect(checkupFormLabel(stubPatient({ intakeCompleted: false }), [])).toBe("ناتمام");
  });

  it("stationProgress و nextStageLabel", () => {
    const stations = [
      st({ id: 1, status: "completed", roomName: "آزمایش", stepOrder: 1 }),
      st({ id: 2, status: "waiting", roomName: "قلب", stepOrder: 2 }),
      st({ id: 3, status: "pending", roomName: "دندان", stepOrder: 3 }),
    ];
    expect(stationProgress(stations)).toMatchObject({ done: 1, total: 3 });
    expect(nextStageLabel(stations)).toBe("قلب");
    expect(nextStageLabel([])).toBe("مسیر امروز ندارد");
    expect(
      nextStageLabel([st({ id: 1, status: "completed", roomName: "آزمایش" })])
    ).toBe("تمام شد");
  });
});
