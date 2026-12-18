/*
 File: frontend/my/src/components/FormJsonStudio.tsx
 Description: ویرایشگر Monaco برای سند JSON تک‌فرم (schema v3) + اعتبارسنجی و پیش‌نمایش
 Parent Dependencies: @monaco-editor/react, lib/form-package-json
 */

import Editor from "@monaco-editor/react";
import React, { useMemo, useState } from "react";
import {
  formDefinitionToPackageDocument,
  previewLinesFromPackageDocument,
  stringifyFormPackageDocument,
  validateFormPackageJsonText,
  type FormPackageFormDocument,
} from "@/lib/form-package-json";
import type { FormDefinition } from "@/types/clinic";
import { toFaDigits } from "@/lib/persian";

interface FormJsonStudioProps {
  form: FormDefinition;
  disabled?: boolean;
  onApply: (document: FormPackageFormDocument) => Promise<void>;
}

export function FormJsonStudio({ form, disabled, onApply }: FormJsonStudioProps) {
  const initial = useMemo(() => stringifyFormPackageDocument(formDefinitionToPackageDocument(form)), [form]);
  const [text, setText] = useState(initial);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState("");

  React.useEffect(() => {
    setText(initial);
    setNotice("");
  }, [initial]);

  const validation = useMemo(() => validateFormPackageJsonText(text), [text]);
  const previewLines = validation.document ? previewLinesFromPackageDocument(validation.document) : [];

  const handleApply = async () => {
    if (!validation.ok || !validation.document) {
      setNotice(validation.errors[0] ?? "JSON نامعتبر است.");
      return;
    }
    if (form.status === "published") {
      // قفل نسخهٔ منتشر — ساختار از استودیو فقط روی Draft مجاز است
      setNotice("نسخهٔ منتشر قفل است؛ ابتدا Fork بزنید یا فرم Draft را انتخاب کنید.");
      return;
    }
    setBusy(true);
    try {
      await onApply(validation.document);
      setNotice("ساختار از JSON اعمال شد.");
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "اعمال JSON ناموفق بود.");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="space-y-3 rounded-2xl border border-slate-200 bg-white p-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h3 className="text-sm font-semibold text-slate-900">استودیو JSON</h3>
          <p className="text-[11px] text-slate-500">سند تک‌فرم هم‌تراز خروجی بسته schema v3</p>
        </div>
        <button
          type="button"
          disabled={disabled || busy}
          onClick={() => void handleApply()}
          className="rounded-xl bg-teal-700 px-3 py-2 text-xs text-white disabled:opacity-50"
        >
          اعمال روی پیش‌نویس
        </button>
      </div>

      <div className="overflow-hidden rounded-xl border border-slate-200">
        <Editor
          height="320px"
          defaultLanguage="json"
          value={text}
          onChange={(v) => setText(v ?? "")}
          options={{
            minimap: { enabled: false },
            fontSize: 12,
            wordWrap: "on",
            readOnly: disabled || busy,
          }}
        />
      </div>

      {!validation.ok ? (
        <ul className="list-disc space-y-1 ps-5 text-[11px] text-rose-700">
          {validation.errors.map((err) => (
            <li key={err}>{err}</li>
          ))}
        </ul>
      ) : (
        <p className="text-[11px] text-teal-800">JSON معتبر · {toFaDigits(previewLines.length)} آیتم</p>
      )}

      {previewLines.length > 0 && (
        <div className="max-h-40 overflow-auto rounded-xl border border-slate-100 bg-slate-50/80 p-3">
          <p className="mb-2 text-[10px] font-medium text-slate-600">پیش‌نمایش آیتم‌ها (فقط‌خواندنی)</p>
          <ul className="space-y-1 text-[10px] text-slate-700">
            {previewLines.slice(0, 40).map((line) => (
              <li key={line}>{line}</li>
            ))}
            {previewLines.length > 40 ? (
              <li className="text-slate-500">… و {toFaDigits(previewLines.length - 40)} مورد دیگر</li>
            ) : null}
          </ul>
        </div>
      )}

      {notice ? <p className="text-xs text-slate-700">{notice}</p> : null}
    </div>
  );
}