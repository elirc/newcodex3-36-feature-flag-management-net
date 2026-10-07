# Feature Flag .NET Upskill Notes

The whole API is [server/Program.cs](../server/Program.cs): 54 lines of ASP.NET Core minimal APIs (`net8.0`). It mirrors the TypeScript twin (`newcodex3-36-feature-flag-management`) with one important difference in how it turns a hash into a bucket. Nothing was built or run with `dotnet` for this guide. The bucket numbers below were computed in Node by reproducing `Bucket` byte-for-byte. Framework defaults are marked **(verify)**.

## 1. Program.cs Trace

| Lines | What it does | Notes |
| --- | --- | --- |
| 1-7 | Usings, builder, allow-any CORS | No auth, no health route |
| 9-13 | `new_checkout` (enabled, 25%, rule `plan eq pro`) and `ai_assist` (off) | Same seed as the TypeScript twin |
| 15 | `GET /api/flags` | Everything, to anyone |
| 16-23 | `PATCH /api/flags/{flagId}`: optional `Enabled`; `Rollout` **clamped** to 0-100 | `150` silently becomes `100`; no audit |
| 25-32 | `POST /sdk/evaluate`: find by key, kill switch, bucket, targeting via `TryGetValue` + `ToString()`, then `targeted || bucket < Rollout` | Environment ignored; `Operator` ignored |
| 36-40 | `Bucket`: `SHA256.HashData`, then `BitConverter.ToUInt16(hash, 0) % 100` | Reads 2 bytes, little-endian |
| 42-50 | `FeatureFlag` class; `Enabled` and `Rollout` settable | Rules are an immutable array |
| 51-54 | `TargetRule`, `UpdateFlag(bool?, int?)`, `EvaluateFlag(..., Dictionary<string, object?> Attributes)`, `Evaluation` | Unknown-flag responses carry `Bucket = 0` |

## 2. The Bucketing Mismatch

Both stacks hash the UTF-8 string `flagKey:userKey` with SHA-256. Then:

- **TypeScript:** parses the first 8 hex characters (4 bytes, big-endian) as an integer, mod 100.
- **.NET:** reads the first 2 bytes as a little-endian `UInt16` (on x86 and ARM, both little-endian), mod 100.

Computed in Node for `new_checkout`: `user-1` is bucket 94 in TypeScript and 58 here; `user-2` is 7 in TypeScript and 56 here. With a 25% rollout, `user-2` is *in* under TypeScript and *out* under .NET. Across 1,000 users the formulas agreed 17 times, which is chance level. If two services in one product evaluate flags with these two implementations, users see inconsistent experiences.

Secondary issue: `65536 % 100 = 36`, so buckets 0-35 each get 656 of the 65,536 possible values while 36-99 get 655. That is a skew of about 0.15%, small but avoidable by using 4 or more bytes.

Fix: choose one documented algorithm (for example "first 4 bytes, big-endian, mod 100", which matches TypeScript: `BinaryPrimitives.ReadUInt32BigEndian(hash) % 100`) and ship shared test vectors (`new_checkout:user-1 -> 94`, `new_checkout:user-2 -> 7`).

## 3. Findings

| ID | Finding | Evidence | Fix |
| --- | --- | --- | --- |
| N-F1 | Bucket formula differs from the TypeScript twin | Lines 38-39 versus TypeScript `index.ts:38-39` | Shared algorithm + vectors |
| N-F2 | Missing `attributes` likely causes a 500 | `Attributes` binds as `null`; line 30 calls `TryGetValue` on it **(verify)** | Default to an empty dictionary |
| N-F3 | Out-of-range rollout silently clamped | Line 21 | Return 400 so the admin knows |
| N-F4 | `Operator` never read | Line 30 | Typed operator switch |
| N-F5 | Environment ignored in lookup | Line 27 | Look up by `(environment, key)` derived from the SDK key |
| N-F6 | Admin and SDK routes unauthenticated; no audit | Lines 15-32 | Auth, SDK keys, audit list |
| N-F7 | Unknown flag looks like a disabled flag | Line 28 | `reason: "flag_not_found"` |

## 4. Behaviour to Expect (read, not run)

| Request | Expected |
| --- | --- |
| `{"rollout": 150}` | 200, rollout becomes 100 |
| Evaluate without `attributes` | `NullReferenceException`, so 500 **(verify)** |
| `attributes: {"plan": "pro"}` | Values bind as `JsonElement`; `ToString()` of a string element returns the raw string `pro`, so it matches **(verify)** |
| `attributes: {"plan": 5}` | `ToString()` gives `"5"`, so a rule value `"5"` would match a number. That coercion differs from TypeScript's `===` |

## 5. Cross-Stack Comparison

| Concern | .NET (this repo) | TypeScript twin |
| --- | --- | --- |
| Bucket bytes | 2, little-endian | 4, big-endian |
| `user-2` on `new_checkout` | 56 (out of 25%) | 7 (in) |
| Rollout over 100 | clamped | rejected (500 HTML, verified) |
| Missing attributes | null, likely 500 **(verify)** | defaults to `{}` |
| Attribute comparison | string form (`5` equals `"5"`) | strict `===` |
| Kill switch | yes | yes |
| Environment in lookup | ignored | ignored |

## 6. Exercises

**N1. Match the TypeScript buckets.** Goal: change `Bucket` to `BinaryPrimitives.ReadUInt32BigEndian(hash) % 100`. Check: unit tests assert `Bucket("new_checkout","user-1") == 94` and `Bucket("new_checkout","user-2") == 7`.

**N2. Null-safe attributes.** Goal: `input.Attributes ?? new()`. Check: an evaluate request without attributes returns 200.

**N3. Reject, do not clamp.** Goal: return `Results.ValidationProblem` for a rollout outside 0-100. Check: `150` returns 400 and the flag is unchanged.

**N4. Typed operators.** Goal: `rule.Operator switch { "eq" => ..., "neq" => ..., _ => throw }`, comparing `JsonElement` values by `ValueKind`. Check: a `neq` rule enables users whose plan is not `pro`, and a number attribute no longer matches a string rule.

**N5. Audit.** Goal: append `AuditEvent(FlagId, ActorId, "flag.updated", Before, After, CreatedAt)` on PATCH. Check: a rollout change records the before and after values.

## 7. Production Checklist

- SDK key authentication that implies the environment.
- Audit events for every flag mutation.
- Cache invalidation or streaming updates to SDKs.
- Variants and a typed rule builder.
- One bucketing algorithm, with test vectors shared across every SDK.

## 8. Interview Prompts

- Why is `Random` wrong for rollout evaluation?
- How do SDK keys differ from admin credentials?
- What happens when cached flag configuration is stale?
- Two services disagree on whether a user is in a rollout. What do you check first?

## Verification Notes

Refined on 2026-10-06 by reading `Program.cs`. The bucket values were computed in Node by applying `readUInt16LE(0) % 100` to the same SHA-256 digest (the TypeScript formula was confirmed against the live TypeScript server). No `dotnet` commands were run. The client is a hardcoded mock, and its `tsconfig.json` extends a base file that exists only in the parent monorepo.
