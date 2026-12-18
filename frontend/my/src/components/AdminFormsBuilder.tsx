/*
 File: frontend/my/src/components/AdminFormsBuilder.tsx
 Description: سازنده فرم پیش‌پذیرش ادمین + export/import بسته JSON/Excel
 Parent Dependencies: lib/api/forms, types/clinic, form-engine
 */

import { AppInput, AppTextarea } from "@/components/AppInput";
import { TerminologyConceptPicker } from "@/components/TerminologyConceptPicker";
import React, { useMemo, useState } from "react";
import {
  ArrowDown,
  ArrowUp,
  CheckCircle2,
  Download,
  Plus,
  Save,
  Trash2,
  Upload,
} from "lucide-react";
import { FormJsonStudio } from "@/components/FormJsonStudio";
import {
  applyFormStructureFromJson,
  downloadFormPackageExcel,
  downloadFormPackageJson,
  forkForm,
  isApiGuid,
  publishForm,
  reorderFormItems,
  setFormChannel,
  uploadFormPackageExcel,
  uploadFormPackageJson,
  upsertForm,
  upsertFormStructure,
} from "@/lib/api/forms";
import type {
  ClinicSnapshot,
  FormConceptKind,
  FormDefinition,
  FormItemDefinition,
  FormSectionDefinition,
  FormVisibilityRule,
} from "@/types/clinic";
import { itemCodingIssues, validateFormDefinitionCoding } from "@/lib/form-engine";
import { toFaDigits } from "@/lib/persian";
import {
  mergeCodingFromConcept,
  resolveCuiLabels,
} from "@/lib/terminology-lookup";
import { randomUUID } from "@/lib/uuid";

interface AdminFormsBuilderProps {
  snapshot: ClinicSnapshot;
  onAction: (payload: Record<string, unknown>) => Promise<void>;
  busy: boolean;
}

const CONCEPT_KINDS: FormConceptKind[] = [
  "demographics",
  "symptom",
  "history",
  "family",
  "lifestyle",
  "screening",
  "behavior",
];

const MARRIED_STATUSES = ["متأهل", "ازدواج‌کرده"] as const;
const SINGLE_STATUSES = ["مجرد"] as const;

type MaritalAudience = "all" | "married" | "single";

function maritalAudienceOf(rules: FormVisibilityRule[]): MaritalAudience {
  const rule = rules.find((r) => r.field === "maritalStatus");
  if (!rule || !Array.isArray(rule.value)) return "all";
  const values = rule.value.map(String);
  if (values.includes("مجرد") && values.length === 1) return "single";
  if (values.some((v) => MARRIED_STATUSES.includes(v as (typeof MARRIED_STATUSES)[number]))) return "married";
  return "all";
}

function maritalAudienceLabel(audience: MaritalAudience): string | null {
  if (audience === "married") return "متأهل";
  if (audience === "single") return "مجرد";
  return null;
}

function withMaritalAudience(rules: FormVisibilityRule[], audience: MaritalAudience): FormVisibilityRule[] {
  const without = rules.filter((r) => r.field !== "maritalStatus");
  if (audience === "married") {
    return [...without, { field: "maritalStatus", op: "in", value: [...MARRIED_STATUSES] }];
  }
  if (audience === "single") {
    return [...without, { field: "maritalStatus", op: "in", value: [...SINGLE_STATUSES] }];
  }
  return without;
}

function emptyItem(sectionId: string, sortOrder: number): FormItemDefinition {
  return {
    id: `item_${randomUUID()}`,
    sectionId,
    code: `CUSTOM_${randomUUID().slice(0, 8).toUpperCase()}`,
    labelFa: "سؤال جدید",
    inputType: "yn_unk",
    required: true,
    sortOrder,
    visibilityRules: [],
    helpText: "",
    notesPolicy: "required_if_yes",
    prefillFromPatient: null,
    readOnlyIfPrefill: false,
    selectOptions: null,
    coding: {
      snomed: [],
      loinc: [],
      icd10: [],
      umls: [],
      conceptKind: "symptom",
      aiTags: [],
      redFlagOnYes: false,
    },
  };
}

function splitCodes(value: string): string[] {
  return value
    .split(",")
    .map((x) => x.trim())
    .filter(Boolean);
}

