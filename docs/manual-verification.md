# Manual verification checklist

Some behavior in this app cannot be pinned by automated tests and must be verified against real
Teams on the **dev** environment:

- **Proactive sends** — `BotService.SendAsync` / `UpdateAsync` (and the `SendMessageAsync` /
  `SendAdaptiveCardAsync` wrappers) compose the concrete `CloudAdapter.ContinueConversationAsync`
  with Bot Framework token acquisition; no test executes that chain. That includes posting into a
  thread (`;messageid=`), `UpdateActivity`, and the roster reads and mention entities behind
  `mentions`.
- **Channel enumeration** — `BotService.EnumerateAndStoreTeamChannelsAsync` runs inside a proactive
  turn and calls the Teams channel-list REST API with a self-built authenticated client.
- **Real Teams payloads** — install/uninstall, channel and team lifecycle events, and card invokes
  arrive with payload shapes that fixtures only approximate.

Run this checklist on dev before promoting any change that touches the bot turn pipeline, the
Agents SDK packages, `BotService`'s proactive paths, or authentication — and after the
`Microsoft.Agents.Extensions.MSTeams` migration specifically, run **all** of it.

## Setup

1. Deploy the build to dev with the deploy workflow in the ops/infra repo. To verify before
   releasing, cut a pre-release from the branch and deploy it by tag
   ([contributing §8, Pre-releases](contributing.md#pre-releases)). A deploy that tracks the
   latest release can put that release back over it on its next run.
2. **Enable the debug logging profile** (app settings on the Function App, added via the ops/infra
   repo or portal for a temporary session):

   | App setting | Value | Effect |
   |---|---|---|
   | `Logging__LogLevel__TeamsNotificationBot` | `Debug` | All handler/service debug logs (activity routing, channel-name resolution fallbacks, teamlookup resolution) |
   | `Logging__LogLevel__Microsoft.Agents` | `Debug` | Agents SDK internals — per-turn route-list matching from `AgentApplication`, adapter and auth diagnostics |

   For a migration-class rollout, deploy dev with these **on from the start** so the first
   exercised paths are captured; remove them once verification passes (Debug volume is noisy and
   App Insights sampling is capped at 20 items/s in `host.json`, so leaving them on degrades
   sampled telemetry).
3. Have App Insights open: `traces` for the debug logs, `dependencies` for storage/Bot Framework
   calls, `exceptions` for anything escaping to the `BotMessages` 500 envelope.

## Checklist

### 0. Bot endpoint authentication

- [ ] **Teams traffic is accepted**: any message to the bot gets its normal answer, and App Insights
  shows `JWT validated: issuer=https://api.botframework.com` (no `BotMessages: rejected`
  warnings). This is the only proof that the function can fetch the Bot Framework signing keys
  through the egress firewall, and that Teams tokens come from the one issuer the app accepts.
- [ ] **Unsigned traffic is refused**: `curl -i -X POST https://<function-app>/api/messages -H
  'Content-Type: application/json' -d '{}'` answers **401**, and the log says
  `BotMessages: rejected unauthenticated request: No Authorization header.`

### 1. Install / uninstall

- [ ] **Install into a team** (pick a non-General channel during install):
  welcome message arrives in the chosen channel; `list-aliases` from that team works;
  App Insights shows the `enumerate_channels` bot operation being processed;
  a `set-alias` + notify (below) proves the install-channel reference row is usable.
- [ ] **Channel enumeration**: after install, aliases created for *other* channels in the team
  resolve names in `list-aliases` (rows were created with names by enumeration).
- [ ] **Install personal chat**: greeting with your name; bot answers `checkin`.
- [ ] **Install group chat**: greeting; `checkin` works.
- [ ] **Uninstall from team**: `remove_team_refs` operation processed; re-run `list-aliases`
  from another scope — aliases pointing at that team show raw IDs (references gone).
- [ ] **Uninstall personal + group chat**: no errors in App Insights.

### 2. Channel lifecycle (in a team where the bot is installed)

- [ ] Create a channel → alias it (`set-alias`) → notify works; `list-aliases` shows its name
  **and the team's name** (not the team GUID), also when run from a 1:1 chat. The
  `channelCreated` payload carries no team name, so this proves it came from `teamlookup`.
- [ ] Rename that channel → `list-aliases` shows the new name and still the team's name.
- [ ] Delete the channel → its reference row is removed (alias renders as raw IDs).
- [ ] Restore the channel → reference reappears; notify works again.

### 3. Team lifecycle

- [ ] Rename the team → `rename_team` operation processed; `list-aliases` shows the new team name.
- [ ] (Optional, destructive) Delete a scratch team → `remove_team_refs` processed.

### 4. Commands and cards

- [ ] `@Bot checkin` **as an @mention in a channel** (mention stripping) and `checkin` in
  personal chat; also `/checkin` with the slash prefix.
- [ ] `help`, `help webhooks`, unknown command.
- [ ] `set-alias` / `list-aliases` / `remove-alias` in channel, personal, and group chat.
- [ ] `create-alias` → submit the card (Action.Submit path) → alias created, confirmation posted.
- [ ] `delete-post`: reply to a bot message; quote a bot message; try it on a human message
  (should refuse politely).
- [ ] `queue-status` / `queue-peek` on an empty poison queue.

### 5. Proactive delivery (the untestable core)

The `/api/v1/*` calls below need `Authorization: Bearer <token>` for a service principal or
managed identity holding the `Notifications.Send` app role on dev. Your own user sign-in won't do:
the role is for applications. A short-lived managed identity federated from CI, deleted after the
run, works well. [API Reference §2](api-reference.md#2-authentication) shows how to get the token
with the Azure CLI or client credentials. A 401 means the token is missing or
invalid, a 403 that it lacks the role. The webhook smoke test is the exception: the ingest URL
(`/api/v1/ingest/updown/{token}`) is anonymous and its path token is the credential, so send it
without a bearer token.

- [ ] `POST /api/v1/notify/{alias}` (text) → message lands in the aliased channel as a **new
  top-level post**, not a thread reply — including after having chatted in a thread with the bot
  (verifies the `;messageid=` strip survives end-to-end).
- [ ] `POST /api/v1/alert/{alias}` → adaptive card renders.
- [ ] Notify a personal-chat alias and a group-chat alias.
- [ ] **Notify an alias on a channel the bot learned by enumeration** (a channel other than the
  one chosen at install, with a row stored before this release if there is one): the message
  lands. Microsoft.Agents 1.10 refuses a reference without a user, and enumerated rows have none;
  `BotService` stands one in (`docs/contributing.md` §9).
- [ ] Webhook smoke: `create-webhook`, POST a sample updown payload to the ingest URL, card lands.
- [ ] (Optional) Force a poison message → poison alert card arrives at the `PoisonAlertAlias`,
  and `GET /api/v1/messages/{messageId}` for it says `failed`.
- [ ] **Delivery status**: `GET /api/v1/messages/{messageId}` for a notify above says `delivered`,
  `postedAs: "post"`, and the channel you expect in `target`.
- [ ] **Reply in a thread**: notify with `"replyTo": "<messageId of a delivered channel post>"` →
  the reply lands in that post's thread; its status says `postedAs: "reply"`. Reply to the reply →
  same thread.
- [ ] **Update in place**: notify with `"update": "<the same messageId>"` and a changed card → the
  original post is replaced (Teams shows "Edited"); no new post appears.
- [ ] **Hold**: send a notify and, at once, a reply to its `messageId` → the reply still lands in the
  thread (it was held until the parent was delivered).
- [ ] **Chat**: `replyTo` a message in a personal or group chat → an ordinary message in that chat.
- [ ] **Mention by UPN and by object ID** in a channel: `"mentions": [{"key": "a", "id": "<UPN>"},
  {"key": "b", "id": "<object ID>"}]` with `<at>a</at>` and `<at>b</at>` in the text → both are
  pinged (they get a notification) under their Teams display names; the status lists no
  `unresolvedMentions`. Repeat with a card.
- [ ] **Someone outside the team**: mention a UPN that isn't a team member → plain text, nobody
  pinged, the UPN in `unresolvedMentions`.
- [ ] **Group chat**: mention a chat member → pinged.
- [ ] **Tag**: mention a real tag of the team → its members are notified. Then an ID the team
  doesn't have → the message still lands, the tag as plain text and in `unresolvedMentions`, and
  any person mention in the same message is still on the right person (no shifted mentions).
- [ ] **Private or shared channel**: mention someone who is in the team but not in the channel, and
  a tag → record what Teams does with each.
- [ ] **Update with mentions**: update a post with a different mention → the edited post shows it.
- [ ] **Direct message by UPN** to a team member who has never chatted with the bot:
  `POST /api/v1/send` with `{"target": {"type": "personal", "userId": "<UPN>"}, ...}` → it arrives
  in a one-to-one chat with the bot; the status shows the person's object ID in `target`, and a
  `user`/`<object ID>` row appears in `conversationreferences`. Send again by object ID → same
  chat, no new search.
- [ ] **Direct message to someone in no installed team** → `failed`, with the "no team" error and no
  poison alert.
- [ ] **Update a direct message**: `/v1/send` with the same target and `"update": "<messageId>"` →
  the message is replaced.

### 6. Teardown

- [ ] Remove the two debug logging app settings.
- [ ] Remove scratch aliases/webhooks created above.

## Recording results

Note the date, build version (`checkin` prints it), and any deviations in the PR or release notes.
Storage rows on dev cannot be read directly with `az` (shared keys disabled; RBAC scoped) — verify
via bot commands and App Insights `dependencies.data` instead.
