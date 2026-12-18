/*
 File: frontend/my/src/lib/fraud-consent.ts
 Description: UC-OWN-16 — گیت رضایت کوتاه قبل از شروع fraud capture
 Parent Dependencies: —
 */

const KEY_PREFIX = "nabz_fraud_consent_";

export function fraudConsentStorageKey(patientKey: string | number): string {
  return `${KEY_PREFIX}${String(patientKey)}`;
}

export function hasFraudConsent(patientKey: string | number): boolean {
  if (typeof sessionStorage === "undefined") return false;
  try {
    return sessionStorage.getItem(fraudConsentStorageKey(patientKey)) === "1";
  } catch {
    return false;
  }
}

/** زمان رضایت برای evidence / فلگ محلی */
export function recordFraudConsent(patientKey: string | number, at = new Date()): string {
  const iso = at.toISOString();
  if (typeof sessionStorage !== "undefined") {
    try {
      sessionStorage.setItem(fraudConsentStorageKey(patientKey), "1");
      sessionStorage.setItem(`${fraudConsentStorageKey(patientKey)}_at`, iso);
    } catch {
      /* ignore */
    }
  }
  return iso;
}

export function fraudConsentAt(patientKey: string | number): string | null {
  if (typeof sessionStorage === "undefined") return null;
  try {
    return sessionStorage.getItem(`${fraudConsentStorageKey(patientKey)}_at`);
  } catch {
    return null;
  }
}
