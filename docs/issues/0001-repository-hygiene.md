# #0001 [SDK] Set up the .NET SDK repository

Type: Story
Points: 2
Status: Done

## What changes and why

Stage 7 adds a .NET server SDK so backend services can read Signalbox flags. It is a new component, so it gets its own repository (decision D3) with the same Stage 0 hygiene as the others: standing orders, licence, SDLC, threat model, issues, CI and central package versions. The engine is not copied: `Pattisoft.Signalbox.Evaluation` is packed by `signalbox-api` and vendored here as a `.nupkg`, so the API and the SDK evaluate with the same code.

## Acceptance criteria

- Given a fresh clone, when `dotnet build` runs, then it restores OpenFeature from nuget.org and the engine from `vendor/`, and builds with zero warnings (warnings are errors).
- Given the repository, then AGENTS.md carries the standing orders copied from `signalbox-api`, and LICENSE, THIRD_PARTY_NOTICES, docs/sdlc.md, docs/threat-model.md, docs/issues/ and .github/ exist.
- Given the engine changes in `../Api`, when `scripts/update-engine` runs, then the package is repacked, vendored and restored.

## Self-review

- [x] `dotnet build` passes with zero warnings
- [x] All tests pass (`dotnet test`): no tests yet; the provider comes in #0002
- [x] No secrets, server keys or real data
- [x] `dotnet list package --vulnerable --include-transitive` reports nothing
- [x] New packages are permissive and recorded in `THIRD_PARTY_NOTICES`
- [x] `CHANGELOG.md` updated
