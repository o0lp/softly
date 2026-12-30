/**
 * Describes the build that runs a test, from the variables that CI systems set.
 *
 * It never reads a variable that can hold a secret, and never says the name of the computer or the user.
 */

import { existsSync, readFileSync } from "node:fs";
import os from "node:os";
import { dirname, join } from "node:path";
import type { Source } from "./source.ts";

const custom = new Map<string, string>();

/**
 * Adds a line about the tested system to every bug report, such as its address or version.
 *
 * Call it once before the tests run, for example in a setup file. Undefined removes the line. The value is masked
 * as all other text, but don't put secrets in it.
 */
export function setEnvironment(name: string, value: string | undefined): void {
    if (value === undefined) custom.delete(name);
    else custom.set(name, value);
}

interface Build {
    system?: string;
    repository?: string;
    branch?: string;
    commit?: string;
    build?: string;
    root?: string;
    /** The address of the source at this commit, to which a path can be added. */
    source?: string;
}

export class BuildEnvironment {
    readonly #build = readBuild();

    describe(): [string, string][] {
        const { system, repository = "", branch = "", commit = "", build } = this.#build;
        const { locale, timeZone } = Intl.DateTimeFormat().resolvedOptions();
        const lines: [string, string][] = [
            ...custom,
            ["Repository", repository],
            ["Branch", branch],
            ["Commit", commit],
            ["Build", build ? `${build} (${system})` : ""],
            ["System", `${describeSystem()}, ${os.machine()}`],
            ["Runtime", `Node.js ${process.versions.node}`],
            ["Culture", `${locale}, time zone ${timeZone}`],
        ];
        return lines.filter(([, value]) => value.trim());
    }

    /** Writes a file and line, as a link when the CI system says where the source is. */
    link({ file, line }: Source, code: (text: string) => string): string {
        const text = code(`${this.shorten(file)}:${line}`);
        const relative = this.#relative(file);
        const { source } = this.#build;
        if (!relative || !source) return text;
        return `[${text}](${source}${relative.split("/").map(encodeURIComponent).join("/")}#L${line})`;
    }

    /**
     * Leaves out the folders above the repository, or all folders when that is not known.
     *
     * A full path often contains the name of a person.
     */
    shorten(file: string): string {
        return this.#relative(file) ?? file.replace(/^.*[\\/]/, "");
    }

    /** Whether a file belongs to the repository, and not to an installed package. */
    isOwn(file: string): boolean {
        const relative = this.#relative(file);
        return relative !== undefined && !relative.includes("node_modules/");
    }

    #relative(file: string): string | undefined {
        file = file.replaceAll("\\", "/");
        const root = (this.#build.root || findRepository(file) || "")
            .replaceAll("\\", "/")
            .replace(/\/+$/, "");
        const isInside = root && file.toLowerCase().startsWith(`${root.toLowerCase()}/`);
        return isInside ? file.slice(root.length + 1) : undefined;
    }
}

function readBuild(): Build {
    if (get("GITHUB_ACTIONS")) {
        const repository = `${get("GITHUB_SERVER_URL")}/${get("GITHUB_REPOSITORY")}`;
        return {
            system: "GitHub Actions",
            repository: get("GITHUB_REPOSITORY"),
            branch: get("GITHUB_HEAD_REF") || get("GITHUB_REF_NAME"),
            commit: get("GITHUB_SHA"),
            build: `${repository}/actions/runs/${get("GITHUB_RUN_ID")}`,
            root: get("GITHUB_WORKSPACE"),
            source: `${repository}/blob/${get("GITHUB_SHA")}/`,
        };
    }
    if (get("TF_BUILD")) {
        const project = encodeURIComponent(get("SYSTEM_TEAMPROJECT"));
        return {
            system: "Azure Pipelines",
            repository: get("BUILD_REPOSITORY_NAME"),
            branch: get("SYSTEM_PULLREQUEST_SOURCEBRANCH") || get("BUILD_SOURCEBRANCHNAME"),
            commit: get("BUILD_SOURCEVERSION"),
            build: `${get("SYSTEM_COLLECTIONURI")}${project}/_build/results?buildId=${get("BUILD_BUILDID")}`,
            root: get("BUILD_SOURCESDIRECTORY"),
        };
    }
    if (get("GITLAB_CI"))
        return {
            system: "GitLab CI",
            repository: get("CI_PROJECT_PATH"),
            branch: get("CI_COMMIT_REF_NAME"),
            commit: get("CI_COMMIT_SHA"),
            build: get("CI_JOB_URL"),
            root: get("CI_PROJECT_DIR"),
            source: `${get("CI_PROJECT_URL")}/-/blob/${get("CI_COMMIT_SHA")}/`,
        };
    if (get("JENKINS_URL"))
        return {
            system: "Jenkins",
            branch: get("BRANCH_NAME") || get("GIT_BRANCH"),
            commit: get("GIT_COMMIT"),
            build: get("BUILD_URL"),
            root: get("WORKSPACE"),
        };
    return {};
}

const repositories = new Map<string, string | undefined>();

function findRepository(file: string): string | undefined {
    if (!repositories.has(file)) {
        let folder = dirname(file);
        // .git is a file in a worktree or a submodule.
        while (!existsSync(join(folder, ".git")) && folder !== dirname(folder)) folder = dirname(folder);
        repositories.set(file, folder === dirname(folder) ? undefined : folder);
    }
    return repositories.get(file);
}

let systemName: string | undefined;

function describeSystem(): string {
    systemName ??= readSystem();
    return systemName;
}

function readSystem(): string {
    if (process.platform === "win32") return `${os.version()} ${os.release()}`;
    if (process.platform === "darwin") return `macOS (Darwin ${os.release()})`;
    try {
        const name = /^PRETTY_NAME="?(.*?)"?$/m.exec(readFileSync("/etc/os-release", "utf8"))?.[1];
        if (name) return name;
    } catch {
        // Not every system has the file.
    }
    return `${os.type()} ${os.release()}`;
}

function get(variable: string): string {
    return process.env[variable]?.trim() ?? "";
}
