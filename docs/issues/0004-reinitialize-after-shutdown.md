# #0004 [SDK] A provider set again after shutdown never refreshes

Type: Bug
Found by: Stage 7 final review
Status: Done

## What changes and why

OpenFeature shuts a provider down when another replaces it, and initializes it again if the application sets it back. The provider cancelled its background work once and never restarted it, so after a second `InitializeAsync` it reported Ready but never polled or streamed again (or, if the download failed, stayed in Error with nothing retrying). It now starts polling and streaming again on each initialization after a shutdown; after disposal it never does.

## Acceptance criteria

- Given a provider that was initialized and shut down, when it is initialized again, then it polls every interval again.

## Self-review

- [x] `dotnet build` passes with zero warnings
- [x] `Initialize_AfterShutdown_ShouldRefreshAgain` failed without the fix and passes with it; suite 42/42, five runs in a row
- [x] No secrets or real data
- [x] `CHANGELOG.md` updated
