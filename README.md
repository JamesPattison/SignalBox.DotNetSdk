# Pattisoft.Signalbox.Server

The OpenFeature server provider for **Signalbox**, Pattisoft's self-hosted feature flag service. A .NET service downloads its environment's flags and rules once with a **server key**, then evaluates every flag in-process with the same engine as the Signalbox API, so lookups are fast and keep working while the API is unreachable.

Status: in development (see `CHANGELOG.md`).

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
- **If the API is down at start-up**, setting the provider doesn't throw: flags return your defaults with `PROVIDER_NOT_READY`, the provider status is Error, and it retries every poll interval until it is Ready.

| Option | Default | |
| --- | --- | --- |
| `BaseUrl` | (required) | The API, such as `http://localhost:5080/` |
| `ServerKey` | (required) | The environment's server key (`sbs_…`) |
| `PollInterval` | 30 s | At least 1 s |
| `Streaming` | `true` | Listen for change notices |
| `RequestTimeout` | 10 s | Per snapshot request |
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
