/*
 File: frontend/my/src/features/v2/SubjectPicker.tsx
 Description: Paged owner/companion record selection without shared-mobile disclosure
 Parent Dependencies: React, V2 API
*/
import { useEffect, useRef, useState } from "react";
import { v2Api, V2ApiError, type SelectableRecord, type SelectableRecordPage } from "./api";

export function SubjectPicker({ token, onSelect, onClear, onUnauthorized }: {
  token: string;
  onSelect: (record: SelectableRecord) => void;
  onClear: () => void;
  onUnauthorized: () => void;
}) {
  const [page, setPage] = useState(1);
  const [data, setData] = useState<SelectableRecordPage | null>(null);
  const [selected, setSelected] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(true);
  const active = useRef<AbortController | null>(null);
  const unauthorized = useRef(onUnauthorized);
  unauthorized.current = onUnauthorized;
  async function load(targetPage: number) {
    active.current?.abort();
    const controller = new AbortController(); active.current = controller;
    setBusy(true); setData(null); setSelected(""); setError("");
    try {
      const result = await v2Api.subjects(token, targetPage, controller.signal);
      if (!controller.signal.aborted) { setData(result); setPage(targetPage); }
    } catch (e) {
      if (controller.signal.aborted) return;
      if (e instanceof V2ApiError && e.status === 401) unauthorized.current();
      else setError("فهرست پرونده‌های مجاز دریافت نشد.");
    } finally { if (active.current === controller) { active.current = null; setBusy(false); } }
  }
  async function choose(recordId: string) {
    onClear(); setSelected(""); setError("");
    active.current?.abort();
    const controller = new AbortController(); active.current = controller;
    setBusy(true);
    try {
      // هر انتخاب دوباره از سرور مجاز بودن را بررسی می‌کند؛ فهرست قبلی مرجع مجوز نیست.
      const current = await v2Api.selectSubject(token, recordId, controller.signal);
      if (!controller.signal.aborted) { setSelected(current.recordId); onSelect(current); }
    } catch (e) {
      if (controller.signal.aborted) return;
      if (e instanceof V2ApiError && e.status === 401) unauthorized.current();
      else { setData(null); setError("این پرونده دیگر در دسترس نیست یا بررسی مجوز انجام نشد. فهرست را به‌روزرسانی کنید."); }
    } finally { if (active.current === controller) { active.current = null; setBusy(false); } }
  }
  useEffect(() => { void load(1); return () => active.current?.abort(); }, [token]);
  return <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm">
    <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
      <h2 className="text-lg font-bold">انتخاب پرونده سلامت</h2>
      <button className="rounded-lg border border-slate-300 px-3 py-2 text-sm" disabled={busy} onClick={() => {onClear(); void load(page);}}>به‌روزرسانی</button>
    </div>
    {busy && <p role="status" className="text-sm text-slate-600">در حال بررسی دسترسی‌ها…</p>}
    {error && <p role="alert" className="rounded-lg bg-red-50 p-3 text-sm text-red-800">{error}</p>}
    {data?.items.length === 0 && <p className="text-sm text-slate-600">در این صفحه پرونده مجازی برای انتخاب وجود ندارد.</p>}
    {data && <div className="space-y-2">
      {data.items.map(item => <button key={item.recordId} type="button" aria-pressed={selected === item.recordId}
          className={"flex w-full items-center justify-between gap-3 rounded-xl border p-3 text-right text-sm " + (selected === item.recordId ? "border-emerald-500 bg-emerald-50" : "border-slate-200 hover:bg-slate-50")}
          disabled={busy} onClick={() => void choose(item.recordId)}>
        <span><span className="font-medium">{item.canViewProfile ? [item.firstName, item.lastName].filter(Boolean).join(" ") : "پرونده همراه"}</span>
          <span className="block text-xs text-slate-600">{item.isSelf ? "پرونده خودم" : item.canViewProfile ? "دسترسی همراه" : "اطلاعات هویتی خارج از دامنه مجوز"}</span></span>
        {!item.canViewProfile && <span dir="ltr" className="text-xs text-slate-500">{item.recordId.slice(0, 8)}</span>}
      </button>)}
      <div className="flex items-center justify-between gap-2 pt-2 text-sm">
        <button className="rounded-lg border border-slate-300 px-3 py-2 disabled:opacity-40" disabled={busy || page <= 1} onClick={() => {onClear(); void load(page-1);}}>قبلی</button>
        <span>صفحه {page.toLocaleString("fa-IR")}</span>
        <button className="rounded-lg border border-slate-300 px-3 py-2 disabled:opacity-40" disabled={busy || !data.hasNext} onClick={() => {onClear(); void load(page+1);}}>بعدی</button>
      </div>
    </div>}
  </section>;
}
