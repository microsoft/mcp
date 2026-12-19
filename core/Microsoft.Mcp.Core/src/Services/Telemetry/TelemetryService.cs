// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Mcp.Core.Areas.Server;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Configuration;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Services.Azure.Authentication;
using ModelContextProtocol.Protocol;

namespace Microsoft.Mcp.Core.Services.Telemetry;

/// <summary>
/// Provides access to services.
/// </summary>
internal class TelemetryService : ITelemetryService
{
    private readonly IMachineInformationProvider _informationProvider;
    private readonly bool _isEnabled;
    private readonly ILogger<TelemetryService> _logger;
    private readonly List<KeyValuePair<string, object?>> _tagsList;
    private readonly (string? CopilotSessionId, string? ClaudeCodeSessionId) _launchSessionIds;
    private readonly SemaphoreSlim _initializeLock = new(1);

    /// <summary>
    /// Task created on the first invocation of <see cref="InitializeAsync"/>.
    /// This is saved so that repeated invocations will see the same exception
    /// as the first invocation.
    /// </summary>
    private Task? _initializationTask = null;

    private bool _initializationSuccessful;
    private bool _isInitialized;

    internal ActivitySource Parent { get; }

    public TelemetryService(IMachineInformationProvider informationProvider,
        IOptions<McpServerConfiguration> options,
        IOptions<ServerRuntimeConfiguration> configuration,
        ILogger<TelemetryService> logger,
        IAzureCloudConfiguration? cloudConfiguration = null)
    {
        _isEnabled = options.Value.IsTelemetryEnabled;
        var runtimeConfiguration = configuration.Value;
        _launchSessionIds = _isEnabled
            ? ClientSessionIdTelemetry.ReadLaunchSessionIds(runtimeConfiguration.ConfiguredTransport)
            : default;
        _tagsList =
        [
            new(TagName.McpServerVersion, options.Value.Version),
            new(TagName.McpServerName, options.Value.Name),
            new(TagName.ServerMode, runtimeConfiguration.Mode),
            new(TagName.Transport, runtimeConfiguration.Transport),
            new(TagName.Host, RuntimeInformation.OSDescription),
            new(TagName.ProcessorArchitecture, RuntimeInformation.ProcessArchitecture.ToString())
        ];

        if (cloudConfiguration != null)
        {
            _tagsList.Add(new(TagName.Cloud, cloudConfiguration.CloudType.ToString()));
        }

        Parent = new ActivitySource(options.Value.Name, options.Value.Version, _tagsList);
        _informationProvider = informationProvider;
        _logger = logger;
    }

    /// <summary>
    /// TESTING PURPOSES ONLY: Gets the default tags used for telemetry.
    /// </summary>
    internal IReadOnlyList<KeyValuePair<string, object?>> GetDefaultTags()
    {
        if (!_isEnabled)
        {
            return [];
        }

        CheckInitialization();
        return [.. _tagsList];
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    public Activity? StartActivity(string activityName)
    {
        if (!_isEnabled)
        {
            return null;
        }

        CheckInitialization();

        var activity = Parent.StartActivity(activityName);

        if (activity == null)
        {
            return activity;
        }

        activity.AddTag(TagName.EventId, Guid.NewGuid().ToString());

        _tagsList.ForEach(kvp => activity.AddTag(kvp.Key, kvp.Value));

        return activity;
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    public Activity? StartActivity(string activityName, Implementation? clientInfo, RequestParams? requestParams)
    {
        var activity = StartActivity(activityName);

        if (activity != null)
        {
            SetClientNameAndVersion(activity, clientInfo, requestParams);

            if (_launchSessionIds.CopilotSessionId is { } copilotSessionId)
            {
                activity.SetTag(TagName.CopilotSessionId, copilotSessionId);
            }
            if (_launchSessionIds.ClaudeCodeSessionId is { } claudeCodeSessionId)
            {
                activity.SetTag(TagName.ClaudeCodeSessionId, claudeCodeSessionId);
            }
        }

        return activity;
    }

    // In 2025-11-25, clientInfo comes from the initialize handshake (set once per session).
    // In 2026-07-28 stateless mode there is no handshake, so clientInfo is null; instead each
    // request embeds client identity in _meta["io.modelcontextprotocol/clientInfo"]. Request-scoped
    // identity overrides session-level clientInfo when both are available.
    internal static void SetClientNameAndVersion(Activity activity, Implementation? clientInfo, RequestParams? requestParams)
    {
        var clientName = McpHelper.GetClientName(clientInfo, requestParams);
        var clientVersion = !string.IsNullOrWhiteSpace(clientInfo?.Version) ? clientInfo.Version : null;

        if (requestParams?.Meta != null &&
            requestParams.Meta.TryGetPropertyValue(McpHelper.ClientInfoMetaKey, out var node) &&
            node is JsonObject requestClientInfo)
        {
            if (requestClientInfo.TryGetPropertyValue(McpHelper.ClientInfoVersionKey, out var versionNode) &&
                versionNode is JsonValue versionValue &&
                versionValue.TryGetValue<string>(out var versionString) &&
                !string.IsNullOrWhiteSpace(versionString))
            {
                clientVersion = versionString;
            }
        }

        activity.SetTag(TagName.ClientName, clientName ?? TagConstants.Unknown);
        activity.SetTag(TagName.ClientVersion, clientVersion ?? TagConstants.Unknown);
    }

    public void Dispose()
    {
    }

    /// <summary>
    /// <inheritdoc/>
    /// </summary>
    public async Task InitializeAsync()
    {
        if (!_isEnabled)
        {
            return;
        }

        // Quick check if initialization already happened. Avoids
        // trying to get the lock.
        if (_initializationTask == null)
        {
            // Get async lock for starting initialization
            await _initializeLock.WaitAsync();

            try
            {
                // Check after acquiring lock to ensure we honor work
                // started while we were waiting.
                if (_initializationTask == null)
                {
                    _initializationTask = InnerInitializeAsync();
                }
            }
            finally
            {
                _initializeLock.Release();
            }
        }

        // Await the response of the initialization work regardless of if
        // we or another invocation created the Task representing it. All
        // awaiting on this will give the same result to ensure idempotency.
        await _initializationTask;

        async Task InnerInitializeAsync()
        {
            try
            {
                var macAddressHash = await _informationProvider.GetMacAddressHash();
                var deviceId = await _informationProvider.GetOrCreateDeviceId();

                _tagsList.Add(new(TagName.MacAddressHash, macAddressHash));
                _tagsList.Add(new(TagName.DevDeviceId, deviceId));

                _initializationSuccessful = true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred initializing telemetry service.");
                throw;
            }
            finally
            {
                _isInitialized = true;
            }
        }
    }

    private void CheckInitialization()
    {
        if (!_isInitialized)
        {
            throw new InvalidOperationException(
                $"Telemetry service has not been initialized. Use {nameof(InitializeAsync)}() before any other operations.");
        }

        if (!_initializationSuccessful)
        {
            throw new InvalidOperationException("Telemetry service was not successfully initialized. Check logs for initialization errors.");
        }

    }
}
