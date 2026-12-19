# #0005 [SDK] Report flag usage

Type: Story
Points: 3
Status: Done

## What changes and why

Signalbox Stage 8 spec D3. The admin shows which flags are still read, so teams can find flags ready to remove from code. Backend lookups never reach the API, so the provider counts them and reports the counts.

## Acceptance criteria

- Given a lookup of a flag in the snapshot, then it is counted under the flag key and the served variation index; a served default (type mismatch) counts as `null`. Unknown flags and lookups before the first snapshot aren't counted.
- Given 8 threads reading at once, then every read is counted, and counting never takes a lock.
- Given `UsageInterval` (default 60 s, at least 1 s), then counts are posted to `/sdk/v1/usage` with the server key on that interval and once on shutdown. Nothing is sent when nothing was counted.
- Given a network error, timeout or `5xx`, then the counts are kept for the next report; given a `4xx`, they're dropped. Nothing throws into the host.
- Given more than 500 pairs, then they're split across reports. At most 1,000 pairs are kept.
- Given `SendUsage = false`, then nothing is counted or sent.

## Self-review

- [x] `UsageCounterTests`, `ProviderUsageTests` and two options tests, watched failing to build before the code existed
- [x] The fake API answers usage reports apart from snapshot requests (202 by default), so the existing tests are unchanged
- [x] Test interval is 7 s, not 10 s: the 10 s request timeout arms timers of its own on the fake clock
- [x] Full suite green: 57 tests, three runs in a row
- [x] README, CHANGELOG, version 0.2.0
