/*
 File: frontend/my/src/components/UiFontScaleControl.tsx
 Description: پاپ‌آپ ثابت هدر برای مقیاس فونت — اسلایدر تا ۲۰۰٪؛ خود کنترل با rem رشد نمی‌کند
 Parent Dependencies: ui-prefs
 */

import { useEffect, useId, useRef, useState } from "react";
import { Type } from "lucide-react";
import {
  clampFontScale,
  fontScalePercentLabel,
  nextFontScale,
  UI_FONT_SCALE_MAX,
  UI_FONT_SCALE_MIN,
  UI_FONT_SCALE_STEP,
} from "@/lib/ui-prefs";

export interface UiFontScaleControlProps {
  value: number;
  onChange: (next: number) => void;
}

/**
 * تریگر و پاپ‌آپ با font-size پیکسلی ثابت تا با تغییر --nabz-ui-scale
 * جای دکمه/اسلایدر نپرد و درگ قطع نشود.
 */
export function UiFontScaleControl({ value, onChange }: UiFontScaleControlProps) {
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);
  const listId = useId();
  const scale = clampFontScale(value);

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

  return (
    <div
      ref={rootRef}
      className={`popover-container relative ${open ? "z-50" : "z-0"}`}
      // قفل اندازهٔ کنترل در برابر مقیاس محتوای main
      style={{ fontSize: 14 }}
    >
      <button
        type="button"
        aria-label="اندازه متن"
        aria-expanded={open}
        aria-controls={listId}
        onClick={() => {
          setOpen((v) => !v);
        }}
        className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl border border-[#e5ebe7] bg-[#f7faf8] text-[#3d5748] hover:bg-white"
      >
        <Type className="h-4 w-4" strokeWidth={2} />
      </button>

      {open && (
        <div
          id={listId}
          role="dialog"
          aria-label="تنظیم اندازه متن"
          className="absolute top-full left-0 z-50 mt-2 w-[260px] rounded-2xl border border-slate-200 bg-white p-3 shadow-xl"
          // پاپ‌آپ هم ثابت بماند تا درگ اسلایدر قطع نشود
          style={{ fontSize: 13 }}
          onMouseDown={(e) => e.stopPropagation()}
        >
          <div className="mb-2 flex items-center justify-between gap-2">
            <p className="text-[12px] font-semibold text-slate-700">اندازه متن</p>
            <span className="min-w-[3rem] text-left text-[12px] font-bold tabular-nums text-teal-800">
              {fontScalePercentLabel(scale)}
            </span>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              aria-label="کوچک‌تر"
              disabled={scale <= UI_FONT_SCALE_MIN}
              onClick={() => onChange(nextFontScale(scale, -1))}
              className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-slate-200 text-[12px] font-bold text-slate-600 hover:bg-slate-50 disabled:opacity-40"
            >
              الف−
            </button>

            <input
              type="range"
              min={UI_FONT_SCALE_MIN}
              max={UI_FONT_SCALE_MAX}
              step={UI_FONT_SCALE_STEP}
              value={scale}
              aria-label="نوار اندازه متن"
              aria-valuemin={Math.round(UI_FONT_SCALE_MIN * 100)}
              aria-valuemax={Math.round(UI_FONT_SCALE_MAX * 100)}
              aria-valuenow={Math.round(scale * 100)}
              aria-valuetext={fontScalePercentLabel(scale)}
              onChange={(e) => onChange(clampFontScale(Number(e.target.value)))}
              className="h-9 w-full min-w-0 cursor-pointer accent-teal-700"
            />

            <button
              type="button"
              aria-label="بزرگ‌تر"
              disabled={scale >= UI_FONT_SCALE_MAX}
              onClick={() => onChange(nextFontScale(scale, 1))}
              className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border border-slate-200 text-[13px] font-bold text-slate-600 hover:bg-slate-50 disabled:opacity-40"
            >
              الف+
            </button>
          </div>

          <div className="mt-1.5 flex justify-between px-1 text-[10px] text-slate-400">
            <span>۹۰٪</span>
            <span>۲۰۰٪</span>
          </div>
        </div>
      )}
    </div>
  );
}
