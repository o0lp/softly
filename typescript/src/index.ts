/** Soft assertions: a test records every failure and fails once, at the end, with all of them. */

export { Check, verify, verifyRejects, verifyThrows } from "./checks.ts";
export { setEnvironment } from "./environment.ts";
export {
    type About,
    addReportSection,
    configure,
    currentLog,
    type EndedTest,
    type Failure,
    onTestEnd,
    type Options,
    reportsEnabled,
    type RunningTest,
    SoftlyError,
    softScope,
    startTest,
    step,
    TestLog,
} from "./log.ts";
export type { Source } from "./source.ts";
