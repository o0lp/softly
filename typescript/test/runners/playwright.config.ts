import { defineConfig } from "@playwright/test";

export default defineConfig({
    testDir: ".",
    testMatch: "*.playwright.ts",
    reporter: "line",
    projects: [{ name: "api" }],
});
