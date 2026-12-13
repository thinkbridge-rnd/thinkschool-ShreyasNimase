# Configuration

## Where values come from (later wins)

1. `appsettings.json`
2. `appsettings.{Environment}.json`
3. user-secrets (Development only)
4. environment variables (`__` stands for `:`, e.g. `Jwt__Key`)
5. Key Vault, when `KeyVault:Uri` is set (secret names use `--` for `:`)

## Secrets

**Nothing secret is committed.** Locally, secrets live in user-secrets (`dotnet user-secrets set ...` from `src/QuotesApi`):
`Jwt:Key` (a random 256-bit key), `SeedUser:Email`, `SeedUser:Password`, optionally `KeyVault:Uri`.
In Azure, `Jwt__Key` and the seed password are Container Apps Key Vault references, read with the app's managed
identity (no password to store), and the Application Insights connection string comes from the vault through
`KeyVault:Uri`. Tests use a fixed throwaway key set in code and run as `Testing`, so they never read user-secrets or call Azure.
The Entra `TenantId` and `ClientId` in `appsettings.json` are identifiers, not secrets.

## Typed options

`JwtOptions`, `EntraOptions` and `ResilienceOptions` are bound from their sections with `AddOptions<T>().Bind(...)
.ValidateOnStart()`, plus an `IValidateOptions<T>` class. A bad value (short key, non-GUID tenant, `AttemptTimeout` not
below `TotalTimeout`) stops the app at startup with every problem listed, not on the first login or the first Entra call.

## IOptions vs IOptionsSnapshot vs IOptionsMonitor

| | Lifetime | Sees changes in `appsettings.json`? | Use it when |
| --- | --- | --- | --- |
| `IOptions<T>` | singleton | No, read once | The value must not change while running, or is only read at startup |
| `IOptionsSnapshot<T>` | scoped (one per request) | Yes, on the **next** request; stable during one request | Per-request code that wants fresh values but a consistent view. Cannot be injected into singletons |
| `IOptionsMonitor<T>` | singleton | Yes, immediately, and `OnChange` can notify you | Singletons that need live values |

How this app chooses:

- JWT **issuer, audience and key** (`AddJwtAuth`, bearer setup) use `IOptions<JwtOptions>`: the validator and the signer must always
  agree, so they are read once. Changing the key means a restart.
- `TokenService` is a singleton that needs the **lifetimes** live, so it uses `IOptionsMonitor<JwtOptions>`. Note the trap it
  guards against: reading the key from the monitor would let signing drift from validation, so only lifetimes come from it.
- `RefreshTokenService` is scoped and uses `IOptionsSnapshot<JwtOptions>`: a request sees one consistent set of lifetimes.
- `ResilienceOptions` is `IOptions`: Polly builds its pipeline once, so a live change would not apply anyway.

`OptionsLifetimeTests` demonstrates all three against the real registration.
