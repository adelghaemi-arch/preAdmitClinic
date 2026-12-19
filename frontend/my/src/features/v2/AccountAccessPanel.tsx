/*
 File: frontend/my/src/features/v2/AccountAccessPanel.tsx
 Description: Account provisioning and explicit companion consent controls
 Parent Dependencies: React, V2 API
*/
import { useEffect, useRef, useState, type FormEvent } from "react";
import { v2Api, V2ApiError, type Role, type RecordScope } from "./api";

const styles = "w-full rounded-xl border border-slate-300 bg-white px-3 py-2.5 text-sm";
const primary = "rounded-xl bg-emerald-700 px-4 py-2.5 text-sm text-white disabled:opacity-50";
const rolesAllowed: { role: Role; label: string }[] = [
  { role: "Owner", label: "مالک پرونده" }, { role: "Companion", label: "همراه" },
  { role: "Clinician", label: "پزشک" }, { role: "Reception", label: "پذیرش" },
  { role: "UnitOperator", label: "اپراتور واحد" },
];
const scopesAllowed: { scope: RecordScope; label: string }[] = [
  { scope: "Profile", label: "اطلاعات هویتی پایه" }, { scope: "Appointment", label: "نوبت" },
  { scope: "Form", label: "فرم" }, { scope: "Journey", label: "راهنمای مسیر" },
  { scope: "Result", label: "نتیجه منتشرشده" }, { scope: "Report", label: "گزارش منتشرشده" },
  { scope: "FollowUp", label: "پیگیری" }, { scope: "File", label: "فایل مجاز" },
];

