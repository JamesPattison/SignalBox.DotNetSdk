# AGENTS.md — signalbox-dotnet-sdk

> **Signalbox** by **Pattisoft**. This repository holds the NuGet package `Pattisoft.Signalbox.Server`: the OpenFeature server provider that .NET services use to read Signalbox flags. It downloads the environment's flags and rules with a server key and evaluates them in-process with the same engine as the API. The API, the product docs (design brief, decisions, threat model) and the end-to-end demo instructions live in `signalbox-api` (`..\Api`).
> **Signalbox** by **Pattisoft**. This repository holds the npm package `@pattisoft/signalbox-web-provider`: the OpenFeature web provider that React and Angular apps use to read Signalbox flags. The API, the product docs (design brief, decisions, threat model) and the end-to-end demo instructions live in `signalbox-api` (`..\Api`).

> Canonical copy: signalbox-api AGENTS.md › Standing orders. Keep this section in step with it.

## Standing orders

These apply to every task. If a request conflicts with one, say so and ask; don't quietly pick one.

### Work tracking

- Every change starts from an issue in the tracker. Nothing is built without one.
- Work is a **Story**, estimated when it's created with Story Points 1, 2, 3, 5 or 8. A real defect is a **Bug**: record who found it, leave it unestimated, and never convert it to a Story. Don't create "Task" issues.
- Each Story has a plain description of what changes and why, and **Given / When / Then** acceptance criteria. A change that spans areas gets one Story per area, titled `[DB] ...`, `[API] ...`, `[Web] ...`, `[Core] ...`.
- A design change gets **new** issues. Never retitle, rewrite or reopen an existing issue; touch one only to change its status, or when the developer names it. A replaced issue is closed as superseded, with a comment linking its replacement.
- Keep status in step with the work: **In Progress** when you start it or open its PR, **Done** when every PR for it has merged.
- A finished change gets its issue, commit and PR in the same session. Never leave finished work uncommitted.
- Until a GitHub remote exists, Stories live in this repository's `docs/issues/` and PRs are local squash-merges — see `docs/sdlc.md`. Cross-repository references use `pattisoft/<repo>#<n>`.

### Branches, commits and PRs

- `master` is the default branch (protected once a remote exists). Branch from it as `feature/<issue>-<short-name>` (`bugfix/<issue>-<short-name>` for a Bug).
- PR title: `#<issue> | <what changes, as a plain sentence> (Core|DB|API|Web)`.
- Within a change the order is DB migration, then API, then web. A web PR merges only after the API it needs has merged.
- Fill in the PR template: what changed, why, how it was tested, security impact, linked issue. Write the description to a file and pass it by path; then read the PR back to check it.
- Commits are signed and use Conventional Commit messages (`feat:`, `fix:`, `test:`, `docs:`, `chore:`).
- Merge only when every required check is green and the review is done: **squash**, delete the source branch, merge message `<PR title> (#<n>)`. Never set auto-complete.
- No one approves their own PR. While there's only one developer, the self-review checklist in the PR template is mandatory and recorded on the PR (see `docs/sdlc.md`).
- After every push, read the PR's review and code-scanning threads. Fix real findings; reply on the thread when something is by design. If a check still fails because something is by design, ask the developer before merging.
- A red build: fix review comments first, then failing tests, then coverage.
- One issue per PR. Keep PRs small enough to review in one sitting.
- Whenever you mention a PR, a CI run or anything a person must act on, give its full link.

### Environments, data and secrets

- This product runs **locally only** for now. Never deploy anything, and never run infrastructure tools (`terraform apply` and the like).
- Seed and test data are **fake**. Never put real customer data, real user data, or anything from any employer's systems, code, tickets or documents into this repo.
- The **Demo** project in the local database is safe to reset and reseed. Never reset a database you didn't create.
- Never print or commit secrets, keys or connection strings. Locally they live in `dotnet user-secrets` or an uncommitted `.env`.

### Built to be licensed

Signalbox starts as a local demo but may be licensed and installed by customers on their own infrastructure. Every change must keep that possible:

- One customer per install, with their own database. No multi-tenancy, no Pattisoft-hosted dependency, no data leaving the install.
- All configuration from environment variables or config files. Never hard-code hosts, ports, origins, identity providers or connection strings.
- Migrations are forward-only and safe to run on an existing install. Never edit a merged migration.
- No telemetry, analytics or update checks unless a setting turns them on, off by default.
- Licensing code, when it arrives, lives behind one interface. **Flag evaluation must never fail or degrade because of licensing.** Development runs with a built-in development licence.

### Local working copy

- Branch in place. No git worktrees and no new top-level folders.
- Another session or person may have uncommitted work in the checkout. Don't stash, reset or switch branches away from it: stage only your own files by name, or ask.

### Dependencies and licensing

This product will be sold, so every dependency must be safe to ship.

