/**
 * Masks common secrets, so that a report can be pasted into a bug ticket.
 *
 * The rules are the ones of the C# package, plus the ways in which Node.js prints a value.
 * spec/redaction.json has the cases that every language must pass.
 */

export const MASK = "***";

const NAMES =
    String.raw`password|passwd|pwd|pw|client[_-]?secret|secret|token|access[_-]?token|refresh[_-]?token` +
    String.raw`|id[_-]?token|(?:x-)?api[_-]?key|x-auth-token`;
// The names of properties say more, so there it is enough that they end like this.
const KEYS =
    String.raw`[\w-]*(?:password|passwd|pwd|secret|token|api[_-]?key)s?|credentials?|pw` +
    String.raw`|(?:set-)?cookies?|(?:proxy-)?authorization`;
// Node.js doubles the backslash before a quote, so any number of them keeps the text going. A text that ends with
// a backslash can get too much masked, never too little.
const DOUBLE_QUOTED = String.raw`"(?:[^"\\]|\\+[^\\])*(?:"|\\*$)`;
const TEXT = String.raw`(?:'(?:[^'\\]|\\+[^\\])*(?:'|\\*$)|${DOUBLE_QUOTED}|${"`"}(?:[^${"`"}\\]|\\+[^\\])*(?:${"`"}|\\*$))`;
const HEADER = String.raw`(?:(?:set-)?cookie|(?:x-)?api-key|x-auth-token)\s*:\s*`;
const NUMBER = String.raw`-?[0-9][0-9.eE+-]*`;

const RULES: readonly [RegExp, string][] = [
    // password=..., in an address, a connection string or a sentence
    [new RegExp(String.raw`((?<![\w-])(?:${NAMES})=)(?!["'])[^&\s"';,)]+`, "gi"), `$1${MASK}`],
    // {"password": "..."}
    [new RegExp(String.raw`("(?:${KEYS})"\s*:\s*)(?:${DOUBLE_QUOTED}|${NUMBER})`, "gi"), `$1"${MASK}"`],
    // JSON inside a JSON string
    [new RegExp(String.raw`((?<!\\)\\+"(?:${KEYS})\\+"\s*:\s*\\+")[^"\\]*`, "gi"), `$1${MASK}`],
    // { password: '...' } and Map(1) { 'password' => '...' }, as Node.js prints them
    [
        new RegExp(
            String.raw`((?:(?<![\w-])(?:${KEYS})|'(?:${KEYS})'|"(?:${KEYS})")(?::\s|\s=>\s))(?!"\*\*\*")(?:${TEXT}|${NUMBER})`,
            "gi",
        ),
        `$1'${MASK}'`,
    ],
    // Header lists: [ 'Authorization', '...' ]
    [new RegExp(String.raw`(\[\s?'(?:${KEYS})',\s*)${TEXT}`, "gi"), `$1'${MASK}'`],
    [new RegExp(String.raw`((?<![\w-])(?:${KEYS})=)(?:${TEXT}|${NUMBER})`, "gi"), `$1'${MASK}'`],
    // $.user.password: expected '...', actual '...', in the list of differences
    [new RegExp(String.raw`(\.(?:${KEYS})(?:[.\[][^\r\n]*?)?: expected )[^\r\n]+`, "gi"), `$1${MASK}`],
    [
        /(\b(?:proxy-)?authorization\s*[:=]\s*(?:basic|bearer|digest|negotiate|token|api[-_]?key)\s+)[^\r\n'"`]+/gi,
        `$1${MASK}`,
    ],
    // In -H 'Cookie: ...' \ of a command, the quote and the backslash that end the line stay. Everything before them
    // goes, because a value can have quotes too.
    [
        new RegExp(
            String.raw`((["'])${HEADER})(?!\s)[^\r\n]*?(\2[ \t]*(?:\\[ \t]*)?(?![^\r\n]))` +
                String.raw`|((?:(?<![\w-])|(?<=\\n))${HEADER})[^\r\n]+`,
            "gi",
        ),
        `$1$4${MASK}$3`,
    ],
    // https://user:password@host
    [/(?<=:\/\/)[^/\s:@]+:[^/\s@]+(?=@)/g, MASK],
    // JSON web tokens and the tokens of GitHub, wherever they are
    [
        /\b(?:eyJ[a-z0-9_-]{8,}\.[a-z0-9_-]{8,}\.[a-z0-9_-]*|gh[pousr]_[a-z0-9]{20,}|github_pat_[a-z0-9_]{20,})/gi,
        MASK,
    ],
    // Needs a digit, so that prose such as "bearer authentication" stays readable.
    [/(\bbearer\s+)(?=[a-z._~+/-]*[0-9])[a-z0-9._~+/-]{8,}=*/gi, `$1${MASK}`],
];

// The name of a list or an object, also in JSON inside a text, where each quote has backslashes.
const NESTED_KEY = new RegExp(
    String.raw`(?:(?<!\\)(\\*["'])(?:${KEYS})\1|(?<![\w-"'\\])(?:${KEYS}))(?:\s*:\s*|\s=>\s)` +
        // The name of a class or a size can come before the bracket, such as Map(1) or User.
        String.raw`(?=(?:[\w$]+(?:\(\d+\))? )?[[{])` +
        // Fetchly has masked this one already.
        String.raw`(?!\[REDACTED\])`,
    "gi",
);
const BRACKET_OR_QUOTE = /(?<!\\)(\\*)(["'`[\]{}])/g;

export function maskSecrets(text: string): string {
    return RULES.reduce((masked, [pattern, mask]) => masked.replace(pattern, mask), maskNested(text));
}

/** Masks a list or an object under a sensitive name as a whole. */
function maskNested(text: string): string {
    const parts: string[] = [];
    let position = 0;
    for (const key of text.matchAll(NESTED_KEY)) {
        if (key.index < position) continue;
        const start = key.index + key[0].length;
        const quote = key[1] ?? "'";
        parts.push(text.slice(position, start), quote, MASK, quote);
        position = endOfNested(text, start, quote.length - 1);
    }
    return parts.join("") + text.slice(position);
}

/** Finds the bracket that closes the first one, or the end of the text when it was cut. */
function endOfNested(text: string, start: number, backslashes: number): number {
    const pattern = new RegExp(BRACKET_OR_QUOTE);
    pattern.lastIndex = start;
    let depth = 0;
    let openQuote = "";
    for (let match = pattern.exec(text); match; match = pattern.exec(text)) {
        const [, { length: before } = "", character = ""] = match;
        if (/["'`]/.test(character)) {
            // Inside a text, a quote with other backslashes than the ones around it belongs to the text.
            const isEnd = before === backslashes || (backslashes === 0 && before % 2 === 0);
            if (!openQuote) openQuote = character;
            else if (character === openQuote && isEnd) openQuote = "";
        } else if (!openQuote) {
            depth += /[[{]/.test(character) ? 1 : -1;
            if (depth === 0) return pattern.lastIndex;
        }
    }
    return text.length;
}
