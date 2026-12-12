/*
 File: frontend/my/src/lib/clinical-chart-form-session.ts
 Description: ماشین حالت پنل فرم بالینی روی پرونده — idle/expanded/minimized (UC-SPC-21)
 Parent Dependencies: —
 */

/** حالت UI پنل تکمیل فرم روی خلاصه پرونده */
export type ChartFormPanelMode = "idle" | "expanded" | "minimized";

export interface ChartFormSessionState {
  mode: ChartFormPanelMode;
  formId: string | null;
  formTitle: string;
  patientLocalId: number;
}

export function createIdleChartFormSession(patientLocalId = 0): ChartFormSessionState {
  return { mode: "idle", formId: null, formTitle: "", patientLocalId };
}

/** باز کردن / ادامهٔ فرم در حالت expanded — formId خالی یعنی فقط صف برای انتخاب */
export function expandChartForm(
  state: ChartFormSessionState,
  formId: string,
  formTitle: string,
  patientLocalId: number
): ChartFormSessionState {
  const id = formId.trim();
  return {
    mode: "expanded",
    formId: id || state.formId,
    formTitle: formTitle.trim() || state.formTitle || (id ? "فرم بالینی" : "انتخاب فرم"),
    patientLocalId,
  };
}

/**
 * مینیمایز فقط وقتی flush پیش‌نویس موفق بوده و فرمی فعال است — وگرنه expanded می‌ماند (Nx UC-SPC-21).
 */
export function minimizeChartForm(
  state: ChartFormSessionState,
  flushOk: boolean
): ChartFormSessionState {
  if (state.mode !== "expanded") return state;
  // بدون فرم فعال، داک معنا ندارد — بستن به idle
  if (!state.formId) {
    return flushOk ? createIdleChartFormSession(state.patientLocalId) : state;
  }
  if (!flushOk) return state;
  return { ...state, mode: "minimized" };
}

/** بستن صریح پنل / پس از ارسال نهایی */
export function closeChartForm(patientLocalId: number): ChartFormSessionState {
  return createIdleChartFormSession(patientLocalId);
}

/**
 * تعویض بیمار: اگر flush لازم بوده و شکست خورده → بلاک؛ وگرنه session برای بیمار جدید idle.
 */
export function switchChartFormPatient(
  state: ChartFormSessionState,
  nextPatientLocalId: number,
  opts: { dirty: boolean; flushOk: boolean }
): { ok: boolean; state: ChartFormSessionState } {
  if (nextPatientLocalId === state.patientLocalId) {
    return { ok: true, state };
  }
  const needsFlush = state.mode !== "idle" && opts.dirty;
  if (needsFlush && !opts.flushOk) {
    return { ok: false, state };
  }
  return { ok: true, state: createIdleChartFormSession(nextPatientLocalId) };
}

/** آیا داک ثابت باید دیده شود (حتی روی تب فهرست) */
export function shouldShowChartFormDock(state: ChartFormSessionState): boolean {
  return state.mode === "minimized" && Boolean(state.formId);
}
