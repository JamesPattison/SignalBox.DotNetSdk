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

Filled in as the provider lands (#0002, #0003).

## Gaps

- **No response integrity beyond TLS.** Snapshots aren't signed; a compromised API or TLS-terminating proxy can serve any rules. Acceptable while flags never gate security.
- **The snapshot holds segment members' keys in memory.** A memory dump of the service reveals them; the same is true of any data the service holds.
