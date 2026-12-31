# What every language must do

Softly exists for more than one language. The files here are the same for all of them, and the tests of each language read them, so a change that is missing somewhere fails a check.

| File | What it says | Who checks it |
|---|---|---|
| [`checks.json`](checks.json) | Every check of the C# package, and what each other language has: its name there (`names`), checks that only that language has (`own`), what to use in its place (`instead`), or that it is still to do (`notYet`). | C#: every fluent check is listed. Others: every C# check has exactly one answer, and every name exists. |
| [`assertions.json`](assertions.json) | Values that must pass or fail a check. | Every language runs all cases of the checks that it has. |
| [`redaction.json`](redaction.json) | Texts with a secret that must be masked, texts that must stay readable, and what must be left of a text to the letter (`exact`), such as a command that people paste into a terminal. | Every language |
| [`differences.json`](differences.json) | The list of what differs between two objects, to the letter. It has numbers only, because each language writes a text in its own way. A member that is missing is `<missing>`, and `null` in C#. | Every language |
| [`reports.json`](reports.json) | The bug report of a failed test, to the letter. `{date}`, `{place}` and `{system}` stand for the parts that differ. | Every language |

Languages: `csharp` is `src/Softly`, `python` is [`python/`](../python), `typescript` is [`typescript/`](../typescript), `java` is [`java/`](../java).

## Changing something

- **A new check or a changed rule:** add the case here first, and then change every language in the same pull request. If a language has to wait, add the check to its `notYet` and an item to the [backlog](../docs/BACKLOG.md).
- **A bug in one language:** add its case here. The other languages often have the same bug.
- **A case that only one language can have,** such as how Python prints a dictionary, goes in the tests of that language.
- **The report** is the same everywhere, except for how a value, a file and a stack trace look in the language. The short list, for people who turn the reports off, has the same parts too: how many failed, then for each failure `[FAIL]`, `Assertion #n`, `Expected`, `Actual`, `Location` and `Message`.
- Never delete or weaken a case to get a language to pass.

The packages have their own versions, because they are released at different times.
