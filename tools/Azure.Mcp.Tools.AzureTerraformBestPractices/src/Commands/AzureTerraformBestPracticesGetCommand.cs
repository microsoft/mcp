// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.Mcp.Core.Commands;
using Microsoft.Mcp.Core.Helpers;
using Microsoft.Mcp.Core.Models.Command;

namespace Azure.Mcp.Tools.AzureTerraformBestPractices.Commands;

[CommandMetadata(
    Id = "5bd36575-6313-4bf4-aa26-a79fe0fa32a8",
    Name = "get",
    Title = "Get Terraform Best Practices for Azure",
    Description = """
        Returns Terraform best practices for Azure. Call this command and follow its guidance before
        generating or suggesting any Terraform code specific to Azure. If this tool needs to be categorized, it belongs to
        the Azure Best Practices category.
        """,
    OperationPlane = ToolOperationPlane.NotApplicable,
    Destructive = false,
    Idempotent = true,
    OpenWorld = false,
    ReadOnly = true,
    Secret = false,
    LocalRequired = false)]
public sealed class AzureTerraformBestPracticesGetCommand()
    : BaseCommand<EmptyOptions, AzureTerraformBestPracticesGetCommand.AzureTerraformBestPracticesGetCommandResult>
{
    private static readonly string s_bestPracticesText = LoadBestPracticesText();

    private static string GetBestPracticesText() => s_bestPracticesText;

    private static string LoadBestPracticesText()
    {
        Assembly assembly = typeof(AzureTerraformBestPracticesGetCommand).Assembly;
        string resourceName = EmbeddedResourceHelper.FindEmbeddedResource(assembly, "terraform-best-practices-for-azure.txt");
        return EmbeddedResourceHelper.ReadEmbeddedResource(assembly, resourceName);
    }

    public override Task<CommandResponse> ExecuteAsync(CommandContext context, EmptyOptions options, CancellationToken cancellationToken)
    {
        var bestPractices = GetBestPracticesText();
        context.Response.Status = HttpStatusCode.OK;
        context.Response.Results = ResponseResult.Create(
            new([bestPractices]),
            AzureTerraformBestPracticesJsonContext.Default.AzureTerraformBestPracticesGetCommandResult);
        context.Response.Message = string.Empty;
        return Task.FromResult(context.Response);
    }

    public sealed record AzureTerraformBestPracticesGetCommandResult(
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] List<string> BestPractices);
}
