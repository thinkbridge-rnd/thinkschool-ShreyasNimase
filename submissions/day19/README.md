# Day 19: Service Bus topic, idempotent handlers and the dead-letter queue

When a quote is deleted, the Quotes API publishes `QuoteDeleted` to an Azure Service Bus topic. Two subscriptions each
get a copy: `cleanup` removes the quote from collections, and `audit` writes a log line.

Tested against a real Azure namespace with the API running locally, then deployed to Azure Container Apps and checked there.

| Asked for | Where |
|---|---|
| Topic with two subscriptions | `quote-events`, with `cleanup` and `audit` |
| Competing-consumer worker | [QuoteDeletedConsumer.cs](../../src/QuotesApi/Messaging/QuoteDeletedConsumer.cs), [log](competing-consumers-log.txt) |
| Idempotent handlers | [QuoteDeletedHandler.cs](../../src/QuotesApi/Messaging/QuoteDeletedHandler.cs), [ProcessedMessageStore.cs](../../src/QuotesApi/Repositories/ProcessedMessageStore.cs), [log](idempotency-log.txt) |
| Poison message in the dead-letter queue | [screenshot](dead-letter-queue.png), [log](dead-letter-log.txt) |
| Publisher | [ServiceBusQuoteDeletedPublisher.cs](../../src/QuotesApi/Messaging/ServiceBusQuoteDeletedPublisher.cs) |

## How it works

```
DELETE /api/quotes/{id} -> save -> publish QuoteDeleted -> topic quote-events
                                                            |-- cleanup: worker 1 or worker 2
                                                            `-- audit:   one worker
```

1. The API saves the delete, then publishes. If the publish fails, it is logged and the caller still gets 204.
2. A worker receives the message under a lock (peek-lock). It is removed only when the worker completes it.
3. The handler looks for the message id in `ProcessedMessages`. If it is there, the message is completed and nothing else happens.
4. If not, it does the work and saves the id.

| Case | Action |
|---|---|
| Success, or a repeat | Complete |
| Handler throws | Abandon: delivered again, dead-lettered after the 3rd failure |
| Unreadable body, or no message id | Dead-letter at once |

## Idempotency

The message id is always `quote-deleted-{id}`. The core of the handler:

```csharp
if (await store.ExistsAsync(subscription, message.MessageId, limit.Token))
{
    logger.LogInformation("Skipping repeat of message {MessageId} on {Subscription}",
        message.MessageId, subscription);
}
else
{
    var logDone = await work(quoteId, scope.ServiceProvider, limit.Token);
    await store.MarkProcessedAsync(subscription, message.MessageId, limit.Token);
    logDone();
}

await args.CompleteMessageAsync(message, CancellationToken.None);
```

- The table key is `Subscription` + `MessageId`, because both subscriptions receive the same id.
- `cleanup` saves the removals and the row in one `SaveChangesAsync`, so both are stored or neither is.
- A row means "done". Failed messages get no row, so one can be fixed and sent again.

## What I tested, and how

By hand, against Azure. All but the last ran with the API on my PC:

| Test | How | Result |
|---|---|---|
| Fan-out | Deleted a quote before any consumer existed, then read both message counts | One copy on each subscription |
| Competing consumers | Started the API with two messages waiting | Worker 1 took one and worker 2 the other |
| Cleanup | Deleted a quote that was in a collection | `removed quote 46 from 1 collections` |
| Repeat | Sent the same message id again through the Service Bus REST API | Skipped on both subscriptions, no new row |
| Handler always fails | Added a temporary SQLite trigger that rejected the save for `poison-999` | 3 failures, then `MaxDeliveryCountExceeded` |
| Unreadable message | Sent `this is not json` as `poison-bad` | Dead-lettered on the first delivery, `UnreadableBody` |
| Deployed app | Deleted a quote through the live API | Published, audited and removed from 1 collection ([log](live-log.txt)) |

![dead-letter queue](dead-letter-queue.png)

Delivery count is 3 for `poison-999` and 0 for `poison-bad`: it goes up when a message is abandoned, and `poison-bad`
never was.

Automated tests: 354 passed (27 domain, 161 unit, 166 integration, SQL Server included), with 97.1% line coverage. They
cover a repeated message, a failed save that leaves no row, both subscriptions using the same id, dead-lettering, and a
failed publish that still returns 204. The repeat test and the failed-publish tests were first seen failing without the
code they protect. `QuoteDeletedConsumer` needs a real connection, so only the manual runs cover it.

## Deployment

- One setting in [infra/resources.bicep](../../infra/resources.bicep): `ServiceBus__Namespace`. There is no secret.
- The app's managed identity got the Data Sender and Data Receiver roles before the setting went live.
- `ProcessedMessages` was created in Azure SQL by the migration that runs at startup.
- My PC no longer uses this namespace, so it can't take the live app's messages.

## Repeat the poison test

Use a namespace that the deployed app does not use, or these messages reach it.

This needs the setup in [docs/quotes-api.md](../../docs/quotes-api.md#service-bus) and the API running. From the repo root:

```powershell
# make every save for poison-999 fail (local database only)
@'
const {DatabaseSync} = require('node:sqlite');
new DatabaseSync('src/QuotesApi/quotes.db').exec("CREATE TRIGGER poison_test BEFORE INSERT ON ProcessedMessages WHEN NEW.MessageId = 'poison-999' BEGIN SELECT RAISE(ABORT, 'poison test'); END");
'@ | node

$token = az account get-access-token --resource https://servicebus.azure.net --query accessToken -o tsv
$uri = "https://<namespace>.servicebus.windows.net/quote-events/messages"
function Send-Test($id, $body) {
  (Invoke-WebRequest -Method Post -Uri $uri -Headers @{ Authorization = "Bearer $token"; BrokerProperties = (@{ MessageId = $id } | ConvertTo-Json -Compress) } -ContentType "application/json" -Body $body -UseBasicParsing).StatusCode
}
Send-Test "poison-999" '{"QuoteId":999}'
Send-Test "poison-bad" 'this is not json'

# afterwards, remove the trigger
@'
const {DatabaseSync} = require('node:sqlite');
new DatabaseSync('src/QuotesApi/quotes.db').exec("DROP TRIGGER IF EXISTS poison_test");
'@ | node
```

In the portal: topic > subscription > Service Bus Explorer > Dead-letter > Peek from start.

## What I learned

- **Topic and competing consumers are different things.** Each subscription gets its own copy; workers on the same subscription share the messages.
- **A failed publish may still have arrived.** One publish timed out after 10 seconds and was logged as failed, but the message was in the queue. A sender that retries would create a duplicate, so consumers must handle repeats.
- **"Done" has to be saved together with the work.** Saved separately, a crash in between could lose the work or do it twice.
- **Abandon and dead-letter mean different things.** Abandon is for a failure that might pass; dead-letter is for a message that can never work.
- **Being Owner is not enough.** Sending and receiving need the Service Bus Data Sender and Data Receiver roles. With those there is no connection string to protect.
- **Tests can reach real resources by accident.** One test loaded my user-secrets and sent a real message on every run. I found it because `quote-deleted-1` appeared twice. Both test factories now blank the setting.

## Known limits

- No outbox: a crash between the delete and the publish loses the event.
- `audit` can repeat its log line, because a log line can't be saved together with the row. The `poison-999` test did this.
- Nothing purges `ProcessedMessages` or the dead-letter queues.
- A local API and a deployed one must not share a namespace, or they take each other's messages.
