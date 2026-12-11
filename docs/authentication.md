# Teams Notification Bot — Authentication & Identity

| Field   | Value |
|---------|-------|
| Status  | Active |
| Created | 2026-03-01 |
| Audience | API consumers, platform engineers, security reviewers |

---

## 1. Overview

> **Why are there multiple identities?** The bot spans two separate trust domains
> that cannot share a single credential. Entra ID handles API callers and Azure
> resource access, while Bot Framework authenticates Teams message traffic through
> Microsoft's `botframework.com` tenant. Because these issuers, audiences, and trust
> models are completely separate, one identity cannot serve both. If you are only
> calling the REST API, you interact with the **API App Registration** alone — the
> other identities are internal plumbing between the bot and Teams.

The Teams Notification Bot uses **four distinct identities** to operate across two authentication
domains that do not share a trust boundary:

1. **Entra ID** — validates API callers and issues tokens for Azure resource access.
2. **Bot Framework** — authenticates message traffic between Teams and the bot, using Microsoft's
   `botframework.com` tenant as an intermediary.

Because these domains have separate issuers, audiences, and trust models, no single identity can
serve both. The result is a layered design where each identity has a narrow, well-defined purpose:

| Identity | Domain | Purpose |
|----------|--------|---------|
| Bot App Registration | Bot Framework + Entra ID | Inbound JWT validation from Bot Framework; outbound MSAL token acquisition for replies |
| API App Registration | Entra ID | EasyAuth on the Function App — validates Bearer tokens on REST API endpoints |
| Bot UAMI | Azure RBAC | Runtime access to Storage and federated credential exchange for Bot Framework tokens |
| Deploy UAMI (optional) | GitHub OIDC | CI/CD deployment via GitHub Actions without stored secrets |

Why this matters: if you are calling the notification API, you only interact with the **API App
Registration**. If you are deploying infrastructure, you interact with the **Deploy UAMI** (or your
own credentials). The Bot App Registration and Bot UAMI are internal — they handle the bot-to-Teams
plumbing automatically.

See also: [Access & Roles](access-and-roles.md) for RBAC and permission details,
[Deployment Guide](deployment-guide.md) for initial setup procedures.

---

## 2. Identity Map

The following diagram shows all four identities and the trust relationships between them.

```mermaid
flowchart TD
    subgraph entra["Entra ID Tenant"]
        botapp["Bot App Registration\n(SingleTenant, signInAudience=AzureADMultipleOrgs)\nUsed for: Bot Framework auth"]
        apiapp["API App Registration\n(SingleTenant, signInAudience=AzureADMyOrg)\nUsed for: EasyAuth on Function App\nDefines: Notifications.Send app role"]
        botuami["Bot UAMI\n(User-Assigned Managed Identity)\nUsed for: Storage, FIC exchange"]
        deployuami["Deploy UAMI (optional)\nUsed for: GitHub Actions OIDC"]
    end

    subgraph azure["Azure Resources"]
        storage["Storage Account\n(Blob, Queue, Table)"]
        funcapp["Function App\n(EasyAuth + CloudAdapter)"]
    end

    subgraph external["External Services"]
        botframework["Bot Framework Connector\n(botframework.com tenant)"]
        github["GitHub OIDC Provider"]
        teams["Microsoft Teams"]
    end

    botuami -."FIC trust".-> botapp
    deployuami -."OIDC trust".-> github
    botuami -- "RBAC: Blob Owner,\nQueue/Table Contributor" --> storage
    botapp -- "MSAL token exchange" --> botframework
    apiapp -- "EasyAuth validation" --> funcapp
    botframework <-->|Messages| teams
```

**Key relationships:**

- **FIC (Federated Identity Credential):** The Bot UAMI has a federated credential that trusts the
  Bot App Registration. This allows MSAL to acquire Bot Framework tokens using the UAMI credential
  instead of a client secret — eliminating secret rotation.
- **EasyAuth:** The API App Registration is configured as the identity provider for the Function
  App's built-in authentication. All API endpoints (except `/api/messages`) require a valid Bearer
  token issued for this app's audience.
- **RBAC:** The Bot UAMI is the only identity with data-plane access to Storage.
  Neither app registration has Azure resource permissions.

