## What changed

## Why

## How it was tested

## Security impact

## Linked issue

#

## Self-review

- [ ] `dotnet build` passes with zero warnings
- [ ] All tests pass (`dotnet test`)
- [ ] New behaviour has tests
- [ ] No secrets, server keys or real data; nothing logs a server key, snapshot body or context value
- [ ] `dotnet list package --vulnerable --include-transitive` reports nothing
- [ ] New packages are permissive (MIT, BSD, Apache-2.0) and recorded in `THIRD_PARTY_NOTICES`
- [ ] AGENTS.md conventions followed
- [ ] `CHANGELOG.md` updated
