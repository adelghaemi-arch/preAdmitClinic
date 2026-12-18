/*
 File: frontend/my/src/components/ClinicalFormWorkspace.tsx
 Description: hub تکمیل فرم بالینی پزشک — بدون طراحی (طراحی فقط Admin/Platform)
 Parent Dependencies: ClinicalFormFillPanel
 */

import React from "react";
import type { PatientFullDto } from "@/types/clinic";
import { ClinicalFormFillPanel } from "./ClinicalFormFillPanel";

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
  return (
    <ClinicalFormFillPanel
      clinicId={clinicId}
      patient={patient}
      layout="hub"
      actorFullName={actorFullName}
      clinicName={clinicName}
    />
  );
}