export function AdminFormsBuilder({ snapshot, onAction, busy }: AdminFormsBuilderProps) {
  const forms = snapshot.forms ?? [];
  const [selectedId, setSelectedId] = useState(forms[0]?.id ?? "");
  const selected = forms.find((f) => f.id === selectedId) ?? forms[0] ?? null;
  const [draft, setDraft] = useState<FormDefinition | null>(null);
  const [sectionId, setSectionId] = useState("");
  const [notice, setNotice] = useState("");
  const [builderMode, setBuilderMode] = useState<"visual" | "json">("visual");
  const clinicId = snapshot.platform.clinics.find((c) => c.isCurrentTenant)?.id ?? snapshot.platform.clinics[0]?.id ?? "";
  const jsonInputRef = React.useRef<HTMLInputElement | null>(null);
  const excelInputRef = React.useRef<HTMLInputElement | null>(null);

  const runPackageIo = async (fn: () => Promise<string | void>, okMsg: string) => {
    if (!clinicId) {
      setNotice("کلینیک جاری یافت نشد.");
      return;
    }
    try {
      const custom = await fn();
      setNotice(custom || okMsg);
      await onAction({ action: "REFRESH_WORKSPACE", silent: true });
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "عملیات بسته فرم ناموفق بود.");
    }
  };

  React.useEffect(() => {
    if (!selected) {
      setDraft(null);
      return;
    }
    setDraft(structuredClone(selected));
    setSectionId((prev) => (selected.sections.some((s) => s.id === prev) ? prev : selected.sections[0]?.id ?? ""));
  }, [selected]);

  const sectionItems = useMemo(() => {
    if (!draft || !sectionId) return [];
    return draft.items.filter((i) => i.sectionId === sectionId).sort((a, b) => a.sortOrder - b.sortOrder);
  }, [draft, sectionId]);

  const codingIssues = useMemo(
    () => (draft ? validateFormDefinitionCoding(draft) : []),
    [draft]
  );

  const targetAudienceJsonOf = (form: FormDefinition) =>
    JSON.stringify({
      gender: form.targetAudience.gender,
      ageMin: form.targetAudience.ageMin,
      ageMax: form.targetAudience.ageMax,
      maritalStatuses: form.targetAudience.maritalStatuses ?? [],
    });

  const persistDraftToApi = async (form: FormDefinition): Promise<string> => {
    if (!clinicId) throw new Error("کلینیک جاری یافت نشد.");
    const summary = await upsertForm(clinicId, {
      formId: isApiGuid(form.id) ? form.id : null,
      code: form.code.trim(),
      title: form.title.trim(),
      warningText: form.warningText || null,
      targetAudienceJson: targetAudienceJsonOf(form),
    });
    await upsertFormStructure(summary.id, { ...form, id: summary.id });
    return summary.id;
  };

  const saveDraft = async () => {
    if (!draft) return;
    if (draft.status !== "draft") {
      setNotice("نسخهٔ منتشر/آرشیو قفل است؛ برای ویرایش ابتدا Fork بزنید.");
      return;
    }
    if (codingIssues.length) {
      setNotice(
        `ذخیره ممکن نیست: ${toFaDigits(codingIssues.length)} آیتم بدون کدینگ کامل (UMLS + SNOMED/LOINC/ICD-10).`
      );
      return;
    }
    try {
      const id = await persistDraftToApi(draft);
      setDraft({ ...draft, id });
      setSelectedId(id);
      await onAction({ action: "REFRESH_WORKSPACE", silent: true });
      setNotice("فرم ذخیره شد.");
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "ذخیره فرم ناموفق بود.");
    }
  };

  const publish = async (bump: boolean) => {
    if (!draft || !clinicId) return;
    const issues = validateFormDefinitionCoding(draft);
    if (issues.length) {
      setNotice(
        `انتشار ممکن نیست: ${toFaDigits(issues.length)} آیتم بدون کدینگ کامل. ابتدا UMLS و حداقل یک کد استاندارد را تکمیل کنید.`
      );
      return;
    }
    try {
      if (draft.status === "published" && bump) {
        if (!isApiGuid(draft.id)) throw new Error("شناسه فرم برای Fork نامعتبر است.");
        const forked = await forkForm(draft.id);
        await publishForm(forked.id, true);
        setSelectedId(forked.id);
        setNotice("نسخه جدید منتشر شد.");
      } else if (draft.status === "draft") {
        const id = await persistDraftToApi(draft);
        await publishForm(id, true);
        setSelectedId(id);
        setNotice("فرم منتشر شد.");
      } else {
        await setFormChannel(clinicId, draft.code, { activeFormId: draft.id, previewFormId: null });
        setNotice("نسخهٔ منتشر فعال شد.");
      }
      await onAction({ action: "REFRESH_WORKSPACE", silent: true });
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "انتشار فرم ناموفق بود.");
    }
  };

  const createForm = async () => {
    if (!clinicId) {
      setNotice("کلینیک جاری یافت نشد.");
      return;
    }
    try {
      const summary = await upsertForm(clinicId, {
        code: `custom_form_${Date.now()}`,
        title: "فرم جدید پیش‌پذیرش",
        warningText:
          "این پرسشنامه برای غربالگری و پشتیبانی تصمیم پزشک است و جایگزین معاینه نیست.",
        targetAudienceJson: JSON.stringify({
          gender: "همه",
          ageMin: null,
          ageMax: null,
          maritalStatuses: [],
        }),
      });
      const secId = randomUUID();
      const seed: FormDefinition = {
        id: summary.id,
        code: summary.code,
        title: summary.title,
        version: summary.version,
        status: "draft",
        sortOrder: forms.length + 1,
        warningText:
          "این پرسشنامه برای غربالگری و پشتیبانی تصمیم پزشک است و جایگزین معاینه نیست.",
        targetAudience: { gender: "همه", ageMin: null, ageMax: null, maritalStatuses: [] },
        sections: [
          {
            id: secId,
            formId: summary.id,
            code: "SEC_1",
            title: "بخش ۱",
            sortOrder: 1,
            timeWindowHint: "",
            guideText: "",
          },
        ],
        items: [emptyItem(secId, 1)],
      };
      await upsertFormStructure(summary.id, seed);
      await onAction({ action: "REFRESH_WORKSPACE", silent: true });
      setSelectedId(summary.id);
      setNotice("فرم جدید ساخته شد.");
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "ساخت فرم ناموفق بود.");
    }
  };

  const moveItem = async (itemId: string, dir: -1 | 1) => {
    if (!draft || !sectionId) return;
    const ordered = [...sectionItems];
    const idx = ordered.findIndex((i) => i.id === itemId);
    const swap = idx + dir;
    if (idx < 0 || swap < 0 || swap >= ordered.length) return;
    const ids = ordered.map((i) => i.id);
    [ids[idx], ids[swap]] = [ids[swap], ids[idx]];
    const nextItems = draft.items.map((item) => {
      if (item.sectionId !== sectionId) return item;
      const order = ids.indexOf(item.id);
      return order >= 0 ? { ...item, sortOrder: order + 1 } : item;
    });
    setDraft({ ...draft, items: nextItems });
    if (draft.status !== "draft" || !isApiGuid(draft.id)) return;
  try {
      await reorderFormItems(
        draft.id,
        ids.map((id, order) => ({ itemId: id, sortOrder: order + 1 }))
      );
    } catch {
      /* پیش‌نمایش محلی کافی است؛ پس از ذخیره همگام می‌شود */
    }
  };

  if (!draft) {
    return (
      <div className="space-y-3">
        {notice ? <p className="text-xs text-teal-800">{notice}</p> : null}
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            disabled={busy || !clinicId}
            onClick={() => void runPackageIo(() => downloadFormPackageJson(clinicId), "بسته JSON دانلود شد.")}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Download className="h-3.5 w-3.5" />
            خروجی JSON
          </button>
          <button
            type="button"
            disabled={busy || !clinicId}
            onClick={() => void runPackageIo(() => downloadFormPackageExcel(clinicId), "بسته Excel دانلود شد.")}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Download className="h-3.5 w-3.5" />
            خروجی Excel
          </button>
          <button
            type="button"
            disabled={busy || !clinicId}
            onClick={() => jsonInputRef.current?.click()}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Upload className="h-3.5 w-3.5" />
            ورود JSON
          </button>
          <button
            type="button"
            disabled={busy || !clinicId}
            onClick={() => excelInputRef.current?.click()}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Upload className="h-3.5 w-3.5" />
            ورود Excel
          </button>
          <button
            type="button"
            disabled={busy}
            onClick={() => void createForm()}
            className="inline-flex items-center gap-1 rounded-xl bg-teal-700 px-3 py-2 text-xs text-white"
          >
            <Plus className="h-3.5 w-3.5" />
            افزودن فرم جدید
          </button>
        </div>
        <input
          ref={jsonInputRef}
          type="file"
          accept="application/json,.json"
          className="hidden"
          onChange={(e) => {
            const file = e.target.files?.[0];
            e.target.value = "";
            if (!file) return;
            void runPackageIo(async () => {
              const r = await uploadFormPackageJson(clinicId, file);
              return `ورود JSON: ${r.importedForms} فرم.`;
            }, "ورود JSON انجام شد.");
          }}
        />
        <input
          ref={excelInputRef}
          type="file"
          accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
          className="hidden"
          onChange={(e) => {
            const file = e.target.files?.[0];
            e.target.value = "";
            if (!file) return;
            void runPackageIo(async () => {
              const r = await uploadFormPackageExcel(clinicId, file);
              return `ورود Excel: ${r.importedForms} فرم.`;
            }, "ورود Excel انجام شد.");
          }}
        />
        <p className="text-xs text-slate-500">هنوز فرمی در کاتالوگ نیست — می‌توانید بسته JSON/Excel وارد کنید.</p>
      </div>
    );
  }

  const currentSection: FormSectionDefinition | undefined = draft.sections.find((s) => s.id === sectionId);

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <h2 className="text-sm font-semibold text-slate-900">مدیریت فرم‌های پیش‌پذیرش</h2>
          <p className="text-[11px] text-slate-500">جامعه هدف، آیتم‌ها، جابجایی و کدینگ استاندارد برای تحلیل AI</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            disabled={busy || !clinicId}
            onClick={() => void runPackageIo(() => downloadFormPackageJson(clinicId), "بسته JSON دانلود شد.")}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Download className="h-3.5 w-3.5" />
            خروجی JSON
          </button>
          <button
            type="button"
            disabled={busy || !clinicId}
            onClick={() => void runPackageIo(() => downloadFormPackageExcel(clinicId), "بسته Excel دانلود شد.")}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Download className="h-3.5 w-3.5" />
            خروجی Excel
          </button>
          <button
            type="button"
            disabled={busy || !clinicId}
            onClick={() => jsonInputRef.current?.click()}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Upload className="h-3.5 w-3.5" />
            ورود JSON
          </button>
          <button
            type="button"
            disabled={busy || !clinicId}
            onClick={() => excelInputRef.current?.click()}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Upload className="h-3.5 w-3.5" />
            ورود Excel
          </button>
          <input
            ref={jsonInputRef}
            type="file"
            accept="application/json,.json"
            className="hidden"
            onChange={(e) => {
              const file = e.target.files?.[0];
              e.target.value = "";
              if (!file) return;
              void runPackageIo(async () => {
                const r = await uploadFormPackageJson(clinicId, file);
                return `ورود JSON: ${r.importedForms} فرم.`;
              }, "ورود JSON انجام شد.");
            }}
          />
          <input
            ref={excelInputRef}
            type="file"
            accept=".xlsx,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
            className="hidden"
            onChange={(e) => {
              const file = e.target.files?.[0];
              e.target.value = "";
              if (!file) return;
              void runPackageIo(async () => {
                const r = await uploadFormPackageExcel(clinicId, file);
                return `ورود Excel: ${r.importedForms} فرم.`;
              }, "ورود Excel انجام شد.");
            }}
          />
          <button
            type="button"
            disabled={busy}
            onClick={() => void createForm()}
            className="inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
          >
            <Plus className="h-3.5 w-3.5" />
            فرم جدید
          </button>
        </div>
      </div>

      <div className="flex flex-wrap gap-2">
        {forms.map((f) => (
          <button
            key={f.id}
            type="button"
            onClick={() => setSelectedId(f.id)}
            className={`rounded-full border px-3 py-1.5 text-[10px] ${
              f.id === draft.id ? "border-teal-600 bg-teal-50 text-teal-800" : "border-slate-200 bg-white text-slate-600"
            }`}
          >
            {f.title} · v{toFaDigits(f.version)} · {f.status}
          </button>
        ))}
      </div>

      <div className="flex flex-wrap gap-2">
        <button
          type="button"
          onClick={() => setBuilderMode("visual")}
          className={`rounded-full border px-3 py-1.5 text-[10px] ${
            builderMode === "visual" ? "border-teal-600 bg-teal-50 text-teal-900" : "border-slate-200 bg-white"
          }`}
        >
          سازندهٔ بصری
        </button>
        <button
          type="button"
          onClick={() => setBuilderMode("json")}
          className={`rounded-full border px-3 py-1.5 text-[10px] ${
            builderMode === "json" ? "border-teal-600 bg-teal-50 text-teal-900" : "border-slate-200 bg-white"
          }`}
        >
          استودیو JSON
        </button>
      </div>

      {builderMode === "json" && draft ? (
        <FormJsonStudio
          form={draft}
          disabled={busy}
          onApply={async (document) => {
            if (!isApiGuid(draft.id)) {
              const id = await persistDraftToApi(draft);
              await applyFormStructureFromJson(id, document);
            } else {
              await applyFormStructureFromJson(draft.id, document);
            }
            await onAction({ action: "REFRESH_WORKSPACE", silent: true });
          }}
        />
      ) : null}

      {builderMode === "visual" ? (
      <>
      <div className="grid gap-3 rounded-2xl border border-slate-200 bg-white p-4 md:grid-cols-2">
        <label className="text-[11px] text-slate-600">
          عنوان
          <AppInput
            value={draft.title}
            onChange={(e) => setDraft({ ...draft, title: e.target.value })}
            className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
          />
        </label>
        <label className="text-[11px] text-slate-600">
          کد فرم
          <AppInput
            value={draft.code}
            onChange={(e) => setDraft({ ...draft, code: e.target.value })}
            className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
          />
        </label>
        <label className="text-[11px] text-slate-600">
          جامعه هدف (جنسیت)
          <select
            value={draft.targetAudience.gender}
            onChange={(e) =>
              setDraft({
                ...draft,
                targetAudience: {
                  ...draft.targetAudience,
                  gender: e.target.value as FormDefinition["targetAudience"]["gender"],
                },
              })
            }
            className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
          >
            <option value="مرد">مرد</option>
            <option value="زن">زن</option>
            <option value="همه">همه</option>
          </select>
        </label>
        <label className="text-[11px] text-slate-600">
          حداقل سن (خالی = بدون محدودیت)
          <AppInput
            type="number"
            min={0}
            value={draft.targetAudience.ageMin ?? ""}
            onChange={(e) => {
              const raw = e.target.value.trim();
              setDraft({
                ...draft,
                targetAudience: {
                  ...draft.targetAudience,
                  ageMin: raw === "" ? null : Number(raw),
                },
              });
            }}
            className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
            dir="ltr"
          />
        </label>
        <label className="text-[11px] text-slate-600">
          حداکثر سن (خالی = بدون محدودیت)
          <AppInput
            type="number"
            min={0}
            value={draft.targetAudience.ageMax ?? ""}
            onChange={(e) => {
              const raw = e.target.value.trim();
              setDraft({
                ...draft,
                targetAudience: {
                  ...draft.targetAudience,
                  ageMax: raw === "" ? null : Number(raw),
                },
              });
            }}
            className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
            dir="ltr"
          />
        </label>
        <label className="text-[11px] text-slate-600">
          وضعیت
          <select
            value={draft.status}
            onChange={(e) => setDraft({ ...draft, status: e.target.value as FormDefinition["status"] })}
            className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
          >
            <option value="draft">draft</option>
            <option value="published">published</option>
            <option value="archived">archived</option>
          </select>
        </label>
        <label className="text-[11px] text-slate-600 md:col-span-2">
          متن هشدار بالای فرم
          <AppTextarea
            value={draft.warningText}
            onChange={(e) => setDraft({ ...draft, warningText: e.target.value })}
            rows={2}
            className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
          />
        </label>
      </div>

      <div className="flex flex-wrap gap-2">
        {draft.sections
          .slice()
          .sort((a, b) => a.sortOrder - b.sortOrder)
          .map((sec) => (
            <button
              key={sec.id}
              type="button"
              onClick={() => setSectionId(sec.id)}
              className={`rounded-full border px-3 py-1.5 text-[10px] ${
                sec.id === sectionId ? "border-slate-800 bg-slate-900 text-white" : "border-slate-200 bg-white"
              }`}
            >
              {sec.title}
            </button>
          ))}
        <button
          type="button"
          className="rounded-full border border-dashed border-slate-300 px-3 py-1.5 text-[10px]"
          onClick={() => {
            const id = `sec_${randomUUID()}`;
            const sec: FormSectionDefinition = {
              id,
              formId: draft.id,
              code: `SEC_${draft.sections.length + 1}`,
              title: `بخش ${draft.sections.length + 1}`,
              sortOrder: draft.sections.length + 1,
              timeWindowHint: "",
              guideText: "",
            };
            setDraft({ ...draft, sections: [...draft.sections, sec] });
            setSectionId(id);
          }}
        >
          + بخش
        </button>
      </div>

      {currentSection && (
        <div className="rounded-2xl border border-slate-200 bg-white p-4">
          <div className="mb-3 grid gap-2 md:grid-cols-2">
            <label className="text-[11px] text-slate-600">
              عنوان بخش
              <AppInput
                value={currentSection.title}
                onChange={(e) =>
                  setDraft({
                    ...draft,
                    sections: draft.sections.map((s) =>
                      s.id === currentSection.id ? { ...s, title: e.target.value } : s
                    ),
                  })
                }
                className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
              />
            </label>
            <label className="text-[11px] text-slate-600">
              راهنما
              <AppInput
                value={currentSection.guideText}
                onChange={(e) =>
                  setDraft({
                    ...draft,
                    sections: draft.sections.map((s) =>
                      s.id === currentSection.id ? { ...s, guideText: e.target.value } : s
                    ),
                  })
                }
                className="mt-1 w-full rounded-xl border border-slate-200 p-2 text-xs"
              />
            </label>
          </div>

          <div className="space-y-3">
            {sectionItems.map((item) => {
              const maritalAudience = maritalAudienceOf(item.visibilityRules);
              const maritalBadge = maritalAudienceLabel(maritalAudience);
              return (
              <div key={item.id} className="rounded-xl border border-slate-100 bg-slate-50/70 p-3">
                <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                  <div className="flex min-w-[220px] flex-1 flex-wrap items-center gap-2">
                    <AppInput
                      value={item.labelFa}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id ? { ...i, labelFa: e.target.value } : i
                          ),
                        })
                      }
                      className="min-w-[180px] flex-1 rounded-lg border border-slate-200 bg-white p-2 text-xs"
                    />
                    {maritalBadge && (
                      <span className="shrink-0 rounded-md border border-teal-200 bg-teal-50 px-1.5 py-0.5 text-[10px] font-medium text-teal-800">
                        {maritalBadge}
                      </span>
                    )}
                    {item.visibilityRules.some((r) => r.field === "age") && (
                      <span className="shrink-0 rounded-md border border-slate-200 bg-white px-1.5 py-0.5 text-[10px] text-slate-600">
                        ≥۵۰
                      </span>
                    )}
                  </div>
                  <div className="flex gap-1">
                    <button type="button" className="rounded-lg border bg-white p-1.5" onClick={() => void moveItem(item.id, -1)}>
                      <ArrowUp className="h-3.5 w-3.5" />
                    </button>
                    <button type="button" className="rounded-lg border bg-white p-1.5" onClick={() => void moveItem(item.id, 1)}>
                      <ArrowDown className="h-3.5 w-3.5" />
                    </button>
                    <button
                      type="button"
                      className="rounded-lg border border-rose-200 bg-white p-1.5 text-rose-600"
                      onClick={() => setDraft({ ...draft, items: draft.items.filter((i) => i.id !== item.id) })}
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </div>
                </div>
                <div className="grid gap-2 md:grid-cols-4">
                  <label className="text-[10px] text-slate-500">
                    کد آیتم
                    <AppInput
                      value={item.code}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) => (i.id === item.id ? { ...i, code: e.target.value } : i)),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                    />
                  </label>
                  <label className="text-[10px] text-slate-500">
                    نوع
                    <select
                      value={item.inputType}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id ? { ...i, inputType: e.target.value as FormItemDefinition["inputType"] } : i
                          ),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                    >
                      <option value="yn_unk">بله/خیر/نمی‌دانم</option>
                      <option value="text">متن</option>
                      <option value="number">عدد</option>
                      <option value="date">تاریخ</option>
                      <option value="select">انتخابی</option>
                      <option value="province_city">استان / شهر</option>
                      <option value="residence_address">آدرس سکونت (نقشه + پلاک)</option>
                    </select>
                  </label>
                  <label className="text-[10px] text-slate-500">
                    conceptKind
                    <select
                      value={
                        (item.coding.conceptKind as string) === "demo"
                          ? "demographics"
                          : item.coding.conceptKind
                      }
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? { ...i, coding: { ...i.coding, conceptKind: e.target.value as FormConceptKind } }
                              : i
                          ),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                    >
                      {CONCEPT_KINDS.map((k) => (
                        <option key={k} value={k}>
                          {k === "demographics" ? "demographics (اطلاعات پایه)" : k}
                        </option>
                      ))}
                    </select>
                  </label>
                  <label className="flex items-center gap-2 text-[10px] text-slate-500">
                    <input
                      type="checkbox"
                      checked={Boolean(item.coding.redFlagOnYes)}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? { ...i, coding: { ...i.coding, redFlagOnYes: e.target.checked } }
                              : i
                          ),
                        })
                      }
                    />
                    redFlagOnYes
                  </label>
                  {(() => {
                    const issues = itemCodingIssues({
                      ...item,
                      coding: {
                        ...item.coding,
                        umls: item.coding.umls ?? [],
                      },
                    });
                    return issues.length ? (
                      <p className="md:col-span-4 rounded-lg border border-amber-200 bg-amber-50 px-2 py-1 text-[10px] text-amber-900">
                        کدینگ ناقص: {issues.join(" · ")}
                      </p>
                    ) : null;
                  })()}
                  <TerminologyConceptPicker
                    disabled={busy}
                    onPick={(concept) =>
                      setDraft({
                        ...draft,
                        items: draft.items.map((i) =>
                          i.id === item.id
                            ? {
                                ...i,
                                coding: mergeCodingFromConcept(
                                  {
                                    ...i.coding,
                                    umls: i.coding.umls ?? [],
                                    snomed: i.coding.snomed ?? [],
                                    loinc: i.coding.loinc ?? [],
                                    icd10: i.coding.icd10 ?? [],
                                  },
                                  concept
                                ),
                              }
                            : i
                        ),
                      })
                    }
                  />
                  <label className="text-[10px] text-slate-500 md:col-span-2">
                    SNOMED (با ویرگول)
                    <AppInput
                      value={(item.coding.snomed ?? []).join(",")}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? {
                                  ...i,
                                  coding: {
                                    ...i.coding,
                                    snomed: splitCodes(e.target.value),
                                  },
                                }
                              : i
                          ),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                      dir="ltr"
                    />
                  </label>
                  <label className="text-[10px] text-slate-500">
                    LOINC
                    <AppInput
                      value={(item.coding.loinc ?? []).join(",")}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? {
                                  ...i,
                                  coding: {
                                    ...i.coding,
                                    loinc: splitCodes(e.target.value),
                                  },
                                }
                              : i
                          ),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                      dir="ltr"
                    />
                  </label>
                  <label className="text-[10px] text-slate-500">
                    ICD-10
                    <AppInput
                      value={(item.coding.icd10 ?? []).join(",")}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? {
                                  ...i,
                                  coding: {
                                    ...i.coding,
                                    icd10: splitCodes(e.target.value),
                                  },
                                }
                              : i
                          ),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                      dir="ltr"
                    />
                  </label>
                  <label className="text-[10px] text-slate-500 md:col-span-2">
                    UMLS CUI (با ویرگول)
                    <AppInput
                      value={(item.coding.umls ?? []).join(",")}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? {
                                  ...i,
                                  coding: {
                                    ...i.coding,
                                    umls: splitCodes(e.target.value),
                                  },
                                }
                              : i
                          ),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                      dir="ltr"
                      placeholder="C0006826"
                    />
                    {(item.coding.umls ?? []).length > 0 && (
                      <p className="mt-1 text-[10px] leading-relaxed text-teal-800" dir="rtl">
                        {resolveCuiLabels(item.coding.umls ?? []).join(" · ")}
                      </p>
                    )}
                  </label>
                  <label className="text-[10px] text-slate-500 md:col-span-2">
                    aiTags (با ویرگول)
                    <AppInput
                      value={(item.coding.aiTags ?? []).join(",")}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? {
                                  ...i,
                                  coding: {
                                    ...i.coding,
                                    aiTags: splitCodes(e.target.value),
                                  },
                                }
                              : i
                          ),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                      dir="ltr"
                    />
                  </label>
                  <label className="text-[10px] text-slate-500 md:col-span-2">
                    شرط نمایش: مخاطب تأهل
                    <select
                      value={maritalAudience}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? {
                                  ...i,
                                  visibilityRules: withMaritalAudience(
                                    i.visibilityRules,
                                    e.target.value as MaritalAudience
                                  ),
                                }
                              : i
                          ),
                        })
                      }
                      className="mt-1 w-full rounded-lg border border-slate-200 bg-white p-1.5 text-[11px]"
                    >
                      <option value="all">همه</option>
                      <option value="married">فقط متأهل / ازدواج‌کرده</option>
                      <option value="single">فقط مجرد</option>
                    </select>
                  </label>
                  <label className="text-[10px] text-slate-500 md:col-span-2">
                    شرط نمایش: سن ≥ ۵۰
                    <input
                      type="checkbox"
                      className="mr-2"
                      checked={item.visibilityRules.some((r) => r.field === "age")}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((i) =>
                            i.id === item.id
                              ? {
                                  ...i,
                                  visibilityRules: e.target.checked
                                    ? [
                                        ...i.visibilityRules.filter((r) => r.field !== "age"),
                                        { field: "age", op: "gte", value: 50 },
                                      ]
                                    : i.visibilityRules.filter((r) => r.field !== "age"),
                                }
                              : i
                          ),
                        })
                      }
                    />
                  </label>
                </div>
              </div>
            );
            })}
          </div>

          <button
            type="button"
            className="mt-3 inline-flex items-center gap-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs"
            onClick={() =>
              setDraft({
                ...draft,
                items: [...draft.items, emptyItem(currentSection.id, sectionItems.length + 1)],
              })
            }
          >
            <Plus className="h-3.5 w-3.5" />
            افزودن آیتم
          </button>
        </div>
      )}
      </>
      ) : null}

      <div className="flex flex-wrap gap-2">
        <button
          type="button"
          disabled={busy}
          onClick={() => void saveDraft()}
          className="inline-flex items-center gap-1 rounded-xl bg-slate-900 px-3 py-2 text-xs text-white"
        >
          <Save className="h-3.5 w-3.5" />
          ذخیره پیش‌نویس
        </button>
        <button
          type="button"
          disabled={busy}
          onClick={() => void publish(false)}
          className="inline-flex items-center gap-1 rounded-xl bg-teal-700 px-3 py-2 text-xs text-white"
        >
          <CheckCircle2 className="h-3.5 w-3.5" />
          انتشار
        </button>
        <button
          type="button"
          disabled={busy}
          onClick={() => void publish(true)}
          className="inline-flex items-center gap-1 rounded-xl border border-teal-700 px-3 py-2 text-xs text-teal-800"
        >
          انتشار نسخه جدید
        </button>
      </div>

      {codingIssues.length > 0 && (
        <div className="rounded-xl border border-amber-200 bg-amber-50 px-3 py-2 text-[11px] text-amber-950">
          <p className="font-medium">
            {toFaDigits(codingIssues.length)} آیتم بدون کدینگ کامل — انتشار تا تکمیل UMLS و حداقل یک کد استاندارد ممکن نیست.
          </p>
          <ul className="mt-1 max-h-28 list-disc space-y-0.5 overflow-auto pr-4 text-[10px]">
            {codingIssues.slice(0, 12).map((row) => (
              <li key={row.itemCode}>
                <span dir="ltr">{row.itemCode}</span> — {row.labelFa}: {row.problems.join(" · ")}
              </li>
            ))}
            {codingIssues.length > 12 && (
              <li>و {toFaDigits(codingIssues.length - 12)} مورد دیگر…</li>
            )}
          </ul>
        </div>
      )}

      {notice && (
        <p className={`text-xs ${codingIssues.length && notice.includes("ممکن نیست") ? "text-amber-800" : "text-emerald-700"}`}>
          {notice}
        </p>
      )}
    </div>
  );
}
