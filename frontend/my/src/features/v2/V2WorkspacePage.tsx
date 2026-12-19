/*
 File: frontend/my/src/features/v2/V2WorkspacePage.tsx
 Description: Isolated V2 integration pilot, real record lookup and roster import
 Parent Dependencies: React, V2 API, roster parser
*/
import { useEffect, useRef, useState, type FormEvent } from "react";
import { ClipboardList, FileSpreadsheet, LogOut, Search, ShieldCheck } from "lucide-react";
import { v2Api, V2ApiError, type ImportResult, type ImportRow, type RecordSummary, type Role, type SelectableRecord } from "./api";
import { readRoster } from "./roster";
import { LoginPanel } from "./LoginPanel";
import { SubjectPicker } from "./SubjectPicker";
import { AccountAccessPanel } from "./AccountAccessPanel";

const input = "w-full rounded-xl border border-slate-300 bg-white px-3 py-2.5 text-sm focus:outline-2 focus:outline-emerald-600";
const button = "inline-flex items-center gap-2 rounded-xl bg-emerald-700 px-4 py-2.5 text-sm font-medium text-white hover:bg-emerald-800 disabled:opacity-50";
const card = "rounded-2xl border border-slate-200 bg-white p-5 shadow-sm";
const status = { Imported: "ثبت شد", Duplicate: "عضویت موجود", Conflict: "نیازمند بررسی", Rejected: "رد شد" } as const;
function message(error: unknown) {
  if (error instanceof V2ApiError) {
    if (error.status === 401) return "نشست معتبر نیست یا منقضی شده است.";
    if (error.status === 403 || error.status === 404) return "پرونده یا دسترسی درخواستی در اختیار شما نیست.";
    if (error.status === 409) return "تعارض در ثبت اطلاعات؛ وضعیت را دوباره بررسی کنید.";
    if (error.status === 429) return "تعداد درخواست‌ها زیاد است. کمی بعد دوباره تلاش کنید.";
  }
  return "درخواست تکمیل نشد. وضعیت اتصال و اطلاعات ورودی را بررسی کنید.";
}

