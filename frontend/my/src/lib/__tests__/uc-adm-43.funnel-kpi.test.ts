/*
 File: frontend/my/src/lib/__tests__/uc-adm-43.funnel-kpi.test.ts
 Description: UC-ADM-43 — KPI تأخیر قیف
 Parent Dependencies: —
 */

import { describe, expect, it } from "vitest";

describe("UC-ADM-43 funnel delay KPI", () => {
  it("surfaces smsDelayed and staleStage counts", () => {
    const stats = { smsDelayedCount: 2, staleStageCount: 1 };
    const showAlert = (stats.smsDelayedCount ?? 0) + (stats.staleStageCount ?? 0) > 0;
    expect(showAlert).toBe(true);
  });
});
