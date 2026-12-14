# 0003: Rich domain model

**Status:** Accepted

## Context
Quote rules (author length, text length) lived in three places that had already drifted apart: a validator (author up to 100),
the EF configuration (max length 100) and the spec (author up to 200). Any code that could `new Quote { ... }` could skip the rules.
Hard-deleting a quote also left collection items pointing at a row that no longer existed. See `docs/WHY.md`.

## Decision
- `Quote` is created only through `Quote.Create`, which returns a result (a quote or an error), not an exception for bad input.
  `Text` is immutable. Deleting is a soft delete (`IsDeleted`), hidden by a query filter.
- `Collection` is an aggregate: name 3 to 80 characters, at most 50 items, no duplicate quote, immutable `CollectionItem`, changed only through
  `AddItem` and `RemoveItem`. Breaking a rule throws `DomainException`, which the API turns into a 400 ProblemDetails.
- The rules are tested in `Quotes.Tests.Domain` with no database, fixtures or mocks.

## Consequences
- The rules exist once, and an invalid object cannot be built, so rules are tested in milliseconds without a database.
- EF Core needs private constructors and owned/backing fields; entities are less convenient to build in a test than a plain object.
- Soft delete means rows stay; reads must go through the filtered queries.
