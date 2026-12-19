/*
 File: frontend/my/src/features/v2/LoginPanel.tsx
 Description: Individual sign-in via personal password or one-time invitation and SMS OTP
 Parent Dependencies: React, V2 API
*/
import { useEffect, useRef, useState, type FormEvent } from "react";
import { v2Api, V2ApiError, type LoginMode, type LoginChallenge, type Role } from "./api";

const input = "mt-2 w-full rounded-xl border border-slate-300 bg-white px-3 py-2.5 text-sm focus:outline-2 focus:outline-emerald-600";
const button = "rounded-xl bg-emerald-700 px-4 py-2.5 text-sm font-medium text-white hover:bg-emerald-800 disabled:opacity-50";
function errorMessage(e: unknown) {
  if (e instanceof V2ApiError && e.status === 401) return "اطلاعات ورود یا کد تأیید معتبر نیست. دوباره بررسی کنید.";
  if (e instanceof V2ApiError && e.status === 429) return "تعداد درخواست‌ها زیاد است. کمی بعد دوباره تلاش کنید.";
  if (e instanceof V2ApiError && e.status === 503) return "خدمت ارسال کد تأیید در دسترس نیست. بعداً تلاش کنید.";
  return "درخواست تکمیل نشد. اطلاعات و اتصال را بررسی کنید.";
}

export function LoginPanel({ onLogin }: { onLogin: (token: string, roles: Role[]) => void }) {
  const [mode, setMode] = useState<LoginMode>("Password");
  const [nationalId, setNationalId] = useState("");
  const [secret, setSecret] = useState("");
  const [challenge, setChallenge] = useState<LoginChallenge | null>(null);
  const [otp, setOtp] = useState("");
  const [password, setPassword] = useState("");
  const [confirm, setConfirm] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const active = useRef<AbortController | null>(null);
  useEffect(() => () => active.current?.abort(), []);
  function back() {
    active.current?.abort(); active.current = null;
    setChallenge(null); setOtp(""); setPassword(""); setConfirm(""); setSecret(""); setError(""); setBusy(false);
  }
  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    if (challenge && mode === "Activation" && password !== confirm) {
      setError("تکرار رمز شخصی با رمز انتخاب‌شده یکسان نیست."); return;
    }
    const controller = new AbortController(); active.current = controller;
    setBusy(true); setError("");
    try {
      if (!challenge) {
        const result = await v2Api.startLogin(nationalId, secret, mode, controller.signal);
        if (!controller.signal.aborted) setChallenge(result);
      } else {
        const issued = await v2Api.finishLogin(challenge.challengeId, otp, mode === "Activation" ? password : null, controller.signal);
        // هیچ توکنی در storage یا URL قرار داده نمی‌شود؛ نقش‌ها از نشست سرور می‌آیند.
        const session = await v2Api.session(issued.token, controller.signal);
        if (!controller.signal.aborted) onLogin(issued.token, session.roles);
      }
    } catch (e) { if (!controller.signal.aborted) setError(errorMessage(e)); }
    finally {
      if (active.current === controller) {
        active.current = null; setBusy(false); setSecret(""); setOtp("");
      }
    }
  }

  return <section className="mx-auto max-w-lg rounded-2xl border border-slate-200 bg-white p-6 shadow-sm">
    <h2 className="mb-2 text-xl font-bold">{challenge ? "تأیید ورود" : "ورود به پیش‌پذیرش"}</h2>
    <p className="mb-5 text-sm leading-7 text-slate-600">{challenge ? "کد یک‌بارمصرف ارسال‌شده به موبایل ثبت‌شده خود را وارد کنید." : "برای حفاظت از پرونده، ورود با هویت فردی و تأیید پیامکی انجام می‌شود."}</p>
    {error && <p role="alert" className="mb-4 rounded-lg bg-red-50 p-3 text-sm text-red-800">{error}</p>}
    <form onSubmit={submit} className="space-y-4">
      {!challenge ? <>
        <fieldset className="flex flex-wrap gap-4 text-sm">
          <legend className="mb-2 font-medium">روش ورود</legend>
          <label className="flex items-center gap-2"><input type="radio" name="loginMode" checked={mode === "Password"} disabled={busy} onChange={() => {setMode("Password"); setSecret(""); setError("");}}/> رمز شخصی</label>
          <label className="flex items-center gap-2"><input type="radio" name="loginMode" checked={mode === "Activation"} disabled={busy} onChange={() => {setMode("Activation"); setSecret(""); setError("");}}/> فعال‌سازی حساب</label>
        </fieldset>
        <label className="block text-sm">کد ملی<input dir="ltr" inputMode="numeric" autoComplete="username" value={nationalId} onChange={e => setNationalId(e.target.value)} className={input} required maxLength={10} disabled={busy}/></label>
        <label className="block text-sm">{mode === "Password" ? "رمز شخصی" : "کد اختصاصی فعال‌سازی"}<input dir="ltr" type="password" autoComplete={mode === "Password" ? "current-password" : "off"} value={secret} onChange={e => setSecret(e.target.value)} className={input} required maxLength={128} disabled={busy}/></label>
      </> : <>
        <label className="block text-sm">کد تأیید شش‌رقمی<input dir="ltr" inputMode="numeric" autoComplete="one-time-code" value={otp} onChange={e => setOtp(e.target.value)} className={input} required maxLength={6} disabled={busy}/></label>
        {mode === "Activation" && <>
          <label className="block text-sm">رمز شخصی جدید<input type="password" dir="ltr" autoComplete="new-password" value={password} onChange={e => setPassword(e.target.value)} className={input} required minLength={12} maxLength={128} disabled={busy}/><span className="text-xs text-slate-600">حداقل ۱۲ نویسه</span></label>
          <label className="block text-sm">تکرار رمز شخصی<input type="password" dir="ltr" autoComplete="new-password" value={confirm} onChange={e => setConfirm(e.target.value)} className={input} required minLength={12} maxLength={128} disabled={busy}/></label>
        </>}
        <p className="text-xs text-slate-600">اعتبار کد تا {new Date(challenge.expiresAt).toLocaleTimeString("fa-IR", {hour: "2-digit", minute: "2-digit"})}</p>
      </>}
      <div className="flex flex-wrap gap-3"><button className={button} disabled={busy}>{busy ? "در حال بررسی…" : challenge ? "تأیید و ورود" : "ارسال کد تأیید"}</button>
        {challenge && <button className="rounded-xl border border-slate-300 px-4 py-2.5 text-sm" type="button" disabled={busy} onClick={back}>بازگشت / درخواست مجدد</button>}</div>
    </form>
  </section>;
}