export function AccountAccessPanel({token, roles, selectedRecordId, onUnauthorized}: {token: string; roles: Role[]; selectedRecordId: string | null; onUnauthorized: () => void}) {
  const [personId, setPersonId] = useState("");
  const [role, setRole] = useState<Role>("Owner");
  const [accountId, setAccountId] = useState("");
  const [verification, setVerification] = useState("");
  const [verified, setVerified] = useState(false);
  const [activationCode, setActivationCode] = useState("");
  const [companionId, setCompanionId] = useState("");
  const [scopes, setScopes] = useState<RecordScope[]>(["Appointment"]);
  const [validUntil, setValidUntil] = useState("");
  const [status, setStatus] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const controller = useRef<AbortController | null>(null);
  useEffect(() => () => controller.current?.abort(), []);
  useEffect(() => { controller.current?.abort(); controller.current = null; setBusy(false); setStatus(""); setError(""); setActivationCode(""); setCompanionId(""); setScopes(["Appointment"]); setValidUntil(""); }, [selectedRecordId]);

  async function run(task: (signal: AbortSignal) => Promise<string>) {
    controller.current?.abort();
    const current = new AbortController(); controller.current = current;
    setBusy(true); setError(""); setStatus("");
    try {
      const result = await task(current.signal);
      if (!current.signal.aborted) setStatus(result);
    } catch (e) {
      if (!current.signal.aborted && e instanceof V2ApiError && e.status === 401) { onUnauthorized(); return; }
      if (!current.signal.aborted) setError(e instanceof V2ApiError && e.status === 403 ?
        "مجوز یا نشست لازم در اختیار شما نیست." : "درخواست ثبت نشد. شناسه‌ها و وضعیت حساب را بررسی کنید.");
    } finally { if (controller.current === current) { controller.current = null; setBusy(false); } }
  }

  return <div className="grid gap-4 lg:grid-cols-2">
    {roles.includes("HospitalAdmin") && <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
      <h2 className="mb-4 text-lg font-bold">ایجاد حساب فرد موجود</h2>
      <form className="space-y-3" onSubmit={(event: FormEvent) => { event.preventDefault(); void run(async signal => {
        const response = await v2Api.provisionAccount(token, personId.trim(), role, signal);
        setPersonId(""); setAccountId(response.value.accountId);
        return "حساب ایجاد شد: " + response.value.accountId + " (احراز هویت فرد جداگانه انجام می‌شود)";
      }); }}>
        <label className="block text-sm">شناسه عمومی فرد<input dir="ltr" value={personId} onChange={e => setPersonId(e.target.value)} className={styles} required pattern="[0-9a-fA-F-]{36}"/></label>
        <label className="block text-sm">نقش اولیه<select className={styles} value={role} onChange={e => setRole(e.target.value as Role)}>{rolesAllowed.map(item => <option key={item.role} value={item.role}>{item.label}</option>)}</select></label>
        <button className={primary} disabled={busy}>ایجاد حساب</button>
      </form>
      <form className="mt-6 space-y-3 border-t border-slate-200 pt-5" onSubmit={event => {
        event.preventDefault(); setActivationCode("");
        void run(async signal => {
          const invite = await v2Api.inviteAccount(token, accountId.trim(), verification.trim(), signal);
          if (!signal.aborted) { setActivationCode(invite.activationCode ?? ""); setVerification(""); setVerified(false); }
          return invite.activationCode ? "دعوت صادر شد. کد را فقط از مسیر امن به شخص احرازشده تحویل دهید." : "دعوت قبلاً صادر شده است؛ کد دوباره نمایش داده نمی‌شود.";
        });
      }}>
        <h3 className="font-bold">دعوت اختصاصی فرد</h3>
        <label className="block text-sm">شناسه عمومی حساب<input dir="ltr" value={accountId} disabled={busy} onChange={e => {setAccountId(e.target.value); setActivationCode("");}} className={styles} required pattern="[0-9a-fA-F-]{36}"/></label>
        <label className="block text-sm">شماره مرجع احراز هویت (بدون اطلاعات شخصی)<input dir="ltr" value={verification} disabled={busy} onChange={e => setVerification(e.target.value)} className={styles} required pattern="[A-Za-z0-9_-]{6,80}"/></label>
        <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={verified} disabled={busy} onChange={e => setVerified(e.target.checked)} required/> هویت فرد را مستقل از شماره موبایل بررسی کرده‌ام.</label>
        <button className={primary} disabled={busy || !verified}>صدور دعوت</button>
        {activationCode && <div className="space-y-2 rounded-lg border border-amber-300 bg-amber-50 p-3">
          <p className="text-xs">کد فقط در همین مرحله نمایش داده می‌شود. در پیامک مشترک ارسال نکنید.</p>
          <p dir="ltr" className="break-all font-mono text-sm select-all">{activationCode}</p>
          <button type="button" className="text-sm underline" onClick={() => setActivationCode("")}>پنهان کردن کد</button>
        </div>}
      </form>
    </section>}
    {roles.includes("Owner") && <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
      <h2 className="mb-4 text-lg font-bold">رضایت دسترسی همراه</h2>
      {!selectedRecordId ? <p className="text-sm text-slate-600">ابتدا پرونده خود را انتخاب کنید.</p> :
      <form className="space-y-3" onSubmit={event => {
        event.preventDefault(); void run(async signal => {
          const until = validUntil ? new Date(validUntil).toISOString() : null;
          await v2Api.grantCompanion(token, selectedRecordId, companionId.trim(), scopes, until, signal);
          return "رضایت با دامنه‌های انتخاب‌شده ثبت شد.";
        });
      }}>
        <label className="block text-sm">شناسه عمومی حساب همراه<input dir="ltr" className={styles} value={companionId} onChange={e => setCompanionId(e.target.value)} required pattern="[0-9a-fA-F-]{36}"/></label>
        <fieldset className="grid grid-cols-2 gap-3"><legend className="mb-2 text-sm font-medium">دامنه مجوز</legend>
          {scopesAllowed.map(item => <label key={item.scope} className="flex items-center gap-2 text-sm">
            <input type="checkbox" checked={scopes.includes(item.scope)} onChange={e => setScopes(prev => e.target.checked ? [...prev, item.scope] : prev.filter(scope => scope !== item.scope))}/>{item.label}
          </label>)}
        </fieldset>
        <label className="block text-sm">اعتبار تا (اختیاری)<input className={styles} type="datetime-local" value={validUntil} onChange={e => setValidUntil(e.target.value)}/></label>
        <div className="flex flex-wrap gap-2"><button className={primary} disabled={busy || scopes.length === 0}>ثبت / جایگزینی رضایت</button>
          <button type="button" className="rounded-xl border border-red-300 px-4 py-2.5 text-sm text-red-700 disabled:opacity-50" disabled={busy || !/^[0-9a-fA-F-]{36}$/.test(companionId)} onClick={() => void run(async signal => {
            await v2Api.revokeCompanion(token, selectedRecordId, companionId.trim(), signal);
            return "رضایت فعال همراه لغو شد.";
          })}>لغو رضایت</button>
        </div>
      </form>}
    </section>}
    {status && <p role="status" className="rounded-xl bg-emerald-50 p-3 text-sm text-emerald-800">{status}</p>}
    {error && <p role="alert" className="rounded-xl bg-red-50 p-3 text-sm text-red-800">{error}</p>}
  </div>;
}
