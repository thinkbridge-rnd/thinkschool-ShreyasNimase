# Why a rich Quote?

## What the rich model bought us

**One place for the rules.** Before, the Quote rules lived in three places: `QuoteValidator` (Author ≤ 100), the EF config (MaxLength 100) and the spec (Author ≤ 200). They had already drifted apart. Now `Quote.Create` is the only way to make a Quote, and the EF config reads `Quote.MaxAuthorLength`, so the rule exists exactly once.

**Rules that can't be skipped.** The validator only ran inside the POST endpoint. A seeder, an import job or a new endpoint could `new Quote { Text = <5000 chars> }` and save it. Now that line doesn't compile.

**Immutable Text by the compiler.** `Text` has a private setter and no method changes it. "Quotes can't be edited" is no longer a code-review rule; `quote.Text = "..."` is a build error.

**Failure is visible.** `Create` returns a `QuoteResult`, so the caller has to handle the error case.

## The bug it catches

With the anemic model, `DELETE /api/quotes/5` ran `_db.Quotes.Remove(quote)`. But `CollectionItem(QuoteId: 5)` has no foreign key, so every collection holding quote 5 kept pointing at a row that no longer existed. Nothing failed; the data was just silently broken.

Now delete means `quote.Delete()`: the row stays with `IsDeleted = true`, the query filter hides it from reads, and collection references never dangle.
