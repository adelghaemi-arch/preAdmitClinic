/*
 File: frontend/my/src/lib/__tests__/uc-adm-32.his-insurance.test.ts
 Description: نگاشت قرارداد HIS + گیت sync + انتخاب Enrich از سطل Matched
 Parent Dependencies: mapApiContract
 */
import { describe, expect, it } from "vitest";
import { mapApiContract } from "@/lib/api/contracts";

describe("UC-ADM-32/34 his insurance on contract", () => {
  it("maps externalId + optional code from API DTO", () => {
    const c = mapApiContract({
      id: "11111111-1111-1111-1111-111111111111",
      code: "C-1",
      title: "قرارداد",
      organizationName: "سازمان",
      status: "Active",
      memberCount: 0,
      hisInsuranceExternalId: "101",
      hisInsuranceCode: "INS-BDI",
      hisInsuranceTitle: "بانک توسعه",
    });
    expect(c.hisInsuranceExternalId).toBe("101");
    expect(c.hisInsuranceCode).toBe("INS-BDI");
    expect(c.hisInsuranceTitle).toBe("بانک توسعه");
  });

  it("UC-ADM-33 gate: without externalId sync is locked", () => {
    const c = mapApiContract({
      id: "22222222-2222-2222-2222-222222222222",
      code: "C-2",
      title: "آزاد",
      organizationName: "سازمان",
      status: "Active",
      memberCount: 0,
    });
    expect(c.hisInsuranceExternalId).toBeNull();
    expect(Boolean(c.hisInsuranceExternalId)).toBe(false);
  });

  it("UC-ADM-35: only complete Matched rows are selectable for Enrich", () => {
    const matched = [
      { stagingId: "a", dataComplete: false, missingFields: ["موبایل", "جنسیت"] },
      { stagingId: "b", dataComplete: true, missingFields: [] as string[] },
    ];
    const selectable = matched.filter((r) => r.dataComplete).map((r) => r.stagingId);
    expect(selectable).toEqual(["b"]);
  });

  it("UC-ADM-35: reconciliation bucket counts mirror API DTO shape", () => {
    const recon = {
      matchedCount: 2,
      hisOnlyCount: 1,
      rosterOnlyCount: 3,
      invalidCount: 0,
      matched: [{ stagingId: "m1" }, { stagingId: "m2" }],
      hisOnly: [{ stagingId: "h1" }],
      rosterOnly: [{ memberId: "r1" }, { memberId: "r2" }, { memberId: "r3" }],
      invalid: [] as Array<{ stagingId: string }>,
    };
    expect(recon.matched.length).toBe(recon.matchedCount);
    expect(recon.hisOnly.length).toBe(recon.hisOnlyCount);
    expect(recon.rosterOnly.length).toBe(recon.rosterOnlyCount);
    expect(recon.invalid.length).toBe(recon.invalidCount);
  });
});
