/*
 File: frontend/my/src/lib/__tests__/uc-cmp-01.companion-lite.test.ts
 Description: UC-CMP-01 — Companion Lite فقط‌خواندنی + نوتیف فراخوان
 Parent Dependencies: workspace, companion-call-notify
 */

import { describe, expect, it } from "vitest";
import { COMPANION_FEATURE_ENABLED, selectableRoles } from "@/lib/workspace";
import { buildCompanionCallNotices } from "@/lib/companion-call-notify";

describe("UC-CMP-01 companion lite", () => {
  it("enables companion role when feature flag is on", () => {
    expect(COMPANION_FEATURE_ENABLED).toBe(true);
    expect(selectableRoles().some((r) => r.id === "patient")).toBe(true);
  });

  it("builds in-app call notice from in_progress stations only", () => {
    const notices = buildCompanionCallNotices([
      {
        id: "1",
        patientId: "p",
        visitDate: "2026-12-16",
        roomCode: "PULMO",
        titleFa: "ریه",
        stepOrder: 1,
        status: "waiting",
      },
      {
        id: "2",
        patientId: "p",
        visitDate: "2026-12-16",
        roomCode: "PULMO",
        titleFa: "ریه",
        stepOrder: 1,
        status: "in_progress",
      },
    ]);
    expect(notices).toHaveLength(1);
    expect(notices[0].messageFa.includes("فراخوان")).toBe(true);
  });
});
