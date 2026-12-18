/*
 File: frontend/my/src/lib/__tests__/uc-own-birth-display.test.ts
 Description: نمایش شمسی + سن برای تاریخ تولد (نوار خودکار بالینی / خلاصه پاسخ)
 Parent Dependencies: person-identity
 */

import { describe, expect, it } from "vitest";
import {
  formatBirthIsoWithAge,
  isBirthDateFieldMeta,
} from "@/lib/person-identity";

describe("UC-OWN birth display — شمسی + سن", () => {
  it("formatBirthIsoWithAge: ISO میلادی → شمسی فارسی + سن", () => {
    const label = formatBirthIsoWithAge("1974-09-03");
    expect(label).not.toContain("1974-09-03");
    expect(label).toMatch(/ساله/);
    expect(label).toMatch(/\d|۰|۱|۲|۳|۴|۵|۶|۷|۸|۹/);
  });

  it("formatBirthIsoWithAge: بدون ISO معتبر همان متن یا —", () => {
    expect(formatBirthIsoWithAge(null)).toBe("—");
    expect(formatBirthIsoWithAge("")).toBe("—");
    expect(formatBirthIsoWithAge("نامعتبر")).toBe("نامعتبر");
  });

  it("isBirthDateFieldMeta: prefill و برچسب فارسی", () => {
    expect(isBirthDateFieldMeta({ prefillFromPatient: "birthDate" })).toBe(true);
    expect(isBirthDateFieldMeta({ code: "CA_M_BASE_birthDate" })).toBe(true);
    expect(isBirthDateFieldMeta({ labelFa: "تاریخ تولد" })).toBe(true);
    expect(isBirthDateFieldMeta({ code: "visitDate", labelFa: "تاریخ مراجعه" })).toBe(false);
  });
});
