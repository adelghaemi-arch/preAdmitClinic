/* File: frontend/my/src/features/v2/main.tsx | Description: Standalone V2 entry | Parent Dependencies: React */
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { V2WorkspacePage } from "./V2WorkspacePage";
import "./v2.css";
createRoot(document.getElementById("root")!).render(<StrictMode><V2WorkspacePage /></StrictMode>);
