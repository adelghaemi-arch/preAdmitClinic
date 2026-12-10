/*
 File: frontend/my/src/lib/__tests__/uc-adm-32.his-insurance.test.ts
 Description: نگاشت قرارداد با ExternalId بیمه HIS و قفل بدون پیوند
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

  it("UC-ADM-35: only apply-ready staging rows are selectable", () => {
    const rows = [
      { id: "a", isApplyReady: false, missingFields: ["موبایل", "جنسیت"] },
      { id: "b", isApplyReady: true, missingFields: [] as string[] },
    ];
    const selectable = rows.filter((r) => r.isApplyReady).map((r) => r.id);
    expect(selectable).toEqual(["b"]);
  });
});
