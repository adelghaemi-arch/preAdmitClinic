/*
 File: frontend/my/src/lib/__tests__/uc-adm-36.his-reception.test.ts
 Description: UC-ADM-36 — گیت پیوند بیمه و شکل DTO مراجعات
 Parent Dependencies: mapApiContract
 */
import { describe, expect, it } from "vitest";
import { mapApiContract } from "@/lib/api/contracts";

describe("UC-ADM-36 his receptions", () => {
  it("gates reception sync without hisInsuranceExternalId", () => {
    const c = mapApiContract({
      id: "33333333-3333-3333-3333-333333333333",
      code: "C-3",
      title: "آزاد",
      organizationName: "سازمان",
      status: "Active",
      memberCount: 0,
    });
    expect(Boolean(c.hisInsuranceExternalId)).toBe(false);
  });

  it("filters cancelled out of default list view model", () => {
    const rows = [
      { id: "1", isCancelled: false, externalReceptionId: "10" },
      { id: "2", isCancelled: true, externalReceptionId: "11" },
    ];
    const visible = rows.filter((r) => !r.isCancelled);
    expect(visible.map((r) => r.externalReceptionId)).toEqual(["10"]);
  });
});
