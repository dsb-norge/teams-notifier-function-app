# System Architecture

A Teams Notification Bot that routes notifications from external systems to Microsoft Teams channels via REST API. It supports Azure Monitor alerts (Common Alert Schema), interactive bot commands, alias-based routing, Adaptive Cards, and proactive messaging. See the [README](../README.md) for quick start and deployment instructions.

---

## Message Flow Diagrams

### M2: Notify Flow

External systems send notifications through the REST API. Messages are validated, enqueued, and delivered asynchronously to Teams.

```mermaid
sequenceDiagram
    participant Client
    participant FuncApp as Function App<br/>(HTTP trigger)
    participant EasyAuth as EasyAuth<br/>(Entra ID)
    participant RateLimit as ThrottlingTroll<br/>(Rate Limiter)
    participant Queue as notifications<br/>queue
    participant QueueProc as QueueProcessor<br/>(Queue trigger)
    participant Tables as Table Storage<br/>(aliases + conversationreferences)
    participant Bot as CloudAdapter<br/>(M365 Agents SDK)
    participant Teams as Bot Framework<br/>Connector → Teams

    Client->>FuncApp: POST /api/v1/notify/{alias}<br/>Authorization: Bearer token
    FuncApp->>EasyAuth: Validate token (Entra ID)
    EasyAuth-->>FuncApp: X-MS-CLIENT-PRINCIPAL-ID + claims
    FuncApp->>FuncApp: Check role: Notifications.Send
    FuncApp->>RateLimit: Rate limit check<br/>(60 req/60s per principal)
    RateLimit-->>FuncApp: OK / 429 Too Many Requests
    FuncApp->>FuncApp: Validate JSON schema + 28KB limit
    FuncApp->>Tables: Check the alias still has a conversation (else 404)
    FuncApp->>FuncApp: Claim Idempotency-Key (replay / 409 / continue)
    FuncApp->>Queue: Enqueue message
    FuncApp-->>Client: 202 Accepted { messageId, correlationId }

    Queue->>QueueProc: Dequeue message
    QueueProc->>Tables: Resolve alias → conversation reference
    opt The message mentions people
        QueueProc->>Teams: Read the roster (cached 5 min)
    end
    QueueProc->>Bot: Send text or Adaptive Card
    Bot->>Teams: POST activity to Teams channel

    Note over Queue,QueueProc: maxDequeueCount=5<br/>Failed messages move to<br/>notifications-poison queue
```

### M3: Alert Flow

Azure Monitor alerts arrive via Action Groups using the Common Alert Schema. The alert payload is transformed into a color-coded Adaptive Card and routed through the same queue pipeline.

```mermaid
sequenceDiagram
    participant Monitor as Azure Monitor
    participant ActionGroup as Action Group<br/>(AAD auth)
    participant FuncApp as Function App<br/>(HTTP trigger)
    participant EasyAuth as EasyAuth<br/>(Entra ID)
    participant AlertFn as AlertFunction
    participant Queue as notifications<br/>queue
    participant QueueProc as QueueProcessor<br/>(Queue trigger)
    participant Tables as Table Storage
    participant Bot as CloudAdapter
    participant Teams as Teams

    Monitor->>ActionGroup: Alert fires
    ActionGroup->>FuncApp: POST /api/v1/alert/{alias}<br/>Entra ID token (AAD auth)
    FuncApp->>EasyAuth: Validate token
    EasyAuth-->>FuncApp: Authenticated principal
    FuncApp->>FuncApp: Check role: Notifications.Send
    FuncApp->>AlertFn: Parse Common Alert Schema
    AlertFn->>AlertFn: Validate schemaId = azureMonitorCommonAlertSchema
    AlertFn->>AlertFn: Build Adaptive Card<br/>(severity colors, alert details)
    AlertFn->>Queue: Enqueue as adaptive-card message
    AlertFn-->>ActionGroup: 202 Accepted

    Queue->>QueueProc: Dequeue message
    QueueProc->>Tables: Resolve alias → conversation reference
    QueueProc->>Bot: Send Adaptive Card
    Bot->>Teams: POST activity to Teams channel
```

