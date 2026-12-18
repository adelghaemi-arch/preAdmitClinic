/*
 File: frontend/my/src/components/ClinicalOptionSearchSelect.tsx
 Description: کمبوی قابل‌جستجوی گزینه‌های فرم بالینی — تایپ از همان فیلد، فهرست فیلترشده، لمس‌دوست برای تبلت
 Parent Dependencies: AppInput, workspace.matchesAllTerms
 */

import { useEffect, useId, useMemo, useRef, useState } from "react";
import { Check, ChevronDown, Search, X } from "lucide-react";
import { AppInput } from "@/components/AppInput";
import { ClinicalFillStatusTip } from "@/components/ClinicalIconTip";
import { matchesAllTerms } from "@/lib/workspace";

/** گزینه‌های ساختگی کاتالوگ که نباید در لیست واقعی بیایند */
const PLACEHOLDER_OPTIONS = new Set(["select", "—", "-", "none"]);

function isUsableOption(opt: string): boolean {
  const t = opt.trim();
  if (!t) return false;
  return !PLACEHOLDER_OPTIONS.has(t.toLowerCase());
}

export interface ClinicalOptionSearchSelectProps {
  id?: string;
  label: string;
  options: string[];
  value: string;
  onChange: (next: string) => void;
  required?: boolean;
  filled?: boolean;
  placeholder?: string;
  /** انتخاب دوبارهٔ همان گزینه مقدار را پاک می‌کند (اشتباه لمسی) */
  allowClear?: boolean;
}

