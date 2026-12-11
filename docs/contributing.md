# Contributing

Guidelines for building, testing, and contributing to the Teams Notification Bot. For local development setup, see [Local Development](local-development.md).

---

## 1. Getting Started

```bash
git clone <repository-url>
cd teams-notification-bot
```

Install the prerequisites listed in [Local Development - Prerequisites](local-development.md#1-prerequisites), then run:

```bash
cd src/TeamsNotificationBot
./setup-local.sh offline
```

This generates `local.settings.json` with mock values so you can build and test without Azure access.

---

## 2. Building

```bash
# Build (from repo root — dotnet finds the .slnx solution file)
dotnet build

# Publish a release build
dotnet publish src/TeamsNotificationBot -c Release -o ./publish
```

The publish output in `./publish` is what gets deployed to the Azure Function App.

---

## 3. Testing

The project has a comprehensive test suite covering all functions, services, middleware, and models.

```bash
# Run all tests
dotnet test --project tests/TeamsNotificationBot.Tests/

# Run a specific test class
dotnet test --project tests/TeamsNotificationBot.Tests/ -- --filter-class "*NotifyFunctionTests"
```

All tests must pass before submitting a pull request. Integration tests require Azurite to be **installed** (`npm install -g azurite`) but not running — `AzuriteFixture` starts its own instance on a dedicated port triple from 11000 and tears it down afterwards. It deliberately ignores any emulator on the default 10000-10002 ports, so a `func host start` session can keep running while you test, and two concurrent `dotnet test` runs won't fight over one emulator.

The Azure Monitor alert endpoint is tested against Microsoft's own payloads. Microsoft publishes no usable machine-readable common alert schema, so `scripts/fetch-alert-samples.py` vendors the documented sample payloads and the essentials field list, at a pinned commit of the docs repository, into `tests/TeamsNotificationBot.Tests/TestData/AzureMonitorAlerts/` (its README has the provenance, licence and refresh steps). Every sample must come out of the alert function as a valid card (`AlertFunctionSampleTests`), and every documented essentials field must be modelled or explicitly left out (`CommonAlertPayloadTests`), so a refresh that brings a new field or alert shape fails until someone decides about it. Real alert payloads captured from an environment never go into that folder or any fixture: they carry internal names and IDs (see [This repository is public](#this-repository-is-public)).

The updown webhook ingress is covered by: unit tests for payload parsing (inline fixtures in `UpdownPayloads.cs`), card building (colour/facts/null-safety/validator-clean/link domain-gating), the webhook token store (hash-only persistence, rotate), `IpMatcher` (IPv4/IPv6/CIDR + `ip:port` normalisation), and command routing; Azurite integration tests for the ingest function (token 404, malformed→200, filter modes → 403/allow, dedupe) and the allowlist service (resolve/diff/DNS-failure-keeps-list/lazy refresh).

---

## 4. App Requirements

The file `src/TeamsNotificationBot/app-requirements.json` declares the app's infrastructure and manifest dependencies. It is consumed by the Terraform module (queues, routes, auth settings, runtime version) and the manifest script (version, Teams app configuration, command lists).

When you change queue names, HTTP routes, function bindings, required app settings, or auth configuration, regenerate and validate the requirements:

```bash
cd scripts
./generate-requirements.sh
./validate-requirements.sh
```

Always commit the updated `app-requirements.json` alongside your code changes.

---

## 5. Code Style

- Follow .NET conventions: `PascalCase` for public members, `camelCase` for private fields and local variables.
- Use `DateTimeOffset.UtcNow` instead of `DateTime.UtcNow` for all timestamp operations to avoid mixed `DateTimeKind` values, which round-trip incorrectly through Azurite and Azure Table Storage.
- Use Azure Functions isolated worker patterns (not in-process).
- Use `async`/`await` throughout. Never use `.Result` or `.Wait()` on tasks.
- Keep functions thin: validate input, delegate to services, return responses.
- Use constructor injection for all dependencies.
- Log at appropriate levels: `Information` for business events, `Warning` for recoverable issues, `Error` for failures.
- Wrap user-controlled values in `LogSanitizer.Sanitize()` before logging (CWE-117 barrier — see the CI/CD section on CodeQL).
- Secret/webhook handling: never log a plaintext token (store/compare only its SHA-256); derive the source IP from the `X-Forwarded-For` first hop via `IpMatcher.ParseClientIp` (strips Azure's `ip:port`) with a fallback to `RemoteIpAddress`; wrap DNS resolution in try/catch so a transient failure degrades gracefully rather than throwing.
- Keep `src/` free of nullable warnings (`CS8602`/`CS8604`). Two lived in `TeamsBotHandler` from the MSTeams migration until 2026-08-26; both were false positives, but while they sat there they surfaced as CI annotations on every PR touching the file and would have masked a real one. Where an invariant is real but invisible to flow analysis, prefer a `?? fallback` over `!` when a sane fallback exists, and comment why.

---

### Broad `catch (Exception)` is deliberate in side-effect paths

GitHub's **Code Quality** surface (separate from code scanning — those alerts are all triaged to
zero) flags `cs/catch-of-all-exceptions` in around a dozen places. Almost all are intentional and
should **not** be narrowed. The rule in this codebase is:

> A failure in a *side concern* must never break notification delivery.

Channel- and team-name backfill (including the `teamlookup` name query), conversation-reference auto-refresh, `LastUpdated` stamping, the
poison-alias nudge, channel enumeration, the updown allowlist warm-up and DNS refresh, delivery-event
tracking and flushing (`DeliveryEvents`, which runs right after a message was queued or delivered,
and at the end of every delivery attempt),
completing and releasing an idempotency claim (`IdempotencyService`, after the message was queued or
while the request's own failure propagates), delivery-record writes after a send or a failure
(`DeliveryRecords`), reading the check-in's optional body (it only labels the source; anything
unreadable means `unknown`), rendering an alert card's custom properties and context
(`AlertCardBuilder`: the card then goes out with its essentials, since Azure doesn't retry the 500
the alert would otherwise get), and best-effort test teardown are all side concerns. So is the `delete-post` command's failure path:
whatever makes `DeleteActivityAsync` fail, the user gets a reply instead of the turn failing
into the `BotMessages` 500 envelope. Each catches broadly and continues, logging at `Debug`/`Warning`; the check-in body
parse and test teardown are silent, since a failure there carries nothing worth logging.
Narrowing them to specific exception types would convert an unforeseen SDK or Table Storage error
into a dropped notification — the opposite of what we want. `PoisonQueueMonitorFunction` catches
everything for the same reason, to avoid a `-poison-poison` cascade.

Two places are **not** side concerns, and there a broad catch is a genuine defect:

- **Auth and validation decisions.** `AuthMiddleware.HasRequiredRole` previously wrapped its
  whole body in `catch (Exception) { return false; }`, which made a bug in the parser
  indistinguishable from a legitimately denied caller — every failure became a 403. It now checks
  shape explicitly with `JsonValueKind` guards and catches only `FormatException` and
  `JsonException`, the two a caller can actually provoke. Anything else surfaces as a 500.
- **Anything that decides whether to send.** If a catch determines *whether* a notification goes
  out (rather than decorating one that is going out anyway), it must be specific.

When adding a broad catch, say in a comment which of the two categories it falls into.

The CodeQL query behind this finding exempts a catch that has an exception filter (`when (…)`)
or that rethrows. Don't add a filter just to quiet it; add one only when it changes behaviour
you want.

**Findings are not dismissed in GitHub.** A deliberate catch or a test-double `IDisposable`
hit is recorded in the permanently ignored table in
[Security and Quality Findings](security-findings.md), citing this section, so the next check
skips it.

### Findings that are rejected on sight

Recorded so they are not re-litigated each scan:

- **`ResponseFabric` is not a typo.** It is the real `ThrottlingTroll` options member
  (`Program.cs`). Tooling periodically suggests "ResponseFactory" — ignore it.
- **Em dashes in comments and docs are intentional** house style. Do not convert them to `--`.
- **`SetupGuideCardBuilder` does not need `PropertyNamingPolicy = CamelCase`.** Every anonymous
  object there already uses lowercase member names, and `AdaptiveTextBlock` carries explicit
  `[JsonPropertyName]` attributes, which override a naming policy anyway. Adding the option is a
  no-op that also allocates a fresh `JsonSerializerOptions` per call.
- **`IDisposable` findings in test doubles.** `TurnContextStateCollection` in `TurnContextStub` is
  returned from a Moq setup and must outlive the helper (the turn pipeline NREs without it), and
  `HttpResponseMessage`s returned from a test `HttpMessageHandler` are disposed by the owning
  `HttpClient`. Both are false positives.
- **"Prefer X-Forwarded-For over CLIENT-IP" is backwards.** `CLIENT-IP` is set by the Flex
  front end; `X-Forwarded-For` can be supplied by the caller. `IpMatcher.ClientIpHeaders` puts
  `CLIENT-IP` first on purpose, for both the updown source-IP filter and the ingest rate-limit
  key, and `IpMatcherTests`/`RateLimitPolicyTests` pin that order. A suggested test asserting
  the opposite precedence is wrong, not missing coverage.
- **`AdaptiveTextBlock` `Type`/`Text` "should be required"** was fixed (fixed getter, `required`
  text). If it resurfaces in another shape, it's the same finding.

---

## 6. Pull Requests

### Before Submitting

1. **Branch from main** with a descriptive branch name.
2. **All tests pass**: `dotnet test --project tests/TeamsNotificationBot.Tests/` exits with code 0.
3. **Requirements are up to date**: Run `scripts/generate-requirements.sh` if you changed infrastructure dependencies. CI will catch staleness automatically.
4. **No leaked secrets or identifiers**: Wrap user-controlled values in `LogSanitizer.Sanitize()` when logging (see §5); secret scanning push protection blocks pushed credentials.
5. **No internal names**: the diff, the commit messages and the PR text name no private repo, internal resource, internal address or person. See [This repository is public](#this-repository-is-public).
6. **Descriptive commit messages**: Use conventional commits where possible (`feat:`, `fix:`, `docs:`, `refactor:`, `test:`).

### This repository is public

This repository is public, and the infrastructure and operations repos that deploy it are
private. Anyone can read what lands here, and some of it can't be taken back: release-please
copies commit messages into `CHANGELOG.md` and the release notes, `main`'s history is not
rewritten, and tags can't be deleted. So nothing that lands here names internal systems or
people. That covers code, comments, docs, test fixtures, commit messages, PR titles and
descriptions, and review replies.

Don't name:

- **Private repositories**, or their workflows and jobs. Write "the ops/infra repo" or "the
  downstream deploy tooling".
- **Internal environments and Azure resources**: subscription, resource group, Function App,
  storage account and landing-zone names. "dev" or "the test environment" is enough.
- **Internal addresses**: IPs, hostnames, CIDRs and email addresses. Public IPs count too: an
  office or VPN egress address identifies the organization. Examples use the documentation
  ranges (`192.0.2.0/24`, `198.51.100.0/24`, `203.0.113.0/24`, `2001:db8::/32`) or the
  Terraform module's defaults, and `example.com` for domains and email addresses.
- **Real Teams and Entra content**: team, channel and alias names, and tenant, app registration,
  object and conversation IDs.
- **People**: write "the maintainer" or "the operator", not a name.
- **Internal documents and tickets** that a reader outside the organization can't open.

Public repositories are fine to name, such as the Terraform module
[`dsb-norge/terraform-azurerm-teams-notification-bot-lz`](https://github.com/dsb-norge/terraform-azurerm-teams-notification-bot-lz).

Most leaks come from things copied out of a real environment: App Insights rows, logs, `az`
output, a pasted test report, or a real Teams payload turned into a test fixture. Paraphrase or
replace them before they go into a doc, a test, a commit or a PR. Secret
scanning catches credentials, not names, so read the diff and the commit messages against this
list before pushing.

### PR Description

Include:
- What changed and why.
- How to test the change (steps or commands).
- Whether Terraform changes are needed alongside the app change.

### Review Checklist

- Does the change maintain backward compatibility with the API?
- Are new endpoints documented in `openapi.yaml`?
- Are new app settings added to both `app-requirements.json` (via the seed file) and `local.settings.json.example`?
- Do new services have corresponding unit tests?

### Review threads: every one gets an answer

Open PRs as **ready for review**, not as drafts: Copilot's automatic review only runs on
ready PRs. After that it reviews every push, and its comments open review threads. `main`'s ruleset
blocks the merge while any thread is unresolved, and `gh pr merge --admin` does **not** bypass
that. Resolve each thread with one of:

1. **The proposed change**, applied as suggested.
2. **A different fix**, when the finding is right but the suggestion isn't the best remedy.
3. **A rationale**, when the finding doesn't apply or the current code is deliberate: say why,
   and if it is a recurring false positive, record it under
   [Findings that are rejected on sight](#findings-that-are-rejected-on-sight) so it isn't
   re-argued.

Reply in the thread saying which of the three it is and linking the fixing commit, then resolve
it. A silent resolve loses the reasoning. Human review threads are handled the same way.

A PR is ready to hand over only when **every thread is resolved** and the review of the latest
push has been read. Pushing a fix triggers a new review, so keep going until one comes back with
nothing unresolved, or a thread needs a decision from a maintainer.

A review can land **after** the PR merged. Handle those threads the same way: fix them in the
next PR and reply on the old thread with a link to it.

---

## 7. CI/CD Pipeline

Every pull request targeting `main` runs the CI jobs below (in `ci.yml`), each gated on a path filter so unrelated changes skip it. A **CI Conclusion** job aggregates their results into a single required status check for branch protection; a skipped job counts as passed.

The workflow-level token has `pull-requests: write` (Validate Requirements posts PR comments). Any job that runs code from the PR branch (Build and Test, Lint Workflows, Deploy Tooling, Release Build) declares `permissions: contents: read`, and checks out with `persist-credentials: false` so the PR's code can't read the token from `.git/config`. Do the same for new jobs.

| Job | What it checks |
|-----|---------------|
| **Build and Test** | Restores, builds, and runs the full test suite (xUnit) with Azurite for storage emulation. Test failures appear as inline annotations and a Job Summary. |
| **Dependency Review** | Blocks PRs that introduce dependencies with known vulnerabilities. Only runs on pull requests. |
| **Validate Requirements** | Regenerates `app-requirements.json` from source and diffs against the committed file. Posts a PR comment with the diff if stale. Then runs `scripts/validate-requirements.sh` for structural validation, and validates a sample Teams manifest with `scripts/deploy/validate-manifest-schema.sh`, the validator a deploy runs. |
| **Lint Workflows** | Runs [actionlint](https://github.com/rhysd/actionlint), which also shellchecks every `run:` block, when anything under `.github/workflows/` or `.github/actions/` changes. Then runs [zizmor](https://docs.zizmor.sh/), a security audit, on `reusable-deploy.yml` (see [The reusable deploy workflow](#the-reusable-deploy-workflow)). Both binaries are pinned by version and SHA-256 in `ci.yml`; bump each pair together. `.github/actionlint.yaml` and `.github/zizmor.yml` hold their configuration. |
| **Deploy Tooling** | When the deploy scripts, their tests or the workflow change: shellcheck and [shfmt](https://github.com/mvdan/sh) on `scripts/deploy/`, `scripts/ci/` and `tests/deploy/`, then the [bats](https://github.com/bats-core/bats-core) suites in `tests/deploy/`. bats is installed at a git-verified commit by `scripts/ci/install-bats.sh`, shfmt by version and SHA-256. |
| **Release Build (dry run)** | On the same changes, runs the shared `build-release-artifacts` action that `release.yml` and `prerelease.yml` use, and checks the three artifacts come out. Nothing is published or attested. |

**CodeQL** runs separately via GitHub's Default Setup (configured in repo settings, not in a workflow file). It performs static analysis for common vulnerability patterns in C# code. A custom model extension in `.github/codeql/extensions/` marks `LogSanitizer.Sanitize()` as a taint barrier for advanced/custom CodeQL setups. **Note:** GitHub **Default Setup does not load repo-local model packs**, so it does not recognise this barrier — `cs/log-forging` alerts still fire on `Sanitize()`-wrapped values and are triaged as **false positives** (the sanitizer strips CR/LF/tab + U+2028/U+2029 and `ILogger` uses structured, non-interpolated logging). Older alerts of this kind were dismissed in GitHub with that rationale; new ones go in the permanently ignored table in [Security and Quality Findings](security-findings.md) instead, which also describes when and how the Security tab is checked. See [`CLAUDE.md`](../CLAUDE.md#things-that-bite) for why this helper must not be renamed or removed without updating the extension in lockstep.

A separate **Microsoft Security DevOps** workflow (`msdo.yml`) runs in parallel:

| Job | When | What it checks |
|-----|------|---------------|
| **Source & Dependency Scan** | PR + push to main | Runs Trivy via MSDO to scan NuGet dependencies for known CVEs. Uploads SARIF to the Security tab and Defender for Cloud. |
| **Binary Scan (BinSkim)** | Push to main only | Runs BinSkim on compiled binaries to check binary-level security properties (DEP, ASLR, stack protection). |

CodeQL and MSDO findings are intentionally non-blocking — they surface in the repository's **Security** tab but do not prevent merging. MSDO additionally feeds findings to Defender for Cloud via SARIF upload.

On push to `main`, the Build/Test, MSDO, and CodeQL jobs run again, plus the [release workflow](#8-versioning-and-releases) triggers.

CI uses concurrency groups — pushing a new commit to a PR cancels any in-progress CI run for that PR.

---

## 8. Versioning and Releases

This project uses [release-please](https://github.com/googleapis/release-please) for automated semantic versioning and release creation.

### How it works

1. **You merge a PR to `main`** with a conventional commit message.
2. **release-please** analyzes the commit and creates (or updates) a release PR that bumps the version, updates `CHANGELOG.md`, and patches version strings in `AppInfo.cs` and `app-requirements.json`.
3. **When the release PR is merged**, release-please creates a GitHub Release with a git tag.
4. **The release workflow** builds the function app, creates signed [build provenance attestations](https://docs.github.com/en/actions/security-for-github-actions/using-artifact-attestations) for the ZIP and `app-requirements.json`, and uploads three artifacts to the release.

GitHub now and then drops the push event of a merge: the release PR is merged, but no workflow
runs for its commit, so there is no tag and no release. Check with
`gh api "repos/dsb-norge/teams-notifier-function-app/actions/runs?head_sha=<sha>" -q .total_count`:
0 a few minutes after the merge means the event was dropped. The merged PR keeps its
`autorelease: pending` label, so release-please creates the tag and the release on the next push
to `main`, for the release PR's own commit. That release can't be deployed: its artifacts are
attested by the later run, so the attestations name the later commit, and the deploy workflow
takes a release only when they name the tag's. The release workflow therefore refuses to build
and attest in a run that didn't start from the release commit, and that release stays without
assets (2.3.0 shipped with assets that no deploy would take, before the check existed). Cut the
next release instead: a `fix` or `feat` merged since does it, or a commit with a
`Release-As: X.Y.Z` footer. Don't tag or upload by hand, and add a line to the stranded
release's notes that points to the next one.

### Commit messages and version bumps

release-please determines the version bump from your commit message prefix:

| Commit prefix | Version bump | Example |
|---------------|-------------|---------|
| `fix:` | Patch (1.2.3 → 1.2.4) | `fix: handle null alias in queue processor` |
| `feat:` | Minor (1.2.3 → 1.3.0) | `feat: add bulk notification endpoint` |
| `perf:` | Patch (1.2.3 → 1.2.4) | `perf: reduce queue processor memory allocation` |
| `feat!:` or `BREAKING CHANGE:` footer | Major (1.2.3 → 2.0.0) | `feat!: remove v1 API endpoints` |
| `docs:`, `chore:`, `refactor:`, `test:` | No release | `docs: update API reference` |

Scoped prefixes work too: `fix(deps):`, `feat(auth):`, etc. The scope appears in the changelog but doesn't affect the bump.

**Important:** When squash-merging a PR, the squash commit message determines the version bump — not the individual commits within the PR. Use the `--subject` flag with `gh pr merge --squash` to control this.

### Release artifacts

Each GitHub Release includes three downloadable artifacts:

| Artifact | Contents | Used by |
|----------|----------|---------|
| `teams-notifier-function-app-v{VERSION}.zip` | Pre-built function app (Release config, R2R compiled for linux-x64) | Deployed to Azure Function App |
| `app-requirements.json` | Infrastructure requirements: queues, routes, auth settings, runtime version | Fed into the Terraform module as `var.app_requirements` |
| `teams-app-package-v{VERSION}.tar.gz` | Teams manifest template, color icon, outline icon | Used by `create-teams-app-package.sh` to build the Teams app ZIP |

The tag format is `teams-notifier-function-app-v{VERSION}` (e.g., `teams-notifier-function-app-v1.2.0`).

See the [Deployment Guide](deployment-guide.md#step-3-deploy-function-app) for how to deploy from release artifacts.

### The reusable deploy workflow

[`.github/workflows/reusable-deploy.yml`](../.github/workflows/reusable-deploy.yml) is how other repositories deploy a release; [Deploy with the reusable workflow](deployment-guide.md#deploy-with-the-reusable-workflow) is the consumer guide. It is part of every release:

- **Its version.** The workflow carries no version of its own. preflight checks `.release-please-manifest.json` out at `job.workflow_sha`, the commit the workflow was called at, and `resolve-target.sh` reads the `"."` package's version from it. The release PR bumps the manifest, so at the tag `teams-notifier-function-app-vX.Y.Z` it says `X.Y.Z` and the workflow deploys its own release; on a branch, a commit SHA or a pre-release tag it names the last full release. **Never add a file under `.github/` to `release-please-config.json` `extra-files`:** `release.yml` runs release-please with `GITHUB_TOKEN`, which can't be given the `workflows` permission, so GitHub rejects its push of the release PR as soon as it touches a workflow file. CI can't catch that, because release-please only runs on `main`; `tests/deploy/workflow.bats` fails instead.
- **Commit types.** A workflow change is a `feat(deploy):` or `fix(deploy):` commit, released like any app change. Consumers get it when they move their `uses:` ref. The inputs are public API: renaming or removing one breaks callers, so it is a `feat(deploy)!:`.
- **What a release owes older workflows.** A caller that passes `tag` runs the workflow at its `uses:` ref against newer releases: an autopilot caller deploys every release with whatever workflow version it last moved to. So every release has to keep what earlier workflows read from it:
  - the tag format `teams-notifier-function-app-vX.Y.Z[-pre.N]`, and the assets `teams-notifier-function-app-v{VERSION}.zip` and `app-requirements.json`, attested on a GitHub-hosted runner for the tag's commit;
  - `notifier_application_version` and `infrastructure_requirements_unique_hash` in `app-requirements.json`, and `version` in the `/api/health` response;
  - `src/TeamsNotificationBot/TeamsNotificationBot.csproj` with one `<TargetFramework>`;
  - `teams-app-package/create-teams-app-package.sh`, accepting the options `build-teams-package.sh` passes and writing `manifest.json` and the `output_zip` named in the caller's `app-metadata.json` to `--output-dir`, a ZIP of exactly `manifest.json`, `color.png` and `outline.png`.

  Changing any of these breaks every caller whose ref is older than the change, and it shows only on their next deploy, in their repository. Mark the commit breaking (`!`) and say in its body that callers must move their `uses:` ref to that release before deploying it.
- **Scripts.** The shell logic is in `scripts/deploy/`, one script per step, with environment variables in and `$GITHUB_OUTPUT` out. Each job checks the scripts out at `job.workflow_sha`, the commit the workflow file was read from, so a release tag, a pre-release tag or a branch always runs its own scripts. actionlint 1.7.12 doesn't know `job.workflow_*` yet; `.github/actionlint.yaml` suppresses exactly that, until a bump makes it unnecessary.
- **Release code never runs with a write token.** The same rule as `prerelease.yml`'s build/publish split, because a caller may deploy a pre-release built from an unreviewed branch. `package-manifest` runs the release's Teams package generator with `contents: read` and hands over only the ZIP, as an artifact. `publish-package`, the one job with `contents: write`, checks out nothing but `scripts/deploy/` at `job.workflow_sha`, names the release from the ZIP's own content and trusts nothing else from the build job. `deploy` holds an OIDC token and runs no release code: it publishes the ZIP and only reads the release's `.csproj`. Every ZIP from a release or from the build job is unpacked only after `check_zip_entries` (`scripts/deploy/lib.bash`) has refused symlinks, other non-regular entries and absolute, parent or backslash paths: Info-ZIP's `unzip` recreates symlinks, so a crafted archive could otherwise make a later write follow one off the extraction directory, on a persistent deploy runner too.
- **Provenance.** `download-verified-asset.sh` runs only in preflight, on a GitHub-hosted runner: it checks each asset's attestation with `--source-digest` set to the tag's commit, so an older release's attested file uploaded under a newer tag is refused. The later jobs take the same assets with `download-asset-by-digest.sh`, which accepts only the SHA-256 preflight output.
- **When the Teams package is built.** `check-health.sh` outputs a `reason` with its decision: `deploy`, `current` (the app already runs the target version) or `unreachable`. `package-manifest` runs after a successful deploy and, through `!cancelled()` in its `if:`, also when the deploy was skipped for `current`, so a caller's branding change ships without a forced deploy. Never for `unreachable`, nor after a failed job. `publish-package` follows a successful `package-manifest`, with its own explicit condition. Publishing skips a release that already exists, including one a concurrent run just created, so the extra builds are harmless. `workflow.bats` evaluates the `if:` over every outcome (`tests/deploy/eval_if.py`).
- **Tests.** `tests/deploy/` has a bats suite per script, run as a process with `gh`, `curl` and `sleep` stubbed on `PATH`, plus `workflow.bats`, which checks the workflow's structure with `yq`: where the version is read from, the inputs, per-job permissions, SHA pins, `persist-credentials: false`, no expression inside a `run:`, and that every job runs the scripts from the workflow's own commit. A real deploy needs Azure and a consumer's runner, so it is proven only by a consumer run, ideally a test instance that deploys each release first.
- **Pre-releases** don't bump `.release-please-manifest.json`, so at a pre-release tag the workflow still names the last full release. Deploy a pre-release by passing its tag as `tag`.

### Pre-releases

To run a change in a test environment before it is released, cut a pre-release from its branch with the **Pre-release** workflow ([`prerelease.yml`](../.github/workflows/prerelease.yml)):

```bash
gh workflow run prerelease.yml --ref <branch>
```

It builds the branch into a GitHub pre-release with the same three artifacts as a real release, built by the same composite action ([`.github/actions/build-release-artifacts`](../.github/actions/build-release-artifacts/action.yml)) and attested the same way. Then deploy it by passing its tag (e.g. `teams-notifier-function-app-v1.8.1-pre.7`) to your deploy workflow; the release notes name the tag.

How it behaves:

- **Version** is `X.Y.(Z+1)-pre.N`: `X.Y.Z` is `.release-please-manifest.json` on the branch, `N` the workflow's run number. It sorts after the current release and before the next one, whatever bump that turns out to be. The version is stamped into `AppInfo.cs` and `app-requirements.json` in the build only, never committed, so `/api/health` and `checkin` report the pre-release version. The infrastructure hash excludes the version, so a deploy that gates on the hash treats a pre-release like the release it came from.
- **The tag uses the release-please format**, so deploy tooling that derives the version from the tag and finds the assets by it works unchanged. release-please ignores these tags: in manifest mode it only looks for the tag of the version recorded in the manifest file.
- **Tags are permanent.** The `Tags - No Deletion` ruleset covers pre-release tags too, so every successful run leaves one behind. The release is created as a draft (drafts have no tag) and published only once every asset is attached, so a failed run leaves at most a draft to delete. Re-running a failed run reuses its run number and is refused if that tag or draft exists — start a new run instead.
- **Branch code never runs with write access.** The branch may be unreviewed, and its build runs NuGet packages, MSBuild targets and scripts from it. So a `build` job does all of that with a read-only token and no OIDC, without leaving the token in `.git/config`, and a separate `publish` job, which checks nothing out, attests the uploaded files and creates the release. Keep that split when editing the workflow.
- **Not a release-please release**: no `CHANGELOG.md` entry, no version bump on `main`. The workflow fails if `app-requirements.json` is stale on the branch, the same check CI runs.
- **Never marked Latest**, so a deploy that tracks the latest release never picks a pre-release up. The reverse can bite: if that deploy only checks whether `/api/health`'s version equals the latest release, its next run **puts the latest release back over a pre-release**. Finish testing before then, or redeploy the pre-release by tag.
- **Teams manifest**: the pre-release version flows into the manifest `version`. The v1.25 schema accepts it, but Microsoft's Store guidelines ask for plain `MAJOR.MINOR.PATCH`, and whether a Teams Admin upload of a custom app accepts a pre-release suffix is unverified. Skip the manifest upload unless the pre-release changes commands or other manifest content.

release-please's own `versioning: prerelease` mode was considered and rejected: it switches every release from `main` to a pre-release, Dependabot patches included, until it is turned off again.

---

## 9. Dependency Management

[Dependabot](https://docs.github.com/en/code-security/dependabot) is configured to scan for outdated NuGet packages, GitHub Actions versions and the deploy tooling's Python packages weekly (Mondays). Tools pinned by version and checksum are bumped by hand; see [Pinned tools](#pinned-tools). The day-to-day rules — pin formats, NuGet bump rules, squash-prefix conventions, post-bump validation, and known pitfalls — live in [`CLAUDE.md`](../CLAUDE.md#bumping-dependencies). This section documents the longer-lived context that doesn't belong in agent instructions.

### Dependency groups

Related packages are grouped so they update together in a single PR:

| Group | Packages |
|-------|----------|
| microsoft-agents | `Microsoft.Agents.*` |
| azure-functions | `Microsoft.Azure.Functions.*`, `Microsoft.Azure.Core.Extensions` |
| azure-sdk | `Azure.*` |
| throttlingtroll | `ThrottlingTroll*` (the middleware and the Azure Table counter store share one core package) |
| testing | `xunit*` (includes `xunit.v3.mtp-v2`), `Microsoft.NET.Test.*`, `coverlet.*`, `Moq`, `GitHubActionsTestLogger` |
| deploy-tooling-python | every package in `scripts/deploy/requirements.txt` (jsonschema and its dependencies) |

### Pinned tools

Everything a workflow downloads is pinned to what executes, not just to a name that upstream can re-point:

| What | Where | Pinned as | Bumped by |
|------|-------|-----------|-----------|
| GitHub Actions | `uses:` lines in `.github/workflows/` and `.github/actions/` | commit SHA of a release tag + `# vX date` comment | Dependabot (fix the comment by hand) |
| .NET SDK | `sdk.version` in `global.json` | the lowest SDK the build accepts (`rollForward: latestFeature`) | hand |
| Azure Functions Core Tools (deploy) | `FUNC_CLI_VERSION` and `FUNC_CLI_SHA256` in `reusable-deploy.yml` | version + SHA-256 of the linux-x64 ZIP | hand |
| jsonschema and its dependencies (deploy and CI) | `scripts/deploy/requirements.in` → `requirements.txt` | exact versions + hashes, installed with `--require-hashes --only-binary :all:` | Dependabot (`pip`) |
| actionlint, zizmor, shfmt (CI) | `env:` of their `ci.yml` jobs | version + SHA-256 | hand |
| bats-core (CI) | `BATS_CORE_REF` in `ci.yml` | `tag@commit`, verified by git | hand |
| shellcheck, yq, jq, python3 (CI) | the `ubuntu-latest` image | not pinned | the runner image |

**GitHub Actions.** Pin the commit a release tag points at, never a branch head. Dependabot compares the version in the pin's comment against the action's tags: `microsoft/security-devops-action` was pinned to the head of its `v1` *branch* under a `# v1` comment, the action has no `v1` tag, so Dependabot never proposed an update, and the pin went two years without one, through a security release.

**.NET SDK.** Dependabot doesn't read `global.json`. The floor decides which runtime and Crossgen2 packs the linux-x64 ReadyToRun publish resolves, and those packs are what Dependabot alerts on (`Microsoft.NETCore.App.Runtime.linux-x64`, `Microsoft.AspNetCore.App.Runtime.linux-x64`), so an alert on them is the signal that the floor is behind. After each .NET security release (Patch Tuesday), raise the floor to the release's 1xx-band SDK and check that the publish resolves the new packs:

```bash
curl -s https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json \
  | jq -r '.releases[0] | "\(.["release-version"]) \(.["release-date"]) \([.sdks[].version] | join(" "))"'
dotnet publish src/TeamsNotificationBot -c Release -r linux-x64 -o /tmp/publish
jq -r '.project.frameworks[].downloadDependencies[] | select(.name | test("linux-x64")) | "\(.name) \(.version)"' \
  src/TeamsNotificationBot/obj/project.assets.json
```

The 1xx band keeps the floor low enough for any newer installed SDK to satisfy it. The app is framework-dependent, so in Azure it runs on the platform's runtime; the packs are only what the build compiles against.

**Azure Functions Core Tools.** Each release has `Azure.Functions.Cli.linux-x64.<version>.zip` and a `.sha2` file beside it. Take the checksum from upstream, confirm GitHub's digest agrees, then change both values in one commit:

```bash
V=4.15.2
gh release download "$V" --repo Azure/azure-functions-core-tools \
  --pattern "Azure.Functions.Cli.linux-x64.$V.zip.sha2" --output -
gh release view "$V" --repo Azure/azure-functions-core-tools \
  --json assets --jq ".assets[] | select(.name == \"Azure.Functions.Cli.linux-x64.$V.zip\") | .digest"
```

The cache key carries both values, so the first deploy after a bump downloads the new ZIP. **Last checked (2026-12-09)**: held at 4.15.2. 4.16.0 to 4.17.0 change templates, `func pack`, `func kubernetes deploy` and the Go worker, nothing on the `func azure functionapp publish` path the deploy uses, and a deploy can't be exercised from this repository's CI. Before the deploy workflow pinned it, the latest release was resolved at run time: a new upstream release went to production unreviewed, and a v5 major is already in preview.

**jsonschema.** Edit the pin in `requirements.in` and recompile, or let Dependabot do both. pip-tools is not a dependency of the repository; run it from a throwaway venv, with `click` below 8.2, whose option handling makes pip-compile write a bogus `--no-index` into the file's header, which Dependabot would then pass back to pip-compile:

```bash
python3 -m venv /tmp/pip-tools && /tmp/pip-tools/bin/pip install pip-tools 'click<8.2'
cd scripts/deploy && /tmp/pip-tools/bin/pip-compile --generate-hashes --allow-unsafe --strip-extras requirements.in
```

Then run `bats tests/deploy/validate-manifest-schema.bats`. jsonschema 4.17 and later check `"format"` values when checking a schema, and the Teams schema writes some patterns in ECMAScript syntax (`\p{L}`) that Python's `re` rejects, so `validate-manifest-schema.py` checks the schema without a format checker. The unpinned `pip install jsonschema` it replaced only worked because it resolved to the older jsonschema the runner image ships.

**actionlint, zizmor, shfmt.** Change the version and the checksum together; the checksum is GitHub's digest of the release asset (`gh release view <tag> --repo <owner>/<repo> --json assets`). Then run the same tool at the new version locally before pushing: a new zizmor release can bring new audits, and a new actionlint release is the moment to try deleting `.github/actionlint.yaml`.

### Known version constraints — revisit checklist

These are pinned via `ignore:` entries in `.github/dependabot.yml`. Don't lift the ignore without confirming every condition below.

#### `Microsoft.ApplicationInsights.WorkerService` (held below 3.0.0)

Version 3.0 removed `ITelemetryInitializer` from the public API, which breaks `Microsoft.Azure.Functions.Worker.ApplicationInsights` 2.x at runtime (`TypeLoadException` on Flex Consumption).

**To revisit**: the Functions Worker ApplicationInsights package must ship a release that targets the AI 3.x API. The move also touches `Services/DeliveryEvents.cs`, which keeps its events out of sampling through the 2.x `ISupportSampling.SamplingPercentage`; `DeliveryEventsTests` checks that they survive a sampling pipeline.

**Last checked (2026-12-09)**: still blocking. `Microsoft.Azure.Functions.Worker.ApplicationInsights` 2.51.0 is still the latest release, prereleases included (`Microsoft.ApplicationInsights.WorkerService` itself is at 3.2.0), and still depends on `Microsoft.ApplicationInsights.PerfCounterCollector >= 2.23.0`, so the condition is unmet. On 2026-08-14, building against `Microsoft.ApplicationInsights.WorkerService` 3.1.2 (still the latest 3.x) failed with `CS0246: ITelemetryInitializer could not be found` in `Helpers/TokenRedactingTelemetryInitializer.cs`. Keep the ignore.

#### `Microsoft.Bcl.Cryptography` (pinned to 10.0.16, a transitive dependency)

`Microsoft.IdentityModel.Tokens` (through `System.IdentityModel.Tokens.Jwt` and the Agents authentication packages) depends on `Microsoft.Bcl.Cryptography` 10.0.2, which is vulnerable to CVE-2026-128145 (GHSA-jhxf-6qff-p2jg, fixed in 10.0.16, part of the .NET 10.0.16 security release). A direct `PackageReference` in the app's `.csproj` lifts it for the app and the tests. Dependabot bumps the pin like any direct reference.

**To revisit**: drop the direct reference once the IdentityModel version the build resolves depends on a fixed `Microsoft.Bcl.Cryptography` (`dotnet nuget why src/TeamsNotificationBot Microsoft.Bcl.Cryptography` shows the chain).

**Last checked (2026-12-11)**: `Microsoft.IdentityModel.Tokens` 8.25.0 (the latest) still depends on 10.0.2. Keep the pin.

### Deferred migrations

#### `TeamsActivityHandler` → `Microsoft.Agents.Extensions.MSTeams` (completed 2026-08-24)

Deferred on 2026-08-14, executed on 2026-08-24 (deliberate decision, ahead of the revisit
conditions — the old package was never deprecated). `TeamsBotHandler` now extends
`AgentApplication` and registers a `TeamsAgentExtension` for channel/team lifecycle events;
`AgentApplication` implements the same `IAgent` contract, so CloudAdapter hosting and
`BotMessagesFunction` were untouched. The command dispatcher stayed a single catch-all message
route to preserve behavior exactly. Before the rewrite, 30 dispatch-level tests
(`TeamsBotHandlerLifecycleTests`) were added to pin install/uninstall, channel/team events,
conversation-reference auto-refresh, mention stripping, and card invokes through the public
`IAgent.OnTurnAsync` seam — they ran unchanged (bar constructor options) against the new model.

Two workarounds shipped with it. Both have since been lifted (the first under
[`Microsoft.Kiota.Abstractions`](#microsoftkiotaabstractions-pin-dropped-2026-08-26) in Lifted
constraints, the second with the move to Agents 1.10, below):

1. ~~**`Microsoft.Kiota.Abstractions` pinned at top level.**~~ Dropped 2026-08-26 when MSTeams
   1.8.50 shipped stable — see Lifted constraints below.
2. ~~**`Helpers/TeamsChannelList.cs` wraps the channel-list REST call.**~~ Retired for inbound
   turns 2026-12-11 with Microsoft.Agents 1.10.90 (see "Microsoft.Agents 1.10" below); what was
   recorded then: `Microsoft.Teams.Api`
   2.0.9's `TeamClient.GetConversationsAsync` deserializes the response as a bare array, but the
   service returns `{"conversations":[...]}` — it throws `JsonException` on every real call
   (caught by the channel-name backfill tests, which replay captured wire JSON). The helper
   issues the same request through the same authenticated `IHttpClient` and deserializes the
   documented wrapper. **Remove it** when bumping `Microsoft.Teams.Api` past 2.0.9 after
   verifying the fix (teams.net main has since corrected the deserialization).
   **Last checked (2026-12-09)**: 2.0.9 is still the latest `Microsoft.Teams.Api` on NuGet, and
   it has no successor under that name. MSTeams 1.9.205 is stable now, and it moved to the
   restructured Teams SDK: it depends on `Microsoft.Teams.Apps` 2.1.2 (on `Microsoft.Teams.Core`)
   instead of `Microsoft.Teams.Api`, so the `Microsoft.Teams.Api` and `Microsoft.Teams.Common`
   namespaces are gone and the build fails in `TeamsChannelList.cs`, `BotService.cs` and
   `TeamsBotHandler.cs` (`CS0234`). The bump to 1.9 is a migration of the channel listing (the
   handler's channel-name fetch, `BotService.GetTeamChannelsProactiveAsync` and this helper) onto
   `Microsoft.Teams.Apps.Clients.TeamClient`, plus the manual pass on dev; that is the point to
   check whether the new `GetConversationsAsync` reads the wrapper and the helper can go. Until
   then the Agents packages stay on 1.8.x. Keep the helper.

Up to 1.8.x, `Microsoft.Agents.Extensions.MSTeams` versioned **separately** from the
`Hosting.AspNetCore`/`Authentication.Msal` pair (its 1.8.50 depends on their 1.8.77); from 1.9.205
all three share a version, and the `microsoft-agents` Dependabot group moves them together.

#### Microsoft.Agents 1.8 → 1.10 (completed 2026-12-11)

1.9 and 1.10 replaced the Teams client library (`Microsoft.Teams.Api`/`Common` 2.0.9 →
`Microsoft.Teams.Apps`/`Core` 2.2.0) and tightened proactive validation. What changed here:

- **Teams types.** `ChannelData` → `Microsoft.Teams.Apps.Schema.TeamsChannelData`, `Channel` →
  `TeamsChannel`, `Team` → `Team` (same namespace). The handler reads channel data the same way.
- **Channel listing.** Inbound turns use the SDK's client
  (`GetTeamsClient(turnContext).Teams.GetConversationsAsync`), which reads the
  `{"conversations":[...]}` wrapper correctly since teams.net 2.1. Proactive turns have no SDK
  client (the AgentApplication pipeline doesn't run, and `ApiClient` has no public constructor in
  2.x), so `Helpers/TeamsChannelList.cs` now calls the documented endpoint with plain `HttpClient`
  and the bot's token, with no Teams library types.
- **The before-turn hook.** `TeamsAgentExtension` builds its Teams client on the turn's
  `IConnectorClient` and `IUserTokenClient`, which must implement `IRestTransport` (the adapter's
  REST clients do), instead of on `Connections`/`HttpClientFactory`. `TurnContextStub.Wrap` gives
  handler tests such clients, with an optional handler for the Teams API.
- **Proactive references need a user.** `ContinueConversationAsync` refuses a reference without
  `User.Id`. Channel references stored by channel enumeration had none, so every send to such a
  channel would have failed. `BotService.ContinueAsync` stands the bot's ID in for a missing user
  and keeps it out of what is sent, so Teams gets the same request as before; new enumerated rows
  carry the installer as their user.
- **Inbound authentication.** 1.10 trusts only the identity the host established. The function
  already authenticates explicitly before the adapter runs (`BotRequestAuthentication`, see
  [authentication.md](authentication.md#4-bot-framework-authentication)); nothing else was needed.
  `AGENTSSDK_ALLOW_ANONYMOUS` is not set anywhere and must not be.

`BotServiceRealAdapterTests` and `BotMessagesFunctionAuthTests` were written against 1.8.77 before
the bump and run the SDK's real adapter: they caught the missing-user refusal, which the mocked
`BotServiceSendTests` could not.

Changes touching the bot turn pipeline, the Agents packages, or `BotService`'s proactive paths
need the manual pass in [manual-verification.md](manual-verification.md) on dev. The real-adapter
tests cover the SDK up to the HTTP request; what Teams does with it is still only seen on dev.

### Dropped automation

#### Copilot review on Dependabot PRs (dropped 2026-08-24)

The "Automatic Copilot Code Review" ruleset only fires when the PR author holds a Copilot seat, so `dependabot[bot]` PRs were never reviewed. `dependabot-copilot-review.yml` requested Copilot explicitly via the GraphQL `requestReviews(botIds:)` mutation. It has been removed.

**It never worked from CI.** The mutation succeeds under `secrets.GITHUB_TOKEN` — it returns `{"data":{"requestReviews":{"clientMutationId":null}}}` — but adds no reviewer. The job went green having done nothing. The mechanism had originally been proven with a *user* token; `GITHUB_TOKEN` cannot request a bot reviewer and GraphQL does not complain.

**Fixing it wasn't worth the cost.** The only remaining route is a PAT: a long-lived, hand-rotated credential with write scope in repo secrets. Weighed against what the review delivers — across #123, #124, #125, #130 and #131, the one Copilot review that did land (requested by hand on #123) produced **zero** comments, just a restatement of the diff. That is the expected result: a dependency bump is a one-line version change, and its risk lives in the changelog, the transitive graph and the breaking-change notes, none of which the reviewer reads. The gates that do catch things here are Dependency Review (it blocked the vulnerable Kiota transitive during the MSTeams evaluation), Build and Test, and a human reading the release notes.

Adding a broadly-scoped standing credential to a repo that SHA-pins its actions specifically to shrink that surface is a poor trade for a reviewer that has so far said nothing.

**Unaffected:** Copilot review on human-authored PRs still runs via the ruleset, and has been genuinely useful there. So has the separate `github-code-quality` bot.

**To revisit**, either of:

1. Dependabot PRs in this repo start carrying more than a version string — a lockfile, a config migration, a vendored patch — so there is real diff surface to review.
2. GitHub makes `GITHUB_TOKEN` able to request Copilot as a reviewer, removing the PAT requirement entirely. Re-test with the mutation above; a `clientMutationId` response is not proof, so check `reviewRequests` afterwards.

### Lifted constraints

#### `Microsoft.Kiota.Abstractions` (pin dropped 2026-08-26, was pinned at 1.22.x)

The MSTeams migration shipped with a top-level `Microsoft.Kiota.Abstractions` pin because
`Microsoft.Agents.Extensions.MSTeams` 1.7.4 resolved `Microsoft.Graph` 5.99.0 → Kiota 1.17.1,
which carries [GHSA-7j59-v9qr-6fq9](https://github.com/advisories/GHSA-7j59-v9qr-6fq9) (HIGH).
The pin lifted Kiota past the advisory while keeping it on the 1.x line that Graph.Core 3.x
expected, so Dependency Review stayed green.

The recorded revisit condition — *"a stable `Microsoft.Agents.Extensions.MSTeams` resolves
`Microsoft.Graph` ≥ 6.x on its own"* — was met by **MSTeams 1.8.50** (stable, 2026-08-26), which
depends on `Microsoft.Graph` 6.5.0 → `Microsoft.Graph.Core` 4.0.1 → Kiota **2.0.0**. The pin then
became an active downgrade: restore failed with `NU1605` (*"Detected package downgrade:
Microsoft.Kiota.Abstractions from 2.0.0 to 1.22.1"*) because the repo builds with warnings as
errors. Both the `PackageReference` and the `ignore: [">=2.0.0"]` entry in
`.github/dependabot.yml` were removed together.

The whole Kiota stack now resolves coherently on 2.0.0 alongside Graph.Core 4.0.1, and
`dotnet list package --vulnerable --include-transitive` reports nothing — the split-across-majors
risk the ignore comment warned about resolved itself once Graph and Kiota moved as a set.

Note this did **not** clear the second migration workaround: `Microsoft.Teams.Api` was still
2.0.9 in the MSTeams 1.8.50 graph. That went with the move to Agents 1.10 (above).


#### `GitHubActionsTestLogger` (unpinned 2026-08-14, was held below 3.0.0)

Version 3.0 added Microsoft Testing Platform (MTP) support with a transitive dependency on `Microsoft.Testing.Platform` v2, which conflicted with `xunit.v3`'s MTP v1 dependency (`CS1705`, plus `CS0400` from `PrivateAssets="all"`). PRs #31 and #36 failed CI for this reason. See [GitHubActionsTestLogger#57](https://github.com/Tyrrrz/GitHubActionsTestLogger/issues/57).

All four revisit conditions are now satisfied, so the test project moved to MTP v2:

1. `xunit.v3.mtp-v2` 3.2.2 ships as the MTP v2 variant of `xunit.v3` — the package the original checklist anticipated.
2. `PrivateAssets="all"` is gone from the `GitHubActionsTestLogger` reference.
3. `xunit.runner.visualstudio` and `Microsoft.NET.Test.Sdk` are removed — MTP replaces the VSTest runner, and the test project is already `OutputType=Exe`.
4. `ci.yml` runs `dotnet test --no-build -c Release -- --report-github --report-github-summary-include-passed false`. Under MTP, arguments after `--` go to the test app, and `--report-github` is the equivalent of the old `--logger GitHubActions`.

Two things make this work and are easy to break:

- **`global.json` carries the opt-in.** `"test": { "runner": "Microsoft.Testing.Platform" }` is what switches `dotnet test` off the VSTest path. Without it the build fails with *"Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later"*. `dotnet.config` is **not** the opt-in mechanism for this SDK band, despite what some docs suggest.
- **Unrecognised `dotnet test` flags are forwarded to the test app.** MTP passes anything it doesn't own straight through, so a stray `--nologo` fails the run with `Unknown option '--nologo'` and *"Zero tests ran"*.

- **Know which side of `--` an argument belongs on.** Options owned by `dotnet test` (`--project`, `--solution`, `--output <Detailed|Normal>`, `--configuration`, `--no-build`, `--list-tests`) go **before** `--`. Options owned by the test app (`--filter-class`, `--filter-method`, `--filter-namespace`, `--report-github*`, `--report-junit`) go **after** it. `dotnet test --help` and `<test-assembly> --help` list the two sets respectively.

- **A bare directory path is no longer accepted.** `dotnet test tests/TeamsNotificationBot.Tests/` now fails with *"Specifying a directory for 'dotnet test' should be via '--project' or '--solution'"*. Use `--project tests/TeamsNotificationBot.Tests/`, or run `dotnet test` with no path at all to use the solution.

### Handling Dependabot PRs

The rules live in [`CLAUDE.md`](../CLAUDE.md#bumping-dependencies). One workflow automates the mechanics:

- **`dependabot-auto-merge.yml`** arms GitHub auto-merge with a conventional `fix(deps):` squash subject for **patch/minor** bumps. It bypasses nothing — the merge still waits for the required human approval, CI Conclusion, CodeQL, and up-to-date-with-main. Major bumps are never armed and stay fully manual.

Dependabot PRs get **no Copilot review**, deliberately — see [Copilot review on Dependabot PRs](#copilot-review-on-dependabot-prs-dropped-2026-08-24).

For human reviewers, the short checklist:

1. Read the package changelog for the bumped major/minor — most regressions are advertised there.
2. Approve. For patch/minor the PR then merges itself once **CI Conclusion** passes (Build and Test, Source & Dependency Scan, Dependency Review, Validate Requirements) and the branch is up to date.
3. For major bumps, squash-merge manually with a `fix(deps):` prefix (or `feat(deps):` if the bump enables a shipped feature) using `gh pr merge --squash --subject "..."` — don't let a non-conventional subject through.

A failing Dependabot PR usually means a breaking API change in a major bump, a transitive conflict, or one of the pitfalls listed in `CLAUDE.md`. Investigate before merging; never bypass CI.

#### Amending a Dependabot PR — add a commit, don't replace one

GitHub Actions bumps routinely need a hand-edit, because Dependabot updates the SHA but leaves the trailing `# vX YYYY-MM-DD` pin comment stale or wrong. When you make that edit, **add a commit on top of Dependabot's** rather than force-pushing a branch rebuilt from `main`.

`dependabot/fetch-metadata` reads the *first* commit on the PR: it checks the author is `dependabot[bot]`, then parses the `Bumps ... from ... to ...` line and YAML trailer out of that commit message. Replace that commit and the metadata is gone — the action reports either *"PR is not from Dependabot"* or *"PR does not contain metadata"*. Neither `skip-verification` nor `skip-commit-verification` recovers it; the data genuinely isn't there any more. The auto-merge workflow now treats that as "nothing to do" instead of failing, but you also lose the automatic `fix(deps):` subject and have to merge by hand.

Keeping Dependabot's commit as the first one preserves the metadata and the auto-merge arming. The squash subject comes from the PR title regardless, so extra commits don't reach `main`.

When a Dependabot PR falls behind `main`, prefer commenting `@dependabot rebase` over rebasing it yourself — Dependabot re-authors its own commit and the metadata survives.

---

## See Also

- [Local Development](local-development.md) -- running and debugging locally
- [Architecture](architecture.md) -- system design and message flows
- [Troubleshooting](troubleshooting.md) -- debugging common issues
- [Security and Quality Findings](security-findings.md) -- checking the Security tab and the permanent ignore list
