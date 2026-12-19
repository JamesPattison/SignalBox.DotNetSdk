# Threat model — Pattisoft.Signalbox.Server

The provider runs inside a customer's .NET service. It downloads the environment's whole snapshot (every flag, rule and segment, including segment member keys) with a server key and evaluates flags locally. The API's own threat model (`signalbox-api/docs/threat-model.md`) covers the server side of this boundary: server keys, the `Origin` refusal, ETags and the stream cap.

Reviewed at the end of every stage, and in any change that adds a request or a stored value (see [sdlc.md](sdlc.md)).

## Assets

| Asset | Where it lives | Sensitivity |
| --- | --- | --- |
| Server key | The service's configuration (user secrets, environment variable or vault) and each request's `X-Server-Key` header | **Secret.** It downloads every flag and rule of an environment, including segment members' keys. Never in source control, logs or a browser. |
| Snapshot | Memory only | Every rule and segment member key of the environment. Never written to disk or logged. |
| Evaluation context | Memory, per call | The service's own user data. Never sent anywhere: evaluation is local. Never logged. |

## Trust boundaries

1. **Service ↔ API.** The provider trusts the API it was configured with over HTTPS (in production). Responses are still validated, because a proxy or a broken deployment can return anything.
2. **Provider ↔ the host service.** The provider runs with the service's privileges and can't defend against the service itself.

## Threats and mitigations

| STRIDE | Threat | Mitigation | Proved by |
| --- | --- | --- | --- |
| Information disclosure | The server key leaks through an exception, a log or a URL | No logging; option errors name the option and never its value; keys with spaces or control characters are refused before any request; the key travels in the `X-Server-Key` header, never the URL | `SignalboxServerOptionsTests` › `Constructor_WithInvalidOptions_ShouldNotEchoServerKey`, `ProviderResolutionTests` › `Initialize_ShouldFetchSnapshotWithServerKeyAndNoOrigin` |
| Information disclosure | Evaluation context values leave the service | Evaluation is local: after the snapshot download, resolving flags sends no requests at all | `ProviderResolutionTests` › `ResolveBoolean_ShouldEvaluateLocallyWithoutRequest` |
| Tampering | A hostile or broken body (HTML from a proxy, truncated JSON) replaces good rules | The body must deserialize as a complete snapshot (`FlagSnapshotJson`, required fields enforced); anything else is a failed fetch and the last snapshot keeps serving | `SnapshotClient` (`JsonException` → Failed); engine tests in signalbox-api |
| Tampering | A served value of the wrong type reaches app code | A value of another JSON type, a non-finite number or an integer that doesn't fit returns the caller's default with `TYPE_MISMATCH` | `ProviderResolutionTests` › `Resolve_WithWrongType_ShouldReturnDefaultWithTypeMismatch` |
| Denial of service | The API is down when the service starts, and the service crashes or hangs | Start-up never throws into the application: flags serve the caller's defaults with `PROVIDER_NOT_READY` and the download is retried each poll interval; requests time out (10 s by default) | `ProviderStartupTests` › `Initialize_WhenApiDown_ShouldServeDefaultsThenBecomeReady` |
| Denial of service | A broken flag or engine bug throws inside a request handler | Resolution catches everything and returns the caller's default with `GENERAL` | `SignalboxServerProvider.Resolve` |

## Gaps

- **No response integrity beyond TLS.** Snapshots aren't signed; a compromised API or TLS-terminating proxy can serve any rules. Acceptable while flags never gate security.
- **The snapshot holds segment members' keys in memory.** A memory dump of the service reveals them; the same is true of any data the service holds.
