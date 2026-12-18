/*
 File: frontend/my/src/lib/__tests__/uc-w7-v3-ops-skeleton.test.ts
 Description: اسکلت V3 — نقش ops فقط با فلگ؛ بدون reorder
 Parent Dependencies: workspace
 */

import { describe, expect, it } from "vitest";
import { V3_OPS_SKELETON, selectableRoles } from "@/lib/workspace";

describe("Wave7 V3 ops skeleton", () => {
  it("exposes reception/paraclinic when skeleton flag is on", () => {
    expect(V3_OPS_SKELETON).toBe(true);
    const ids = selectableRoles().map((r) => r.id);
    expect(ids).toEqual(expect.arrayContaining(["reception", "paraclinic"]));
  });
});
