// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics.CodeAnalysis;
using System.Net;
using Azure;
using Azure.Identity;
using Microsoft.Identity.Client;
using Microsoft.Mcp.Core.Services.Azure.Authentication;

namespace Microsoft.Mcp.Core.Commands;

/// <summary>
/// A base class for commands that require authentication.
/// </summary>
/// <typeparam name="TOptions">The type of the options for the command.</typeparam>
/// <typeparam name="TResult">The type of the result for the command.</typeparam>
public abstract class AuthenticatedCommand<
    [DynamicallyAccessedMembers(TrimAnnotations.CommandAnnotations)] TOptions, TResult> : BaseCommand<TOptions, TResult>
    where TOptions : class
{
    protected override string GetErrorMessage(Exception ex) => ex switch
    {
        // CredentialUnavailableException derives from AuthenticationFailedException, so it must be
        // matched first to surface a clear, actionable message for the common "not signed in" case.
        CredentialUnavailableException credEx =>
            "Azure credentials not found or unavailable. Please run 'az login' to authenticate, then try again. " +
            $"For the complete list of supported credentials, see: https://aka.ms/azmcp/auth. Details: {credEx.Message}",
        AuthenticationFailedException authEx =>
            $"Authentication failed. Please run 'az login' to sign in to Azure. Details: {authEx.Message}",
        RequestFailedException rfEx => HandleRequestFailedException(rfEx),
        HttpRequestException httpEx => HandleHttpRequestException(httpEx),
        TimeoutException timeoutEx =>
            $"The operation timed out. Details: {timeoutEx.Message.TrimEnd('.')}",
        TaskCanceledException canceledEx =>
            $"The operation timed out or was canceled. Details: {canceledEx.Message.TrimEnd('.')}",
        _ => ex.Message  // Just return the actual exception message
    };

    protected override HttpStatusCode GetStatusCode(Exception ex) => ex switch
    {
        ArgumentException => HttpStatusCode.BadRequest,
        KeyNotFoundException => HttpStatusCode.NotFound,
        AuthenticationFailedException => HttpStatusCode.Unauthorized,
        OnBehalfOfUserTokenRequiredException => HttpStatusCode.Forbidden,
        RequestFailedException rfEx => (HttpStatusCode)rfEx.Status,
        MsalServiceException msalServiceEx => (HttpStatusCode)msalServiceEx.StatusCode,
        HttpRequestException httpEx => httpEx.StatusCode ?? HttpStatusCode.ServiceUnavailable,
        InvalidOperationException => HttpStatusCode.UnprocessableEntity,
        TimeoutException => HttpStatusCode.GatewayTimeout,
        TaskCanceledException => HttpStatusCode.GatewayTimeout,
        _ => HttpStatusCode.InternalServerError
    };

    // A response status is only present when the service answered; client errors must not be
    // reported as connectivity problems, or agents tell users to retry instead of fixing the cause.
    private static string HandleHttpRequestException(HttpRequestException ex) => ex.StatusCode switch
    {
        HttpStatusCode.Unauthorized =>
            "Authentication failed: the service rejected the credentials (HTTP 401). Run 'az login' to sign in to Azure, then try again. " +
            $"For the complete list of supported credentials, see: https://aka.ms/azmcp/auth. Details: {ex.Message}",
        HttpStatusCode.Forbidden =>
            "Authorization failed: the signed-in identity does not have permission to perform this operation (HTTP 403). " +
            $"Check that it has the required Azure role assignment, then try again. Details: {ex.Message}",
        HttpStatusCode.BadRequest =>
            "The service rejected the request as invalid (HTTP 400). Check the request parameters and try again. " +
            $"Details: {ex.Message}",
        HttpStatusCode.NotFound =>
            $"The requested resource was not found (HTTP 404). Verify the resource name and that it exists. Details: {ex.Message}",
        _ => $"Service unavailable or network connectivity issues. Details: {ex.Message}"
    };

    private static string HandleRequestFailedException(RequestFailedException ex)
    {
        string message = ex.Message ?? string.Empty;

        if (ex.Status == 401 && message.Contains("InvalidAuthenticationTokenTenant", StringComparison.OrdinalIgnoreCase))
        {
            return "Authentication failed due to a tenant mismatch. " +
            "Your credential is authenticated to a different Azure tenant than the one required by this subscription. " +
            "To resolve: " +
            "1. Authenticate to the target tenant using one of the supported credential types: " +
            "   - Azure CLI: Run 'az login --tenant <tenant_id>' and set AZURE_TOKEN_CREDENTIALS=AzureCliCredential, " +
            "   - Azure PowerShell: Run 'Connect-AzAccount -Tenant <tenant_id>' and set AZURE_TOKEN_CREDENTIALS=AzurePowerShellCredential, " +
            "   - Azure Developer CLI: Run 'azd auth login --tenant-id <tenant_id>' and set AZURE_TOKEN_CREDENTIALS=AzureDeveloperCliCredential, " +
            "2. Restart the MCP Server. " +
            "For the complete list of supported credentials, see: https://aka.ms/azmcp/auth";
        }

        return message;
    }
}
