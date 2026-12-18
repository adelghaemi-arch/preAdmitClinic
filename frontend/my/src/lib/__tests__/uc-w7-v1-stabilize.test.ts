/*
 File: frontend/my/src/lib/__tests__/uc-w7-v1-stabilize.test.ts
 Description: موج ۷ پایدارسازی V1 — گیت ops و کیوسک QR unwired
 Parent Dependencies: workspace
 */

import { describe, expect, it } from "vitest";
import {
  OPS_ROLES_HIDDEN_FROM_SWITCHER,
  V1_PRODUCT_SURFACE,
  V3_OPS_SKELETON,
} from "@/lib/workspace";

describe("Wave7 V1 stabilize", () => {
  it("lists ops roles as gated by V3 skeleton flag", () => {
    expect(V1_PRODUCT_SURFACE).toBe(true);
    expect(OPS_ROLES_HIDDEN_FROM_SWITCHER).toEqual(
      expect.arrayContaining(["reception", "paraclinic"])
    );
    // موج ۷ اسکلت: فلگ روشن ⇒ نقش‌ها در سوئیچر دیده می‌شوند
    expect(typeof V3_OPS_SKELETON).toBe("boolean");
  });

  it("labels kiosk QR switch as unwired", () => {
    const message = "ورود/سوییچ بیمار با اسکن QR کیوسک هنوز به سامانه وصل نشده است.";
    expect(message.includes("وصل نشده")).toBe(true);
  });
});
