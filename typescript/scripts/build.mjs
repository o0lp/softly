// The package is CommonJS, which every test runner can load, Jest included. Only the setup of Vitest isn't.
import { execSync } from "node:child_process";
import { mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";

const compile = (project) => execSync(`npx tsc -p ${project}`, { stdio: "inherit" });

rmSync("dist", { recursive: true, force: true });
compile("tsconfig.build.json");
writeFileSync("dist/package.json", '{ "type": "commonjs" }\n');

mkdirSync("dist/esm");
writeFileSync("dist/esm/package.json", '{ "type": "module" }\n');
compile("tsconfig.esm.json");
// It has to use the files above, because two copies of Softly wouldn't see each other's tests.
const setup = readFileSync("dist/esm/vitest.js", "utf8");
// Vitest loads a .js file of a package once for all test files of a process, and an .mts file again for each. Without
// isolation, only the tests of the first file would get the hooks.
rmSync("dist/esm/vitest.js");
writeFileSync(
    "dist/esm/vitest.mts",
    setup.replace('"@o0lp/softly"', '"../index.js"').replace('"@o0lp/softly/command"', '"../command.js"'),
);
