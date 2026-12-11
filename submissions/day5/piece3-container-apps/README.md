# Day 5 Piece 3: Azure Container Apps environment

I created a resource group and a Container Apps environment in centralindia, using the names from the lesson. No app is deployed yet; that comes in a later piece.

## Commands, in order

```powershell
# One-time setup: the az containerapp commands, and the subscription allowed to use Container Apps
az extension add --name containerapp --upgrade
az provider register --namespace Microsoft.App --wait

# Create
az group create -n thinkschool-rg -l centralindia
az containerapp env create -n thinkschool-env -g thinkschool-rg -l centralindia

# Show
az containerapp env show -n thinkschool-env -g thinkschool-rg -o json
```

With no `--logs-workspace-id`, `env create` also created a Log Analytics workspace (`workspace-thinkschoolrgq9vl`) in the same resource group. It is the environment's shared log destination.

## `az containerapp env show` output

Redacted: the subscription ID, the Log Analytics `customerId`, the domain verification ID and my account email.

```json
{
  "id": "/subscriptions/<subscription-id>/resourceGroups/thinkschool-rg/providers/Microsoft.App/managedEnvironments/thinkschool-env",
  "location": "Central India",
  "name": "thinkschool-env",
  "properties": {
    "appInsightsConfiguration": null,
    "appLogsConfiguration": {
      "destination": "log-analytics",
      "logAnalyticsConfiguration": {
        "customerId": "<log-analytics-customer-id>",
        "dynamicJsonColumns": false,
        "sharedKey": null
      }
    },
    "availabilityZones": null,
    "customDomainConfiguration": {
      "certificateKeyVaultProperties": null,
      "certificatePassword": null,
      "certificateValue": null,
      "customDomainVerificationId": "<redacted>",
      "dnsSuffix": null,
      "expirationDate": null,
      "subjectName": null,
      "thumbprint": null
    },
    "daprAIConnectionString": null,
    "daprAIInstrumentationKey": null,
    "daprConfiguration": {
      "version": "1.16.4-msft.15"
    },
    "defaultDomain": "agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io",
    "diskEncryptionConfiguration": null,
    "environmentMode": "WorkloadProfiles",
    "eventStreamEndpoint": "https://centralindia.azurecontainerapps.dev/subscriptions/<subscription-id>/resourceGroups/thinkschool-rg/managedEnvironments/thinkschool-env/eventstream",
    "infrastructureResourceGroup": null,
    "ingressConfiguration": null,
    "kedaConfiguration": {
      "version": "2.20.2"
    },
    "openTelemetryConfiguration": null,
    "peerAuthentication": {
      "mtls": {
        "enabled": false
      }
    },
    "peerTrafficConfiguration": {
      "encryption": {
        "enabled": false
      }
    },
    "provisioningState": "Succeeded",
    "publicNetworkAccess": "Enabled",
    "staticIp": "20.235.232.199",
    "vnetConfiguration": null,
    "workloadProfiles": [
      {
        "enableFips": false,
        "name": "Consumption",
        "workloadProfileType": "Consumption"
      }
    ],
    "zoneRedundant": false
  },
  "resourceGroup": "thinkschool-rg",
  "systemData": {
    "createdAt": "2026-12-11T08:04:14.848188",
    "createdBy": "<my-account-email>",
    "createdByType": "User",
    "lastModifiedAt": "2026-12-11T08:04:14.848188",
    "lastModifiedBy": "<my-account-email>",
    "lastModifiedByType": "User"
  },
  "type": "Microsoft.App/managedEnvironments"
}
```

## Key fields

| Field | What it tells me |
| ----- | ---------------- |
| `provisioningState: Succeeded` | The environment is ready. It showed `Waiting` for several minutes while Azure set it up. |
| `defaultDomain` | Every app in this environment gets a hostname under this domain, for example `quotes-api.agreeablemeadow-72ef804b.centralindia.azurecontainerapps.io`. |
| `staticIp` | The single public IP that all external ingress for the environment comes in on. Apps share it and are routed by hostname. |
| `appLogsConfiguration` | Container console and system logs go to Log Analytics. `customerId` is the workspace's ID; that's the "shared logging" part of the environment. |
| `workloadProfiles` / `Consumption` | `environmentMode` is `WorkloadProfiles` (the CLI's current default), with only the serverless `Consumption` profile. Apps are billed per use and can scale to zero. Dedicated profiles could be added later. |

## Notes

- An **environment** is the shared boundary: apps in it share a virtual network, the ingress IP and domain, and the Log Analytics destination.
- An **app** is one container image plus its scale rules, running inside an environment.
- A **revision** is an immutable snapshot of an app's template (image, env vars, scale). Changing the template creates a new revision. Several revisions can run at once and split traffic, for blue-green or canary deployments.
- Flags I'll use when deploying `quotes-api` later:
  - `--ingress external`: give the app a public HTTPS endpoint (`internal` = reachable only inside the environment).
  - `--target-port 8080`: the port my container listens on (the .NET container image default).
  - `--scale-rule-name` / `--scale-rule-type` / `--scale-rule-http-concurrency` (and `--min-replicas` / `--max-replicas`): the autoscale trigger, for example HTTP concurrent requests.

## What I learned

- The environment is the expensive-to-change part (network, logs, region); apps and revisions are cheap and disposable on top of it. That's why it's created once and separately.
- `env create` does more than it says: it needs the `Microsoft.App` provider registered and the `containerapp` extension, and it quietly creates a Log Analytics workspace if I don't pass one.
- The show output contains identifiers I shouldn't publish (subscription ID, workspace ID, my email), so evidence needs redacting before it goes into Git.

## What would break this

- `Microsoft.App` not registered, or the `containerapp` extension missing, so `env create` fails.
- Region capacity or quota limits in centralindia.
- `--target-port` not matching the container's port (8080), so the revision is unhealthy or ingress gives 502/504.
- Committing the subscription ID or workspace keys unredacted.
