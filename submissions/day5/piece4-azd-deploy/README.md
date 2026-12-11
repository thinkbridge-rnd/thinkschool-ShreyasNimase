# Day 5 Piece 4: Deploy quotes-api with azd

I deployed the Quotes API to Azure Container Apps with the Azure Developer CLI (azd 1.40.2). One `azd up` built the image, pushed it to Azure Container Registry, and deployed it.

**Live URL:** https://quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io

`/` returns 401 on purpose: there's no route there, and the fallback policy rejects requests without a token. Use `/health` or `/api/quotes`.

## Commands, in order

```powershell
winget install microsoft.azd            # the lesson says brew; this is Windows
azd auth login

# At the repo root: "Use code in current directory", then "Confirm and continue"
azd init -e quotes-api-dev -l centralindia
# azd 1.40 keeps infra in memory, so write it out as Bicep
azd infra gen

# Jwt:Key must be base64 of 32+ bytes; it goes into .azure/ (git-ignored), never printed
$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
azd env set JWT_KEY ([Convert]::ToBase64String($b))

azd provision --preview                 # what-if, nothing applied
azd up
```

## azure.yaml

`azd init` scanned the whole repo and found three .NET projects: the two Day 1 exercises and the Quotes API. I removed the Day 1 projects so only `quotes-api` is deployed.

```yaml
# yaml-language-server: $schema=https://raw.githubusercontent.com/Azure/azure-dev/main/schemas/v1.0/azure.yaml.json

name: thinkschool-shreyasnimase
metadata:
    template: azd-init@1.40.2
services:
    quotes-api:
        project: ./quotes/quotes-api/QuotesApi
        host: containerapp
        language: dotnet
resources:
    quotes-api:
        type: host.containerapp
        port: 8080
```

## What I changed in the generated files

| File | Change | Why |
| ---- | ------ | --- |
| `infra/resources.bicep` | `@secure() param jwtKey`, a Container Apps secret `jwt-key`, and the env var `Jwt__Key` taken from the secret with `secretRef` | In Production the app crashes on start without `Jwt:Key` (`ValidateOnStart`). As a secret, the key isn't visible in the portal or in deployment logs. |
| `infra/resources.bicep` | env var `ConnectionStrings__Quotes` = `Data Source=/tmp/quotes.db` | `/app` is owned by root and the app runs as the non-root `app` user, so the default `quotes.db` path fails with SQLite Error 14. |
| `infra/resources.bicep` | reference the **existing** `thinkschool-env` in `thinkschool-rg` instead of creating an environment | The subscription allows only one Container Apps environment per region (see "First attempt" below). |
| `infra/main.bicep`, `infra/main.parameters.json` | `jwtKey` param, mapped from `${JWT_KEY}` | azd fills it from `.azure/quotes-api-dev/.env`, so the key never ends up in Git. |
| `QuotesApi.csproj` | `ContainerBaseImage` = `aspnet:10.0` when `ContainerRegistry` is set | azd always publishes with `-r linux-x64` (glibc). The Piece 2 base image `aspnet:10.0-alpine` is musl, so that build would crash with `DllNotFoundException: e_sqlite3`. azd passes `-p:ContainerRegistry=<acr>`, and a local Piece 2 build doesn't set it, so Piece 2 still gets Alpine. |

I checked the csproj line locally. `-r linux-x64 -p:ContainerRegistry=...` builds on `aspnet:10.0`, which is Ubuntu 24.04 (glibc). The Piece 2 command `--os linux-musl --arch x64 /t:PublishContainer` still builds on `aspnet:10.0-alpine`. I confirmed the `-r linux-x64` in azd's source (`pkg/tools/dotnet/dotnet.go`, `PublishContainer`): it's hard-coded, and nothing in `azure.yaml` changes it.

## First attempt: failed

The generated Bicep creates its own Container Apps environment. Preflight rejected it:

```
ERROR: The Container Apps deployment template is invalid.

InvalidTemplateDeployment: The template deployment 'container-apps-environment' is not valid according to the validation procedure. ...
MaxNumberOfRegionalEnvironmentsInSubExceeded: The subscription '<subscription-id>' cannot have more than 1 Container App Environments in Central India.
```

Central India already has `thinkschool-env` from Piece 3. I changed the Bicep to use it as an `existing` resource. That only reads it, so Piece 3's environment is unchanged. `azd provision --preview` then showed `Create: Container App quotes-api` and no environment.

## `azd up` output

Redacted: subscription ID, principal ID, and the portal links that contain the subscription ID.

