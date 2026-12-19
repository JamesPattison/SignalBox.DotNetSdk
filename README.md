# Pattisoft.Signalbox.Server

The OpenFeature server provider for **Signalbox**, Pattisoft's self-hosted feature flag service. A .NET service downloads its environment's flags and rules once with a **server key**, then evaluates every flag in-process with the same engine as the Signalbox API, so lookups are fast and keep working while the API is unreachable.

Version 0.1.0 (see `CHANGELOG.md`). Nothing is published while Signalbox is local-only.

## Install

Pack it and add the folder as a local NuGet source:

```bash
dotnet pack Pattisoft.Signalbox.Server -c Release -o artifacts
# in your service: a nuget.config source pointing at that folder (and one for this repository's vendor/,
# which holds Pattisoft.Signalbox.Evaluation), then
dotnet add package Pattisoft.Signalbox.Server --version 0.2.0
```

The Signalbox samples (`signalbox-samples/dotnet-api`) vendor both `.nupkg` files this way.

## Use it

```csharp
using OpenFeature;
using Pattisoft.Signalbox.Server;

await Api.Instance.SetProviderAsync(new SignalboxServerProvider(new SignalboxServerOptions
{
    BaseUrl = new Uri("http://localhost:5080/"),
    ServerKey = builder.Configuration["Signalbox:ServerKey"]!, // from user secrets or the environment, never source control
}));

var flags = Api.Instance.GetClient();
var context = EvaluationContext.Builder().SetTargetingKey("user-bob").Set("country", "GB").Build();
var newCheckout = await flags.GetBooleanValueAsync("new-checkout", false, context);
```

- **Server key.** Create one in the admin UI (Keys › New key › Server SDK key). It downloads every flag and rule of its environment, so treat it as a secret. The API refuses it from browsers.
- **Local evaluation.** After the first download, lookups run in-process with the same engine as the API and never wait on the network. Results match the API's evaluate endpoint, except that the variant is the variation's index (`"0"`, `"1"`) rather than its display name.
- **Never put a server key in a browser app.** The API refuses server keys on requests that carry an `Origin` header, so a key pasted into a web app fails instead of leaking rules. Browsers use client keys and `@pattisoft/signalbox-web-provider`.

## Staying fresh

- **Polling.** Every `PollInterval` (30 s) the provider asks for the snapshot with `If-None-Match`; an unchanged environment costs a bodiless `304`.
- **Streaming** (on by default). The provider listens to `GET /sdk/v1/stream`. A `changed` notice polls at once, so a save in the admin reaches the service in well under a second. Notices that arrive during a poll queue one more poll. A dropped stream reconnects after 1 s, doubling to 30 s; 45 s without even a heartbeat counts as dropped; `401`/`403` stops streaming for good (polling carries on).
- **Events.** A new snapshot emits `PROVIDER_CONFIGURATION_CHANGED` with the keys of flags added, removed or changed (a segment-only change emits it with no keys).

## Usage reports

The provider counts each lookup of a flag in its snapshot, by flag and served variation, and posts the counts to `POST /sdk/v1/usage` every `UsageInterval` (60 s) and once on shutdown. The admin uses them to show which flags are still read and which only ever serve one value.

- Counts only: no context, no targeting keys, no values.
- Counting is lock-free and never slows a lookup. Unknown flags and lookups before the first snapshot aren't counted; a served default (type mismatch) counts as no variation.
- At most 1,000 distinct (flag, variation) pairs are kept between reports.
- A network error, timeout or `5xx` keeps the counts for the next report; a `4xx` drops them. Reporting never throws into your code.
- `SendUsage = false` turns it off.

## When things go wrong

| What happens | What the provider does |
| --- | --- |
| The API is down at start-up | Setting the provider doesn't throw. Status Error; every flag returns your default with `PROVIDER_NOT_READY`; it retries every poll interval and becomes Ready (event `PROVIDER_READY`) on the first success. |
| A poll fails later (network, timeout, `5xx`, a revoked key, a body that isn't a snapshot) | Keeps serving the last snapshot. Emits `PROVIDER_STALE` once, then `PROVIDER_READY` when a poll succeeds again. |
| The API's database is down | Nothing visible: the API serves the snapshot from memory. |
| The stream drops or is refused | Status doesn't change; polling keeps flags fresh within the poll interval. |
| A flag is missing, has another type, or there is no targeting key | Your default, with `FLAG_NOT_FOUND`, `TYPE_MISMATCH` or `TARGETING_KEY_MISSING`. |
| Anything unexpected inside an evaluation | Your default, with `GENERAL`. Evaluations never throw. |

## Options

| Option | Default | |
| --- | --- | --- |
| `BaseUrl` | (required) | The API, such as `http://localhost:5080/` |
| `ServerKey` | (required) | The environment's server key (`sbs_…`) |
| `PollInterval` | 30 s | At least 1 s |
| `Streaming` | `true` | Listen for change notices |
| `RequestTimeout` | 10 s | Per snapshot or usage request |
| `SendUsage` | `true` | Report flag usage counts |
| `UsageInterval` | 60 s | At least 1 s |
| `HttpClient` | one the provider owns | Bring your own (for example from `IHttpClientFactory`) |
| `TimeProvider` | system clock | For tests |

## Build and test

```bash
dotnet build
dotnet test
```

Requires the .NET 10 SDK (`global.json`). The engine package `Pattisoft.Signalbox.Evaluation` is vendored in `vendor/`; after it changes in `../Api`, run `scripts/update-engine.sh` (or `.ps1`).

## Licence

Proprietary: see `LICENSE`. Third-party packages are listed in `THIRD_PARTY_NOTICES`.
