# Pattisoft.Signalbox.Server

The OpenFeature server provider for **Signalbox**, Pattisoft's self-hosted feature flag service. A .NET service downloads its environment's flags and rules once with a **server key**, then evaluates every flag in-process with the same engine as the Signalbox API, so lookups are fast and keep working while the API is unreachable.

Status: in development (see `CHANGELOG.md`). Usage comes with the provider (#0002).

## Build and test

```bash
dotnet build
dotnet test
```

Requires the .NET 10 SDK (`global.json`). The engine package `Pattisoft.Signalbox.Evaluation` is vendored in `vendor/`; after it changes in `../Api`, run `scripts/update-engine.sh` (or `.ps1`).

## Licence

Proprietary: see `LICENSE`. Third-party packages are listed in `THIRD_PARTY_NOTICES`.
