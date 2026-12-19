# #0002 [SDK] OpenFeature server provider with local evaluation

Type: Story
Points: 5
Status: Done

## What changes and why

.NET services need Signalbox flags without a network call per lookup. `SignalboxServerProvider` downloads the environment's snapshot with a server key (`GET /sdk/v1/snapshot`, `X-Server-Key`) and evaluates flags in-process with `Pattisoft.Signalbox.Evaluation`, the engine the API uses, so results match. Refreshing (polling with ETags, streaming, change events) follows in #0003.

## Acceptance criteria

- Given valid options, when the provider initializes, then it sends one `GET /sdk/v1/snapshot` with `X-Server-Key` and no `Origin`, and is Ready.
- Given a loaded snapshot, when flags are resolved 100 times, then no further requests are sent.
- Given the Demo snapshot, then Bob gets new-checkout true and Alice false, as the API's evaluate endpoint serves; the reason (`FALLTHROUGH`) passes through and the variant is the variation index.
- Given an unknown flag, a value of another type, or no targeting key, then the caller's default comes back with `FLAG_NOT_FOUND`, `TYPE_MISMATCH` or `TARGETING_KEY_MISSING`.
- Given the API is down at start-up, then setting the provider doesn't throw, the status is Error and flags return defaults with `PROVIDER_NOT_READY`; after a successful retry one poll interval later, the status is Ready and real values are served.
- Given a poll interval under one second, a missing or malformed server key, a bad base URL or a non-positive timeout, then construction throws an `ArgumentException` naming the option, and no message contains the key.

## Self-review

- [x] `dotnet build` passes with zero warnings
- [x] All tests pass (`dotnet test`): 22 passed; the startup test was also checked to fail with the Ready event removed
- [x] New behaviour has tests
- [x] No secrets, server keys or real data (tests use a made-up key; the fixture is the fake Demo seed)
- [x] `dotnet list package --vulnerable --include-transitive` reports nothing
- [x] No new packages beyond #0001's
- [x] `CHANGELOG.md` updated
