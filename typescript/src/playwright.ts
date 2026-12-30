/** Makes every test of Playwright soft: import `test`, `expect` and `verify` from here. */

import { test as base } from "@playwright/test";
import { relativePath, writeCommand } from "./command.ts";
import { startTest } from "./log.ts";

export { expect } from "@playwright/test";
export type * from "@playwright/test";
export * from "./index.ts";

/** The `test` of Playwright. A failed check is recorded, and the test fails once, at its end. */
export const test = base.extend<{ softly: void }>({
    softly: [
        async ({}, use, info) => {
            const [, ...titles] = info.titlePath;
            const running = startTest([relativePath(info.file), ...titles].join(" > "));
            await use();
            const project = info.project.name ? [`--project=${JSON.stringify(info.project.name)}`] : [];
            const error = info.status === info.expectedStatus ? undefined : info.error;
            const command = writeCommand("npx playwright test", `${info.file}:${info.line}`, ...project);
            const report = running.end({ command, error });
            // Playwright shows the error itself.
            if (report) await info.attach("bug-report.md", { body: report, contentType: "text/markdown" });
        },
        { auto: true, title: "Softly" },
    ],
});
