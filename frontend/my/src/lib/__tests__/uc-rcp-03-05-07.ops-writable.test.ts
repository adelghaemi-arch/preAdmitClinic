/*
 File: frontend/my/src/lib/__tests__/uc-rcp-03-05-07.ops-writable.test.ts
 Description: UC-RCP-03/05/07 — فلگ writable و صفحات پذیرش برای admin/platform/reception
 Parent Dependencies: workspace
 */

import { describe, expect, it } from "vitest";
import {
  V3_OPS_SKELETON,
  V3_OPS_WRITABLE,
  filterPagesForCompanionFeature,
  selectableRoles,
  ROLE_NAV,
} from "@/lib/workspace";

describe("UC-RCP-03/05/07 Wave8 ops writable surface", () => {
  it("keeps skeleton + writable flags on for Block 1", () => {
    expect(V3_OPS_SKELETON).toBe(true);
    expect(V3_OPS_WRITABLE).toBe(true);
  });

  it("exposes reception in switcher and admission pages for admin/platform/reception", () => {
    const ids = selectableRoles().map((r) => r.id);
    expect(ids).toEqual(expect.arrayContaining(["reception", "admin", "platform"]));

    for (const role of ["reception", "admin", "platform"] as const) {
      const pages = filterPagesForCompanionFeature(
        ROLE_NAV[role].groups.flatMap((g) => g.pages)
      );
      expect(pages).toEqual(expect.arrayContaining(["admission", "queues"]));
    }
  });
});
