import { Navigate, Route, Routes } from "react-router-dom";
import { V2WorkspacePage } from "@/features/v2/V2WorkspacePage";
import { HomePage } from "@/pages/HomePage";
import { LoginPage } from "@/pages/LoginPage";
import { PatientTokenPage } from "@/pages/PatientTokenPage";

export default function App() {
  return (
    <Routes>
      <Route path="/v2" element={<V2WorkspacePage />} />
      <Route path="/" element={<HomePage />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/patient" element={<PatientTokenPage />} />
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