export function ClinicalOptionSearchSelect({
  id,
  label,
  options,
  value,
  onChange,
  required,
  filled,
  placeholder = "بنویسید تا فیلتر شود…",
  allowClear = true,
}: ClinicalOptionSearchSelectProps) {
  const listId = useId();
  const rootRef = useRef<HTMLDivElement>(null);
  const inputRef = useRef<HTMLInputElement>(null);
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState("");
  const [highlight, setHighlight] = useState(0);

  const usable = useMemo(() => options.filter(isUsableOption), [options]);

  const filtered = useMemo(() => {
    const q = query.trim();
    if (!q) return usable;
    return usable.filter((opt) => matchesAllTerms(opt, q));
  }, [usable, query]);

  useEffect(() => {
    if (!open) {
      setQuery("");
      setHighlight(0);
    }
  }, [open, value]);

  useEffect(() => {
    setHighlight(0);
  }, [query]);

  useEffect(() => {
    if (!open) return;
    const onDoc = (e: MouseEvent | TouchEvent) => {
      if (!rootRef.current?.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener("mousedown", onDoc);
    document.addEventListener("touchstart", onDoc);
    return () => {
      document.removeEventListener("mousedown", onDoc);
      document.removeEventListener("touchstart", onDoc);
    };
  }, [open]);

  const pick = (opt: string) => {
    // همان گزینهٔ فعال دوباره → خالی (بدون پاسخ)
    onChange(allowClear && opt === value ? "" : opt);
    setOpen(false);
    setQuery("");
  };

  const clear = () => {
    onChange("");
    setQuery("");
    setOpen(true);
    window.setTimeout(() => inputRef.current?.focus(), 0);
  };

  // اجباریِ خالی نارنجی؛ اختیاریِ خالی کهربایی ملایم
  const shell = filled
    ? "rounded-xl border border-[#9cc9b0] bg-[#f3faf6] px-2.5 py-2"
    : required
      ? "rounded-xl border-2 border-dashed border-orange-400 bg-orange-50 px-2.5 py-2"
      : "rounded-xl border border-dashed border-amber-300 bg-amber-50/40 px-2.5 py-2";

  return (
    <div ref={rootRef} className={`relative ${open ? "z-40" : "z-0"} ${shell}`}>
      <div className="flex items-center justify-between gap-2">
        <label htmlFor={id} className="text-xs font-semibold text-[#2d4638]">
          {label}
          {required ? <span className="mr-1 text-rose-600">*</span> : null}
        </label>
        <ClinicalFillStatusTip filled={Boolean(filled)} />
      </div>

      {!open ? (
        <button
          type="button"
          id={id}
          aria-label={label}
          aria-haspopup="listbox"
          aria-expanded={false}
          onClick={() => {
            setOpen(true);
            window.setTimeout(() => inputRef.current?.focus(), 0);
          }}
          className="mt-1.5 flex min-h-11 w-full items-center gap-2 rounded-lg border border-[#c5d4cb] bg-white px-3 py-2 text-right transition hover:border-[#287957]/60 focus:outline-none focus:ring-2 focus:ring-[#287957]/25"
        >
          <span className={`min-w-0 flex-1 truncate text-sm ${value ? "font-semibold text-[#2d4638]" : "text-[#9aab9f]"}`}>
            {value || placeholder}
          </span>
          <ChevronDown className="h-4 w-4 shrink-0 text-[#6e7c74]" />
        </button>
      ) : (
        <>
          <div className="relative mt-1.5">
            {/* آیکن‌ها بیرون از متن؛ !padding چون .app-input shorthand را می‌شکند */}
            <Search
              className="pointer-events-none absolute top-1/2 right-3 z-[1] h-4 w-4 -translate-y-1/2 text-[#6e7c74]"
              aria-hidden
            />
            <AppInput
              ref={inputRef}
              id={id}
              role="combobox"
              aria-label={label}
              aria-expanded
              aria-controls={listId}
              aria-autocomplete="list"
              aria-activedescendant={filtered[highlight] ? `${listId}-opt-${highlight}` : undefined}
              value={query}
              placeholder={value ? `جستجو… (انتخاب فعلی: ${value})` : placeholder}
              autoComplete="off"
              autoCorrect="off"
              spellCheck={false}
              lang="fa"
              dir="rtl"
              enterKeyHint="search"
              // تایپ از همان فیلد؛ فهرست با فوکوس باز می‌ماند
              onChange={(e) => {
                setQuery(e.target.value);
                setOpen(true);
              }}
              onKeyDown={(e) => {
                if (e.key === "Escape") {
                  e.preventDefault();
                  setOpen(false);
                  return;
                }
                if (e.key === "ArrowDown") {
                  e.preventDefault();
                  setHighlight((h) => Math.min(h + 1, Math.max(filtered.length - 1, 0)));
                  return;
                }
                if (e.key === "ArrowUp") {
                  e.preventDefault();
                  setHighlight((h) => Math.max(h - 1, 0));
                  return;
                }
                if (e.key === "Enter") {
                  e.preventDefault();
                  const hit = filtered[highlight] ?? (filtered.length === 1 ? filtered[0] : null);
                  if (hit) pick(hit);
                }
              }}
              className="app-input min-h-11 w-full border border-[#287957] bg-white text-sm font-semibold text-[#2d4638] outline-none ring-2 ring-[#287957]/20 !py-2.5 !pr-11 !pl-11"
            />
            {value || query ? (
              <button
                type="button"
                tabIndex={-1}
                aria-label="پاک کردن"
                onClick={clear}
                className="absolute inset-y-0 left-0 z-[1] flex min-w-11 items-center justify-center text-[#6e7c74] hover:text-[#2d4638]"
              >
                <X className="h-4 w-4" />
              </button>
            ) : (
              <span className="pointer-events-none absolute inset-y-0 left-0 z-[1] flex min-w-11 items-center justify-center text-[#6e7c74]">
                <ChevronDown className="h-4 w-4 rotate-180" />
              </span>
            )}
          </div>

          <ul
            id={listId}
            role="listbox"
            className="absolute inset-x-2.5 z-50 mt-1 max-h-[min(18rem,45vh)] overflow-auto rounded-xl border border-[#c5d4cb] bg-white py-1 shadow-lg shadow-[#1a2e22]/12"
          >
            {filtered.length === 0 ? (
              <li className="px-3 py-3 text-xs text-[#6e7c74]">موردی با این جستجو پیدا نشد.</li>
            ) : (
              filtered.map((opt, idx) => {
                const active = opt === value;
                const hi = idx === highlight;
                return (
                  <li key={opt} role="option" aria-selected={active} id={`${listId}-opt-${idx}`}>
                    <button
                      type="button"
                      className={`flex min-h-11 w-full items-center gap-2 px-3 py-2.5 text-right text-sm transition ${
                        hi ? "bg-[#eef6f1]" : active ? "bg-[#f3faf6]" : "hover:bg-[#f7faf8]"
                      }`}
                      onMouseEnter={() => setHighlight(idx)}
                      onMouseDown={(e) => e.preventDefault()}
                      onClick={() => pick(opt)}
                    >
                      <span className={`min-w-0 flex-1 leading-snug ${active ? "font-semibold text-[#1e6548]" : "text-[#2d4638]"}`}>
                        {opt}
                      </span>
                      {active ? <Check className="h-4 w-4 shrink-0 text-[#287957]" /> : null}
                    </button>
                  </li>
                );
              })
            )}
          </ul>
        </>
      )}
    </div>
  );
}
