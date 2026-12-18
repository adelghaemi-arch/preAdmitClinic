/*
 File: frontend/my/src/components/HisReceptionTimeline.tsx
 Description: لیست فقط‌خواندنی مراجعات HIS؛ اتصال اختیاری به جلسه (UC-SPC-22/23)
 Parent Dependencies: ApiHisReceptionDto, formatFaDate
 */

import { formatFaDate, toFaDigits } from "@/lib/persian";
import type { ApiHisReceptionDto } from "@/lib/api/contracts";

interface HisReceptionTimelineProps {
  items: ApiHisReceptionDto[] | null;
  loading?: boolean;
  error?: string | null;
  emptyHint?: string;
  /** ReceptionId متصل به جلسهٔ جاری */
  attachedReceptionId?: string | null;
  onAttach?: (row: ApiHisReceptionDto) => void;
  onDetach?: () => void;
  attachBusy?: boolean;
}

export function HisReceptionTimeline({
  items,
  loading,
  error,
  emptyHint = "همگام نشده یا مراجعه‌ای برای این بیمار ثبت نشده است.",
  attachedReceptionId,
  onAttach,
  onDetach,
  attachBusy,
}: HisReceptionTimelineProps) {
  if (loading) {
    return <p className="text-[11px] text-slate-500">در حال بارگذاری مراجعات بیمارستان…</p>;
  }
  if (error) {
    return <p className="text-[11px] text-rose-700">{error}</p>;
  }
  if (!items || items.length === 0) {
    return <p className="text-[11px] text-slate-500">{emptyHint}</p>;
  }

  return (
    <div className="max-h-56 overflow-auto rounded-lg border border-slate-200">
      <table className="w-full text-[11px]">
        <thead className="sticky top-0 bg-slate-100 text-slate-600">
          <tr>
            <th className="px-2 py-1.5 text-right font-medium">تاریخ</th>
            <th className="px-2 py-1.5 text-right font-medium">ReceptionId</th>
            <th className="px-2 py-1.5 text-right font-medium">نام</th>
            {onAttach ? <th className="px-2 py-1.5 text-right font-medium">جلسه</th> : null}
          </tr>
        </thead>
        <tbody>
          {items.map((row) => {
            const attached = attachedReceptionId === row.externalReceptionId;
            return (
              <tr key={row.id} className="border-t border-slate-100">
                <td className="px-2 py-1">
                  {row.receptionDate ? formatFaDate(row.receptionDate) : "—"}
                </td>
                <td className="px-2 py-1 font-mono" dir="ltr">
                  {toFaDigits(row.externalReceptionId)}
                </td>
                <td className="px-2 py-1">
                  {row.firstName} {row.lastName}
                  {row.isCancelled ? (
                    <span className="mr-1 text-[10px] font-semibold text-rose-600"> (لغو)</span>
                  ) : null}
                </td>
                {onAttach ? (
                  <td className="px-2 py-1">
                    {attached ? (
                      <button
                        type="button"
                        disabled={attachBusy}
                        className="text-[10px] font-bold text-rose-700 hover:underline disabled:opacity-50"
                        onClick={() => onDetach?.()}
                      >
                        قطع
                      </button>
                    ) : (
                      <button
                        type="button"
                        disabled={attachBusy || row.isCancelled}
                        className="text-[10px] font-bold text-teal-800 hover:underline disabled:opacity-50"
                        onClick={() => onAttach(row)}
                      >
                        اتصال
                      </button>
                    )}
                  </td>
                ) : null}
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
