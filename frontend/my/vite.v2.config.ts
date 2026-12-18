/* File: frontend/my/vite.v2.config.ts | Description: Standalone V2 pilot build; legacy code excluded | Parent Dependencies: Vite, React, Tailwind */
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";
import { fileURLToPath, URL } from "node:url";
export default defineConfig({
  root: fileURLToPath(new URL("./v2", import.meta.url)),
  publicDir: false,
  plugins: [react(), tailwindcss()],
  build: { outDir: fileURLToPath(new URL("./dist-v2", import.meta.url)), emptyOutDir: true },
});
