---
name: adr
description: Write or change an architecture decision record (ADR) in docs/decisions/. Use whenever a decision record is added or changed, or a review comment asks for one.
---

# Architecture decision records

Decision records live in `docs/decisions/NNNN-<slug>.md`. Use the next free number; never reuse one.

## Rules

- **Short:** about one screen. Add details only when the maintainer asks for them, and no implementation details such as error messages.
- **Say everything once.** Don't repeat a point in another section.
- **Risks:** list only those that are real now.
- **Don't record who proposed what.** The record states the decision, not its history.
- **Status:** a record that is new, or not yet accepted, is `proposed`. Changing an `accepted` record sets the status of the whole record to `proposed update`. Only the maintainer sets `accepted`. On acceptance, also remove proposal wording (e.g. a heading "Proposal", "if accepted").
- **Deciders:** a role, e.g. "maintainer", never a name.
- **Only what is verified**, with links to official docs. Mark anything else as not verified.

## Template

```markdown
# ADR-NNNN: [Decision Title]

**Date**: YYYY-MM-DD
**Status**: proposed | proposed update | accepted | deprecated | superseded by ADR-NNNN
**Deciders**: [roles involved, e.g. maintainer]

## Context

What is the issue that we're seeing that is motivating this decision or change?

[2-5 sentences describing the situation, constraints, and forces at play]

## Decision

What is the change that we're proposing and/or doing?

[1-3 sentences stating the decision clearly]

## Alternatives Considered

### Alternative 1: [Name]
- **Pros**: [benefits]
- **Cons**: [drawbacks]
- **Why not**: [specific reason this was rejected]

## Consequences

What becomes easier or more difficult to do because of this change?

### Positive
- [benefit]

### Negative
- [trade-off]

### Risks
- [risk and mitigation]
```

Open questions, if any, go in a short list at the end.