---

## 3. API Authentication

When an external system sends a notification through the REST API, the following sequence occurs.

```mermaid
sequenceDiagram
    participant Caller as API Caller
    participant Entra as Entra ID
    participant EasyAuth as EasyAuth (Function App)
    participant Middleware as AuthMiddleware
    participant Function as Notification Function

    Caller->>Entra: POST /oauth2/v2.0/token<br/>scope=api://<api-app-id>/.default<br/>grant_type=client_credentials
    Entra-->>Caller: Access token (JWT)

    Caller->>EasyAuth: POST /api/v1/notify/{alias}<br/>Authorization: Bearer <token>

    Note over EasyAuth: Validates JWT:<br/>issuer, audience (api://<api-app-id>),<br/>signature, expiry

    alt Invalid or missing token
        EasyAuth-->>Caller: 401 Unauthorized
    else Valid token
        EasyAuth->>Middleware: Request + headers:<br/>X-MS-CLIENT-PRINCIPAL-ID<br/>X-MS-CLIENT-PRINCIPAL (base64 claims)

        Middleware->>Middleware: Decode X-MS-CLIENT-PRINCIPAL<br/>Extract roles from claims

        alt Missing Notifications.Send role
            Middleware-->>Caller: 403 Forbidden
        else Has Notifications.Send role
            Middleware->>Function: Execute notification logic
            Function-->>Caller: 200 OK / 202 Accepted
        end
    end
```

**Important details:**

- The `appRoleAssignmentRequired` property is set to `true` on the API App Registration's service
  principal. This means Entra ID itself will reject token requests from principals that have not
  been granted the `Notifications.Send` app role — providing defense-in-depth before EasyAuth even
  sees the request.
- EasyAuth is a platform-level feature (runs outside your application code). It sets the
  `X-MS-CLIENT-PRINCIPAL-ID` header to the caller's Entra ID object ID, which is also used as the
  rate-limiting key.
- The token endpoint is:
  `https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/token`

### Alert Webhook Authentication

Azure Monitor Action Groups use the same API app registration for AAD-authenticated
webhook calls. The Action Group acquires a token from Entra ID with audience
`api://<api_app_id>` and includes it as a Bearer token in webhook requests. EasyAuth
on the Function App validates this token the same way it validates direct API calls.