### M4: Inbound Bot Messages

Users interact with the bot in Teams via @mentions and direct messages. The Bot Framework Connector delivers activities to the function app, where `BotMessagesFunction` validates the Bot Framework JWT and the M365 Agents SDK dispatches commands.

```mermaid
sequenceDiagram
    participant User as Teams User
    participant Teams as Microsoft Teams
    participant Connector as Bot Framework<br/>Connector
    participant FuncApp as Function App<br/>POST /api/messages
    participant Adapter as CloudAdapter
    participant Handler as TeamsBotHandler
    participant Tables as Table Storage

    User->>Teams: @mention bot + command
    Teams->>Connector: Route activity
    Connector->>FuncApp: POST /api/messages<br/>Authorization: Bearer JWT
    Note over FuncApp: /api/messages excluded<br/>from EasyAuth
    FuncApp->>FuncApp: Validate Bot Framework JWT<br/>(401 if missing or invalid)
    FuncApp->>Adapter: ProcessAsync(request, response, agent)
    Adapter->>Adapter: Check serviceUrl host
    Adapter->>Handler: OnMessageActivityAsync

    alt help
        Handler-->>User: Command reference card
    else set-alias <name>
        Handler->>Tables: Create alias for current channel
        Handler-->>User: Confirmation
    else create-alias
        Handler-->>User: Interactive Adaptive Card form
    else remove-alias <name>
        Handler->>Tables: Delete alias
        Handler-->>User: Confirmation
    else list-aliases
        Handler->>Tables: Query all aliases
        Handler-->>User: Alias list card
    else checkin
        Handler-->>User: Health status
    else queue-status / queue-peek / queue-retry
        Handler->>Tables: Query queue metrics
        Handler-->>User: Queue management card
    else setup-guide
        Handler-->>User: API auth setup instructions
    else delete-post
        Handler->>Teams: Delete referenced message
    end
```

### M5: updown.io Webhook Ingress Flow

