# #0006 [SDK] Cap usage counts at the API's limit

Type: Bug
Found by: Stage 8 final review
Status: Done

## What changes and why

The API refuses a usage report if any entry's count is over 1,000,000, and the SDK drops a refused report. A flag read that often between reports, or counts kept through an API outage, made every report fail. The flag never got a "Last used" time, and the admin said it was unused. Counts are now capped at 1,000,000 per entry: the flag is still marked used, and its read count is a lower bound.

## Acceptance criteria

- Given a flag read 2,500,000 times since the last report, when the report is taken, then its entry's count is 1,000,000.

## Self-review

- [x] Test written first and seen to fail: `Take_WithCountOverTheApiLimit_ShouldCapItAtOneMillion`
- [x] Full suite green twice: 58 passed
- [x] Version 0.2.1, `CHANGELOG.md` updated, package packed to `artifacts/`
