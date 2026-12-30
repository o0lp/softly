import { defineConfig } from "vitest/config";

export default defineConfig({
    test: {
        root: import.meta.dirname,
        setupFiles: ["@o0lp/softly/vitest"],
        // As when the package is installed. Here it is outside of node_modules.
        server: { deps: { external: [/typescript\/dist\/.*\.js$/] } },
    },
});
