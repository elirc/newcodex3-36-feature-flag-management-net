# Feature Flag .NET Upskill Notes

## Core patterns

- Use deterministic hashing for percentage rollouts.
- Keep environment config and SDK keys separate.
- Treat flag mutations as production changes and audit them.
- Evaluate rule data with a typed evaluator, not arbitrary code.

## Production checklist

- Add SDK key authentication.
- Add audit events for every flag mutation.
- Add cache invalidation or streaming updates.
- Add variants and typed rule builder.

## Interview prompts

- Why is `Random` wrong for rollout evaluation?
- How do SDK keys differ from admin credentials?
- What happens when cached flag config is stale?
