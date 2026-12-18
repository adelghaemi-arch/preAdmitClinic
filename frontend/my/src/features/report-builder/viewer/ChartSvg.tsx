/*
 File: frontend/my/src/features/report-builder/viewer/ChartSvg.tsx
 Description: رندر SVG قطعی bar/line/pie با پالت برند نفس
 Parent Dependencies: types, clinical-report-styles
 */

import type { ReportChartPoint } from "../types";
import { CLINICAL_REPORT } from "../clinical-report-styles";

interface Props {
  chartType?: string | null;
  series: ReportChartPoint[];
}

const BRAND_SERIES = [CLINICAL_REPORT.brand, "#1f684e", "#3d9b78", "#5f7469", "#b45309"];

export function ChartSvg({ chartType, series }: Props) {
  const type = (chartType || "bar").toLowerCase();
  const w = 360;
  const h = 160;
  const pad = 24;
  if (!series.length) {
    return <p className="text-[11px] text-[#5f7469]">سری داده خالی است.</p>;
  }
  const max = Math.max(...series.map((s) => s.value), 1);

  if (type === "pie") {
    const cx = w / 2;
    const cy = h / 2;
    const r = 55;
    const total = series.reduce((a, s) => a + Math.max(s.value, 0), 0) || 1;
    let angle = -Math.PI / 2;
    return (
      <svg viewBox={`0 0 ${w} ${h}`} className="w-full max-w-md" role="img" aria-label="نمودار دایره‌ای">
        {series.map((s, i) => {
          const slice = (Math.max(s.value, 0) / total) * Math.PI * 2;
          const x1 = cx + r * Math.cos(angle);
          const y1 = cy + r * Math.sin(angle);
          angle += slice;
          const x2 = cx + r * Math.cos(angle);
          const y2 = cy + r * Math.sin(angle);
          const large = slice > Math.PI ? 1 : 0;
          const d = `M ${cx} ${cy} L ${x1} ${y1} A ${r} ${r} 0 ${large} 1 ${x2} ${y2} Z`;
          return <path key={s.label + i} d={d} fill={BRAND_SERIES[i % BRAND_SERIES.length]} opacity={0.9} />;
        })}
      </svg>
    );
  }

  const innerW = w - pad * 2;
  const barW = innerW / series.length;
  const points = series.map((s, i) => {
    const x = pad + i * barW + barW / 2;
    const y = h - pad - (s.value / max) * (h - pad * 2);
    return { x, y, s };
  });

  return (
    <svg viewBox={`0 0 ${w} ${h}`} className="w-full max-w-md" role="img" aria-label="نمودار">
      <line x1={pad} y1={h - pad} x2={w - pad} y2={h - pad} stroke={CLINICAL_REPORT.rule} />
      {type === "line" ? (
        <polyline
          fill="none"
          stroke={CLINICAL_REPORT.brand}
          strokeWidth={2}
          points={points.map((p) => `${p.x},${p.y}`).join(" ")}
        />
      ) : (
        points.map((p, i) => {
          const bh = h - pad - p.y;
          return (
            <rect
              key={p.s.label + i}
              x={p.x - barW * 0.3}
              y={p.y}
              width={barW * 0.6}
              height={bh}
              fill={CLINICAL_REPORT.brand}
              opacity={0.88}
              rx={2}
            />
          );
        })
      )}
      {points.map((p, i) => (
        <text key={"l" + i} x={p.x} y={h - 6} textAnchor="middle" fontSize={9} fill={CLINICAL_REPORT.muted}>
          {p.s.label}
        </text>
      ))}
    </svg>
  );
}