An **anonymous, token-authenticated** ingress (distinct trust zone from the AAD `/api/v1/*` routes).
[updown.io](https://updown.io) posts uptime/SSL events; the app renders them as validator-safe
Adaptive Cards and delivers them through the same queue path as `/notify` (reusing the direct-target
message, so `QueueProcessor` is unchanged).

```mermaid
sequenceDiagram
    participant U as updown.io
    participant EA as EasyAuth<br/>(ingress path excluded)
    participant AM as AuthMiddleware<br/>(skips /api/v1/ingest/updown/)
    participant IF as UpdownIngestFunction
    participant WT as webhooktokens<br/>(SHA-256 lookup)
    participant Q as notifications queue
    participant QP as QueueProcessor → Teams

    U->>EA: POST /api/v1/ingest/updown/{token}
    EA->>AM: forward (no bearer token → anonymous)
    Note over AM: correlation id + source IP set; auth skipped
    AM->>IF: forward (per-source-IP rate limit)
    Note over IF: source-IP allowlist (off/log-only/enforce)<br/>enforce + not allowed → 403
    IF->>WT: point-read SHA-256(token)
    WT-->>IF: miss → 404 · hit → webhook config
    Note over IF: parse event array (lenient/null-safe)<br/>per event: filter + dedupe + build card
    IF->>Q: enqueue QueueMessage{ Target, adaptive-card }
    IF-->>U: 200 (5xx only if enqueue itself failed)
    Q->>QP: dequeue → resolve target → deliver
```

Malformed/unparseable bodies are logged and answered **200** (a bad body won't parse on retry —
avoids updown's up-to-25× retry storm); only a transient enqueue failure returns 5xx.

---

## Components

### Function App

Azure Functions Flex Consumption plan (FC1 SKU), running .NET 10 on the isolated worker model. Per-function scaling means each trigger type gets its own instance group.

| Trigger Type | Function | Route / Queue | Purpose |
|---|---|---|---|
| HTTP | Health | `GET /api/health` | Liveness probe |
| HTTP | Notify | `POST /api/v1/notify/{alias}` | Send notification to alias |
| HTTP | Alert | `POST /api/v1/alert/{alias}` | Azure Monitor alert webhook |
| HTTP | CheckIn | `POST /api/v1/checkin/{alias}` | Deployment verification ping |
| HTTP | Send | `POST /api/v1/send` | Direct-target send (by team/channel/user ID) |
| HTTP | UpdownIngest | `POST /api/v1/ingest/updown/{token}` | **Anonymous** updown.io webhook ingress; token-authenticated, isolated trust zone |
| HTTP | GetMessage | `GET /api/v1/messages/{messageId}` | Delivery status of a queued message |
| HTTP | GetAliases | `GET /api/v1/aliases` | List aliases (debug mode only) |
| HTTP | OpenApi | `GET /api/v1/openapi.yaml` | OpenAPI specification |
| HTTP | BotMessages | `POST /api/messages` | Bot Framework messaging endpoint |
| Queue | QueueProcessor | `notifications` | Deliver queued messages to Teams |
| Queue | BotOperations | `botoperations` | Internal ops (channel enumeration on install) |
| Queue | NotificationsPoisonMonitor | `notifications-poison` | Alert on failed notifications |
| Queue | BotOperationsPoisonMonitor | `botoperations-poison` | Alert on failed bot operations |
| Timer | StorageCleanup | daily, 02:30 UTC | Purge expired idempotency and delivery records |

**Authentication layers:**

- **API endpoints** (`/api/v1/*`): EasyAuth (Entra ID) validates Bearer tokens; AuthMiddleware checks the `Notifications.Send` app role; ThrottlingTroll enforces rate limits (60 req/60s per principal).
- **Bot endpoint** (`/api/messages`): Excluded from EasyAuth. `BotMessagesFunction` validates the Bot Framework JWT (signature, issuer, audience, lifetime) before the adapter runs, and the adapter's `OutboundHostValidator` refuses a `serviceUrl` outside Bot Framework and Teams hosts. See [Authentication](authentication.md#4-bot-framework-authentication).
- **Health and OpenAPI**: No authentication required.

### Storage Account

Azure Storage with shared access keys disabled. All access via RBAC (User-Assigned Managed Identity).

**Tables** (8):

| Table | Purpose |
|---|---|
| `aliases` | Maps alias names to conversation targets (channel, personal, groupChat) |
| `conversationreferences` | Stores Bot Framework conversation references (auto-populated on bot install) |
| `teamlookup` | Maps team thread IDs to AAD group GUIDs and team names; written on install, updated on team rename. Channel events carry neither the GUID nor the team name, so this is where both come from |
| `idempotencykeys` | `Idempotency-Key` records for `/v1/notify` and `/v1/send`, keyed by the SHA-256 of caller, target and key, plus updown webhook `(token,event,time)` dedupe markers. Expire after `Idempotency__ExpiryHours` (default 7 days); purged daily by the `StorageCleanup` timer |
| `deliveryrecords` | One row per queued message: `queued` → `delivered` or `failed`, where it went, and its Teams activity ID. Served by `GET /v1/messages/{messageId}`; lets the queue processor skip a message already delivered. Kept `DeliveryRecords__RetentionDays` (default 180); purged daily by the `StorageCleanup` timer |
| `ThrottlingTrollCounters` | Rate limiter fixed window counters |
| `webhooktokens` | updown.io webhook capability tokens (SHA-256 hashed) → conversation target + event filter |
| `updownipallowlist` | Cached updown source-IP allowlist (resolved from `ips.updown.io`) for the ingress source-IP filter; refreshed lazily-when-stale + on demand |

**Queues** (4):

| Queue | Purpose |
|---|---|
| `notifications` | Outbound notification messages pending delivery |
| `notifications-poison` | Notifications that failed delivery after 5 attempts |
| `botoperations` | Internal bot operations (channel enumeration, team rename) |
| `botoperations-poison` | Failed bot operations |

### Bot Service

Azure Bot Service (F0 free tier, SingleTenant app type) with the Teams channel enabled. The messaging endpoint points to `https://<function-app-name>.azurewebsites.net/api/messages`. The bot app registration requires `signInAudience = AzureADMultipleOrgs` because the Bot Framework Connector authenticates from Microsoft's `botframework.com` tenant.

### Networking

Virtual network with two subnets, private endpoints, and IP restrictions. See the [Infrastructure diagram](#infrastructure--m9) below.

**Outbound egress requirements:** the function app runs on Flex Consumption with VNet integration, so all outbound traffic — including to public Microsoft endpoints — exits through the integrated subnet's NIC and is subject to whatever NSG / firewall / UDR the consumer has in front of it. The bot will silently fail (accept inbound `/api/messages`, never reply, or queue triggers never wake from scale-to-zero) if egress is locked down without the right FQDN allow rules. The authoritative list lives in the Terraform module's [`required_outbound_fqdns` output](https://github.com/dsb-norge/terraform-azurerm-teams-notification-bot-lz/blob/main/outputs.tf) and is documented in its [README](https://github.com/dsb-norge/terraform-azurerm-teams-notification-bot-lz#required-outbound-network-access-important-for-byon-consumers) — categories cover Entra ID auth, Bot Framework, Teams reply path, Flex Consumption platform (Container Apps managed-identity + bootstrap), the host's own self-hairpin for SyncTriggers, and optionally App Insights ingestion.

The updown webhook ingress adds one **DNS-only** requirement: resolving `ips.updown.io` (A/AAAA) to refresh the source-IP allowlist. This is name resolution through the platform/firewall DNS proxy — no outbound *connection* to updown is made — so it needs no new egress allow-rule. Inbound, the anonymous ingress route requires the consumer to open site inbound (e.g. a `0.0.0.0/0` `allowed_caller_rules` entry) so updown can reach it; auth is the per-webhook token plus the in-app source-IP filter.

### Monitoring

Application Insights backed by a Log Analytics Workspace. Includes a pre-built KQL query pack with 14 saved queries covering bot traffic, function executions, MSAL token acquisition, JWT validation events, error tracking, and end-to-end request timelines. Every queued notification also produces unsampled `NotificationQueued`, `NotificationDelivered` and `NotificationDeliveryFailed` custom events with the caller and its `metadata`; see [Troubleshooting](troubleshooting.md#notification-delivery-trail). Telemetry is buffered and sent every few seconds, and Flex Consumption can scale a queue trigger's instance in as soon as an invocation ends, so the queue processor flushes it (bounded to 5 seconds) at the end of every invocation; without that, the delivery events and the warnings that explain a failure were lost on dev.

---

## Data Model -- M8

```mermaid
erDiagram
    aliases {
        string PartitionKey "always 'alias'"
        string RowKey "alias name (lowercase)"
        string TargetType "channel | personal | groupChat"
        string TeamId "nullable"
        string ChannelId "nullable"
        string UserId "nullable"
        string ChatId "nullable"
        string Description ""
        string CreatedBy "Entra ID OID"
        string CreatedByName ""
        datetime CreatedAt ""
    }

    conversationreferences {
        string PartitionKey "team GUID | 'user' | 'chat'"
        string RowKey "channel thread ID | user OID | chat ID"
        string ConversationReference "JSON serialized"
        string ConversationType "channel | personal | groupChat"
        string TeamName "nullable"
        string ChannelName "nullable"
        string UserName "nullable"
        datetime InstalledAt ""
        datetime LastUpdated ""
    }

    teamlookup {
        string PartitionKey "always 'teamlookup'"
        string RowKey "team thread ID (19:...@thread.tacv2)"
        string TeamGuid "AAD group GUID"
        string TeamName "nullable"
    }

    idempotencykeys {
        string PartitionKey "operation ('notify', 'send', 'updown-ingest')"
        string RowKey "SHA-256 hex of caller, target and key"
        string State "'pending' while claimed, then 'completed'"
        string ResponseBody "cached JSON response"
        int StatusCode ""
        datetime CreatedAt "first use; expiry counts from here"
    }

    deliveryrecords {
        string PartitionKey "messageId"
        string RowKey "always empty"
        string Status "queued | delivered | failed"
        string Source "route that queued it"
        string PrincipalId "calling principal"
        string Alias "lowercase; null for /v1/send"
        string RequestedTarget "the /v1/send target as requested, for the same-target rule"
        string PostedAs "post | reply | update"
        string TargetType "channel | personal | groupChat"
        string ConversationId "Teams conversation the activity lives in"
        string ActivityId "Teams activity ID"
        string ThreadActivityId "activity that roots the thread"
        string UnresolvedMentions "JSON array of the mentions written as plain text"
        string Error "why it failed"
        datetime EnqueuedAt "retention counts from here"
        datetime DeliveredAt ""
    }

    ThrottlingTrollCounters {
        string PartitionKey "counter key"
        string RowKey "window identifier"
        int Count "request count"
    }

    webhooktokens {
        string PartitionKey "always 'webhook'"
        string RowKey "SHA-256(token) hex — plaintext never stored"
        string Id "short public id (list/remove/rotate)"
        string Source "'updown'"
        string TargetType "channel | personal | groupChat"
        string TeamId "nullable"
        string ChannelId "nullable"
        string UserId "nullable"
        string ChatId "nullable"
        string Description ""
        string UpdownAccount "human label shown on cards"
        string EnabledEvents "comma-joined; empty = defaults"
        datetime LastReceivedAt "nullable"
    }

    updownipallowlist {
        string PartitionKey "always 'updown'"
        string RowKey "always 'current'"
        string Cidrs "resolved IPs/CIDRs, comma-joined"
        string Source "'ips.updown.io'"
        datetime RefreshedAt ""
        string RefreshedBy "'lazy' | operator name"
        string ResolveError "empty on success"
    }

    notifications_queue {
        string messageId "unique message ID"
        string alias "target alias name"
        string message "text or Adaptive Card JSON"
        string format "text | adaptive-card"
        datetime enqueuedAt ""
    }

    notifications_poison_queue {
        string content "original message after 5 failures"
    }

    aliases ||--o{ conversationreferences : "resolves via TargetType + keys"
    notifications_queue ||--o| notifications_poison_queue : "after maxDequeueCount failures"
```

---

## Infrastructure -- M9

```mermaid
flowchart TD
    subgraph Internet
        Client["API Clients<br/>(Bearer token)"]
        TeamsCloud["Microsoft Teams"]
        MonitorAG["Azure Monitor<br/>Action Groups"]
    end

    subgraph Azure["Azure Resource Group: &lt;resource-group&gt;"]

        subgraph VNet["Virtual Network (10.0.0.0/16)"]
            subgraph SubnetFunc["snet-function-app (10.0.0.0/24)<br/>Delegation: Microsoft.App/environments"]
                FuncApp["Function App<br/>&lt;function-app-name&gt;<br/>Flex Consumption FC1<br/>.NET 10 isolated worker"]
            end
            subgraph SubnetPE["snet-private-endpoints (10.0.1.0/24)"]
                PE_Blob["PE: blob"]
                PE_Queue["PE: queue"]
                PE_Table["PE: table"]
            end
        end

        Storage["Storage Account<br/>&lt;storage-account-name&gt;<br/>Tables + Queues<br/>Keys disabled, RBAC only"]
        UAMI["User-Assigned<br/>Managed Identity<br/>&lt;uami-client-id&gt;"]
        BotSvc["Bot Service (F0)<br/>SingleTenant<br/>Teams channel"]
        AppInsights["Application Insights"]
        LAW["Log Analytics<br/>Workspace"]

        subgraph DNS["Private DNS Zones"]
            DNS_Blob["privatelink.blob.core.windows.net"]
            DNS_Queue["privatelink.queue.core.windows.net"]
            DNS_Table["privatelink.table.core.windows.net"]
        end
    end

    Client -->|"HTTPS + Bearer"| FuncApp
    TeamsCloud -->|"Bot Framework JWT"| BotSvc
    BotSvc -->|"/api/messages"| FuncApp
    MonitorAG -->|"Entra ID token"| FuncApp
    FuncApp -->|"VNet integration"| SubnetFunc

    PE_Blob --> Storage
    PE_Queue --> Storage
    PE_Table --> Storage

    FuncApp -.->|"private endpoint"| PE_Blob
    FuncApp -.->|"private endpoint"| PE_Queue
    FuncApp -.->|"private endpoint"| PE_Table

    UAMI -.->|"RBAC"| Storage
    FuncApp -.->|"identity"| UAMI

    FuncApp -->|"outbound"| BotSvc
    AppInsights --> LAW

    DNS_Blob -.-> PE_Blob
    DNS_Queue -.-> PE_Queue
    DNS_Table -.-> PE_Table
```

**IP restrictions on the Function App:**

| Priority | Rule | Source |
|---|---|---|
| 100 | AllowAzureBotService | `AzureBotService` service tag |
| 101-102 | AllowTeamsService | `52.112.0.0/14`, `52.122.0.0/15` (M365 infrastructure) |
| 103 | AllowAzureMonitorActionGroup | `ActionGroup` service tag |
| 200+ | Management IPs | Configurable per deployment |
| Default | Deny | All other traffic |

**Storage network rules:** Default deny with `AzureServices` bypass. Function app accesses storage exclusively through private endpoints via VNet integration. Management IPs are allowed for Terraform operations.

---

## Queue Processing

Azure Functions Flex Consumption uses **per-function scaling**: each queue trigger function runs on its own instance group, independent of HTTP triggers and other queue triggers. This means `QueueProcessor` (notifications), `BotOperations`, `NotificationsPoisonMonitor`, and `BotOperationsPoisonMonitor` each scale independently.

**Queue configuration** (from `host.json`):

| Setting | Value | Description |
|---|---|---|
| `maxDequeueCount` | 5 | Attempts before moving to poison queue |
| `batchSize` | 16 | Messages fetched per poll |
| `maxPollingInterval` | 2 seconds | Polling frequency |
| `visibilityTimeout` | 30 seconds | Retry delay after failed processing |

**Outbound throttling (429) resilience:** Bot Framework throttles a bot's outbound sends under burst
(e.g. many updown events at once), surfacing as `ReplyToActivity … '(429) TooManyRequests'`. `BotService`
wraps each send in `ThrottleRetry`, which retries the whole send with **capped exponential backoff**
on a detected 429, then rethrows so the queue can still retry. At the defaults (4 attempts, 20 s cap)
that is 3 waits between attempts — 1 s, 2 s, 4 s (each doubles the previous, clamped to the 20 s
cap), so the cap only binds once the attempt count is raised.
This smooths short bursts without burning the queue's dequeue budget (a persistent throttle would
otherwise reach `maxDequeueCount` and poison the card).

**Delivery records, replies and updates:** before sending, the processor reads the message's
delivery record and skips it if it is already `delivered` (the queue delivers at least once).
Right before the Teams call it claims the send on the record (`sending`, ETag-guarded, with a
5-minute lease), so two copies of one message can't both post it: a copy that finds the claim taken
is held and looks again, and a failed send gives the claim back. Every failure of an attempt,
whether reading records, holding, claiming or sending, is reported once as
`NotificationDeliveryFailed`. Delivery stays at least once: if the write that records a delivery
(or gives back a failed claim) fails after the Azure SDK's own retries, the row stays `sending`,
and after the lease another copy may post again, or the status stays `queued`. Teams can't be asked
whether a proactive post already happened, so there is nothing to reconcile against; these need a
storage outage right after a send. A
reply or update reads the record of the message it refers to. If that message is still queued, the
processor puts the reply back on the queue with a 20-second visibility delay rather than throwing,
so waiting doesn't use up delivery attempts; after 10 minutes it stops waiting. A reply to a
delivered channel message is sent to `<channel>;messageid=<thread root>` in that message's
conversation; an update calls `UpdateActivity` on its activity ID. A failure no retry can fix (an
update to a message that was never delivered, a removed alias) marks the record `failed` without
throwing, so it raises no poison alert. See [API Reference](api-reference.md#threads-and-updates).

**Mentions:** the request is checked when it arrives (placements, limits, and whether the
conversation it goes to takes them), and the people in it are resolved in the proactive turn that
sends the message. `BotService` reads the roster through the turn's connector client: paged for a
channel, whole for a group chat. It finds each person by Entra object ID or UPN and builds the
mention entities with the roster's Teams ID and display name, on the activity for text and in
`msteams.entities` for a card. Rosters are cached in memory per conversation for 5 minutes, per
instance (Flex scales the queue trigger on its own instances). A roster Teams refuses (a 4xx other
than 429) leaves the people as plain text instead of failing the message; other errors propagate
for the queue to retry, and 429s go through `ThrottleRetry`. Tags aren't checked, so a 400 from
Teams for a message with tags is answered by sending it once more with the tags as plain text.
Everything written as plain text is recorded in the delivery record's `UnresolvedMentions`. See
[API Reference](api-reference.md#mentions).

**Direct messages:** a `/v1/send` to a person is resolved at delivery by
`BotService.FindPersonalConversationAsync`. An object ID with a stored personal conversation
(`user`/`<object ID>`, the same row a personal installation writes) is used as it is. Otherwise
the processor searches the teams in `teamlookup` (only the one given in `target.teamId`, if any):
for each it continues a stored conversation of the team, preferably its General channel, and reads
the team roster (its thread ID) through the same roster cache mentions use. On the first match it
calls `CreateConversationAsync` with the member's Teams ID, the team's tenant and the bot account,
and stores the returned reference under the member's object ID, so the next message skips the
search. Teams returns the existing chat if there is one, so a retry creates nothing new. A person
in no roster fails the message for good (`RecipientNotFound`); a roster Teams refuses skips that
team; other errors propagate for the queue to retry. See
[API Reference](api-reference.md#direct-messages).

**Poison queue monitoring:**

When a message exceeds `maxDequeueCount`, it moves to the corresponding `-poison` queue. The `PoisonQueueMonitorFunction` triggers on poison queue messages and sends an Adaptive Card alert to the channel configured by the `PoisonAlertAlias` environment variable. To prevent cascading failures (creating `-poison-poison` queues), the monitor function catches all exceptions internally.

**Bot commands for queue management:**

| Command | Description |
|---|---|
| `queue-status` | Show message counts for all queues |
| `queue-peek` | Preview messages in a poison queue |
| `queue-retry` | Move a specific poison message back for reprocessing |
| `queue-retry-all` | Move all poison messages back for reprocessing |

---

## App Requirements File

The file `src/TeamsNotificationBot/app-requirements.json` declares what this app version needs from infrastructure and the Teams manifest. It is generated by `scripts/generate-requirements.sh` and contains:

- **Runtime version**: .NET version required by the function app
- **Queues**: Storage queue names the app binds to (triggers and writes)
- **Routes**: Well-known HTTP routes consumed by infrastructure (alert webhook endpoint)
- **App settings**: Required function app setting names (flat list)
- **Auth settings**: Platform auth configuration and required app role
- **Bot service**: Bot type and messaging endpoint (used by Terraform to configure Bot Service and derive EasyAuth excluded paths)
- **Teams app configuration**: Manifest-only fields — scopes, notification mode, channel features
- **Teams app command lists**: Bot commands per scope (manifest-only)
- **Infra hash**: Fingerprint of infrastructure-relevant fields for CI change detection

The Terraform module consumes the infrastructure sections (`function_app_runtime_version`, `storage_account_required_queues`, `well_known_routes`, `function_app_required_app_settings`, `bot_auth_settings`, `bot_service`) via its `app_requirements` variable. The manifest script consumes the manifest sections (`notifier_application_version`, `teams_app_configuration`, `teams_app_command_lists`). Extra fields are silently ignored by each consumer.

---

## Related Documentation

| Document | Description |
|---|---|
| [README](../README.md) | Quick start, deployment, and usage |
| [deployment-guide.md](deployment-guide.md) | End-to-end deployment walkthrough |
| [access-and-roles.md](access-and-roles.md) | Permissions reference and RBAC guidance |
| [authentication.md](authentication.md) | Identity, auth flows, and credential management |
