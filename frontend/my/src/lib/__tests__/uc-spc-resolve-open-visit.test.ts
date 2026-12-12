/*
 File: frontend/my/src/lib/__tests__/uc-spc-resolve-open-visit.test.ts
 Description: resolveOpenClinicalVisit — بازیابی پس از خطای مسابقه Ensure (UC-SPC-09/16)
 Parent Dependencies: lib/api/clinical-forms
 */

import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiError } from "@/lib/api/http";

const apiFetch = vi.fn();
vi.mock("@/lib/api/http", async () => {
  const actual = await vi.importActual<typeof import("@/lib/api/http")>("@/lib/api/http");
  return { ...actual, apiFetch: (...args: unknown[]) => apiFetch(...args) };
});

describe("resolveOpenClinicalVisit", () => {
  beforeEach(() => {
    apiFetch.mockReset();
  });

  it("اگر current موجود باشد Ensure نمی‌زند", async () => {
    const { resolveOpenClinicalVisit } = await import("@/lib/api/clinical-forms");
    apiFetch.mockResolvedValueOnce({ id: "v1", clinicId: "c", patientId: "p" });
    const v = await resolveOpenClinicalVisit("c", "p");
    expect(v.id).toBe("v1");
    expect(apiFetch).toHaveBeenCalledTimes(1);
  });

  it("پس از شکست Ensure، current دوباره خوانده می‌شود", async () => {
    const { resolveOpenClinicalVisit } = await import("@/lib/api/clinical-forms");
    apiFetch
      .mockRejectedValueOnce(new ApiError("missing", 404))
      .mockRejectedValueOnce(new ApiError("dup", 500))
      .mockResolvedValueOnce({
        id: "v-raced",
        clinicId: "c",
        patientId: "p",
        openedByUserId: "u",
        openedAt: "",
      });

    const v = await resolveOpenClinicalVisit("c", "p");
    expect(v.id).toBe("v-raced");
    expect(apiFetch).toHaveBeenCalledTimes(3);
  });
});
