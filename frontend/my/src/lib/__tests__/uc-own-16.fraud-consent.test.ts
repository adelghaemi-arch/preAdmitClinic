/*
 File: frontend/my/src/lib/__tests__/uc-own-16.fraud-consent.test.ts
 Description: UC-OWN-16 — گیت رضایت fraud
 Parent Dependencies: fraud-consent
 */

import { beforeEach, describe, expect, it } from "vitest";
import { hasFraudConsent, recordFraudConsent } from "@/lib/fraud-consent";

describe("UC-OWN-16 fraud consent gate", () => {
  beforeEach(() => {
    sessionStorage.clear();
  });

  it("blocks until consent recorded", () => {
    expect(hasFraudConsent("p1")).toBe(false);
    const at = recordFraudConsent("p1");
    expect(hasFraudConsent("p1")).toBe(true);
    expect(at).toMatch(/^\d{4}-/);
  });
});
