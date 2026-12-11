# Changelog

## [2.3.4](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.3.3...teams-notifier-function-app-v2.3.4) (2026-12-11)


### Bug Fixes

* **bot:** keep JwtBearer's rejected-token exceptions out of telemetry ([5e3a7cc](https://github.com/dsb-norge/teams-notifier-function-app/commit/5e3a7cc2899a37c1c9185cef21af8868de26d1e5))
* **bot:** log a rejected bot token once, without an exception ([fb8d1bf](https://github.com/dsb-norge/teams-notifier-function-app/commit/fb8d1bf0a2cb714d61c7ed629b8f4cef4cbc5cc7))
* **bot:** stop returning exception messages from /api/messages ([328e67d](https://github.com/dsb-norge/teams-notifier-function-app/commit/328e67d50c4d72af6400d0575fa4535654a74136))

## [2.3.3](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.3.2...teams-notifier-function-app-v2.3.3) (2026-12-11)


### Bug Fixes

* **bot:** accept inbound bot tokens from Bot Connector only ([9b114b1](https://github.com/dsb-norge/teams-notifier-function-app/commit/9b114b1473eb8e9873a17e9060805930489ba80b))
* **bot:** require HTTPS on Bot Framework and Teams hosts for service URLs ([ba46065](https://github.com/dsb-norge/teams-notifier-function-app/commit/ba460659d4784ed0d0e38568105c322a90e04523))
* **bot:** set the Bot Connector signing keys once, not per request ([de2a92f](https://github.com/dsb-norge/teams-notifier-function-app/commit/de2a92fcd05b4ecf4b04baf716c665a8b4780e0f))
* **bot:** talk only to Bot Framework and Teams service URLs ([48c7507](https://github.com/dsb-norge/teams-notifier-function-app/commit/48c750703733c4e45c46e73a0aa500b29a0450e2))
* **bot:** validate the Bot Framework token before the adapter runs a turn ([dc8038a](https://github.com/dsb-norge/teams-notifier-function-app/commit/dc8038a5c93ea4145dfb4842fce04975b45365c6))
* **deps:** pin Microsoft.Bcl.Cryptography to 10.0.16 ([6292f18](https://github.com/dsb-norge/teams-notifier-function-app/commit/6292f18aa2829a530481326890a44eb34f8169fb))

## [2.3.2](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.3.1...teams-notifier-function-app-v2.3.2) (2026-12-09)


### Bug Fixes

* **deps:** bump actions/dependency-review-action to v5.0.1 ([8acecc8](https://github.com/dsb-norge/teams-notifier-function-app/commit/8acecc8eb043bdd4fb3f86bc71b7de5e97b38daf))
* **deps:** bump actions/setup-dotnet to v6.1.0 ([6b26394](https://github.com/dsb-norge/teams-notifier-function-app/commit/6b26394a1508ff7d885e759622c6ae99cf7ba435))
* **deps:** bump Azure.Storage.Blobs to 12.30.2 and Azure.Storage.Queues to 12.28.2 ([7665c09](https://github.com/dsb-norge/teams-notifier-function-app/commit/7665c099ace4fd57c13c9a7a15b6d3956d1b0dcf))
* **deps:** bump Functions.Worker.Extensions.Storage.Queues to 5.5.6 ([1cfbdb1](https://github.com/dsb-norge/teams-notifier-function-app/commit/1cfbdb1e01c712556aaf95b6c873e5f25b504937))
* **deps:** bump github/codeql-action/upload-sarif to v4.39.5 ([e679d83](https://github.com/dsb-norge/teams-notifier-function-app/commit/e679d83c2c53e414ba95b4511187a81145caf29e))
* **deps:** bump googleapis/release-please-action to v5.0.1 ([6698eb8](https://github.com/dsb-norge/teams-notifier-function-app/commit/6698eb8d0077cc9cb19c101ab8d7da9730549f21))
* **deps:** bump ThrottlingTroll to 11.0.0 ([b654e7e](https://github.com/dsb-norge/teams-notifier-function-app/commit/b654e7ee6f9c0d9c235283fb22941ffd48a89b96))
* **deps:** bump xunit.v3.mtp-v2 to 4.0.4 and GitHubActionsTestLogger to 3.0.6 ([333db62](https://github.com/dsb-norge/teams-notifier-function-app/commit/333db620d84fea199e5f6b6151c7249cbb621c0a))
* **deps:** pin microsoft/security-devops-action to v1.12.1 ([ec51446](https://github.com/dsb-norge/teams-notifier-function-app/commit/ec5144621da69064066030a650c2732764514fdd))
* **deps:** raise SDK floor to 10.0.116 for patched runtime pack ([205a634](https://github.com/dsb-norge/teams-notifier-function-app/commit/205a63404f8c758412e24d1c725230b56049c043))

## [2.3.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.3.0...teams-notifier-function-app-v2.3.1) (2026-10-16)


### Bug Fixes

* **release:** publish no artifacts from a run that isn't the release commit's ([50fe775](https://github.com/dsb-norge/teams-notifier-function-app/commit/50fe7752b0b921a940f643cab0f2fa9e2679b683))

## [2.3.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.2.3...teams-notifier-function-app-v2.3.0) (2026-10-16)


### Features

* **alert:** link the alert, and the portal URLs in its context, to the Azure portal ([7668800](https://github.com/dsb-norge/teams-notifier-function-app/commit/7668800384ed014ffe0cf0ad3d456939f2399d8b))
* **alert:** show the rule's custom properties and the alert context on the card ([157312d](https://github.com/dsb-norge/teams-notifier-function-app/commit/157312d3175ee05d898529f1a9eeb535416b0c86))


### Bug Fixes

* **alert:** accept alert payloads up to Azure's 256 KB, not 28 KB ([522481f](https://github.com/dsb-norge/teams-notifier-function-app/commit/522481f85b387da60e03734fe505083e333c228c))
* **alert:** colour a firing alert by severity, and only a resolved one green ([dfa1953](https://github.com/dsb-norge/teams-notifier-function-app/commit/dfa195343ca417ae90282e9f70c15968393bce96))
* **alert:** leave out the essentials Azure sends as null ([c79631f](https://github.com/dsb-norge/teams-notifier-function-app/commit/c79631f1146731ca62c3e40fc43b2080c3bf5353))
* **alert:** let the card's field names wrap at their dots ([92dd4a0](https://github.com/dsb-norge/teams-notifier-function-app/commit/92dd4a0f7d5ee7f8187ef017ede9891f7eab2cb6))
* **alert:** show HTML in the alert context as text ([cc66d4d](https://github.com/dsb-norge/teams-notifier-function-app/commit/cc66d4d096b28f0f1cfa85c74e4fae9d3a017581))
* **alert:** show the alert's times in UTC, with the zone ([f8a9414](https://github.com/dsb-norge/teams-notifier-function-app/commit/f8a94145e96d75c2413203c804436f632571cfbc))
* **api:** answer 413 for a message too large for the queue, not 500 ([f210ce8](https://github.com/dsb-norge/teams-notifier-function-app/commit/f210ce875350db2e40acc0382f751c6c935b954d))
* **queue:** escape only what JSON requires in the queue message ([6a89324](https://github.com/dsb-norge/teams-notifier-function-app/commit/6a893241e581b59a6b6f6e0bb46f525f697e75b2))

## [2.2.3](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.2.2...teams-notifier-function-app-v2.2.3) (2026-10-15)


### Bug Fixes

* **deps:** Bump xunit.v3.mtp-v2 from 4.0.1 to 4.0.2 ([#188](https://github.com/dsb-norge/teams-notifier-function-app/issues/188)) ([b2ea8a7](https://github.com/dsb-norge/teams-notifier-function-app/commit/b2ea8a761d59eead0fbbb65cf2e10a06b0b8fe68))

## [2.2.2](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.2.1...teams-notifier-function-app-v2.2.2) (2026-10-09)


### Bug Fixes

* **deps:** bump Azure.Storage.Blobs to 12.30.1 and Azure.Storage.Queues to 12.28.1 ([b3961bf](https://github.com/dsb-norge/teams-notifier-function-app/commit/b3961bf101eed38f523b445ae34674ab6a44145b))
* **deps:** bump upload-artifact to v7.0.2, download-artifact to v8.0.2 and codeql-action to v4.38.3 ([ad85903](https://github.com/dsb-norge/teams-notifier-function-app/commit/ad859039d9c03b14509bae7585dca4b4e7ebb9cc))

## [2.2.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.2.0...teams-notifier-function-app-v2.2.1) (2026-10-08)


### Bug Fixes

* let a failed send or update reach the queue instead of the channel ([1adf018](https://github.com/dsb-norge/teams-notifier-function-app/commit/1adf018bfed028f0bdefb32c029fa7e10a173757))

## [2.2.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.1.0...teams-notifier-function-app-v2.2.0) (2026-10-08)


### Features

* an ids command that shows the IDs of mentioned people and tags ([f9a88cd](https://github.com/dsb-norge/teams-notifier-function-app/commit/f9a88cdf3efc792a80d50c0905149eb41a5cc431))
* **api:** direct messages by object ID or UPN, and updates on /v1/send ([cadbd4d](https://github.com/dsb-norge/teams-notifier-function-app/commit/cadbd4d8c2e2b520e1968f9f640bae39f76c2cf3))
* **api:** limit the size of metadata ([e0a0e6d](https://github.com/dsb-norge/teams-notifier-function-app/commit/e0a0e6dee11eaee3691b05b712189a753fa3b57e))
* **api:** mention people and tags from /v1/notify ([435f544](https://github.com/dsb-norge/teams-notifier-function-app/commit/435f544e496fbe0ef602f9d36fb353bae528a726))
* **api:** record each message's delivery and serve its status ([d3b29e8](https://github.com/dsb-norge/teams-notifier-function-app/commit/d3b29e8abb82cd019347f68d7f33bbe6b584f5ef))
* **api:** reply in a message's thread, or update it in place ([8aa1fbf](https://github.com/dsb-norge/teams-notifier-function-app/commit/8aa1fbfca4ad57d32fd6168056af2a1ee5abb133))
* **api:** return 404 when an alias's conversation is gone ([4a605e8](https://github.com/dsb-norge/teams-notifier-function-app/commit/4a605e829b69a40aa8a529a67c8ffbf6bb877b2d))
* **api:** scope idempotency keys per caller and target, atomically, with expiry ([78404b0](https://github.com/dsb-norge/teams-notifier-function-app/commit/78404b08d48b09a2c5e86d59a9ba4650c573494a))
* let BotService find a person in the installed teams' rosters and open a chat ([5edb62a](https://github.com/dsb-norge/teams-notifier-function-app/commit/5edb62acc20eba6f60ea680d29fd7833991fe2bf))
* let BotService mention people and tags, checked against the roster ([ae62bc2](https://github.com/dsb-norge/teams-notifier-function-app/commit/ae62bc23386e910ecbdf985b0ee8938c94e77793))
* let BotService report where a message landed, post in a thread, and update it ([710a244](https://github.com/dsb-norge/teams-notifier-function-app/commit/710a244fcdafc242d807582746d21efffcbba70a))
* log every queued and delivered notification as an unsampled event ([b20a491](https://github.com/dsb-norge/teams-notifier-function-app/commit/b20a4911200c2783dfaf98a7da286fc97b61bd69))


### Bug Fixes

* **api:** always send Retry-After as whole seconds ([91ec632](https://github.com/dsb-norge/teams-notifier-function-app/commit/91ec632a27e7fa460ac21468993a9ef639a44ca5))
* describe threads, mentions, direct messages and status in help endpoints ([e50c79b](https://github.com/dsb-norge/teams-notifier-function-app/commit/e50c79bc77284b6d34dac8a2505d5b51b0f7ba04))
* find a group chat member mentioned by object ID ([f63901c](https://github.com/dsb-norge/teams-notifier-function-app/commit/f63901cb55ed2e6688560e5abe6950ab2d880e45))
* flush telemetry at the end of every delivery attempt ([03fbf32](https://github.com/dsb-norge/teams-notifier-function-app/commit/03fbf324dd8b6175c4f06aaaf1f612c23ebf0355))
* let ids recognise a tag as Teams sends it, and record the tag verified ([ade650f](https://github.com/dsb-norge/teams-notifier-function-app/commit/ade650f4ab7b2b1a58476cc73e72cd0fbbd52a84))
* log Teams' reason when it rejects tag mentions or a roster read ([bd2d8ac](https://github.com/dsb-norge/teams-notifier-function-app/commit/bd2d8ac7cb5c288b8272fb4a54c2731775b1483b))
* recognise a throttled connector call by its status code ([6b8d71b](https://github.com/dsb-norge/teams-notifier-function-app/commit/6b8d71bf7538bc5da286da860fdb0c4806b02c85))
* reject alias names that end in a newline ([f7161d7](https://github.com/dsb-norge/teams-notifier-function-app/commit/f7161d73cc32592dbd7348c231fb92588777b0f0))
* store a channel's conversation from the first message the bot gets in it ([cf1c713](https://github.com/dsb-norge/teams-notifier-function-app/commit/cf1c71355d5c56554f4ce197035466906ea72bec))

## [2.1.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.0.3...teams-notifier-function-app-v2.1.0) (2026-10-02)


### Features

* **deploy:** add a reusable deploy workflow ([cd7783e](https://github.com/dsb-norge/teams-notifier-function-app/commit/cd7783ea52e75ea3c85d772ebdc4ff63c8782ca2))

## [2.0.3](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.0.2...teams-notifier-function-app-v2.0.3) (2026-09-30)


### Bug Fixes

* **deps:** Bump github/codeql-action/upload-sarif from 4.38.1 to 4.38.2 ([0b56170](https://github.com/dsb-norge/teams-notifier-function-app/commit/0b5617064d56e0ec39ea360e2ceefc6329f66ab7))
* **deps:** Bump the testing group with 1 update ([0188dc2](https://github.com/dsb-norge/teams-notifier-function-app/commit/0188dc26d33fd067e49dfd893f3d6d9e2029e418))
* **deps:** raise SDK floor to 10.0.112 for patched runtime pack ([9767aea](https://github.com/dsb-norge/teams-notifier-function-app/commit/9767aea48a418a57b53bbd74711363514324397a))

## [2.0.2](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.0.1...teams-notifier-function-app-v2.0.2) (2026-09-25)


### Bug Fixes

* clear the poison-alias nudge when a card creates the alias ([b21444f](https://github.com/dsb-norge/teams-notifier-function-app/commit/b21444f490a10a892eda9e0775ad90b25e8021a3))
* skip the channel-list call when every alias row has a name ([8467f70](https://github.com/dsb-norge/teams-notifier-function-app/commit/8467f70cf7f6a0ddcb9c96009e54624d540c06d1))

## [2.0.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v2.0.0...teams-notifier-function-app-v2.0.1) (2026-09-25)


### Bug Fixes

* backfill missing team names from teamlookup on list-aliases ([8ccd1a3](https://github.com/dsb-norge/teams-notifier-function-app/commit/8ccd1a3f75cf5e316c4b41f999dcd8d050faef3f))
* take the team name from teamlookup on channel events ([95ee391](https://github.com/dsb-norge/teams-notifier-function-app/commit/95ee39119c6842550ff8ca9e96a4a853a41a175c))
* update channel rows in place instead of overwriting them ([dd1a8c7](https://github.com/dsb-norge/teams-notifier-function-app/commit/dd1a8c78c5f6c0a78d6ad3a8a0e0cef62a43b4a5))

## [2.0.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.8.1...teams-notifier-function-app-v2.0.0) (2026-09-24)


### ⚠ BREAKING CHANGES

* a call to /api/v1/* without a valid token now gets EasyAuth's 401, which has no problem+json body and no X-Correlation-Id header, instead of the app's RFC 7807 401. Clients should branch on the status code. 403 (valid token, missing role) and all other errors are unchanged. openapi.yaml, the API reference, authentication and troubleshooting docs say so.

### Features

* reject unauthenticated calls at the platform with EasyAuth ([fa5f62a](https://github.com/dsb-norge/teams-notifier-function-app/commit/fa5f62abc37e33c5f60145c6ae3adf932bc6427d))


### Bug Fixes

* anchor rate-limit rules and keep openapi.yaml out of the principal rule ([4cfabad](https://github.com/dsb-norge/teams-notifier-function-app/commit/4cfabadc7646239d0f551bd4da28c65a9a046a4d))

## [1.8.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.8.0...teams-notifier-function-app-v1.8.1) (2026-09-24)


### Bug Fixes

* **deps:** Bump github/codeql-action/upload-sarif from 4.37.8 to 4.38.1 ([1e65058](https://github.com/dsb-norge/teams-notifier-function-app/commit/1e6505809df946c50905dff92ed01b5e5750b30f))
* **deps:** Bump the azure-sdk group with 1 update ([5e3d036](https://github.com/dsb-norge/teams-notifier-function-app/commit/5e3d036e3f217bc639a15d7e6057576ea67a7f52))
* **deps:** Bump xunit.v3.mtp-v2 from 4.0.0 to 4.0.1 ([4892d15](https://github.com/dsb-norge/teams-notifier-function-app/commit/4892d1597d4dd572a31ef09b32d6ecbb02ffb921))
* match auth-exempt routes exactly ([b2ef1b3](https://github.com/dsb-norge/teams-notifier-function-app/commit/b2ef1b3eb4aaeb3082e6a4fc0cf855fa3a2730e0))

## [1.8.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.7.3...teams-notifier-function-app-v1.8.0) (2026-08-26)


### Features

* migrate Teams handler to Microsoft.Agents.Extensions.MSTeams ([a69aa94](https://github.com/dsb-norge/teams-notifier-function-app/commit/a69aa94d80172833cc3324538fc2acc560cfd6e4))


### Bug Fixes

* **deps:** Bump github/codeql-action/upload-sarif from 4.37.7 to 4.37.8 ([4f85e38](https://github.com/dsb-norge/teams-notifier-function-app/commit/4f85e38f3efd48ba09ad0adaab7636d6b67be253))
* **deps:** Bump the azure-sdk group with 1 update ([74e7109](https://github.com/dsb-norge/teams-notifier-function-app/commit/74e7109f04e0ab9d7d165d97e36cc976201a44a2))
* **deps:** Bump the azure-sdk group with 1 update ([7e9db42](https://github.com/dsb-norge/teams-notifier-function-app/commit/7e9db423266fdb0b326ab571e1a1b817498ce5ca))
* **deps:** Bump the microsoft-agents group with 3 updates ([8e53c1d](https://github.com/dsb-norge/teams-notifier-function-app/commit/8e53c1d46bc524957c9a0ad2fae3f89b4da0e93d))
* narrow the EasyAuth claims catch and triage the Code Quality findings ([a2a5856](https://github.com/dsb-norge/teams-notifier-function-app/commit/a2a5856359c8b5c63baf8af8015a8fc102010829))

## [1.7.3](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.7.2...teams-notifier-function-app-v1.7.3) (2026-08-17)


### Bug Fixes

* backfill null ChannelName on the bot's install channel ([#126](https://github.com/dsb-norge/teams-notifier-function-app/issues/126)) ([2d0ba25](https://github.com/dsb-norge/teams-notifier-function-app/commit/2d0ba2588b874a10262b8f34a1cc48d214156777))
* **ci:** stop auto-merge failing on amended Dependabot PRs, and fail closed ([b5538c6](https://github.com/dsb-norge/teams-notifier-function-app/commit/b5538c675182439d40b9f4c12d527936f75d3ee6))
* clear CodeQL constant-condition alerts and correct updown test fixtures ([65c278b](https://github.com/dsb-norge/teams-notifier-function-app/commit/65c278b72dac70dda0904b4a997d6cc1c1363a10))
* **deps:** bump actions/attest-build-provenance from 4.1.1 to 4.2.2 ([45b1114](https://github.com/dsb-norge/teams-notifier-function-app/commit/45b1114193a439813496f7bb3569d9bbf9656b7d))
* **deps:** bump actions/checkout from 7.0.0 to 7.0.1 ([5c159c6](https://github.com/dsb-norge/teams-notifier-function-app/commit/5c159c6609bab350c8ae1687ebbc0afca705d62c))
* **deps:** bump actions/setup-dotnet from 5.4.0 to 6.0.0 ([2645e40](https://github.com/dsb-norge/teams-notifier-function-app/commit/2645e401e62682af23c69b4fea47857aca621da6))
* **deps:** bump dorny/paths-filter from 4.0.1 to 4.0.3 ([cc96b89](https://github.com/dsb-norge/teams-notifier-function-app/commit/cc96b890f656a3b135ab3e30e8e8798948f9c7e0))
* **deps:** bump github/codeql-action/upload-sarif from 4.36.2 to 4.37.6 ([14fe2a9](https://github.com/dsb-norge/teams-notifier-function-app/commit/14fe2a9109a0c96a0c0fc667c1eadff367a59b42))
* **deps:** bump github/codeql-action/upload-sarif from 4.37.6 to 4.37.7 ([46a3ba6](https://github.com/dsb-norge/teams-notifier-function-app/commit/46a3ba64b08552422e7b4de34ea4a1f2100d7416))
* **deps:** Bump Microsoft.Azure.Functions.Worker.Extensions.Storage.Queues from 5.5.4 to 5.5.5 ([ed489b1](https://github.com/dsb-norge/teams-notifier-function-app/commit/ed489b1ac8903903502c8d271cd883b70a279d22))
* **deps:** bump Microsoft.NET.Test.Sdk from 18.7.0 to 18.9.0 ([8c56d44](https://github.com/dsb-norge/teams-notifier-function-app/commit/8c56d4478c64984b15c0158f3e84e9947c72b3ff))
* **deps:** bump the azure-functions group with 2 updates ([b932b8e](https://github.com/dsb-norge/teams-notifier-function-app/commit/b932b8e9634abab663ec6ef57a5679ce25684d7c))
* **deps:** bump the microsoft-agents group with 3 updates ([94a005d](https://github.com/dsb-norge/teams-notifier-function-app/commit/94a005d520a3cdb01fc0c90d421bfcd864487b02))
* **deps:** Bump xunit.v3.mtp-v2 from 3.2.2 to 4.0.0 ([2bb4442](https://github.com/dsb-norge/teams-notifier-function-app/commit/2bb444299c2322b9368457fcaeaab910409f9240))
* **deps:** raise SDK floor to 10.0.111 and move tests to Microsoft Testing Platform ([346a7a6](https://github.com/dsb-norge/teams-notifier-function-app/commit/346a7a66f414fd163d01ba6f7beeac5970dfca35))

## [1.7.2](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.7.1...teams-notifier-function-app-v1.7.2) (2026-07-03)


### Bug Fixes

* **updown-webhook:** show-ip-allow-list mode reads the single source of truth ([21b112c](https://github.com/dsb-norge/teams-notifier-function-app/commit/21b112c1353eeb72bada1310c7c2e52a898c1cab))

## [1.7.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.7.0...teams-notifier-function-app-v1.7.1) (2026-07-03)


### Bug Fixes

* **updown-webhook:** address PR [#97](https://github.com/dsb-norge/teams-notifier-function-app/issues/97) review (Copilot) ([bec2919](https://github.com/dsb-norge/teams-notifier-function-app/commit/bec29191369121bd65ea9cfaf18f44ac5fa7af67))
* **updown-webhook:** back off on outbound 429 throttling (F11) ([e31a791](https://github.com/dsb-norge/teams-notifier-function-app/commit/e31a7910774434b554b9d8e3fee75d65fe5ff4a1))
* **updown-webhook:** default IP filter to enforce (secure by default) (F12) ([5d0a6ad](https://github.com/dsb-norge/teams-notifier-function-app/commit/5d0a6adf11c1e2ea69c1d1e817173cad85b27871))
* **updown-webhook:** read client IP from CLIENT-IP header on Flex (F8) ([5c670bd](https://github.com/dsb-norge/teams-notifier-function-app/commit/5c670bdf33f71c2ac16ba95bea8f530bba05b68f))

## [1.7.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.6.0...teams-notifier-function-app-v1.7.0) (2026-07-03)


### Features

* **updown-webhook:** add show-webhook &lt;id&gt; command (F4) ([4a7cb92](https://github.com/dsb-norge/teams-notifier-function-app/commit/4a7cb92a86c32287f212229da7178266d76c6801))
* **updown-webhook:** configure-webhook shows before/after (F6) ([40d30b2](https://github.com/dsb-norge/teams-notifier-function-app/commit/40d30b2d6295137bb7def83c0da3d64babefa12e))
* **updown-webhook:** per-command help via help &lt;command&gt; (F5) ([b15bf22](https://github.com/dsb-norge/teams-notifier-function-app/commit/b15bf22ac15b3c8ef38a1c4852640d2fd68fdd16))
* **updown-webhook:** require account + description on create-webhook (F3) ([d3a80e3](https://github.com/dsb-norge/teams-notifier-function-app/commit/d3a80e34fee65e2dd7f19796bda9e0a0362ce316))
* **updown-webhook:** warm the source-IP allowlist at startup (F1) ([f6015af](https://github.com/dsb-norge/teams-notifier-function-app/commit/f6015afae8450a8a277b83e0cd85fe3d57f24017))


### Bug Fixes

* **updown-webhook:** address PR [#95](https://github.com/dsb-norge/teams-notifier-function-app/issues/95) review (Copilot) ([dbab4f5](https://github.com/dsb-norge/teams-notifier-function-app/commit/dbab4f54b58b77503fcae2207eb564e12e19af1d))
* **updown-webhook:** delete-post honors quoted messages (F7) ([e896fe1](https://github.com/dsb-norge/teams-notifier-function-app/commit/e896fe162e75ce98e3bf2224c485c4d1f39fbd3f))
* **updown-webhook:** redact ingest token from trace telemetry (F9) ([4c3fbe5](https://github.com/dsb-norge/teams-notifier-function-app/commit/4c3fbe551c81c125803fb6791a53f3249af9d550))
* **updown-webhook:** render card timestamps as explicit UTC (F10) ([becab48](https://github.com/dsb-norge/teams-notifier-function-app/commit/becab486f0b6d5eb27310bd5423c4c6d99da5a81))
* **updown-webhook:** resolve client IP from Azure forwarding headers (F8) ([0c2a211](https://github.com/dsb-norge/teams-notifier-function-app/commit/0c2a211822edb078a8b10a3b2d3afa0a5342774f))

## [1.6.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.5.1...teams-notifier-function-app-v1.6.0) (2026-07-02)


### Features

* **updown-webhook:** add source-IP allowlist filtering for the ingress ([4498d17](https://github.com/dsb-norge/teams-notifier-function-app/commit/4498d178b6534060088064f6d4cda3dd8ca9c704))
* **updown-webhook:** implement anonymous updown.io webhook ingress ([faad213](https://github.com/dsb-norge/teams-notifier-function-app/commit/faad213e64ca54222db08936954c278de9e39e52))


### Bug Fixes

* **deps:** bump NuGet packages (dependabot [#86](https://github.com/dsb-norge/teams-notifier-function-app/issues/86), [#90](https://github.com/dsb-norge/teams-notifier-function-app/issues/90), [#91](https://github.com/dsb-norge/teams-notifier-function-app/issues/91)) ([aac269a](https://github.com/dsb-norge/teams-notifier-function-app/commit/aac269a811cf26ca7799564415ef2c3611e42511))
* **deps:** bump pinned GitHub Actions (dependabot [#85](https://github.com/dsb-norge/teams-notifier-function-app/issues/85), [#87](https://github.com/dsb-norge/teams-notifier-function-app/issues/87), [#88](https://github.com/dsb-norge/teams-notifier-function-app/issues/88), [#89](https://github.com/dsb-norge/teams-notifier-function-app/issues/89)) ([2be466b](https://github.com/dsb-norge/teams-notifier-function-app/commit/2be466b55cea1c0152a3c25e8c4875ada520d57f))
* **updown-webhook:** address PR [#92](https://github.com/dsb-norge/teams-notifier-function-app/issues/92) review (Copilot + code-quality) ([900da60](https://github.com/dsb-norge/teams-notifier-function-app/commit/900da60c8c52cb00d5740a2428c650648affe4d3))
* **updown-webhook:** robust source-IP parse + effective-mode display (Copilot review [#94](https://github.com/dsb-norge/teams-notifier-function-app/issues/94)) ([7b13665](https://github.com/dsb-norge/teams-notifier-function-app/commit/7b13665b4e8b492d08b05c92d2347ddf990dd254))
* **updown-webhook:** robustify rate-limit key, DNS timeout, maxage clamp (Copilot review [#94](https://github.com/dsb-norge/teams-notifier-function-app/issues/94)) ([08ec862](https://github.com/dsb-norge/teams-notifier-function-app/commit/08ec862640125dd063ab157d7fcfafcec023e236))
* **updown-webhook:** validate source arg on IP-allowlist commands (Copilot review [#94](https://github.com/dsb-norge/teams-notifier-function-app/issues/94)) ([0c2cfc9](https://github.com/dsb-norge/teams-notifier-function-app/commit/0c2cfc94543601c1f56aab354dce88118daf4edf))

## [1.5.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.5.0...teams-notifier-function-app-v1.5.1) (2026-06-19)


### Bug Fixes

* **deps:** bump actions/checkout from 6.0.2 to 6.0.3 ([1f69d61](https://github.com/dsb-norge/teams-notifier-function-app/commit/1f69d61b08dc7baec308263f495826c25e6b31f4))
* **deps:** bump actions/setup-dotnet from 5.2.0 to 5.3.0 ([4cfd7dc](https://github.com/dsb-norge/teams-notifier-function-app/commit/4cfd7dc496a61e012f329a05d1ae12232d03181e))
* **deps:** bump azure-sdk group (Storage.Blobs + Storage.Queues) ([daa26f9](https://github.com/dsb-norge/teams-notifier-function-app/commit/daa26f931d30ffc3ac14bbdd8bfd7897e0cca07c))
* **deps:** bump github/codeql-action from 4.35.5 to 4.36.2 ([9e45d54](https://github.com/dsb-norge/teams-notifier-function-app/commit/9e45d54a9de3b3f2d1e1f3123d323b6fbf4ab4cb))
* **deps:** bump Microsoft.Azure.Functions.Worker.ApplicationInsights from 2.50.0 to 2.51.0 ([df2fd8a](https://github.com/dsb-norge/teams-notifier-function-app/commit/df2fd8a1e5f3248979dd7807c232672ab05ffced))
* **deps:** bump Microsoft.NET.Test.Sdk from 18.5.1 to 18.6.0 ([99876fc](https://github.com/dsb-norge/teams-notifier-function-app/commit/99876fcff0cd360e12cc1f8143ff43785c80a60d))
* tighten BotService batch ops + LastUpdated retry ([a9da943](https://github.com/dsb-norge/teams-notifier-function-app/commit/a9da943abd2781b8c0649b7e8e718dbee1c7c3e3))

## [1.5.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.4.1...teams-notifier-function-app-v1.5.0) (2026-06-16)


### Features

* **teams-app-package:** separate --teams-app-id from --bot-app-id ([#80](https://github.com/dsb-norge/teams-notifier-function-app/issues/80)) ([989e87d](https://github.com/dsb-norge/teams-notifier-function-app/commit/989e87d9f22909c7c0fc96d68402cc8ae3279828))

## [1.4.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.4.0...teams-notifier-function-app-v1.4.1) (2026-05-18)


### Bug Fixes

* **deps:** bump actions/cache from 5.0.4 to 5.0.5 ([7e69132](https://github.com/dsb-norge/teams-notifier-function-app/commit/7e6913236fd8294afad53fea7b69b31fbdb71654))
* **deps:** bump actions/dependency-review-action from 4.9.0 to 5.0.0 ([583834f](https://github.com/dsb-norge/teams-notifier-function-app/commit/583834f9c11b10d16a60494686515ca99e37c4bc))
* **deps:** bump azure-sdk group (Storage.Blobs + Storage.Queues) ([461ab28](https://github.com/dsb-norge/teams-notifier-function-app/commit/461ab2884bf6bd0b6473b87cb011c42fd4d23066))
* **deps:** bump github/codeql-action from 4.35.1 to 4.35.5 ([e79ffea](https://github.com/dsb-norge/teams-notifier-function-app/commit/e79ffea410dd55fca1f78be46e9aafdeaaec0c6f))
* **deps:** bump googleapis/release-please-action from 4.4.0 to 5.0.0 ([e007837](https://github.com/dsb-norge/teams-notifier-function-app/commit/e00783748f94ddc46e549514ad9ee1bca8373166))
* **deps:** bump microsoft-agents 1.4.83 → 1.5.184 + drop Bcl.Memory pin ([30c564e](https://github.com/dsb-norge/teams-notifier-function-app/commit/30c564eb3bf4acad638ea4cfba55d46ae12c276b))
* **deps:** bump Microsoft.Azure.Functions.Worker from 2.51.0 to 2.52.0 ([6536b48](https://github.com/dsb-norge/teams-notifier-function-app/commit/6536b4849dc6e0173235b6178c48c6e062a59d4b))
* **deps:** bump Microsoft.NET.Test.Sdk from 18.4.0 to 18.5.1 ([84700a6](https://github.com/dsb-norge/teams-notifier-function-app/commit/84700a6949d98e9fb041a67f6cb6b51fa47bc848))
* migrate ContinueConversationAsync to ClaimsIdentity overload ([c893d39](https://github.com/dsb-norge/teams-notifier-function-app/commit/c893d391fb04c0a193a4923a2f208894ee536897))

## [1.4.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.3.6...teams-notifier-function-app-v1.4.0) (2026-04-15)


### Features

* **deps:** bump ThrottlingTroll from 9.2.0 to 10.0.1 ([388c331](https://github.com/dsb-norge/teams-notifier-function-app/commit/388c331b91f66ff5ba8690e6e2f07bc3ad10ceb7))

## [1.3.6](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.3.5...teams-notifier-function-app-v1.3.6) (2026-04-15)


### Bug Fixes

* **deps:** add Microsoft.Bcl.Memory 10.0.4 (CVE-2026-26127) ([ce84256](https://github.com/dsb-norge/teams-notifier-function-app/commit/ce842564d262c6404d745789a6707f80f5437459))
* **deps:** block GitHubActionsTestLogger &gt;=3.0.0 in Dependabot ([c65f501](https://github.com/dsb-norge/teams-notifier-function-app/commit/c65f5019ebf5d64e8e6c6a88b18ce80c235653eb))
* **deps:** bump actions/cache from 5.0.3 to 5.0.4 ([b63dcf6](https://github.com/dsb-norge/teams-notifier-function-app/commit/b63dcf64e55546d9fdc0af2f76d6b206c04e7be0))
* **deps:** bump Azure.Identity from 1.18.0 to 1.21.0 ([d59f444](https://github.com/dsb-norge/teams-notifier-function-app/commit/d59f4443e6d5ba3a7b7b9cff28c710263d0a36a4))
* **deps:** bump github/codeql-action from 4.32.6 to 4.35.1 ([61ae3fc](https://github.com/dsb-norge/teams-notifier-function-app/commit/61ae3fc5a3706d599b99bdb95cb39a366adc6abe))
* **deps:** bump Microsoft.Bcl.Memory from 10.0.4 to 10.0.6 ([96b7e46](https://github.com/dsb-norge/teams-notifier-function-app/commit/96b7e46cb8301f429505d419cf3f5d629e2994dd))
* **deps:** bump Microsoft.NET.Test.Sdk from 18.3.0 to 18.4.0 ([209a805](https://github.com/dsb-norge/teams-notifier-function-app/commit/209a80546ce4f6ed61ac42372ab44b384349cda1))
* **deps:** bump Storage.Queues extension from 5.5.3 to 5.5.4 ([9e838f7](https://github.com/dsb-norge/teams-notifier-function-app/commit/9e838f727b908a8fb7d1aae005bdddf5f8c476f0))

## [1.3.5](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.3.4...teams-notifier-function-app-v1.3.5) (2026-03-08)


### Bug Fixes

* **deps:** bump actions/attest-build-provenance from 2.4.0 to 4.1.0 ([d5008d9](https://github.com/dsb-norge/teams-notifier-function-app/commit/d5008d97c73c1ae23c5bf8c69af205b9442c1d7b))

## [1.3.4](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.3.3...teams-notifier-function-app-v1.3.4) (2026-03-08)


### Bug Fixes

* add GitHubActionsTestLogger to dependabot testing group ([79a37a8](https://github.com/dsb-norge/teams-notifier-function-app/commit/79a37a83d038c44492364e4fa0785fb340fd5a4b))

## [1.3.3](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.3.2...teams-notifier-function-app-v1.3.3) (2026-03-07)


### Bug Fixes

* switch CodeQL to Default Setup with model extension auto-discovery ([86adec7](https://github.com/dsb-norge/teams-notifier-function-app/commit/86adec7d26e37849ccca7ef166e48dc1efcec411))

## [1.3.2](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.3.1...teams-notifier-function-app-v1.3.2) (2026-03-07)


### Bug Fixes

* add CI Conclusion job as single required status check ([a5c68a1](https://github.com/dsb-norge/teams-notifier-function-app/commit/a5c68a17248ee4fc9d19b5230c693ce18a69f753))
* sanitize log parameters to prevent log forging (CWE-117) ([3333d5c](https://github.com/dsb-norge/teams-notifier-function-app/commit/3333d5c787cc54f8e6c3ea6f96966a4c21d3604c))

## [1.3.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.3.0...teams-notifier-function-app-v1.3.1) (2026-03-07)


### Bug Fixes

* add SARIF category to MSDO uploads to avoid CodeQL rejection ([adb864f](https://github.com/dsb-norge/teams-notifier-function-app/commit/adb864f47a4ad711ce4dc7e4b382230ab33a9b04))
* merge BinSkim SARIF runs before upload to fix CodeQL rejection ([c423a3b](https://github.com/dsb-norge/teams-notifier-function-app/commit/c423a3bf171636ca942db7725ab4f7d05da8843a))
* replace Trivy with MSDO, add artifact attestation and requirements staleness check ([377e26d](https://github.com/dsb-norge/teams-notifier-function-app/commit/377e26d51c1827c789c0b85f633b000d7d6f7490))

## [1.3.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.2.0...teams-notifier-function-app-v1.3.0) (2026-03-06)


### Features

* document CI/CD pipeline, release process, and artifact deployment ([2cbf07d](https://github.com/dsb-norge/teams-notifier-function-app/commit/2cbf07d50ef8ca52626d45a04be790dda9627234))


### Bug Fixes

* address Copilot review on setup-guide card builder ([142dab3](https://github.com/dsb-norge/teams-notifier-function-app/commit/142dab3fb9fd29b3cba04c343cf138f0f21a9aa0))

## [1.2.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.1.2...teams-notifier-function-app-v1.2.0) (2026-03-06)


### Features

* rewrite setup-guide card for clarity and approachability ([b1bcca9](https://github.com/dsb-norge/teams-notifier-function-app/commit/b1bcca998382ac3a92f45d7566bd2d6517e9f883))

## [1.1.2](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.1.1...teams-notifier-function-app-v1.1.2) (2026-03-06)


### Bug Fixes

* **deps:** revert Microsoft.ApplicationInsights.WorkerService to 2.23.0 ([ea1116f](https://github.com/dsb-norge/teams-notifier-function-app/commit/ea1116fd2cacd55ab0039b46643bd6675c0b7ba2))

## [1.1.1](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.1.0...teams-notifier-function-app-v1.1.1) (2026-03-06)


### Bug Fixes

* **deps:** bump actions/cache from 4 to 5 ([1ccc7a9](https://github.com/dsb-norge/teams-notifier-function-app/commit/1ccc7a9eecdab48057e9196d42ca5d1df164f53e))
* **deps:** bump actions/checkout from 4 to 6 ([a3069de](https://github.com/dsb-norge/teams-notifier-function-app/commit/a3069de2ed466ddcacad0d92c1cc4c79849a7b7b))
* **deps:** bump actions/setup-dotnet from 4 to 5 ([9538300](https://github.com/dsb-norge/teams-notifier-function-app/commit/95383008fff62cb02963f72019ba106533e522a5))
* **deps:** bump aquasecurity/setup-trivy from 0.2.1 to 0.2.5 ([d4e0ee7](https://github.com/dsb-norge/teams-notifier-function-app/commit/d4e0ee76848dea3ff206458ffcb6b8e541fe0497))
* **deps:** bump Azure.Identity from 1.17.1 to 1.18.0 ([8187c4e](https://github.com/dsb-norge/teams-notifier-function-app/commit/8187c4ef66fd3f6a07f940c5861d728be7888473))
* **deps:** bump Microsoft.ApplicationInsights.WorkerService from 2.23.0 to 3.0.0 ([df731ba](https://github.com/dsb-norge/teams-notifier-function-app/commit/df731bad7d685730dab7609527a1491070aa9a0d))

## [1.1.0](https://github.com/dsb-norge/teams-notifier-function-app/compare/teams-notifier-function-app-v1.0.0...teams-notifier-function-app-v1.1.0) (2026-03-06)


### Features

* add Teams app manifest packaging tooling ([3b78d2b](https://github.com/dsb-norge/teams-notifier-function-app/commit/3b78d2b07f4d463a9dadf66ad9fab76e824c6c03))
* add Teams Notification Bot function app ([5e10062](https://github.com/dsb-norge/teams-notifier-function-app/commit/5e100628c7e6a7bd4e913060d41cbe02a3582d73))


### Bug Fixes

* address Copilot code review feedback ([d55303e](https://github.com/dsb-norge/teams-notifier-function-app/commit/d55303e7aa3df9bd4b7d4a0fc0b0378ab7ed3433))
* address Copilot code review feedback (round 4) ([013d25c](https://github.com/dsb-norge/teams-notifier-function-app/commit/013d25cc8fe8053ae222eb35ff225abdb741d0ac))
* dispose JsonDocument instances and fix Azurite readiness check ([0eec168](https://github.com/dsb-norge/teams-notifier-function-app/commit/0eec168f91ced071e2c3ebd7ef11d56f198e0fe8))
* remove all Key Vault references from docs and scripts ([0eed957](https://github.com/dsb-norge/teams-notifier-function-app/commit/0eed9574c969849dba1332aa4e63fffca1a9913e))
* restructure repo for VS Code development at root ([5425fe1](https://github.com/dsb-norge/teams-notifier-function-app/commit/5425fe14bb7b5fcd66eb39cb3e2c6b5fb6ab6b1f))
* update stale app/ and app.tests/ path references to new layout ([abb6806](https://github.com/dsb-norge/teams-notifier-function-app/commit/abb6806e83fbad1a73a6bd1c12c806e711c6f725))


### Performance Improvements

* use shared JsonSerializerOptions instance in BotService ([f00429d](https://github.com/dsb-norge/teams-notifier-function-app/commit/f00429d8705ded344a210f704e288e34e0bd7324))

## Changelog
