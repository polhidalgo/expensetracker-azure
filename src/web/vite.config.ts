import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

// The build goes straight into the API's wwwroot, so ASP.NET Core serves the app
export default defineConfig({
  plugins: [react(), tailwindcss()],
  build: {
    outDir: "../ExpenseTracker.Api/wwwroot",
    emptyOutDir: true,
    chunkSizeWarningLimit: 1000, // recharts is most of the bundle; fine for a personal app
  },
  server: {
    proxy: {
      "/api": "http://localhost:5080",
    },
  },
});