**Deployment constraint:** Creating an Action Group with AAD webhook auth requires
the deploying identity to own the target app registration. See
[prerequisites section 3.2](prerequisites.md#32-api-app-registration).

---

## 4. Bot Framework Authentication

When a user interacts with the bot in Teams, messages flow through the Bot Framework Connector,
which acts as a trusted intermediary.

```mermaid
sequenceDiagram
    participant User as Teams User
    participant Teams as Microsoft Teams
    participant BFC as Bot Framework Connector
    participant FuncApp as Function App (/api/messages)
    participant CloudAdapter as CloudAdapter (M365 Agents SDK)
    participant Handler as TeamsNotificationBot Handler
    participant MSAL as MSAL Token Client

    User->>Teams: Sends message / installs bot
    Teams->>BFC: Routes activity

    BFC->>BFC: Adds Authorization JWT<br/>(issuer: login.botframework.com)

    BFC->>FuncApp: POST /api/messages<br/>Authorization: Bearer <token>

    Note over FuncApp: /api/messages is excluded<br/>from EasyAuth (configured<br/>in Terraform excludedPaths)

    FuncApp->>FuncApp: Validate JWT (BotRequestAuthentication):<br/>signature (Bot Framework keys),<br/>issuer, audience (<bot-app-id>), lifetime

    alt Missing or invalid token
        FuncApp-->>BFC: 401 Unauthorized
    else Valid token
        FuncApp->>CloudAdapter: Forward request with the validated identity
        CloudAdapter->>CloudAdapter: Check the activity's serviceUrl<br/>(Microsoft hosts, same host as the token's serviceurl claim)
        CloudAdapter->>Handler: Process activity

        Note over Handler: Handle message,<br/>conversationUpdate, etc.

        Handler->>MSAL: Acquire outbound token<br/>(bot app credentials)

        Note over MSAL: With FIC: uses UAMI credential<br/>to exchange for bot app token<br/>via federated credential

        MSAL-->>Handler: Bot Framework token

        Handler->>BFC: Send reply activity<br/>Authorization: Bearer <token>
        BFC->>Teams: Deliver reply
        Teams->>User: Shows bot response
    end
```

**Why `/api/messages` is excluded from EasyAuth:**

EasyAuth would strip or reject the Bot Framework Authorization header because it uses a different
issuer (`login.botframework.com`) and audience (`<bot-app-id>`) than what EasyAuth expects. This
exclusion is configured in Terraform via `excludedPaths` on the auth settings resource.

**Who validates the Bot Framework token:**

The app does, in `BotMessagesFunction`, before the adapter sees the request
(`Helpers/BotRequestAuthentication.cs`). `AddAgentAspNetAuthentication()` registers a JwtBearer
scheme with the Bot Framework signing keys and issuer and the bot's app ID as audience,
but the isolated worker runs no ASP.NET Core authentication middleware, so nothing invokes that
scheme on its own. The M365 Agents SDK does not validate the token either: `CloudAdapter` takes
the caller's identity from `HttpContext.User`, and 1.8 decoded an unvalidated bearer token when
that was empty. So the function authenticates each request explicitly and answers 401 to a request
without a valid token, and to every request if `TokenValidation` is missing or disabled.

A validated token is not enough on its own: the activity names the `serviceUrl` the bot answers to,
with the bot's own Bot Framework token. `OutboundHostValidator` in `appsettings.json`, enforced by
`Helpers/ServiceUrlValidator.cs`, makes the adapter refuse an activity whose `serviceUrl` is not
HTTPS on a Bot Framework or Teams host, or not on the host of the token's `serviceurl` claim, and
`BotService` applies the same check before every proactive turn, since stored conversation
references come from inbound activities. The host list is explicit (`IncludeDefaultMicrosoftHosts`
is off): the SDK's defaults also allow Graph, SharePoint and Blob Storage, for attachment downloads,
and in Microsoft.Agents 1.8 its validator does not check the scheme, so `ServiceUrlValidator`
requires HTTPS itself.

Only `https://api.botframework.com` is an accepted issuer (`TokenValidation:ValidIssuers` in
`appsettings.json`), which is the only issuer of the Bot Connector tokens Teams sends. The sample
`AspNetExtensions.cs` was copied from also accepts Microsoft's Bot Service tenants and, from
`TenantId`, this tenant's Entra ID issuers when the list is empty. Entra issues an app-only token
for the bot's app ID to any app registration or managed identity in the tenant, so with those
issuers any workload in the tenant could post activities as any user. Don't empty the list or add
issuers to it without a caller that needs them.

The signing keys are fetched at runtime from `login.botframework.com`, so the function's egress must
allow it. A blocked fetch shows as `BotMessages: rejected unauthenticated request` warnings for
every Teams message.

**Why `signInAudience` must be `AzureADMultipleOrgs`:**

Even though the bot is SingleTenant, the Bot Framework Connector lives in Microsoft's
`botframework.com` tenant. With `AzureADMyOrg`, the Connector cannot authenticate to the bot,
causing Teams to silently drop all messages.

---

## 5. Webhook Token Authentication (updown.io ingress)

`POST /api/v1/ingest/updown/{token}` is a deliberately **separate, anonymous trust zone** for
[updown.io](https://updown.io) webhooks (which cannot obtain an Entra ID token and are unsigned).
It never shares code with the AAD-gated routes.

- **The `{token}` is the credential.** It is a high-entropy capability secret embedded in the URL,
  created by the `create-webhook` bot command and bound to one conversation. Only its **SHA-256** is
  stored (`webhooktokens` table); the plaintext is shown **once** and never logged. Rotate with
  `rotate-webhook` if a URL leaks.
- **How the ingress stays anonymous while the rest of the app doesn't.** EasyAuth runs with
  `require_authentication=true` and `unauthenticatedClientAction=Return401`: a request without a
  valid token gets a platform `401` before it reaches the app. The exceptions are the excluded
  paths `/api/messages`, `/api/health`, `/api/v1/openapi.yaml`, and the ingress, listed as both
  `/api/v1/ingest/updown` and `/api/v1/ingest/updown/*`. Microsoft documents only the
  `/path/subpath/*` form and not whether a bare path covers its children, and without a working
  exclusion every updown webhook would get a 401. That is why the ingress is listed both ways.
  Verified on dev (2026-09-24): real updown webhooks to `/api/v1/ingest/updown/<token>` reached
  the handler and were enqueued, so the `/*` entry works. The bare entry is kept because it is
  harmless; the bare path itself has no route (404).
- **The allowlist runs before the token lookup.** In `enforce` mode, a request from a non-updown IP
  gets `403` ("Source IP not allowed", problem+json with `X-Correlation-Id`) whatever its token,
  so a probe with an unknown token from elsewhere sees 403, not 404.
- **`AuthMiddleware` is the second layer.** It serves exactly those routes without a principal
  (the ingress by the `/api/v1/ingest/updown/` prefix, the rest by exact match; a suffix match
  would also exempt alias-shaped paths such as `/api/v1/notify/health`). Everything else still
  needs the EasyAuth-validated `X-MS-CLIENT-PRINCIPAL-ID` header and the `Notifications.Send` role.
  The excluded paths come from `scripts/generate-requirements.sh`, and `validate-requirements.sh`
  fails if a route `AuthMiddleware` serves anonymously is missing from them.
- **Source-IP allowlist — defense-in-depth, not the primary control.** The ingress optionally
  restricts callers to updown's published IPs (resolved from `ips.updown.io`), with modes
  `off` / `log-only` / `enforce` (**default — secure by default**). `enforce` returns `403` for a
  non-updown IP; an empty/unresolved list never blocks (fail-safe). Managed via the `show-ip-allow-list` /
  `update-ip-allow-list` bot commands. The token remains the primary gate.
  - **Client IP source (Flex):** the real caller IP is read from the `CLIENT-IP` request header (the
    ARR front end sets it; `X-Forwarded-For`/`X-Azure-*` are absent on Flex Consumption + isolated
    worker, where the connection is loopback). See `IpMatcher.ClientIpHeaders`.
  - **Allowlist lifecycle:** populated automatically — a startup warm-up (`IHostedService`) plus a
    lazy refresh on ingest when the cached list is stale (default 48 h). No bot command or deploy step
    needed; `update-ip-allow-list` forces an immediate refresh.
- **Token redaction in telemetry — partial.** The token must never reach App Insights. Worker-emitted
  telemetry is scrubbed: `TokenRedactingTelemetryInitializer` rewrites `.../ingest/updown/<token>` →
  `/***` in `RequestTelemetry` **and** `TraceTelemetry`, and all logged values pass through
  `LogSanitizer`. **Residual:** the HTTP `requests` telemetry for an isolated-worker trigger is emitted
  by the **Functions host**, which a worker-registered initializer can't reach, so `requests.url` may
  still contain the raw token. Mitigate by restricting **App Insights read access**; rotate a webhook
  (`rotate-webhook <id>`) if its URL may have been exposed. (Tracked in
  `docs/feat-updown-io-webhook/refinements.md` F9.)
- Cards are rendered by the app (validator-safe, no actionable content), labelled *unverified
  sender*, so a leaked token is bounded to benign card text.

---

## 6. Rate Limiting

API endpoints are protected by ThrottlingTroll middleware to prevent abuse and ensure fair access
across callers. Two disjoint rules apply:

| Zone | Key | Window / limit |
|------|-----|----------------|
| AAD routes (`/api/v1/notify\|alert\|send\|checkin\|aliases`) | `X-MS-CLIENT-PRINCIPAL-ID` (per authenticated caller, set by EasyAuth) | 60 req / 60 s |
| updown ingress (`/api/v1/ingest/*`) | **source IP** (resolved via `IpMatcher.ClientIpHeaders` — `CLIENT-IP` on Flex; see §5) | 100 req / 60 s (defaults) |

**Never trust a principal header on an EasyAuth excluded path.** On dev (2026-09-24), 60 anonymous
`GET /api/v1/openapi.yaml` requests carrying a forged `X-MS-CLIENT-PRINCIPAL-ID` drew a `429`:
EasyAuth passes client-supplied principal headers through on the paths it doesn't check. So
`openapi.yaml` is outside the principal-keyed rule, and both rule patterns are anchored on
`scheme://host/`. ThrottlingTroll matches the full URL including the query string, and unanchored,
`/api/messages?x=/api/v1/send` would have fallen under the principal rule. `AuthMiddleware` never
reads principal headers on the routes it exempts.

Counters are stored in the `ThrottlingTrollCounters` Azure Table; exceeding a limit returns
`429 Too Many Requests` with a `Retry-After` header. The AAD rule uses a negative-lookahead pattern
so it never applies to the anonymous ingress; the ingress rule is keyed by source IP because those
requests carry no principal.

---

## 7. Configuration Reference

Auth-related environment variables on the Function App, set by Terraform at deployment time.

| Variable | Purpose |
|----------|---------|
| `BotAppId` | Bot app registration client ID. Used for proactive messaging (`ContinueConversationAsync`) and displayed in diagnostic output. |
| `TenantId` | Entra ID tenant ID. Used for the MSAL authority endpoint. Inbound bot tokens are not accepted from the tenant's issuers (see section 4). |
| `ApiAppId` | API app registration client ID. Displayed in the `setup-guide` bot command to help callers configure their token requests. |
| `AzureWebJobsStorage__credential` | Set to `managedidentity`. Tells the Functions host to use managed identity instead of connection strings for storage access. |
| `AzureWebJobsStorage__clientId` | Bot UAMI client ID. Identifies which managed identity to use when multiple are assigned to the Function App. |
| `AzureWebJobsStorage__blobServiceUri` | Blob endpoint for the storage account. Used by the Functions host for internal state (leases, deployment). |
| `AzureWebJobsStorage__queueServiceUri` | Queue endpoint. Used by queue triggers and the Functions host. |
| `AzureWebJobsStorage__tableServiceUri` | Table endpoint. Used by the Functions host and application code for conversation references, aliases, and throttling counters. |
| `Connections__ServiceConnection__Settings__ClientSecret` | Bot client secret. Only used for local Dev Tunnels testing — in production, the FIC (federated identity credential) eliminates the need for secrets. Not set in the deployed Function App. |

**Note:** The M365 Agents SDK also reads from `appsettings.json` (baked into the published app) for
`TokenValidation` and `Connections` configuration. These values (`<bot-app-id>`, `<tenant-id>`,
`<uami-client-id>`) are compiled into the app and must match the Terraform-injected environment
variables. Ensure these values are consistent between `appsettings.json` and the Terraform module configuration.

### Webhook ingress settings (optional)

These tune the updown ingress (§5). All are **optional with production-safe defaults** and are
**not** exposed as Terraform module inputs — set them ad-hoc on the Function App (`az functionapp
config appsettings set ...`) only when you need to deviate from the default.

| Variable | Default | Purpose |
|----------|---------|---------|
| `UpdownWebhook__IpFilterMode` | `enforce` | Source-IP allowlist mode: `off` / `log-only` / `enforce`. Secure by default; loosen (per-deployment via `az`, or `local.settings.json` for local curl testing) only when needed — an `az` override reverts to this default on the next infra apply. |
| `UpdownWebhook__IpAllowlistHost` | `ips.updown.io` | DNS name resolved for the allowlist. |
| `UpdownWebhook__IpAllowlistMaxAgeHours` | `48` | Staleness threshold that triggers a lazy allowlist refresh. |
| `UpdownWebhook__DebugLogPayload` | `false` | When `true`, logs the raw webhook body (sanitized, no token) at Debug. Turn off after troubleshooting. |
| `UpdownWebhook__MaxBodyBytes` | `28672` (28 KB) | Ingress body cap; keeps the Base64-encoded queue message under Storage's 64 KB limit. |

### API settings (optional)

Optional with defaults in code, and not Terraform module inputs, like the webhook settings above.

| Variable | Default | Purpose |
|----------|---------|---------|
| `Idempotency__ExpiryHours` | `168` (7 days) | How long an `Idempotency-Key` (and an updown dedupe marker) counts. See [API Reference §7](api-reference.md#7-idempotency). |
| `DeliveryRecords__RetentionDays` | `180` | How long a message's delivery record is kept, for `GET /v1/messages/{messageId}`. |

---

*Last updated: 2026-07-02*
