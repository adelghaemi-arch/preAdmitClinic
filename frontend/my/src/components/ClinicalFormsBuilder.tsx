/*
 File: frontend/my/src/components/ClinicalFormsBuilder.tsx
 Description: سازنده فرم بالینی سطح کلینیک — فقط Admin/Platform (UC-ADM-27)
 Parent Dependencies: lib/api/clinical-forms, types/clinic, form-engine
 */

import { AppInput, AppTextarea } from "@/components/AppInput";
import { FormJsonStudio } from "@/components/FormJsonStudio";
import { TerminologyConceptPicker } from "@/components/TerminologyConceptPicker";
import React, { useCallback, useEffect, useMemo, useState } from "react";
import { CheckCircle2, GitBranch, Plus, Save, Trash2 } from "lucide-react";
import {
  applyClinicalStructureFromJson,
  downloadClinicalFormPackageJson,
  fetchClinicalFormStructure,
  forkClinicalForm,
  listClinicalFormDefinitions,
  publishClinicalForm,
  saveClinicalDefinitionFromForm,
  uploadClinicalFormPackageJson,
  type ClinicalFormSummaryApi,
} from "@/lib/api/clinical-forms";
import { mergeCodingFromConcept } from "@/lib/terminology-lookup";
import type { FormDefinition, FormItemDefinition, FormSectionDefinition } from "@/types/clinic";
import { toFaDigits } from "@/lib/persian";
import { randomUUID } from "@/lib/uuid";

interface ClinicalFormsBuilderProps {
  clinicId: string;
  /** همیشه true — طراحی فقط Admin/Platform با OwnerScope=Clinic؛ prop برای سازگاری فراخوانی ادمین */
  asClinicAdmin?: boolean;
}

function emptyItem(sectionId: string, sortOrder: number): FormItemDefinition {
  return {
    id: `item_${randomUUID()}`,
    sectionId,
    code: `CLIN_${randomUUID().slice(0, 8).toUpperCase()}`,
    labelFa: "سوال جدید",
    inputType: "yn_unk",
    required: false,
    sortOrder,
    visibilityRules: [],
    helpText: "",
    notesPolicy: "never",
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
    },
  };
}

