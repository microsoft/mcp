// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Core;
using Azure.Mcp.Core.Services.Azure;
using Azure.Mcp.Tools.Support.Models;
using Azure.ResourceManager.Support;
using Azure.ResourceManager.Support.Models;

namespace Azure.Mcp.Tools.Support.Services;

public sealed class SupportService(IAzureService azureService) : BaseAzureService(azureService), ISupportService
{
    public async Task<SupportTicket> CreateTicketAsync(
        string subscription,
        SupportTicketCreateRequest request,
        string? tenant,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequiredParameters(
            (nameof(subscription), subscription),
            (nameof(request.Title), request.Title),
            (nameof(request.Description), request.Description),
            (nameof(request.ProblemClassificationId), request.ProblemClassificationId));

        var subscriptionResource = await AzureService.GetSubscription(subscription, tenant, cancellationToken: cancellationToken);

        var contact = new SupportContactProfile(
            request.FirstName,
            request.LastName,
            new PreferredContactMethod(request.ContactMethod.ToLowerInvariant()),
            request.Email,
            request.Timezone,
            request.Country,
            request.Language)
        {
            PhoneNumber = request.PhoneNumber
        };

        var data = new SupportTicketData(
            request.Description,
            request.ProblemClassificationId,
            new SupportSeverityLevel(request.Severity.ToLowerInvariant()),
            AdvancedDiagnosticConsent.No,
            contact,
            request.Title,
            GetServiceIdFromProblemClassificationId(request.ProblemClassificationId));

        if (!string.IsNullOrWhiteSpace(request.TechnicalResourceId))
        {
            data.TechnicalTicketDetailsResourceId = new ResourceIdentifier(request.TechnicalResourceId);
        }

        var ticketName = string.IsNullOrWhiteSpace(request.TicketName) ? Guid.NewGuid().ToString() : request.TicketName;

        var operation = await subscriptionResource.GetSubscriptionSupportTickets()
            .CreateOrUpdateAsync(WaitUntil.Started, ticketName, data, cancellationToken);
        await WaitForLroCompletionAsync(operation, cancellationToken);

        return MapTicket(operation.Value.Data);
    }

    internal static string GetServiceIdFromProblemClassificationId(string problemClassificationId)
    {
        const string Separator = "/problemClassifications/";
        var index = problemClassificationId.IndexOf(Separator, StringComparison.OrdinalIgnoreCase);
        if (index <= 0)
        {
            throw new ArgumentException(
                "The problem classification ID must be in the format '/providers/Microsoft.Support/services/{serviceName}/problemClassifications/{problemClassificationName}'.",
                nameof(problemClassificationId));
        }

        return problemClassificationId[..index];
    }

    private static SupportTicket MapTicket(SupportTicketData data) => new(
        data.Name,
        data.Id?.ToString(),
        data.SupportTicketId,
        data.Title,
        data.Description,
        data.Status?.ToString(),
        data.Severity.ToString(),
        data.ServiceId,
        data.ServiceDisplayName,
        data.ProblemClassificationId,
        data.ProblemClassificationDisplayName,
        data.TechnicalTicketDetailsResourceId?.ToString(),
        data.SupportPlanType?.ToString(),
        data.SupportEngineerEmailAddress,
        data.CreatedOn,
        data.ModifiedOn);
}
