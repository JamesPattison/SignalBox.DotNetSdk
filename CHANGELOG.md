# Changelog

All notable changes to `Pattisoft.Signalbox.Server` are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- `SignalboxServerProvider`, an OpenFeature server provider: downloads the environment's snapshot from `GET /sdk/v1/snapshot` with a server key and evaluates flags locally with the API's engine (no request per lookup). Reasons match the API's; the variant is the variation index. Missing targeting key, unknown flags and wrong types return the caller's default with the OpenFeature error code. If the API is down at start-up, flags serve defaults with `PROVIDER_NOT_READY` and the download is retried each poll interval until Ready. (#0002)
- Repository set-up: AGENTS.md, SDLC, threat model, issues, CI workflow, central package versions, and the vendored `Pattisoft.Signalbox.Evaluation` 0.7.0 engine. (#0001)
