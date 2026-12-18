/*
 File: frontend/my/src/lib/__tests__/specialty.test.ts
 Description: برچسب تخصص — gp → پزشک عمومی
 Parent Dependencies: lib/specialty
 */

import { describe, expect, it } from "vitest";
import { specialtyLabel } from "@/lib/specialty";

describe("specialtyLabel", () => {
  it("gp را پزشک عمومی برمی‌گرداند", () => {
    expect(specialtyLabel("gp")).toBe("پزشک عمومی");
  });

  it("کد ناشناخته و خالی null است", () => {
    expect(specialtyLabel("unknown-xyz")).toBeNull();
    expect(specialtyLabel("")).toBeNull();
    expect(specialtyLabel(null)).toBeNull();
  });
});
