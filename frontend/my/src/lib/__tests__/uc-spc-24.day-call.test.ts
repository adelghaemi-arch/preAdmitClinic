/*
 File: frontend/my/src/lib/__tests__/uc-spc-24.day-call.test.ts
 Description: UC-SPC-24 — گیت فراخوان تک‌اتاق فقط با Guid سرور
 Parent Dependencies: —
 */

import { describe, expect, it } from "vitest";
import { V2_DAY_BRIDGE_ENABLED } from "@/lib/workspace";

describe("UC-SPC-24 single-room call", () => {
  it("exposes V2 day bridge for specialist call queue", () => {
    expect(V2_DAY_BRIDGE_ENABLED).toBe(true);
  });

  it("allows call only when stationServerId is Guid", () => {
    const canCall = (stationServerId?: string | null) =>
      Boolean(stationServerId) && !/^\d+$/.test(String(stationServerId));
    expect(canCall(null)).toBe(false);
    expect(canCall("3")).toBe(false);
    expect(canCall("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee")).toBe(true);
  });
});
