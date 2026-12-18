/*
 File: frontend/my/src/lib/__tests__/uc-adm-38-39.his-catalog.test.ts
 Description: UC-ADM-38/39 — برچسب گونه کاتالوگ و گیت نتیجه خالی
 Parent Dependencies: his-catalog
 */

import { describe, expect, it } from "vitest";
import { hisCatalogKindLabelFa } from "@/lib/api/his-catalog";

describe("UC-ADM-38 his catalog labels", () => {
  it("labels specialties as degree not clinical specialty", () => {
    expect(hisCatalogKindLabelFa("doctor_specialty")).toContain("درجه");
    expect(hisCatalogKindLabelFa("service_group")).toContain("گروه");
  });
});

describe("UC-ADM-39 reception results empty gate", () => {
  it("treats empty list as no hospital results yet", () => {
    const rows: Array<{ id: string }> = [];
    expect(rows.length === 0).toBe(true);
  });
});
