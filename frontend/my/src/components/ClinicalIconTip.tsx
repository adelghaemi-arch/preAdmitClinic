/*
 File: frontend/my/src/components/ClinicalIconTip.tsx
 Description: آیکن‌راهنما برای برچسب‌های تکراری بالینی — متن با هاور/کلیک
 Parent Dependencies: lucide-react
 */

import React, { useEffect, useRef, useState } from "react";
import { Check, CircleDashed } from "lucide-react";

export function ClinicalIconTip({
  label,
  tone = "slate",
  children,
}: {
  label: string;
  /** رنگ‌ها متمایزند تا آیکن‌های مختلف با هم قاطی نشوند */
  tone?: "teal" | "amber" | "slate" | "sky" | "violet";
  children: React.ReactNode;
}) {
  const [pinned, setPinned] = useState(false);
  const rootRef = useRef<HTMLSpanElement>(null);

  useEffect(() => {
    if (!pinned) return;
    const onPointerDown = (e: PointerEvent) => {
      if (rootRef.current?.contains(e.target as Node)) return;
      setPinned(false);
    };
    window.addEventListener("pointerdown", onPointerDown, true);
    return () => window.removeEventListener("pointerdown", onPointerDown, true);
  }, [pinned]);

  const toneClass =
    tone === "teal"
      ? "bg-[#eef6f1] text-[#2d7352]"
      : tone === "amber"
        ? "bg-amber-50 text-amber-800"
        : tone === "sky"
          ? "bg-sky-50 text-sky-800"
          : tone === "violet"
            ? "bg-violet-50 text-violet-700"
            : "bg-slate-100 text-slate-600";

  return (
    <span
      ref={rootRef}
      className={`group/tip relative inline-flex h-6 min-w-6 shrink-0 items-center justify-center rounded-md px-1 ${toneClass}`}
      title={label}
      aria-label={label}
      role="button"
      tabIndex={0}
      onClick={(e) => {
        // انتخاب فرم/فوکوس فیلد را قطع نکند؛ فقط راهنما را پین کن
        e.preventDefault();
        e.stopPropagation();
        setPinned((v) => !v);
      }}
      onKeyDown={(e) => {
        if (e.key !== "Enter" && e.key !== " ") return;
        e.preventDefault();
        e.stopPropagation();
        setPinned((v) => !v);
      }}
    >
      {children}
      <span
        role="tooltip"
        className={`pointer-events-none absolute bottom-[calc(100%+4px)] left-1/2 z-30 -translate-x-1/2 whitespace-nowrap rounded-md bg-slate-900 px-2 py-1 text-[10px] font-semibold text-white shadow-sm transition ${
          pinned
            ? "visible opacity-100"
            : "invisible opacity-0 group-hover/tip:visible group-hover/tip:opacity-100 group-focus-visible/tip:visible group-focus-visible/tip:opacity-100"
        }`}
      >
        {label}
      </span>
    </span>
  );
}

/** وضعیت پر/خالی فیلد — تیک ساده (نه دایرهٔ تیک که با «ارسال» قاطی شود) */
export function ClinicalFillStatusTip({ filled }: { filled: boolean }) {
  if (filled) {
    return (
      <ClinicalIconTip label="پر شده" tone="teal">
        <Check className="h-3.5 w-3.5 stroke-[2.5]" aria-hidden />
      </ClinicalIconTip>
    );
  }
  return (
    <ClinicalIconTip label="خالی" tone="amber">
      <CircleDashed className="h-3.5 w-3.5" aria-hidden />
    </ClinicalIconTip>
  );
}
