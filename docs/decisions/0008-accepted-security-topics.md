# ADR-0008: Topics that are not security problems

**Date**: 2026-12-29
**Status**: proposed
**Deciders**: maintainer

## Context

Reviews raised the same security topics repeatedly.

## Decision

These are not treated as security problems:

- Users can consent to foreign apps requesting the API scope `access_as_user`.
- Access in staging that someone with write access created can outlive its pull request.
- The display name of the staging test account can appear in state or logs.
- School and class can appear in page and API URLs. Survey answers must stay out of URLs and logs.

## Alternatives Considered

### Alternative 1: Handle them as security findings
- **Pros**: closes these paths
- **Cons**: extra work
- **Why not**: the maintainer does not consider them problems

## Consequences

Reviewers don't raise these topics again.
