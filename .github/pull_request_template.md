## What does this change?

<!-- One or two sentences: what and why. -->

## How did you check it?

<!-- Tests you ran, requests you sent, screenshots. Real output, not "it works". -->

- [ ] `dotnet build QuotesApi.slnx` has no warnings
- [ ] `dotnet test QuotesApi.slnx --filter "Category!=E2E"` passes
- [ ] No secrets, tokens, `.env` or `.db` files in the diff

## This is solid / needs eyes

**This is solid** (I tested it and I'm confident):

-

**Needs eyes** (please look closely here):

-

## Doubts

<!-- Things I am unsure about, shortcuts I took, questions for the reviewer. Honest doubts are welcome. -->

-

## Deploy impact

- [ ] None
- [ ] Touches `infra/`, `azure.yaml` or `.azure/` (explain: could this change the live URL or Azure resources?)
