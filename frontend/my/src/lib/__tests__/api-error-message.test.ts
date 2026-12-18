/*
 File: frontend/my/src/lib/__tests__/api-error-message.test.ts
 Description: sanitize پیام خطای API — بدون stack خام
 Parent Dependencies: lib/api/http
 */

import { describe, expect, it } from "vitest";
import { looksLikeRawException, resolveApiErrorMessage } from "@/lib/api/http";

describe("resolveApiErrorMessage", () => {
  it("۵۰۰ با detail استکی را فارسی کوتاه می‌کند", () => {
    const detail =
      "System.InvalidOperationException: A second operation was started on this context instance before a previous operation completed.\n   at Microsoft.EntityFrameworkCore.DbContext...";
    expect(looksLikeRawException(detail)).toBe(true);
    expect(resolveApiErrorMessage(500, { detail })).toMatch(/مشکل موقت/);
  });

  it("۴۰۰ با error فارسی را نگه می‌دارد", () => {
    expect(resolveApiErrorMessage(400, { error: "کد ملی نامعتبر است." })).toBe("کد ملی نامعتبر است.");
  });
});
