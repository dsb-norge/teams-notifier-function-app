# Security and Quality Findings

The repository's **Security and quality** tab collects findings from several scanners: CodeQL
code scanning (Default Setup), Code Quality, Trivy and BinSkim (via `msdo.yml`), Dependabot
(vulnerabilities and malware), and secret scanning (default and generic patterns). Copilot's PR
review catches some of the same problems, but not reliably, so these findings are checked
separately at fixed points.

## When to check

- **After merging a PR**, once the scans on the merge commit have finished.
- **Before merging a release-please PR**, so a release doesn't ship with an open finding nobody
  has looked at.

## How to check

```bash
bash scripts/security-findings.sh --wait   # waits for the scans on main's HEAD, then reports
bash scripts/security-findings.sh          # reports now; warns if scans are still running
bash scripts/security-findings.sh --all    # also lists the ignored findings below
bash scripts/security-findings.sh --json   # machine-readable, including URLs
```

The script is read-only. It lists every open finding except those in the
[permanently ignored](#permanently-ignored-findings) table, and it names any entry in that table
that is no longer open so the entry can be removed. It needs `gh` with the `repo` scope and `jq`.

**Code Quality AI findings are not covered.** GitHub has no API for them (checked 2026-09-25);
they exist only in the web UI and are not part of this routine.

## How to assess a finding

Treat each finding as a question, not an instruction. A scanner's suggested fix is often wrong
for this codebase: broad catches in side concerns are deliberate
([contributing.md §5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths)),
and some findings are rejected on sight
([§5](contributing.md#findings-that-are-rejected-on-sight)). For each one, decide:

1. **Fix it** in a follow-up PR. Before a release, decide whether the fix has to land first.
   GitHub closes a fixed finding by itself on the next scan of `main`.
2. **Ignore it permanently** when the code is deliberate or the finding is a false positive and
   that won't change. Add a row to the table below with the reason.
3. **Leave it open** when it is real but not worth acting on yet. It will show up again at the
   next check, which is intended.

**Findings are not dismissed or resolved in GitHub.** The table below is the record. Alerts that
were dismissed in GitHub before this routine existed stay dismissed and don't appear in the
report.

## Permanently ignored findings

Entries are per finding number, not per rule, so a new instance of a known rule is still
assessed: a new broad catch in an auth path is a defect even though the ones below are fine. GitHub
often opens the same finding under a new number when the code around it moves, even by a few
lines: assess it again, add the new ID, and remove the old one (the script lists it as no longer
open). A "Was" note in the reason keeps the trail.

The script reads the ID from the first column, so keep it in the form `` `<kind>#<number>` ``,
where `<kind>` is `code-scanning`, `code-quality`, `dependabot` or `secret-scanning`.

| ID | Rule | Location (when recorded) | Why it is ignored | Recorded |
|----|------|--------------------------|-------------------|----------|
| `code-scanning#52` | `cs/log-forging` | `src/TeamsNotificationBot/Middleware/AuthMiddleware.cs:82` | Values pass through `LogSanitizer.Sanitize()` into structured `ILogger` parameters. Default Setup can't apply the repo's `Sanitize` barrier to a source-analyzed method; the same line was dismissed as `code-scanning#32` and `code-scanning#33` before it shifted. | 2026-10-08 |
| `code-scanning#53` | `cs/log-forging` | `src/TeamsNotificationBot/Middleware/AuthMiddleware.cs:82` | Same line and reason as `code-scanning#52`. | 2026-10-08 |
| `code-scanning#54` | Trivy `CVE-2026-128145` | `tests/TeamsNotificationBot.Tests/bin/Release/net10.0/.azurefunctions/function.deps.json:1577` | `System.Text.Json` 10.0.10 is named only in the manifest of the extension bundle the Worker SDK generates (`.azurefunctions/`), pulled in by `Microsoft.Azure.WebJobs.Extensions.Storage.Queues` 5.3.10 through `Microsoft.Extensions.Hosting` 10.0.10. No `System.Text.Json.dll` ships in the bundle: the Functions host loads its own, so the vulnerable assembly never runs in this app, and the generated project can't be pinned from the `.csproj`. Revisit when a `System.Text.Json.dll` appears in `.azurefunctions/`, or when a queue extension release moves past 10.0.10 (the finding then closes by itself). Checked 2026-12-11 against Worker extension 5.5.6, the latest. | 2026-12-11 |
| `code-scanning#55` | Trivy `CVE-2026-136570` | `tests/TeamsNotificationBot.Tests/bin/Release/net10.0/.azurefunctions/function.deps.json:1577` | Same package, bundle and reason as `code-scanning#54`. | 2026-12-11 |
| `code-scanning#56` | Trivy `CVE-2026-128145` | `src/TeamsNotificationBot/bin/Release/net10.0/.azurefunctions/function.deps.json:1577` | Same package, bundle and reason as `code-scanning#54`. | 2026-12-11 |
| `code-scanning#57` | Trivy `CVE-2026-136570` | `src/TeamsNotificationBot/bin/Release/net10.0/.azurefunctions/function.deps.json:1577` | Same package, bundle and reason as `code-scanning#54`. | 2026-12-11 |
| `code-scanning#58` | Trivy `CVE-2026-128145` | `src/TeamsNotificationBot/obj/Release/net10.0/WorkerExtensions/bin/Release/net8.0/Microsoft.Azure.Functions.Worker.Extensions.deps.json:1577` | Same package, bundle and reason as `code-scanning#54`. | 2026-12-11 |
| `code-scanning#59` | Trivy `CVE-2026-136570` | `src/TeamsNotificationBot/obj/Release/net10.0/WorkerExtensions/bin/Release/net8.0/Microsoft.Azure.Functions.Worker.Extensions.deps.json:1577` | Same package, bundle and reason as `code-scanning#54`. | 2026-12-11 |
| `code-scanning#60` | Trivy `CVE-2026-128145` | `src/TeamsNotificationBot/obj/Release/net10.0/WorkerExtensions/bin/Release/net8.0/bin/function.deps.json:1577` | Same package, bundle and reason as `code-scanning#54`. | 2026-12-11 |
| `code-scanning#61` | Trivy `CVE-2026-136570` | `src/TeamsNotificationBot/obj/Release/net10.0/WorkerExtensions/bin/Release/net8.0/bin/function.deps.json:1577` | Same package, bundle and reason as `code-scanning#54`. | 2026-12-11 |
| `code-quality#221` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/TeamsBotHandler.cs:266` | Poison-alias nudge is a side concern. Was `code-quality#191`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#222` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/TeamsBotHandler.cs:528` | Team name lookup in `teamlookup` is a side concern; a failure must not stop the turn. Was `code-quality#192`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#223` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/TeamsBotHandler.cs:599` | Channel list fetch for name backfill is a side concern. Was `code-quality#193`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#226` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/TeamsBotHandler.cs:1607` | `delete-post` failure path: whatever makes `DeleteActivityAsync` fail, the user gets a reply instead of a 500. Was `code-quality#224`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#227` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/TeamsBotHandler.cs:1962` | Conversation-reference auto-refresh is a side concern. Was `code-quality#225`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#235` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/BotService.cs:598` | Channel- and team-name backfill is a side concern. Was `code-quality#228`, before that `code-quality#215`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#237` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/BotService.cs:758` | Channel enumeration at install is a side concern. Was `code-quality#230`, before that `code-quality#217`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#236` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/BotService.cs:912` | `LastUpdated` stamping runs after the send; a failure must not make the queue post again. Was `code-quality#229`, before that `code-quality#216`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#201` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/DeliveryRecords.cs:105` | Releasing a send claim runs while the send failure propagates. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#208` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/DeliveryRecords.cs:178` | Recording a permanent failure; the failure is already reported. Was `code-quality#202`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#209` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/DeliveryRecords.cs:196` | Removing the record of a failed enqueue runs while that failure propagates. Was `code-quality#203`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#210` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/DeliveryRecords.cs:242` | Recording a delivery runs after Teams accepted the message; a throw would make the queue post it twice. Was `code-quality#204`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#220` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/DeliveryEvents.cs:114` | Delivery-event tracking runs right after a message was queued or delivered. Was `code-quality#186`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#219` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/DeliveryEvents.cs:99` | Flushing telemetry at the end of a delivery attempt runs after the outcome is decided; a throw would make the queue post a delivered message again. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#187` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/IdempotencyService.cs:114` | Completing an idempotency claim runs after the message was queued. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#188` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/IdempotencyService.cs:136` | Releasing an idempotency claim runs while the request's own failure propagates. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#196` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Functions/PoisonQueueMonitorFunction.cs:51` | Marking a poisoned message failed must not stop the poison alert. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#198` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Functions/PoisonQueueMonitorFunction.cs:97` | Best-effort parse of `enqueuedAt` for the alert card, inside a function that must never throw. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#197` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Functions/PoisonQueueMonitorFunction.cs:109` | The poison monitor catches everything to avoid a `-poison-poison` cascade. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#184` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Functions/CheckInFunction.cs:63` | The check-in body is optional and only labels the source; any failure to read it means `unknown`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-08 |
| `code-quality#232` | `cs/catch-of-all-exceptions` | `src/TeamsNotificationBot/Services/AlertCardBuilder.cs:72` | Rendering an alert card's custom properties and context is a side concern: if it fails, the card goes out with its essentials, since Azure doesn't retry the 500 the alert would otherwise get. Was `code-quality#231`. [§5](contributing.md#broad-catch-exception-is-deliberate-in-side-effect-paths) | 2026-10-16 |
| `code-quality#166` | `cs/local-not-disposed` | `tests/TeamsNotificationBot.Tests/Services/TeamsBotHandlerChannelNameBackfillTests.cs:148` | `HttpResponseMessage` returned from a test `HttpMessageHandler` is disposed by the owning `HttpClient`. [§5](contributing.md#findings-that-are-rejected-on-sight) | 2026-09-25 |
| `code-quality#167` | `cs/local-not-disposed` | `tests/TeamsNotificationBot.Tests/Services/TeamsBotHandlerChannelNameBackfillTests.cs:149` | Same test handler as `code-quality#166`. [§5](contributing.md#findings-that-are-rejected-on-sight) | 2026-09-25 |