export function ClinicalFormsBuilder({ clinicId, asClinicAdmin = true }: ClinicalFormsBuilderProps) {
  void asClinicAdmin;
  const [summaries, setSummaries] = useState<ClinicalFormSummaryApi[]>([]);
  const [selectedId, setSelectedId] = useState("");
  const [draft, setDraft] = useState<FormDefinition | null>(null);
  const [sectionId, setSectionId] = useState("");
  const [notice, setNotice] = useState("");
  const [busy, setBusy] = useState(false);
  const [loadError, setLoadError] = useState("");
  const [studioTab, setStudioTab] = useState<"visual" | "json">("visual");

  const reloadList = useCallback(async () => {
    if (!clinicId) return;
    setLoadError("");
    try {
      const list = await listClinicalFormDefinitions(clinicId);
      setSummaries(list);
      if (!selectedId && list[0]) setSelectedId(list[0].id);
    } catch (e) {
      setLoadError(e instanceof Error ? e.message : "بارگذاری فهرست فرم بالینی ناموفق بود.");
    }
  }, [clinicId, selectedId]);

  useEffect(() => {
    void reloadList();
  }, [reloadList]);

  useEffect(() => {
    if (!selectedId || !clinicId) {
      setDraft(null);
      return;
    }
    let cancelled = false;
    (async () => {
      setBusy(true);
      try {
        const form = await fetchClinicalFormStructure(selectedId);
        if (!cancelled) {
          setDraft(form);
          setSectionId((prev) => (form.sections.some((s) => s.id === prev) ? prev : form.sections[0]?.id ?? ""));
        }
      } catch (e) {
        if (!cancelled) setNotice(e instanceof Error ? e.message : "بارگذاری ساختار فرم ناموفق بود.");
      } finally {
        if (!cancelled) setBusy(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [selectedId, clinicId]);

  const sectionItems = useMemo(() => {
    if (!draft || !sectionId) return [];
    return draft.items.filter((i) => i.sectionId === sectionId).sort((a, b) => a.sortOrder - b.sortOrder);
  }, [draft, sectionId]);

  const scopeHint = "فرم‌های این تب در سطح کلینیک برای همه پزشکان قابل استفاده‌اند.";

  const saveAll = async () => {
    if (!draft || !clinicId) return;
    setBusy(true);
    setNotice("");
    try {
      const id = await saveClinicalDefinitionFromForm(clinicId, draft);
      setSelectedId(id);
      setNotice("فرم بالینی ذخیره شد.");
      await reloadList();
      const refreshed = await fetchClinicalFormStructure(id);
      setDraft(refreshed);
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "ذخیره ناموفق بود.");
    } finally {
      setBusy(false);
    }
  };

  const publish = async () => {
    if (!draft || !clinicId) return;
    setBusy(true);
    setNotice("");
    try {
      const id = await saveClinicalDefinitionFromForm(clinicId, draft);
      setSelectedId(id);
      await publishClinicalForm(id, true);
      setNotice("فرم بالینی منتشر و Active شد.");
      await reloadList();
      const refreshed = await fetchClinicalFormStructure(id);
      setDraft({ ...refreshed, status: "published" });
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "انتشار ناموفق بود.");
    } finally {
      setBusy(false);
    }
  };

  const fork = async () => {
    if (!selectedId) return;
    setBusy(true);
    try {
      const created = await forkClinicalForm(selectedId);
      setSelectedId(created.id);
      await reloadList();
      const refreshed = await fetchClinicalFormStructure(created.id);
      setDraft(refreshed);
      setNotice(`نسخهٔ پیش‌نویس ${toFaDigits(created.version)} ساخته شد.`);
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "Fork ناموفق بود.");
    } finally {
      setBusy(false);
    }
  };

  const createForm = () => {
    const id = randomUUID();
    const secId = randomUUID();
    const form: FormDefinition = {
      id,
      code: `clinical_${Date.now()}`,
      title: "فرم بالینی کلینیک",
      version: 1,
      status: "draft",
      sortOrder: summaries.length + 1,
      warningText: "",
      targetAudience: { gender: "همه", ageMin: null, ageMax: null, maritalStatuses: [] },
      sections: [
        {
          id: secId,
          formId: id,
          code: "SEC_1",
          title: "بخش ۱",
          sortOrder: 1,
          timeWindowHint: "",
          guideText: "",
        },
      ],
      items: [emptyItem(secId, 1)],
    };
    setDraft(form);
    setSelectedId("");
    setSectionId(secId);
    setNotice("فرم پیش‌نویس محلی ساخته شد؛ پس از ذخیره شناسه سرور می‌گیرید.");
  };

  const addSection = () => {
    if (!draft) return;
    const secId = randomUUID();
    const sec: FormSectionDefinition = {
      id: secId,
      formId: draft.id,
      code: `SEC_${draft.sections.length + 1}`,
      title: `بخش ${toFaDigits(draft.sections.length + 1)}`,
      sortOrder: draft.sections.length + 1,
      timeWindowHint: "",
      guideText: "",
    };
    setDraft({ ...draft, sections: [...draft.sections, sec], items: [...draft.items, emptyItem(secId, 1)] });
    setSectionId(secId);
  };

  const addItem = () => {
    if (!draft || !sectionId) return;
    const nextOrder = sectionItems.length + 1;
    setDraft({ ...draft, items: [...draft.items, emptyItem(sectionId, nextOrder)] });
  };

  if (!clinicId) {
    return (
      <div className="rounded-2xl border border-amber-200 bg-amber-50 p-6 text-xs text-amber-900">
        کلینیک جاری یافت نشد.
      </div>
    );
  }

  return (
    <div className="space-y-4">
      <p className="text-xs text-slate-500">{scopeHint}</p>
      {loadError && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">{loadError}</div>
      )}
      {notice && (
        <div className="rounded-xl border border-sky-200 bg-sky-50 p-3 text-xs font-bold text-sky-900">{notice}</div>
      )}

      <div className="flex flex-wrap gap-2">
        <button type="button" onClick={() => createForm()} className="primary-button inline-flex items-center gap-1">
          <Plus className="h-4 w-4" />
          فرم جدید
        </button>
        <button type="button" disabled={!selectedId || busy} onClick={() => void fork()} className="secondary-button inline-flex items-center gap-1">
          <GitBranch className="h-4 w-4" />
          Fork نسخه
        </button>
        <button
          type="button"
          disabled={busy}
          onClick={() => {
            void (async () => {
              try {
                const blob = await downloadClinicalFormPackageJson(clinicId);
                const url = URL.createObjectURL(blob);
                const a = document.createElement("a");
                a.href = url;
                a.download = "clinical-form-package.json";
                a.click();
                URL.revokeObjectURL(url);
              } catch (e) {
                setNotice(e instanceof Error ? e.message : "خروجی بسته ناموفق بود.");
              }
            })();
          }}
          className="secondary-button"
        >
          خروجی JSON
        </button>
        <label className="secondary-button cursor-pointer">
          ورود JSON
          <input
            type="file"
            accept="application/json"
            className="hidden"
            onChange={(e) => {
              const file = e.target.files?.[0];
              e.target.value = "";
              if (!file) return;
              void (async () => {
                try {
                  await uploadClinicalFormPackageJson(clinicId, file);
                  setNotice("بسته بالینی وارد شد.");
                  await reloadList();
                } catch (err) {
                  setNotice(err instanceof Error ? err.message : "ورود بسته ناموفق بود.");
                }
              })();
            }}
          />
        </label>
        <button type="button" disabled={!draft || busy} onClick={() => void saveAll()} className="secondary-button inline-flex items-center gap-1">
          <Save className="h-4 w-4" />
          ذخیره
        </button>
        <button type="button" disabled={!draft || busy} onClick={() => void publish()} className="secondary-button inline-flex items-center gap-1">
          <CheckCircle2 className="h-4 w-4" />
          انتشار
        </button>
      </div>

      <div className="grid gap-4 lg:grid-cols-12">
        <aside className="space-y-2 lg:col-span-3">
          <h2 className="text-sm font-extrabold text-slate-800">فهرست فرم‌ها</h2>
          {summaries.map((s) => (
            <button
              key={s.id}
              type="button"
              onClick={() => setSelectedId(s.id)}
              className={`w-full rounded-xl border px-3 py-2 text-right text-xs ${
                selectedId === s.id ? "border-teal-500 bg-teal-50 font-bold" : "border-slate-200 bg-white"
              }`}
            >
              {s.title}
              <span className="mt-1 block text-[10px] text-slate-500">
                {s.code} · {s.status} · {s.ownerScope}
              </span>
            </button>
          ))}
        </aside>

        {draft && (
          <div className="space-y-4 rounded-2xl border border-slate-200 bg-white p-4 lg:col-span-9">
            <div className="flex flex-wrap gap-2">
              <button
                type="button"
                onClick={() => setStudioTab("visual")}
                className={`rounded-lg px-3 py-1.5 text-xs font-bold ${studioTab === "visual" ? "bg-teal-700 text-white" : "bg-slate-100 text-slate-700"}`}
              >
                ویرایش بصری
              </button>
              <button
                type="button"
                onClick={() => setStudioTab("json")}
                className={`rounded-lg px-3 py-1.5 text-xs font-bold ${studioTab === "json" ? "bg-teal-700 text-white" : "bg-slate-100 text-slate-700"}`}
              >
                استودیو JSON
              </button>
            </div>

            {studioTab === "json" ? (
              <FormJsonStudio
                form={draft}
                disabled={busy}
                onApply={async (doc) => {
                  if (!selectedId) throw new Error("ابتدا فرم را ذخیره کنید.");
                  await applyClinicalStructureFromJson(selectedId, doc);
                  const refreshed = await fetchClinicalFormStructure(selectedId);
                  setDraft(refreshed);
                }}
              />
            ) : null}

            {studioTab === "visual" ? (
            <div className="space-y-4">
            <div className="grid gap-3 sm:grid-cols-2">
              <div>
                <label className="mb-1 block text-xs font-bold text-slate-700">عنوان</label>
                <AppInput value={draft.title} onChange={(e) => setDraft({ ...draft, title: e.target.value })} className="w-full" />
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold text-slate-700">کد</label>
                <AppInput value={draft.code} onChange={(e) => setDraft({ ...draft, code: e.target.value })} className="w-full" />
              </div>
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-700">مخاطب (JSON)</label>
              <AppTextarea
                rows={2}
                value={JSON.stringify(draft.targetAudience)}
                onChange={(e) => {
                  try {
                    const parsed = JSON.parse(e.target.value) as FormDefinition["targetAudience"];
                    setDraft({ ...draft, targetAudience: parsed });
                  } catch {
                    /* تا JSON معتبر نشود ویرایش محلی نگه داشته می‌شود */
                  }
                }}
                className="w-full font-mono text-[11px]"
              />
            </div>
            <FormSectionTabs draft={draft} sectionId={sectionId} setSectionId={setSectionId} addSection={addSection} />
            <div className="space-y-3">
              {sectionItems.map((item) => (
                <div key={item.id} className="rounded-xl border border-slate-100 bg-slate-50/80 p-3">
                  <AppInput
                    value={item.labelFa}
                    onChange={(e) =>
                      setDraft({
                        ...draft,
                        items: draft.items.map((it) => (it.id === item.id ? { ...it, labelFa: e.target.value } : it)),
                      })
                    }
                    className="mb-2 w-full text-sm font-bold"
                  />
                  <div className="grid gap-2 sm:grid-cols-3">
                    <AppInput
                      value={item.code}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((it) => (it.id === item.id ? { ...it, code: e.target.value } : it)),
                        })
                      }
                      className="text-xs"
                      placeholder="کد آیتم"
                    />
                    <select
                      value={item.inputType}
                      onChange={(e) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((it) =>
                            it.id === item.id ? { ...it, inputType: e.target.value as FormItemDefinition["inputType"] } : it
                          ),
                        })
                      }
                      className="rounded-xl border border-slate-200 px-2 py-2 text-xs"
                    >
                      <option value="yn_unk">بله / خیر / نمی‌دانم</option>
                      <option value="text">متن</option>
                      <option value="textarea">توضیح</option>
                      <option value="number">عدد</option>
                      <option value="date">تاریخ</option>
                    </select>
                    <label className="flex items-center gap-2 text-xs">
                      <input
                        type="checkbox"
                        checked={item.required}
                        onChange={(e) =>
                          setDraft({
                            ...draft,
                            items: draft.items.map((it) => (it.id === item.id ? { ...it, required: e.target.checked } : it)),
                          })
                        }
                      />
                      الزامی
                    </label>
                  </div>
                  <div className="mt-2">
                    <TerminologyConceptPicker
                      disabled={busy}
                      onPick={(concept) =>
                        setDraft({
                          ...draft,
                          items: draft.items.map((it) =>
                            it.id === item.id
                              ? {
                                  ...it,
                                  coding: mergeCodingFromConcept(
                                    {
                                      ...it.coding,
                                      umls: it.coding.umls ?? [],
                                      snomed: it.coding.snomed ?? [],
                                      loinc: it.coding.loinc ?? [],
                                      icd10: it.coding.icd10 ?? [],
                                    },
                                    concept
                                  ),
                                }
                              : it
                          ),
                        })
                      }
                    />
                    <p className="mt-1 font-mono text-[9px] text-slate-500">
                      umls: {(item.coding.umls ?? []).join(",") || "—"} · snomed:{" "}
                      {(item.coding.snomed ?? []).join(",") || "—"}
                    </p>
                  </div>
                  <button
                    type="button"
                    className="mt-2 text-[10px] text-rose-600"
                    onClick={() =>
                      setDraft({ ...draft, items: draft.items.filter((it) => it.id !== item.id) })
                    }
                  >
                    <Trash2 className="inline h-3 w-3" /> حذف سؤال
                  </button>
                </div>
              ))}
              <button type="button" onClick={addItem} className="secondary-button text-xs">
                <Plus className="inline h-3 w-3" /> سؤال در این بخش
              </button>
            </div>
            </div>
            ) : null}
          </div>
        )}
      </div>
    </div>
  );
}

function FormSectionTabs({
  draft,
  sectionId,
  setSectionId,
  addSection,
}: {
  draft: FormDefinition;
  sectionId: string;
  setSectionId: (id: string) => void;
  addSection: () => void;
}) {
  return (
    <div className="flex flex-wrap gap-2 border-b border-slate-100 pb-2">
      {draft.sections.map((s) => (
        <button
          key={s.id}
          type="button"
          onClick={() => setSectionId(s.id)}
          className={`rounded-lg px-3 py-1.5 text-xs ${sectionId === s.id ? "bg-teal-600 text-white" : "bg-slate-100"}`}
        >
          {s.title}
        </button>
      ))}
      <button type="button" onClick={addSection} className="rounded-lg border border-dashed border-slate-300 px-2 py-1 text-xs">
        + بخش
      </button>
    </div>
  );
}