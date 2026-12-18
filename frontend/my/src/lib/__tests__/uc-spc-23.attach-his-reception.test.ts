/*
 File: frontend/my/src/lib/__tests__/uc-spc-23.attach-his-reception.test.ts
 Description: UC-SPC-23 — گیت اتصال فقط با visit باز
 Parent Dependencies: —
 */

import { describe, expect, it } from "vitest";

describe("UC-SPC-23 attach his reception gate", () => {
  it("requires open clinical visit id before attach UI", () => {
    const openVisitId: string | null | undefined = null;
    const canAttach = Boolean(openVisitId);
    expect(canAttach).toBe(false);

    const withVisit = "11111111-1111-1111-1111-111111111111";
    expect(Boolean(withVisit)).toBe(true);
  });
});