export function V2WorkspacePage() {
  const [token, setToken] = useState("");
  const [roles, setRoles] = useState<Role[] | null>(null);
  const [recordId, setRecordId] = useState("");
  const [record, setRecord] = useState<RecordSummary | null>(null);
  const [selectedSubject, setSelectedSubject] = useState<SelectableRecord | null>(null);
  const [contractId, setContractId] = useState("");
  const [rows, setRows] = useState<ImportRow[]>([]);
  const [results, setResults] = useState<ImportResult[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const active = useRef<AbortController | null>(null);
  useEffect(() => () => active.current?.abort(), []);
  function clear() {
    active.current?.abort(); active.current = null;
    setToken(""); setRoles(null); setRecord(null); setSelectedSubject(null); setRecordId(""); setContractId("");
    setResults([]); setRows([]); setError(""); setBusy(false);
  }
  async function run<T>(task: (signal: AbortSignal) => Promise<T>, apply: (data: T) => void) {
    active.current?.abort();
    const controller = new AbortController(); active.current = controller;
    setBusy(true); setError("");
    try { const data = await task(controller.signal); if (!controller.signal.aborted) apply(data); }
    catch (e) { if (!controller.signal.aborted) { if (e instanceof V2ApiError && e.status === 401) clear(); setError(message(e)); } }
    finally { if (active.current === controller) { active.current = null; setBusy(false); } }
  }
  async function logOut() {
    active.current?.abort();
    const controller = new AbortController(); active.current = controller;
    setBusy(true);
    let warning = "";
    try { await v2Api.logout(token, controller.signal); }
    catch (e) { if (!controller.signal.aborted && !(e instanceof V2ApiError && e.status === 401)) warning = "اطلاعات محلی پاک شد؛ لغو نشست در سرور تأیید نشد."; }
    finally { if (active.current === controller) { clear(); if (warning) setError(warning); } }
  }
  function search(event: FormEvent) {
    event.preventDefault(); setRecord(null); setSelectedSubject(null);
    void run(signal => v2Api.record(token, recordId.trim(), signal), setRecord);
  }
  function clearSelection() {
    active.current?.abort(); active.current = null; setBusy(false);
    setSelectedSubject(null); setRecord(null); setRecordId(""); setError("");
  }
  function selectSubject(subject: SelectableRecord) {
    clearSelection();
    setSelectedSubject(subject); setRecordId(subject.recordId);
    if (subject.canViewProfile) void run(signal => v2Api.record(token, subject.recordId, signal), setRecord);
  }
  function importMembers(event: FormEvent) {
    event.preventDefault(); setResults([]);
    void run(signal => v2Api.importMembers(token, contractId.trim(), rows, signal), data => { setResults(data); setRows([]); });
  }
  return <main dir="rtl" className="min-h-screen bg-slate-50 text-slate-800">
    <header className="border-b border-slate-200 bg-white">
      <div className="mx-auto flex max-w-6xl items-center justify-between gap-4 px-5 py-5">
        <div className="flex items-center gap-3"><span className="rounded-xl bg-emerald-50 p-3 text-emerald-700"><ShieldCheck size={25}/></span><div><h1 className="text-xl font-bold">پیش‌پذیرش</h1><p className="text-sm text-slate-500">محیط آزمون اتصال نسخهٔ جدید</p></div></div>
        {roles && <button className="inline-flex items-center gap-2 text-sm text-slate-700" disabled={busy} onClick={() => void logOut()}><LogOut size={18}/> پایان نشست</button>}
      </div>
    </header>
    <div className="mx-auto max-w-6xl space-y-4 p-5">
      {error && <div role="alert" className="rounded-xl border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-800">{error}</div>}
      {!roles ? <LoginPanel onLogin={(issuedToken, issuedRoles) => { setToken(issuedToken); setRoles(issuedRoles); setError(""); }} /> : <div className="grid gap-4 lg:grid-cols-2">
        {(roles.includes("Owner") || roles.includes("Companion")) && <SubjectPicker token={token} onSelect={selectSubject} onClear={clearSelection} onUnauthorized={clear}/>}
        {(roles.includes("Clinician") || selectedSubject !== null || record !== null) && <section className={card}>
          <div className="mb-5 flex items-center gap-2"><ClipboardList className="text-emerald-700"/><h2 className="text-lg font-bold">پرونده سلامت</h2></div>
          {roles.includes("Clinician") && <form onSubmit={search} className="space-y-3"><label className="block text-sm">شناسه عمومی پرونده<input dir="ltr" className={input + " mt-2"} value={recordId} onChange={e => setRecordId(e.target.value)} required pattern="[0-9a-fA-F-]{36}"/></label><button className={button} disabled={busy}><Search size={16}/> مشاهده پرونده</button></form>}
          {selectedSubject && !selectedSubject.canViewProfile && <p className="text-sm text-slate-600">پرونده همراه انتخاب شد. مشاهده اطلاعات هویتی آن مجاز نیست.</p>}
          {record && <div className="mt-4 rounded-xl border border-slate-200 bg-slate-50 p-4"><p className="font-bold">{record.firstName} {record.lastName}</p><p className="mt-2 text-xs text-slate-600">شناسه پرونده</p><p className="break-all text-sm" dir="ltr">{record.recordId}</p></div>}
        </section>}
        {roles.includes("HospitalAdmin") && <section className={card}>
          <div className="mb-5 flex items-center gap-2"><FileSpreadsheet className="text-emerald-700"/><h2 className="text-lg font-bold">ورود گروهی اعضای قرارداد</h2></div>
          <form onSubmit={importMembers} className="space-y-3">
            <label className="block text-sm">شناسه قرارداد<input dir="ltr" inputMode="numeric" pattern="[1-9][0-9]*" className={input + " mt-2"} value={contractId} onChange={e => setContractId(e.target.value)} required /></label>
            <label className="block text-sm">فایل اکسل<input type="file" accept=".xlsx" className={input + " mt-2"} disabled={busy} onChange={e => { const file = e.target.files?.[0]; setRows([]); setResults([]); if (file) void run(() => readRoster(file), setRows); e.target.value = ""; }}/></label>
            <p className="text-xs leading-6 text-slate-600">ستون‌های الزامی: nationalId، mobile، firstName، lastName. کد ملی و موبایل را به صورت متن وارد کنید. تاریخ تولد اختیاری به قالب YYYY-MM-DD.</p>
            {rows.length > 0 && <p className="text-sm">{rows.length.toLocaleString("fa-IR")} ردیف آمادهٔ بررسی</p>}
            <button className={button} disabled={busy || rows.length === 0}>بررسی و ثبت ردیف‌ها</button>
          </form>
          {results.length > 0 && <div className="mt-4 max-h-80 overflow-auto"><table className="w-full text-right text-sm"><thead className="sticky top-0 bg-slate-100"><tr><th className="p-2">ردیف</th><th className="p-2">وضعیت</th><th className="p-2">کد نتیجه</th></tr></thead><tbody>{results.map(result => <tr key={result.row} className="border-b border-slate-100"><td className="p-2">{result.row}</td><td className="p-2">{status[result.status]}</td><td className="p-2 text-xs">{result.code ?? "—"}</td></tr>)}</tbody></table></div>}
        </section>}
      </div>}
      {roles && <AccountAccessPanel token={token} roles={roles} selectedRecordId={selectedSubject?.isSelf ? selectedSubject.recordId : null} onUnauthorized={clear} />}
      {busy && <p role="status" className="text-sm text-slate-500">در حال پردازش…</p>}
    </div>
  </main>;
}
