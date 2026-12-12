/*
 File: frontend/my/src/components/ClinicalFormWorkspace.tsx
 Description: ویزیت بالینی — hub تکمیل + طراحی فرم‌های اختصاصی پزشک
 Parent Dependencies: ClinicalFormFillPanel, ClinicalFormsBuilder
 */

import React, { useState } from "react";
import type { PatientFullDto } from "@/types/clinic";
import { ClinicalFormFillPanel } from "./ClinicalFormFillPanel";
import { ClinicalFormsBuilder } from "./ClinicalFormsBuilder";

interface ClinicalFormWorkspaceProps {
  clinicId: string;
  patient: PatientFullDto;
  actorFullName?: string;
  clinicName?: string;
}

export function ClinicalFormWorkspace({
  clinicId,
  patient,
  actorFullName = "",
  clinicName = "",
}: ClinicalFormWorkspaceProps) {
  const [hubTab, setHubTab] = useState<"fill" | "design">("fill");

  return (
    <div className="space-y-5">
      <div className="flex gap-2">
        <button
          type="button"
          className={`rounded-xl px-3 py-2 text-xs font-bold ${hubTab === "fill" ? "bg-teal-700 text-white" : "bg-slate-100 text-slate-700"}`}
          onClick={() => setHubTab("fill")}
        >
          تکمیل فرم
        </button>
        <button
          type="button"
          className={`rounded-xl px-3 py-2 text-xs font-bold ${hubTab === "design" ? "bg-teal-700 text-white" : "bg-slate-100 text-slate-700"}`}
          onClick={() => setHubTab("design")}
        >
          طراحی فرم‌های من
        </button>
      </div>

      {hubTab === "design" ? (
        <ClinicalFormsBuilder clinicId={clinicId} asClinicAdmin={false} />
      ) : (
        <ClinicalFormFillPanel
          clinicId={clinicId}
          patient={patient}
          layout="hub"
          actorFullName={actorFullName}
          clinicName={clinicName}
        />
      )}
    </div>
  );
}
