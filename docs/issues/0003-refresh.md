# #0003 [SDK] Keep the snapshot fresh by polling and streaming

Type: Story
Points: 5
Status: Done

## What changes and why

A service must see flag changes without a restart. The provider polls with ETags and, by default, listens to the API's change stream so a save in the admin reaches the service in under a second. It tells the application what happened through OpenFeature events, and keeps serving the last snapshot when the API is unreachable.

## Acceptance criteria

- Given a loaded snapshot, when 30 s pass, then the provider polls with `If-None-Match: W/"<version>"`; a `304` keeps the snapshot and emits nothing.
- Given a poll returns a new snapshot, then `PROVIDER_CONFIGURATION_CHANGED` is emitted with the keys of flags added, removed or with a new version, and evaluations use the new rules.
- Given polls start failing, then `PROVIDER_STALE` is emitted once and the last snapshot keeps serving; when a poll succeeds again, `PROVIDER_READY` is emitted.
- Given streaming, when a `changed` notice arrives, then a poll is sent at once; notices arriving during a poll queue exactly one more poll.
- Given the stream ends, then it reconnects after 1 s, then 2 s; given 45 s without data, it reconnects; given heartbeats every 15 s, it stays open; given `401`, it never reconnects and polling continues.
- Given stream failures alone, then no status event is emitted. Given `Streaming = false`, no stream is opened.
- Given `ShutdownAsync`, then no further polls or stream connections are made and the open stream is closed.
- Given a CRLF split across reads, the event parser dispatches one message (the Stage 6 web provider bug, not repeated here).

## Self-review

- [x] `dotnet build` passes with zero warnings
- [x] All tests pass (`dotnet test`): 41 passed, eight runs in a row; the CRLF test was checked to fail with the Stage 6 logic
- [x] Live check: a console app with `dev-server-key` against the local API saw `ConfigurationChanged [new-checkout]` 8 ms after an admin save (flag restored afterwards)
- [x] New behaviour has tests
- [x] No secrets, server keys or real data
- [x] `dotnet list package --vulnerable --include-transitive` reports nothing
- [x] No new packages
- [x] `CHANGELOG.md` updated
