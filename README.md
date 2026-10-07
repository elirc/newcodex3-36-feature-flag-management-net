# 36. Feature Flag Management (.NET + React)

An ASP.NET Core (`net8.0`) and React TypeScript learning app for feature flags: rollout percentages, deterministic SHA-256 bucketing, targeting rules, and SDK evaluation. It is the .NET twin of `newcodex3-36-feature-flag-management`.

## What is inside

| Path | What it is |
| --- | --- |
| `server/Program.cs` | The whole minimal API in 54 lines: list flags, PATCH `enabled`/`rollout`, `POST /sdk/evaluate` |
| `server/FeatureFlagManagement.Api.csproj` | Web SDK, `net8.0`, no package references |
| `client/` | A hardcoded flag console mock; it does not call the API |
| `docs/upskill.md` | Trace, the cross-stack bucketing mismatch, findings, exercises |

**Worth knowing first:** this twin turns the hash into a bucket differently from the TypeScript app (2 little-endian bytes versus 4 big-endian bytes), so the two put the same user in different buckets. Rollouts are clamped rather than validated, rule operators are ignored, and SDK keys, environments, and audit are not implemented.

Inferred and not run: `dotnet run --project server` with a .NET 8 SDK.

Start with [docs/upskill.md](docs/upskill.md).
