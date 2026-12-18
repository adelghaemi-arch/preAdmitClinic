/* React Grab — فقط dev: هور روی عنصر + Ctrl+C تا کانتکست سورس کپی شود (https://github.com/aidenybai/react-grab#vite) */
if (import.meta.env.DEV) {
  import("react-grab");
}

import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import App from "./App";
import "@jalali-js/react/date-picker.css";
import "./index.css";

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <BrowserRouter>
      <App />
    </BrowserRouter>
  </StrictMode>
);