```
Provisioning and deploying (azd up)
Packaging overlaps with provisioning for faster execution.

  quotes-api: Packaging
Initialize bicep provider
Creating a deployment plan
Comparing deployment state
Validating deployment
  (!) Warning: Role assignment permissions at the target scopes were not verified
      The deployment-subscription check does not cover every target scope.
      Principal ID: <principal-id>
      Environment subscription: <subscription-id>
      Required permission: Microsoft.Authorization/roleAssignments/write

      Suggestion: Verify that your account has 'Microsoft.Authorization/roleAssignments/write' at the scopes of the role assignments.

  1 warning found.
Creating/Updating resources

  You can view detailed progress in the Azure Portal:
  <portal link redacted>

  (✓) Done: Resource group: rg-quotes-api-dev (1.352s)
  (✓) Done: Log Analytics workspace: log-nf2jrcycpza5w (21.5s)
  (✓) Done: Container Registry: crnf2jrcycpza5w (12.536s)
  (✓) Done: Application Insights: appi-nf2jrcycpza5w (1.031s)
  (✓) Done: Portal dashboard: dash-nf2jrcycpza5w (3.683s)
  quotes-api: Publishing
  quotes-api: Publishing (Logging into registry) [1s]
  quotes-api: Publishing (Publishing container image) [1s]
  quotes-api: Deploying [41s]
  quotes-api: Deploying (Updating container app revision) [41s]
  quotes-api: Deploying (Waiting for container revision (15s)) [56s]
  quotes-api: Deploying (Fetching endpoints for service) [1m0s]
  quotes-api: Done [1m1s]
  - Endpoint: https://quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io/


SUCCESS: Your application was provisioned and deployed to Azure in 3 minutes 12 seconds.
  Provisioning: 2 minutes 9 seconds
  Deploying:    1 minute 1 second
```

The role-assignment warning is a preflight notice. The AcrPull role for the app's managed identity was created, so the app pulls its image from ACR without a password.

## Curls against the live URL

These are the same checks I ran locally in Piece 2. Windows' built-in `curl.exe` has no HTTP/2 support (`--http2`: "the installed libcurl version does not support this"), so it shows `HTTP/1.1`.

```
> curl.exe -i https://quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io/health
HTTP/1.1 200 OK
content-type: text/plain
server: Kestrel
cache-control: no-store, no-cache
x-correlation-id: 0HNQNE0S5AT69:00000001

Healthy

> curl.exe -i https://quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io/api/quotes
HTTP/1.1 200 OK
content-type: application/json; charset=utf-8
server: Kestrel
x-correlation-id: 0HNQNE0S5AT6A:00000001

[]

> curl.exe -i -X POST .../api/quotes -H "Content-Type: application/json" -d '{"text":"x","author":"y"}'
HTTP/1.1 401 Unauthorized
content-type: application/problem+json
www-authenticate: Bearer
x-correlation-id: 0HNQNE0S5AT6D:00000001

{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.2","title":"Unauthorized","status":401,...}
```

## State in Azure

```
> az containerapp show -n quotes-api -g rg-quotes-api-dev --query "properties.provisioningState" -o tsv
Succeeded

> az containerapp revision list -n quotes-api -g rg-quotes-api-dev -o table
Name                        Active    Running    Health    Replicas
--------------------------  --------  ---------  --------  ----------
quotes-api--azd-1796985987  True      Running    Healthy   1
```

Container logs on start: `Hosting environment: Production`, `Now listening on: http://[::]:8080`, `Application started`, with no exceptions. Migrations ran against the SQLite file in `/tmp`, so `/health`'s database check passes.

## What azd created

`rg-quotes-api-dev` (centralindia) holds: Container Registry `crnf2jrcycpza5w` (Basic), Log Analytics `log-nf2jrcycpza5w`, Application Insights `appi-nf2jrcycpza5w` with a dashboard, a user-assigned managed identity with AcrPull on the registry, and the container app `quotes-api` (external ingress on 8080, 0.5 vCPU / 1 GiB, 1–10 replicas). The app runs in Piece 3's `thinkschool-env`, so it shares that environment's domain and log workspace.

## What I learned

- `azd up` is three steps in one: provision (Bicep), publish (image to ACR), deploy (new revision). `azure.yaml` says what to build, `infra/` says where it runs, and `.azure/<env>/.env` holds the per-environment values (location, subscription, my `JWT_KEY`). That last one stays out of Git.
- For a .NET project with no Dockerfile, azd calls `dotnet publish /t:PublishContainer` itself, with a hard-coded `-r linux-x64`. That brought Piece 2's musl/glibc trap back. Reading azd's source showed what it passes (`-p:ContainerRegistry`), and that gave me a clean switch in the csproj.
- A generated template assumes a fresh subscription. Azure's quota (one Container Apps environment per region) broke that assumption. Referencing the existing environment with Bicep's `existing` was smaller and cheaper than a second region. `azd provision --preview` showed the plan before anything was created.
- Secrets go in as Container Apps secrets with `secretRef`, not plain env values. Plain values show up in the portal and in `az containerapp show`.

## What would break this

- `Jwt__Key` missing or not mapped (`JWT_KEY` unset in the azd environment, or the `secretRef` removed): `ValidateOnStart` crashes the app on boot, and the revision never becomes healthy.
- An unwritable SQLite path (dropping `ConnectionStrings__Quotes`): SQLite Error 14 on start.
- The glibc-on-musl RID crash: if azd stops passing `-p:ContainerRegistry`, or someone removes the conditional base image, the `linux-x64` build lands on Alpine and fails with `e_sqlite3`.
- `/tmp` data resets on every new revision or restart. Every `azd deploy` starts with an empty database, and with no seeded users nobody can log in. Real data needs Azure SQL or a mounted volume.
- An ingress target port that doesn't match 8080: the revision is unhealthy, or ingress returns 502/504.
- The one-environment-per-region quota: a fresh `azd up` in a subscription that already has an environment in that region fails at preflight.
- Cost: ACR Basic, Log Analytics and one always-on replica (`scaleMinReplicas: 1`) bill until `azd down --purge`. `thinkschool-env` is in another group, so `azd down` leaves it alone.
