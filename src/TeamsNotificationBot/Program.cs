using System.Text.Json;
using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Queues;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Agents.Builder;
using Microsoft.Agents.Authentication;
using Microsoft.Agents.Hosting.AspNetCore;
using Microsoft.Agents.Authentication.Msal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TeamsNotificationBot.Helpers;
using TeamsNotificationBot.Middleware;
using TeamsNotificationBot.Services;
using ThrottlingTroll;
using ThrottlingTroll.CounterStores.AzureTable;

var host = new HostBuilder()
    .ConfigureFunctionsWebApplication(worker =>
    {
        worker.UseMiddleware<AuthMiddleware>();

        // Rate limiting (v1.4 §2) — keyed by EasyAuth principal ID, applied to API endpoints only
        var connStr = Environment.GetEnvironmentVariable("AzureWebJobsStorage");
        ICounterStore counterStore;
        if (!string.IsNullOrEmpty(connStr))
        {
            // Local development: Azurite
            counterStore = new AzureTableCounterStore(connStr, "ThrottlingTrollCounters");
        }
        else
        {
            // Azure: Managed Identity
            var acctName = Environment.GetEnvironmentVariable("StorageAccountName");
            var clientId = Environment.GetEnvironmentVariable("AzureWebJobsStorage__clientId");
            var cred = new DefaultAzureCredential(new DefaultAzureCredentialOptions
            {
                ManagedIdentityClientId = clientId
            });
            var tableServiceClient = new TableServiceClient(
                new Uri($"https://{acctName}.table.core.windows.net"), cred);
            counterStore = new AzureTableCounterStore(tableServiceClient, "ThrottlingTrollCounters");
        }

        worker.UseThrottlingTroll(options =>
        {
            options.CounterStore = counterStore;
            options.Config = new ThrottlingTrollConfig
            {
                Rules =
                [
                    // AAD routes: keyed by EasyAuth principal (excludes the anonymous ingest sub-path).
                    new ThrottlingTrollRule
                    {
                        LimitMethod = new FixedWindowRateLimitMethod
                        {
                            PermitLimit = RateLimitPolicy.ApiPermitLimit(),
                            IntervalInSeconds = RateLimitPolicy.ApiIntervalSeconds()
                        },
                        IdentityIdExtractor = request =>
                            RateLimitPolicy.PrincipalKey(
                                request.Headers.TryGetValue("X-MS-CLIENT-PRINCIPAL-ID", out var principalId)
                                    ? principalId.ToString() : null),
                        UriPattern = RateLimitPolicy.ApiUriPattern
                    },
                    // Anonymous updown ingest: keyed by source IP (public endpoint, no principal).
                    new ThrottlingTrollRule
                    {
                        LimitMethod = new FixedWindowRateLimitMethod
                        {
                            PermitLimit = RateLimitPolicy.IngestPermitLimit(),
                            IntervalInSeconds = RateLimitPolicy.IngestIntervalSeconds()
                        },
                        IdentityIdExtractor = request =>
                            RateLimitPolicy.SourceIpKey(
                                name => request.Headers.TryGetValue(name, out var v) ? v.ToString() : null,
                                null),
                        UriPattern = RateLimitPolicy.IngestUriPattern
                    }
                ]
            };

            options.ResponseFabric = async (checkResults, requestProxy, responseProxy, requestAborted) =>
            {
                var limitExceeded = checkResults
                    .OrderByDescending(r => r.RetryAfterInSeconds)
                    .FirstOrDefault(r => r.RequestsRemaining < 0);
                if (limitExceeded == null) return;

                var retryAfter = RateLimitPolicy.RetryAfterSeconds(limitExceeded.RetryAfterInSeconds);
                responseProxy.StatusCode = 429;
                responseProxy.SetHttpHeader("Retry-After",
                    retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture));
                responseProxy.SetHttpHeader("Content-Type", "application/problem+json");

                var problem = new
                {
                    type = "https://httpstatuses.io/429",
                    title = "Too Many Requests",
                    status = 429,
                    detail = $"Rate limit exceeded. Try again in {retryAfter} seconds.",
                    instance = requestProxy.UriWithoutQueryString
                };
                await responseProxy.WriteAsync(JsonSerializer.Serialize(problem));
            };
        });
    })
    .ConfigureAppConfiguration(config =>
    {
        // appsettings.json provides defaults: Logging, ConnectionsMap, Scopes, AuthType.
        // Hardcoded identity values are placeholders — overridden by env vars below.
        config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: false);

        // Environment variables override appsettings.json (last-registered source wins).
        config.AddEnvironmentVariables();

        // Map simple env vars to M365 Agents SDK config paths.
        var botAppId = Environment.GetEnvironmentVariable("BotAppId");
        var tenantId = Environment.GetEnvironmentVariable("TenantId");
        var uamiClientId = Environment.GetEnvironmentVariable("AzureWebJobsStorage__clientId");

        var overrides = new Dictionary<string, string?>();

        if (!string.IsNullOrEmpty(botAppId))
        {
            overrides["TokenValidation:Audiences:0"] = botAppId;
            overrides["Connections:ServiceConnection:Settings:ClientId"] = botAppId;
        }

        if (!string.IsNullOrEmpty(tenantId))
        {
            overrides["TokenValidation:TenantId"] = tenantId;
            overrides["Connections:ServiceConnection:Settings:AuthorityEndpoint"] =
                $"https://login.microsoftonline.com/{tenantId}";
        }

        if (!string.IsNullOrEmpty(uamiClientId))
        {
            overrides["Connections:ServiceConnection:Settings:FederatedClientId"] = uamiClientId;
        }

        if (overrides.Count > 0)
        {
            config.AddInMemoryCollection(overrides);
        }
    })
    .ConfigureServices((context, services) =>
    {
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();

        // Redact the updown ingress {token} from request telemetry (App Insights logs URLs by default).
        services.AddSingleton<Microsoft.ApplicationInsights.Extensibility.ITelemetryInitializer,
            TeamsNotificationBot.Helpers.TokenRedactingTelemetryInitializer>();

        // Override the Application Insights default logging filter that suppresses Info-level logs
        services.Configure<LoggerFilterOptions>(options =>
        {
            LoggerFilterRule? toRemove = options.Rules.FirstOrDefault(rule => rule.ProviderName
                == "Microsoft.Extensions.Logging.ApplicationInsights.ApplicationInsightsLoggerProvider");
            if (toRemove is not null)
            {
                options.Rules.Remove(toRemove);
            }
        });

        // M365 Agents SDK: HTTP clients (needed by MSAL and RestChannelServiceClientFactory)
        services.AddHttpClient();

        // M365 Agents SDK: outbound token acquisition (reads Connections/ConnectionsMap from config)
        services.AddDefaultMsalAuth(context.Configuration);

        // M365 Agents SDK: IConnections reads Connections/ConnectionsMap from config
        // (normally registered by AddAgentCore which requires IHostApplicationBuilder)
        services.AddSingleton<IConnections, ConfigurationConnections>();

        // M365 Agents SDK: IChannelServiceClientFactory creates ConnectorClient/UserTokenClient
        // (needed by CloudAdapter to send responses back through Bot Framework)
        services.AddSingleton<IChannelServiceClientFactory, RestChannelServiceClientFactory>();

        // M365 Agents SDK: the service URLs the bot may talk to (appsettings.json "OutboundHostValidator",
        // HTTPS only). Registered once so CloudAdapter (inbound activities) and BotService (proactive
        // turns) check against the same instance; CloudAdapter would otherwise build the SDK's own
        // validator from the same section, which accepts plain HTTP.
        services.AddSingleton<IOutboundHostValidator>(ServiceUrlValidator.FromConfiguration(context.Configuration));

        // M365 Agents SDK: CloudAdapter as IAgentHttpAdapter + dependencies
        services.AddCloudAdapter();

        // M365 Agents SDK: AgentApplication turn options for the route-based TeamsBotHandler.
        // The DI ctor defaults TurnStateFactory to MemoryStorage — this bot keeps no turn state.
        // Connections + HttpClientFactory are resolved with GetRequiredService so a missing
        // AddHttpClient()/IConnections registration fails at startup, not at turn time. (Up to
        // Microsoft.Agents 1.8 the TeamsAgentExtension before-turn hook needed both on every
        // Teams turn; from 1.10 it builds its Teams client on the turn's connector transport, and
        // needs the logger factory below.) Behavior flags (mention handling, typing
        // timer) come from TeamsBotHandler.ApplyHandlerOptionInvariants — shared with the test
        // helper so test and production configuration cannot drift.
        // Do NOT pass loggerFactory: null — the SDK would substitute an isolated warning-only
        // logger factory, silently breaking the Logging__LogLevel__Microsoft.Agents debug profile.
        services.AddSingleton(sp => TeamsBotHandler.ApplyHandlerOptionInvariants(
            new Microsoft.Agents.Builder.App.AgentApplicationOptions(
                sp,
                context.Configuration,
                sp.GetRequiredService<CloudAdapter>(),
                loggerFactory: sp.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>())
            {
                Connections = sp.GetRequiredService<IConnections>(),
                HttpClientFactory = sp.GetRequiredService<System.Net.Http.IHttpClientFactory>(),
            }));

        // M365 Agents SDK: register the bot handler as the agent. Singleton on purpose: the
        // AgentApplication base ctor reflection-scans the whole class and builds the route table
        // per construction, the route table is immutable afterwards, every injected dependency is
        // a singleton, and per-turn state flows through ITurnContext/ITurnState. (Singleton also
        // makes the poison-nudge cache actually cache; it is volatile-safe for concurrent turns.)
        services.AddSingleton<IAgent, TeamsBotHandler>();

        // M365 Agents SDK: inbound JWT validation for Bot Framework and Entra ID tokens
        services.AddAgentAspNetAuthentication(context.Configuration);

        // Storage clients (Table Storage + Queue)
        var connectionString = Environment.GetEnvironmentVariable("AzureWebJobsStorage");
        var useConnectionString = !string.IsNullOrEmpty(connectionString);

        if (useConnectionString)
        {
            // Local development with Azurite
            var convRefClient = new TableClient(connectionString, "conversationreferences");
            var aliasClient = new TableClient(connectionString, "aliases");
            var teamLookupClient = new TableClient(connectionString, "teamlookup");
            convRefClient.CreateIfNotExists();
            aliasClient.CreateIfNotExists();
            teamLookupClient.CreateIfNotExists();
            services.AddSingleton(convRefClient);
            services.AddKeyedSingleton("teamlookup", teamLookupClient);
            services.AddSingleton<IAliasService>(new AliasService(aliasClient));
            services.AddSingleton(new QueueClient(connectionString, "notifications",
                new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
            services.AddKeyedSingleton("botoperations",
                new QueueClient(connectionString, "botoperations",
                    new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
            services.AddKeyedSingleton("notifications-poison",
                new QueueClient(connectionString, "notifications-poison",
                    new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
            services.AddKeyedSingleton("botoperations-poison",
                new QueueClient(connectionString, "botoperations-poison",
                    new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
            var idempotencyClient = new TableClient(connectionString, "idempotencykeys");
            idempotencyClient.CreateIfNotExists();
            services.AddSingleton<IIdempotencyService>(sp => new IdempotencyService(
                idempotencyClient, TeamsNotificationBot.Helpers.IdempotencyConfig.Expiry, TimeProvider.System,
                sp.GetRequiredService<ILogger<IdempotencyService>>()));

            var deliveryRecordsClient = new TableClient(connectionString, "deliveryrecords");
            deliveryRecordsClient.CreateIfNotExists();
            services.AddSingleton<IDeliveryRecords>(sp => new DeliveryRecords(
                deliveryRecordsClient, TeamsNotificationBot.Helpers.DeliveryRecordsConfig.Retention, TimeProvider.System,
                sp.GetRequiredService<ILogger<DeliveryRecords>>()));

            var webhookClient = new TableClient(connectionString, "webhooktokens");
            webhookClient.CreateIfNotExists();
            services.AddSingleton<IWebhookService>(new WebhookService(webhookClient));

            var ipAllowlistClient = new TableClient(connectionString, "updownipallowlist");
            ipAllowlistClient.CreateIfNotExists();
            services.AddSingleton<IUpdownIpAllowlistService>(new UpdownIpAllowlistService(ipAllowlistClient));
        }
        else
        {
            // Azure with Managed Identity
            var accountName = Environment.GetEnvironmentVariable("StorageAccountName");
            var managedIdentityClientId = Environment.GetEnvironmentVariable("AzureWebJobsStorage__clientId");

            var credential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
            {
                ManagedIdentityClientId = managedIdentityClientId
            });

            var tableUri = new Uri($"https://{accountName}.table.core.windows.net");
            var queueBaseUri = $"https://{accountName}.queue.core.windows.net";

            var convRefClient = new TableClient(tableUri, "conversationreferences", credential);
            var aliasClient = new TableClient(tableUri, "aliases", credential);
            var teamLookupClient = new TableClient(tableUri, "teamlookup", credential);
            convRefClient.CreateIfNotExists();
            aliasClient.CreateIfNotExists();
            teamLookupClient.CreateIfNotExists();
            services.AddSingleton(convRefClient);
            services.AddKeyedSingleton("teamlookup", teamLookupClient);
            services.AddSingleton<IAliasService>(new AliasService(aliasClient));

            services.AddSingleton(new QueueClient(
                new Uri($"{queueBaseUri}/notifications"),
                credential,
                new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
            services.AddKeyedSingleton("botoperations",
                new QueueClient(
                    new Uri($"{queueBaseUri}/botoperations"),
                    credential,
                    new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
            services.AddKeyedSingleton("notifications-poison",
                new QueueClient(
                    new Uri($"{queueBaseUri}/notifications-poison"),
                    credential,
                    new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));
            services.AddKeyedSingleton("botoperations-poison",
                new QueueClient(
                    new Uri($"{queueBaseUri}/botoperations-poison"),
                    credential,
                    new QueueClientOptions { MessageEncoding = QueueMessageEncoding.Base64 }));

            var idempotencyClient = new TableClient(tableUri, "idempotencykeys", credential);
            idempotencyClient.CreateIfNotExists();
            services.AddSingleton<IIdempotencyService>(sp => new IdempotencyService(
                idempotencyClient, TeamsNotificationBot.Helpers.IdempotencyConfig.Expiry, TimeProvider.System,
                sp.GetRequiredService<ILogger<IdempotencyService>>()));

            var deliveryRecordsClient = new TableClient(tableUri, "deliveryrecords", credential);
            deliveryRecordsClient.CreateIfNotExists();
            services.AddSingleton<IDeliveryRecords>(sp => new DeliveryRecords(
                deliveryRecordsClient, TeamsNotificationBot.Helpers.DeliveryRecordsConfig.Retention, TimeProvider.System,
                sp.GetRequiredService<ILogger<DeliveryRecords>>()));

            var webhookClient = new TableClient(tableUri, "webhooktokens", credential);
            webhookClient.CreateIfNotExists();
            services.AddSingleton<IWebhookService>(new WebhookService(webhookClient));

            var ipAllowlistClient = new TableClient(tableUri, "updownipallowlist", credential);
            ipAllowlistClient.CreateIfNotExists();
            services.AddSingleton<IUpdownIpAllowlistService>(new UpdownIpAllowlistService(ipAllowlistClient));
        }

        // The one way onto the notifications queue, for every route that queues a message, and
        // the unsampled per-message events it and the queue processor emit
        services.AddSingleton<IDeliveryEvents, DeliveryEvents>();
        services.AddSingleton<INotificationQueue, NotificationQueue>();

        // Queue management service (for queue commands + poison queue monitoring)
        services.AddSingleton<IQueueManagementService, QueueManagementService>();

        // Bot service (uses CloudAdapter + TableClient for proactive messaging)
        services.AddSingleton<IBotService, BotService>();

        // Warm the updown source-IP allowlist at startup so it's populated before the first webhook
        // (refinements.md F1) — best-effort, staleness-gated, detached from worker readiness.
        services.AddHostedService<UpdownIpAllowlistWarmupService>();
    })
    .Build();

host.Run();
