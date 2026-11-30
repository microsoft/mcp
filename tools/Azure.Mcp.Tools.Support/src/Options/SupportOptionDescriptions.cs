// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.Support.Options;

public static class SupportOptionDescriptions
{
    public const string Title = "The title of the support ticket. Keep it short and specific to the problem.";
    public const string Description = "Detailed description of the problem. Include diagnostic evidence gathered before creating the ticket, such as error messages, correlation/activity IDs, timestamps, resource health status, and AppLens or Azure Monitor findings.";
    public const string ProblemClassification = "The full ID of the problem classification, in the format '/providers/Microsoft.Support/services/{serviceName}/problemClassifications/{problemClassificationName}'. List the valid IDs for a service from '/providers/Microsoft.Support/services/{serviceName}/problemClassifications', for example with the Azure Resource Manager tools. The service is derived from this ID.";
    public const string Severity = "The severity of the ticket. Allowed values: 'minimal', 'moderate', 'critical', 'highestcriticalimpact'. 'critical' and 'highestcriticalimpact' require an eligible support plan and a phone number.";
    public const string FirstName = "The first name of the primary contact for the ticket.";
    public const string LastName = "The last name of the primary contact for the ticket.";
    public const string Email = "The primary email address of the contact for the ticket.";
    public const string ContactMethod = "The preferred contact method. Allowed values: 'email', 'phone'. Defaults to 'email'. A phone number is required when 'phone' is selected.";
    public const string PhoneNumber = "The phone number of the contact. Required when the preferred contact method is 'phone' or the severity is 'critical' or 'highestcriticalimpact'.";
    public const string Timezone = "The preferred time zone of the contact, as a Windows time zone name (for example 'Pacific Standard Time').";
    public const string Country = "The country of the contact, as an ISO 3166-1 alpha-3 code (for example 'USA').";
    public const string Language = "The preferred support language of the contact, as a language tag (for example 'en-US').";
    public const string TechnicalResource = "Optional full Azure resource ID of the resource affected by the problem, for technical tickets.";
    public const string TicketName = "Optional name for the new support ticket resource. A GUID is generated when not specified.";
}
