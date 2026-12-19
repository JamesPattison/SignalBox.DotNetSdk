# Changelog

All notable changes to `Pattisoft.Signalbox.Server` are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.2.1] - 2026-12-19

### Fixed

- A flag read more than 1,000,000 times between reports is reported as 1,000,000 instead of making the API refuse the whole report, which marked busy flags unused. Pair with Signalbox API 0.8.0, whose usage endpoint takes the largest report (500 entries) the SDK sends. (#0006)

## [0.2.0] - 2026-12-19

### Added

- Flag usage: the provider counts lookups by flag and served variation, lock-free, and posts them to `POST /sdk/v1/usage` every `UsageInterval` (default 60 s) and once on shutdown. Counts only, never context; at most 1,000 pairs; kept on network errors and `5xx`, dropped on `4xx`. `SendUsage = false` turns it off. Needs Signalbox API 0.8.0. (#0005)

## [0.1.1] - 2026-12-19

### Fixed

- A provider initialized again after a shutdown (as when an application sets it back as the OpenFeature provider) polls and streams again; it used to report Ready and never refresh. (#0004)

## [0.1.0] - 2026-12-19

### Added

- Refresh: polls every `PollInterval` with `If-None-Match` (a `304` keeps the snapshot) and, with `Streaming` on (the default), listens to `GET /sdk/v1/stream` and polls at once on a `changed` notice; notices during a poll queue one more. Reconnects after 1 s doubling to 30 s, treats 45 s of silence as a dropped stream, and stops streaming for good on `401`/`403`. A new snapshot emits `PROVIDER_CONFIGURATION_CHANGED` with the changed flag keys; a failed poll keeps serving and emits `PROVIDER_STALE` once, then `PROVIDER_READY` on recovery. `ShutdownAsync` stops both. (#0003)
- `SignalboxServerProvider`, an OpenFeature server provider: downloads the environment's snapshot from `GET /sdk/v1/snapshot` with a server key and evaluates flags locally with the API's engine (no request per lookup). Reasons match the API's; the variant is the variation index. Missing targeting key, unknown flags and wrong types return the caller's default with the OpenFeature error code. If the API is down at start-up, flags serve defaults with `PROVIDER_NOT_READY` and the download is retried each poll interval until Ready. (#0002)
- Repository set-up: AGENTS.md, SDLC, threat model, issues, CI workflow, central package versions, and the vendored `Pattisoft.Signalbox.Evaluation` 0.7.0 engine. (#0001)
