# Local Development Guide

This guide covers running the Teams Notification Bot function app on your local machine for development and testing. For deployment to Azure, see the [Deployment Guide](deployment-guide.md). For troubleshooting deployed environments, see [Troubleshooting](troubleshooting.md).

---

## 1. Prerequisites

| Tool | Install |
|------|---------|
| .NET 10 SDK | At or above the `global.json` floor. `dotnet --list-sdks` should include one; an older SDK fails with *"A compatible .NET SDK was not found"* |
| Azure Functions Core Tools v4 | `func --version` should show `4.17.0` or later; see [§8](#8-troubleshooting-local-development) for what fails on 4.16 |
| Azurite | `npm install -g azurite` |
| jq | `sudo apt install jq` (needed for online mode) |
| Azure CLI | Needed for online mode, and offline for adding an alias to Azurite ([§3](#3-offline-mode)) |

---

## 2. Quick Start

```bash
cd src/TeamsNotificationBot

# Generate local.settings.json (offline mode -- no Azure access needed)
./setup-local.sh offline

# Start Azurite
azurite --silent --location /tmp/azurite --skipApiVersionCheck &

# Start the function app
func host start
```

Functions available at:

| Function | URL |
|----------|-----|
| Notify | `POST /api/v1/notify/{alias}` |
| Alert | `POST /api/v1/alert/{alias}` |
| Send | `POST /api/v1/send` |
| GetMessage | `GET /api/v1/messages/{messageId}` |
| GetAliases | `GET /api/v1/aliases` |
| Health | `GET /api/health` |
| CheckIn | `POST /api/v1/checkin/{alias}` |
| BotMessages | `POST /api/messages` (answers 401 locally: it accepts only a token Azure Bot Service signed, and there is no anonymous mode) |
| OpenApi | `GET /api/v1/openapi.yaml` |
| QueueProcessor | Queue trigger (automatic) |
| PoisonQueueMonitor | Queue trigger (automatic) |
| StorageCleanup | Timer trigger, daily at 02:30 UTC |

Offline mode stores no conversation references and delivers nothing, so a message's delivery
record stays `queued`.

All HTTP endpoints are served at `http://localhost:7071`.

---

## 3. Offline Mode

Runs entirely locally with mock values. No Azure access needed, no real Teams delivery.

```bash
./setup-local.sh offline
```

This generates `local.settings.json` with:
- `TEAMS_INTEGRATION_DISABLED=true` -- bot service calls are skipped
- Azurite for storage (`UseDevelopmentStorage=true`)

It creates no aliases: they live in the Azurite `aliases` table, and offline you can't run the
`set-alias` bot command. Insert one by hand to have something to notify (the table exists once the
function host has started; `az storage table create` makes it earlier). Teams integration is
disabled, so the IDs don't have to be real:

```bash
AZURITE='DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;TableEndpoint=http://127.0.0.1:10002/devstoreaccount1'
az storage table create --name aliases --connection-string "$AZURITE"
az storage entity insert --connection-string "$AZURITE" --table-name aliases \
  --entity PartitionKey=alias RowKey=test TargetType=channel \
  TeamId=00000000-0000-0000-0000-000000000000 ChannelId=19:local@thread.tacv2
```

### Test the HTTP API

In offline mode, you must simulate EasyAuth headers that would normally be injected by Azure App Service. The two required headers are `X-MS-CLIENT-PRINCIPAL-ID` (the caller's object ID) and `X-MS-CLIENT-PRINCIPAL` (a base64-encoded claims payload).

```bash
curl -X POST http://localhost:7071/api/v1/notify/test \
  -H "Content-Type: application/json" \
  -H "X-MS-CLIENT-PRINCIPAL-ID: local-test-user" \
  -H "X-MS-CLIENT-PRINCIPAL: $(echo '{"auth_typ":"aad","claims":[{"typ":"roles","val":"Notifications.Send"}],"name_typ":"name","role_typ":"roles"}' | base64 -w0)" \
  -d '{"message": "hello from local dev", "format": "text"}'
```

The message will be queued and processed by the QueueProcessor, but since Teams integration is disabled, no actual message is sent. You will see the full processing flow in the function host logs. The health endpoint (`GET /api/health`) does not require auth headers.

### Test the updown webhook ingress

The updown ingress (`POST /api/v1/ingest/updown/{token}`) is **anonymous** — no EasyAuth headers.
Two things to know for local testing:

1. **Disable the source-IP filter** so requests from your machine aren't rejected. It now defaults to
   `enforce` (secure by default), which — once the allowlist resolves `ips.updown.io` — would `403`
   your machine's IP. Set `UpdownWebhook__IpFilterMode=off` in `local.settings.json` for local curl
   testing (`log-only` also works — it logs but never blocks).
2. **You need a webhook token.** Create one via the `create-webhook` bot command (online mode), or
   for a pure-offline test insert a row into the Azurite `webhooktokens` table with
   `RowKey = SHA-256(hex)` of your chosen token (see `WebhookService.Sha256Hex`).

Then POST an updown event array (updown always sends an array):

```bash
curl -sS -X POST "http://localhost:7071/api/v1/ingest/updown/<token>" \
  -H "Content-Type: application/json" \
  -d '[{"event":"check.down","time":"2026-07-01T10:48:48Z",
        "description":"DOWN: https://example.com, reason: 500",
        "check":{"token":"xyz0","url":"https://example.com","alias":"prod-site","down":true},
        "downtime":{"details_url":"https://updown.io/downtimes/abc","started_at":"2026-07-01T10:38:48Z"}}]'
# → 200; an adaptive-card message is enqueued on `notifications` (verify via Azurite / queue-status).
```

Negative cases worth checking: unknown token → `404`; malformed/non-array body → `200` (logged, not
enqueued); `check.performance_drop` → skipped (off by default). Event types and per-event card
fields are in [api-reference.md](api-reference.md); the bot commands (`create-webhook`,
`show-ip-allow-list`, …) are in [bot-commands.md](bot-commands.md).

---

## 4. Online Mode

Sends real messages to Teams from a locally running function app. Uses Azurite for local storage but with real conversation references seeded from Azure.

### Prerequisites

1. **Azure CLI logged in** and subscription set:
   ```bash
   az login
   az account set --subscription "<subscription-id>"
   ```

2. **RBAC role**: Your user needs `Storage Table Data Reader` on the `<storage-account-name>` storage account to copy conversation references. RBAC propagation takes 1-2 minutes after assignment.

3. **Azurite running** with `--skipApiVersionCheck` (required for .NET 10 Azure SDK compatibility):
   ```bash
   azurite --silent --location /tmp/azurite --skipApiVersionCheck
   ```

### Setup

```bash
./setup-local.sh online
```

This will:
1. Verify prerequisites (az CLI, jq, Azurite connectivity)
2. Create the `conversationreferences` table and `notifications` queue in Azurite
3. Copy all conversation references from Azure Table Storage into Azurite
4. Generate `local.settings.json` with real config and channel aliases

Start the function app with `func host start`, then send a test message using the same curl pattern shown in the Offline Mode section, replacing the alias with a real one. Expected: HTTP 202, message appears in the Teams channel within seconds.

### Known Issues (Online Mode)

- **Azurite `--skipApiVersionCheck`**: Required because .NET 10 Azure SDK sends a storage API version that Azurite does not yet recognize. Start Azurite with this flag or upgrade Azurite when a newer version adds support.
- **`LastUsed` update warning**: After message delivery you may see `Failed to update LastUsed ... DateTime has a Kind of Local`. This is a non-blocking issue caused by how Azurite returns DateTime values. Messages still deliver successfully.

---

## 5. Running Tests

The test project uses xUnit and Moq covering all functions, services, middleware, and models.

Integration tests need Azurite **installed** (`npm install -g azurite`) but not running. `AzuriteFixture` starts its own emulator on a dedicated port triple from 11000 and deletes its data directory afterwards, so it never touches the `func host start` emulator on the default 10000-10002 ports. You can keep a local function host running while you test, and two `dotnet test` runs can execute side by side.

```bash
# Run all tests
dotnet test --project tests/TeamsNotificationBot.Tests/

# Run with verbose output
dotnet test --project tests/TeamsNotificationBot.Tests/ --output detailed

# Run a specific test class
dotnet test --project tests/TeamsNotificationBot.Tests/ -- --filter-class "*NotifyFunctionTests"

# Run only integration tests
dotnet test --project tests/TeamsNotificationBot.Tests/ -- --filter-class "*Integration*"
```

### Test Coverage

| Directory | What It Covers |
|-----------|----------------|
| `Functions/` | All HTTP triggers (Notify, Alert, Send, Health, CheckIn, GetMessage, GetAliases), queue triggers (QueueProcessor, BotOperations, PoisonQueueMonitor), and the StorageCleanup timer trigger |
| `Models/` | Request validation (NotificationRequest) and Adaptive Card security (AdaptiveCardValidator) |
| `Services/` | Alias CRUD, queue management, idempotency, bot handler command routing, and all card builders (Alert, Poison, SetupGuide, CreateAlias) |
| `Middleware/` | EasyAuth header parsing, role-based authorization, and rate limiting |
| `Integration/` | End-to-end notify flow, queue serialization round-trip, and service integration tests against a fixture-owned Azurite (see `Integration/Fixtures/AzuriteFixture.cs`) |

---

## 6. VS Code Debugging

The `.vscode/` directory at the repository root is pre-configured. Press **F5** to build, start `func host start` with the debugger attached, and set breakpoints in any `.cs` file. Recommended extensions (prompted on first open): Azure Functions, C# Dev Kit, and Azurite.

---

## 7. Project Structure

```
.vscode/                 # VS Code config (launch, tasks, extensions)
global.json              # .NET SDK version pin

src/TeamsNotificationBot/
  Functions/           # Azure Function triggers (HTTP + Queue + Timer)
  Helpers/             # Shared utilities (API responses, app info)
  Middleware/          # EasyAuth + role-based auth middleware
  Models/              # Request/response models, validation, entities
  Services/            # Bot service, alias service, queue management,
                       #   card builders, idempotency service
  Program.cs           # DI setup, storage config
  host.json            # Functions host configuration
  appsettings.json     # M365 Agents SDK auth config
  openapi.yaml         # OpenAPI specification
  app-requirements.json # App requirements for Terraform module and Teams manifest
  setup-local.sh       # Local dev setup script (offline/online)

tests/TeamsNotificationBot.Tests/
  Functions/           # Function unit tests
  Models/              # Model/validation tests
  Services/            # Service tests (including card builders)
  Middleware/          # Auth and rate limiting tests
  Integration/         # Integration tests (storage, end-to-end flows)
  Helpers/             # Test utilities
```

---

## 8. Troubleshooting (Local Development)

| Symptom | Cause | Fix |
|---------|-------|-----|
| `func host start` fails with `Could not load file or assembly 'System.Memory.Data, Version=10.0.0.3'` | Core Tools 4.16 or older: its host ships `System.Memory.Data` 8.0.1, and the queue extension (`Microsoft.Azure.Functions.Worker.Extensions.Storage.Queues` 5.5.6, since 2.3.2) needs 10.0.0.3. Deployed apps are unaffected: the Azure host is newer. | Update Core Tools to 4.17.0 or later, which bundles `System.Memory.Data` 10.0 (the assembly's version was checked in the 4.17.0 release package; starting the app on 4.17.0 has not been tried yet). |
| `func host start` fails with storage error | Azurite not running | Start Azurite: `azurite --silent --location /tmp/azurite --skipApiVersionCheck` |
| `API version not supported by Azurite` | Missing `--skipApiVersionCheck` flag | Restart Azurite with the flag. This is required because .NET 10 Azure SDK uses a newer storage API version. |
| `setup-local.sh online` fails with permissions error | Missing RBAC role or wrong subscription | Run `az account set --subscription "<subscription-id>"` and assign `Storage Table Data Reader` to your user. |
| `setup-local.sh online` hangs at "Checking prerequisites" | Azurite not running (curl timeout) | Start Azurite first, then run the script. |
| HTTP 401 on curl request | Missing EasyAuth simulation headers | Include both `X-MS-CLIENT-PRINCIPAL-ID` and `X-MS-CLIENT-PRINCIPAL` headers. See the curl examples in Offline Mode above. |
| HTTP 403 on curl request | Missing `Notifications.Send` role in claims | Ensure the base64-encoded `X-MS-CLIENT-PRINCIPAL` header includes `{"typ":"roles","val":"Notifications.Send"}` in the claims array. |
| Message queued but not delivered (offline) | Expected behavior | `TEAMS_INTEGRATION_DISABLED=true` skips bot delivery. Use online mode for real Teams delivery. |
| `QueueNotFound` error on notify | Queue not created in Azurite | Re-run `./setup-local.sh` (both modes create the required queues). Alternatively, ensure Azurite was running before `func host start`. |
| Port 7071 already in use | Another instance of `func host start` running | Kill the existing process: `lsof -ti:7071 \| xargs kill` or use `func host start --port 7072`. |
| `dotnet test` fails with build errors | Stale build artifacts after framework change | Delete `obj/` and `bin/` directories in both `src/TeamsNotificationBot/` and `tests/TeamsNotificationBot.Tests/`, then rebuild. |
| Online mode: messages delivered but alias not found | Alias not seeded into Azurite | Re-run `./setup-local.sh online` to re-copy aliases from Azure. Or use the `set-alias` bot command in Teams first. |

---

## See Also

- [Architecture](architecture.md) -- system design and message flow diagrams
- [Authentication](authentication.md) -- Entra ID configuration and token flow
- [Troubleshooting](troubleshooting.md) -- production troubleshooting and KQL queries
- [Contributing](contributing.md) -- build, test, and contribution guidelines