- The product is proprietary: `LICENSE` reads `Copyright (c) 2026 Pattisoft. All rights reserved.` Never add an open-source licence file, licence headers that contradict it, or code you can't relicense.
- Only add packages under permissive licences: MIT, BSD, Apache-2.0. Record each new one in `THIRD_PARTY_NOTICES` in the same PR.
- **Banned:** anything GPL, AGPL, RPL or commercial-only; MediatR 13+; AutoMapper 15+; FluentAssertions 8+; MassTransit 9+. Use AwesomeAssertions for assertions.
- Never copy code from Unleash (AGPLv3) or Flipt v2 (Fair Core License). Code from MIT/BSD/Apache projects may be adapted with attribution in `THIRD_PARTY_NOTICES`.

### Tests

- Agents write tests themselves in the main session, not through sub-agents, and run them before raising the PR.
- Names say what things are (`OtherProjectId`, `AliceUserKey`, `CheckoutFlagKey`), never `T1`, `R1` or `A1` shorthand. Every fixture property gets a doc comment.

### Wording

Use the product's vocabulary consistently in code, UI text, issues and docs:

| Say | Not |
| --- | --- |
| flag | toggle, switch, feature |
| variation | value, option (for a flag's possible values) |
| rule, clause | condition, filter |
| segment | group, audience |
| project, environment | app, stage |
| client key | API key, token (for browser keys) |
| server key | API key, SDK key, secret (for `sbs_` keys) |
| evaluation context | user object, attributes bag |

---

## 1. What this package is

A server-side OpenFeature provider. `InitializeAsync` downloads the environment's snapshot (every flag and segment) from the API's `GET /sdk/v1/snapshot` with a server key (`X-Server-Key`). Evaluations then run locally and synchronously with `Pattisoft.Signalbox.Evaluation`, the engine the API itself uses, so results match the API's. The provider refreshes the snapshot by polling with ETags and, by default, by listening to `GET /sdk/v1/stream` for change notices.

The wire format is `FlagSnapshotJson`, which lives in the engine (`signalbox-api`, `Signalbox.Evaluation/Serialization`). A format change lands in `signalbox-api` first; this repository then vendors the repacked engine (`scripts/update-engine`).

## 2. Layout

```
Pattisoft.Signalbox.Server/
  SignalboxServerProvider.cs   the provider: lifecycle, resolution, events
  SignalboxServerOptions.cs
  Http/                        snapshot requests and the change stream
  Evaluation/                  OpenFeature context → engine context; engine result → ResolutionDetails
  Refresh/                     polling, streaming and back-off
tests/
  Pattisoft.Signalbox.Server.Tests/   NUnit; Fakes/ holds the fake Signalbox HTTP handler
  fixtures/sdk-snapshot.json          a snapshot captured from the real API
vendor/                        Pattisoft.Signalbox.Evaluation .nupkg, packed from ../Api
docs/                          sdlc.md, threat-model.md, issues/
```

## 3. .NET conventions

- .NET 10, nullable on, warnings as errors, `AnalysisLevel` latest-recommended. One type per file, named after it.
- The package depends on `OpenFeature` and `Pattisoft.Signalbox.Evaluation` only. Nothing else at runtime.
- **No logging of secrets.** The server key, snapshot bodies and evaluation context values never appear in a log, an exception message or an event payload. Option errors name the option, never its value.
- The provider never throws into callers. Evaluation methods return the caller's default with an OpenFeature error code; background refresh failures are caught.
- Flag lookups never block on I/O: the current snapshot lives in one field that is swapped atomically, and evaluation reads it without locks.
- Time goes through `TimeProvider` and HTTP through an injectable `HttpClient`, so tests run with fake time and a fake handler.
- Public API changes follow semver and get a `CHANGELOG.md` line.

## 4. Testing

- NUnit with AwesomeAssertions, in `tests/`. The HTTP handler and time are faked (`Fakes/`, `FakeTimeProvider`), never the code under test.
- Test names read `Method_Condition_ShouldExpectation`. Each test has `// Arrange`, `// Act`, `// Assert` comments.
- Names say what things are (`BobUserKey`, `CheckoutFlagKey`), never `t1` or `a1`.
- `tests/fixtures/sdk-snapshot.json` is a snapshot captured from the real API; a contract test keeps it readable and evaluates it. Recapture it when the format changes.

## 5. Build, run, test

```bash
dotnet build
dotnet test
dotnet list package --vulnerable --include-transitive
```

After the engine changes in `../Api`: `scripts/update-engine.sh` (or `.ps1`) repacks it, vendors the `.nupkg` and restores.

## 6. Anti-patterns — do NOT do these

- Logging, or putting the server key, a snapshot body or a context value into any message.
- Using a server key in a browser app, or sending an `Origin` header with it (the API refuses it).
- `Thread.Sleep`, `DateTime.UtcNow` or `Task.Delay` without the injected `TimeProvider`.
- Locking around evaluation, or awaiting I/O inside a resolve method.
- Copying engine code into this repository instead of vendoring the package.
- Running `dotnet nuget push` (nothing is published while the product is local-only).

## 7. When in doubt

Read the API's `docs/design-brief.md`, `docs/superpowers/specs/2026-12-18-signalbox-v1-decisions.md` and `docs/superpowers/specs/2026-12-19-signalbox-stage7-design.md`. If a request conflicts with a standing order, say so and ask.
