/*
 File: frontend/my/src/lib/__tests__/uc-adm-40-41.day-bridge.test.ts
 Description: UC-ADM-40/41 — گیت سطح V2 day bridge و نگاشت وضعیت نوبت
 Parent Dependencies: workspace, contracts map
 */

import { describe, expect, it } from "vitest";
import { V2_DAY_BRIDGE_ENABLED, filterPagesForCompanionFeature } from "@/lib/workspace";

describe("UC-ADM-40/41 day bridge surface", () => {
  it("exposes contract-schedule when V2 day bridge is on", () => {
    expect(V2_DAY_BRIDGE_ENABLED).toBe(true);
    // queues دیگر با V3_OPS عبور می‌کند؛ pathways هنوز خارج از سطح محصول است
    const pages = filterPagesForCompanionFeature(["contracts", "contract-schedule", "pathways"]);
    expect(pages).toContain("contract-schedule");
    expect(pages).not.toContain("pathways");
  });
});
