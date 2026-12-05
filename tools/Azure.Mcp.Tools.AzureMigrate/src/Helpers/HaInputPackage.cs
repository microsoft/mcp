// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Azure.Mcp.Tools.AzureMigrate.Services;

namespace Azure.Mcp.Tools.AzureMigrate.Helpers;

/// <summary>
/// Builds and uploads the HA input "mini zip": a zip holding only manifest.json with the read SAS URLs of the inventory and the
/// assessment output. The HA skill downloads the files itself, so azmcp never transfers them. SAS query strings are never logged.
/// </summary>
internal static class HaInputPackage
{
    internal const string ManifestEntryName = "manifest.json";
    internal const int MaxUploadAttempts = 3;
    internal static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Returns the mini zip bytes with manifest.json { inventorySasUri, assessmentSasUri } for HA, or, for a business case, the
    /// bc-dataplane-links/1 manifest (inventory, assessments, onPremTco and ha links).
    /// </summary>
    internal static byte[] Build(HaInput input)
    {
        using MemoryStream stream = new();
        using (ZipArchive archive = new(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            ZipArchiveEntry entry = archive.CreateEntry(ManifestEntryName, CompressionLevel.Optimal);
            using Stream entryStream = entry.Open();
            using Utf8JsonWriter writer = new(entryStream);
            writer.WriteStartObject();
            if (input.BusinessCaseSasUri is not null || input.HaSasUri is not null)
            {
                WriteBusinessCaseLinks(writer, input);
            }
            else
            {
                writer.WriteString("inventorySasUri", input.InventorySasUri);
                writer.WriteString("assessmentSasUri", input.AssessmentSasUri);
            }

            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    internal const string BusinessCaseLinksSchema = "bc-dataplane-links/1";

    // Business case agent manifest: { schema, inventory.uri, assessments[{type, uri}] (assessedMachines, plus sqlAssessments when
    // present), onPremTco.manifestUri, ha.manifestUri }.
    private static void WriteBusinessCaseLinks(Utf8JsonWriter writer, HaInput input)
    {
        writer.WriteString("schema", BusinessCaseLinksSchema);
        writer.WriteStartObject("inventory");
        writer.WriteString("uri", input.InventorySasUri);
        writer.WriteEndObject();
        writer.WriteStartArray("assessments");
        writer.WriteStartObject();
        writer.WriteString("type", "assessedMachines");
        writer.WriteString("uri", input.AssessmentSasUri);
        writer.WriteEndObject();
        if (input.SqlAssessmentSasUri is not null)
        {
            writer.WriteStartObject();
            writer.WriteString("type", "sqlAssessments");
            writer.WriteString("uri", input.SqlAssessmentSasUri);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        if (input.BusinessCaseSasUri is not null)
        {
            writer.WriteStartObject("onPremTco");
            writer.WriteString("manifestUri", input.BusinessCaseSasUri);
            writer.WriteEndObject();
        }

        if (input.HaSasUri is not null)
        {
            writer.WriteStartObject("ha");
            writer.WriteString("manifestUri", input.HaSasUri);
            writer.WriteEndObject();
        }
    }

    /// <summary>
    /// Uploads the mini zip to the HA write SAS URL as a block blob in one PUT. The PUT overwrites, so throttling, server and network
    /// errors are retried up to <see cref="MaxUploadAttempts"/> times. Returns the last HTTP status (null on a network error) and an
    /// error, which is null on success.
    /// </summary>
    internal static async Task<(int? Status, string? Error)> UploadAsync(
        HttpClient http,
        string writeSasUrl,
        byte[] zip,
        ILogger logger,
        Func<TimeSpan, CancellationToken, Task> delayAsync,
        CancellationToken cancellationToken)
    {
        string logUrl = writeSasUrl.Split('?')[0];
        int? status = null;
        string? error = null;
        for (int attempt = 0; attempt < MaxUploadAttempts; attempt++)
        {
            if (attempt > 0)
            {
                await delayAsync(InitialRetryDelay * Math.Pow(2, attempt - 1), cancellationToken);
            }

            try
            {
                using HttpRequestMessage request = new(HttpMethod.Put, writeSasUrl) { Content = new ByteArrayContent(zip) };
                request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
                request.Headers.Add("x-ms-blob-type", "BlockBlob");

                using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
                status = (int)response.StatusCode;
                logger.LogInformation("AzureMigrate HA: upload input {Url} returned {Status} (attempt {Attempt}).", logUrl, status, attempt + 1);
                if (response.IsSuccessStatusCode)
                {
                    return (status, null);
                }

                string body = await response.Content.ReadAsStringAsync(cancellationToken);
                error = $"Uploading the HA input failed (HTTP {status}): {(body.Length > 500 ? body[..500] : body)}";
                if (!IsTransient(response.StatusCode))
                {
                    return (status, error);
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                status = null;
                error = $"Uploading the HA input failed: {ex.GetType().Name}: {ex.Message}";
                logger.LogWarning("AzureMigrate HA: upload input {Url} failed: {Error} (attempt {Attempt}).", logUrl, ex.Message, attempt + 1);
            }
        }

        return (status, error);
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)status >= 500;
}
