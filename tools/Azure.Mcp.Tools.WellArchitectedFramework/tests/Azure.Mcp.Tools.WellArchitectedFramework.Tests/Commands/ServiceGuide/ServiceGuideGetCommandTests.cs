// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Azure.Mcp.Tools.WellArchitectedFramework.Commands;
using Azure.Mcp.Tools.WellArchitectedFramework.Commands.ServiceGuide;
using Azure.Mcp.Tools.WellArchitectedFramework.Services.ServiceGuide;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Mcp.Core.Models.Command;
using Microsoft.Mcp.Tests.Client;
using Xunit;

namespace Azure.Mcp.Tools.WellArchitectedFramework.Tests.Commands.ServiceGuide;

public class ServiceGuideGetCommandTests : CommandUnitTestsBase<ServiceGuideGetCommand, IServiceGuideService>
{
    public ServiceGuideGetCommandTests()
    {
        Services.AddSingleton<IServiceGuideService, ServiceGuideService>();
    }

    [Fact]
    public void Constructor_InitializesCommandCorrectly()
    {
        Assert.Equal("get", Command.Name);
        Assert.NotEmpty(Command.Description);
        Assert.False(Command.Metadata.Destructive);
        Assert.True(Command.Metadata.Idempotent);
        Assert.False(Command.Metadata.OpenWorld);
        Assert.True(Command.Metadata.ReadOnly);
        Assert.False(Command.Metadata.LocalRequired);
        Assert.False(Command.Metadata.Secret);
    }

    [Theory]
    [InlineData("--service app-service", true)]
    [InlineData("--service databricks", true)]
    [InlineData("--service \"app service\"", true)]
    [InlineData("--service cosmos-db", true)]
    [InlineData("", true)]  // Empty args should succeed and return list of services
    [InlineData("--service", false)]  // --service without value should fail
    public async Task ExecuteAsync_ValidatesInputCorrectly(string args, bool shouldSucceed)
    {
        // Arrange
        var parseResult = CommandDefinition.Parse(args);

        // Assert
        if (shouldSucceed)
        {
            // Act
            var response = await ExecuteCommandAsync(args);

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.NotNull(response.Results);
        }
        else
        {
            // For failure cases, check if there are parse errors first
            if (parseResult.Errors.Count > 0)
            {
                // Parse-time validation errors (option without value)
                Assert.True(parseResult.Errors.Count > 0);
                Assert.Contains("--service", parseResult.Errors.Select(e => e.Message).FirstOrDefault() ?? string.Empty);
            }
            else
            {
                // Act
                var response = await ExecuteCommandAsync(args);

                // Runtime validation errors
                Assert.NotEqual(HttpStatusCode.OK, response.Status);
                Assert.Contains("'--service'", response.Message);
            }
        }
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsServiceList_WhenNoServiceProvided()
    {
        // Arrange & Act
        var response = await ExecuteCommandAsync("");

        // Assert
        var result = ValidateAndDeserializeResponse(response, WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult);

        Assert.Single(result.Guidance);
        Assert.Contains("Azure Well-Architected Framework service guides are available for the following services:", result.Guidance[0]);
        Assert.Contains("To get guidance for a specific service, use this command with the --service <service-name> option", result.Guidance[0]);
        // Should contain at least some common service names
        Assert.Contains("app-service", result.Guidance[0]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("--service app-service")]
    public async Task ExecuteAsync_SerializesCamelCaseGuidanceMatchingOutputSchema(string args)
    {
        var response = await ExecuteCommandAsync(args);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.NotNull(response.Results);
        var payload = JsonSerializer.SerializeToElement(response.Results);
        var property = Assert.Single(payload.EnumerateObject());
        Assert.Equal("guidance", property.Name);
        Assert.Equal(JsonValueKind.Array, property.Value.ValueKind);
        Assert.Equal(JsonValueKind.String, Assert.Single(property.Value.EnumerateArray()).ValueKind);

        var schema = JsonSchemaExporter.GetJsonSchemaAsNode(
            WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult,
            new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true });
        Assert.Equal("object", schema["type"]?.GetValue<string>());
        var schemaProperty = Assert.Single(Assert.IsType<JsonObject>(schema["properties"]));
        Assert.Equal(property.Name, schemaProperty.Key);
        Assert.Equal("array", schemaProperty.Value?["type"]?.GetValue<string>());
        Assert.Equal("string", schemaProperty.Value?["items"]?["type"]?.GetValue<string>());
    }

    [Theory]
    [InlineData("""{"guidance":null}""", "{}")]
    [InlineData("""{"guidance":[]}""", """{"guidance":[]}""")]
    public void ResponseResult_OmitsNullGuidanceButPreservesEmptyGuidance(string input, string expected)
    {
        // Null can be read from JSON even though normal command execution always supplies guidance.
        var typeInfo = WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult;
        var result = JsonSerializer.Deserialize(input, typeInfo);
        Assert.NotNull(result);

        var responseResult = ResponseResult.Create(result, typeInfo);

        Assert.Equal(expected, JsonSerializer.Serialize(responseResult));
    }

    [Theory]
    [InlineData("app-service")]
    [InlineData("databricks")]
    [InlineData("\"app service\"")]
    [InlineData("cosmos-db")]
    public async Task ExecuteAsync_ReturnsGuidance_WhenValidServiceProvided(string serviceName)
    {
        // Arrange & Act
        var response = await ExecuteCommandAsync($"--service {serviceName}");

        // Assert
        var result = ValidateAndDeserializeResponse(response, WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult);

        Assert.Single(result.Guidance);
        // Check for the key parts of the multi-line response
        Assert.Contains($"For detailed Azure Well-Architected Framework guidance on", result.Guidance[0]);
        Assert.Contains("please refer to the markdown file at this URL:", result.Guidance[0]);
        var serviceGuideUrlPrefix = "https://learn.microsoft.com/azure/well-architected/service-guides";
        Assert.Contains(serviceGuideUrlPrefix, result.Guidance[0]);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsRenderedLearnLink_WhenServiceGuideIsAvailable()
    {
        var response = await ExecuteCommandAsync("--service app-service");
        var result = ValidateAndDeserializeResponse(response, WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult);

        Assert.Contains(
            "https://learn.microsoft.com/azure/well-architected/service-guides/app-service-web-apps",
            result.Guidance[0]);
        Assert.DoesNotContain("raw.githubusercontent.com", result.Guidance[0]);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsPlaceholderGuidance_WhenServiceResourceNotFound()
    {
        // Arrange
        var serviceName = "non-existent-service-12345";

        // Act
        var response = await ExecuteCommandAsync("--service", serviceName);

        // Assert - Should return OK with placeholder guidance instead of error
        var result = ValidateAndDeserializeResponse(response, WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult);

        Assert.Single(result.Guidance);
        Assert.Contains($"Azure Well-Architected Framework guidance for '{serviceName}' service is not available.", result.Guidance[0]);
        Assert.Contains("For more information, visit: https://learn.microsoft.com/azure/well-architected/service-guides", result.Guidance[0]);
    }

    [Theory]
    [InlineData("azure-sql-database")]  // Exact match with hyphens
    [InlineData("Azure-SQL-Database")]  // Case insensitive
    [InlineData("azure_sql_database")]  // With underscores
    [InlineData("azuresqldatabase")]    // Without hyphens, underscores, or spaces
    [InlineData("\"azure sql database\"")]  // With spaces. Double quotes needed
    [InlineData("\"azure-sql-database\"")]  // Extra double quotes to test trimming
    [InlineData("'azure-sql-database'")]  // Extra single quotes to test trimming
    [InlineData("sql-database")] // Another service name variation, with same checks as above
    [InlineData("SQL-Database")]
    [InlineData("sql_database")]
    [InlineData("SQLDATABASE")]
    [InlineData("\"sql database\"")]
    [InlineData("\"sql-database\"")]
    [InlineData("'sql-database'")]
    [InlineData("sql-db")] // Another service name variation, with same checks as above
    [InlineData("SQL-DB")]
    [InlineData("sql_db")]
    [InlineData("SQLDB")]
    [InlineData("\"sql db\"")]
    [InlineData("\"sql-db\"")]
    [InlineData("'sql-db'")]
    public async Task ExecuteAsync_HandlesServiceNameVariationsNormalized_Correctly(string serviceNameInput)
    {
        // Arrange & Act
        var response = await ExecuteCommandAsync($"--service {serviceNameInput}");

        // Assert
        var result = ValidateAndDeserializeResponse(response, WellArchitectedFrameworkJsonContext.Default.ServiceGuideGetCommandResult);

        Assert.Single(result.Guidance);

        // Should return guidance URL (not the "not available" message)
        Assert.Contains("For detailed Azure Well-Architected Framework guidance on", result.Guidance[0]);
        Assert.Contains("please refer to the markdown file at this URL:", result.Guidance[0]);
        // azure-sql-database.md should be present in the URL regardless of input variation
        Assert.Contains("https://learn.microsoft.com/azure/well-architected/service-guides/azure-sql-database", result.Guidance[0]);
    }

    /// <summary>
    /// Tests how the command handles different quote styles around service names.
    /// Key findings:
    /// - Double quotes ("...") are properly handled by the System.CommandLine parser and are stripped from the value
    /// - Single quotes ('...') are treated as literal characters and become part of the actual value. This is the standard .NET command-line parsing behavior.
    /// - Single quotes with spaces create unparsed tokens that cause validation errors (BadRequest)
    /// - This test documents the actual behavior of the command-line parser
    /// </summary>
    [Theory]
    [InlineData("app-service", "app-service", true)]  // No quotes, no spaces
    [InlineData("\"app-service\"", "app-service", true)]  // Double quotes, no spaces - stripped by parser
    [InlineData("\"app service\"", "app service", true)]  // Double quotes with spaces - stripped by parser
    [InlineData("\"Azure App Service\"", "Azure App Service", true)]  // Double quotes with spaces and mixed case
    [InlineData("'app-service'", "'app-service'", true)]  // Single quotes, no spaces - preserved as literals
    [InlineData("'app service'", "'app", false)]  // Single quotes with spaces - parser error due to unparsed token 'service'
    [InlineData("'Azure App Service'", "'Azure", false)]  // Single quotes with spaces - parser error due to unparsed tokens 'App Service'
    public async Task ExecuteAsync_HandlesQuotedServiceNames_Correctly(string inputServiceName, string expectedServiceName, bool shouldSucceed)
    {
        // Arrange
        var args = CommandDefinition.Parse($"--service {inputServiceName}");

        // Act
        var response = await ExecuteCommandAsync($"--service {inputServiceName}");

        // Assert
        Assert.NotNull(response);

        if (shouldSucceed)
        {
            // Verify the command executes successfully
            Assert.Equal(HttpStatusCode.OK, response.Status);
            Assert.NotNull(response.Results);

            // Verify the service name was parsed correctly by checking the bound options
            var options = Command.BindOptions(args);

            Assert.NotNull(options);
            Assert.Equal(expectedServiceName, options.Service);
        }
        else
        {
            // Single quotes with spaces create unparsed tokens that cause validation errors
            Assert.Equal(HttpStatusCode.BadRequest, response.Status);
            Assert.NotNull(response.Message);
        }
    }

    [Fact]
    public void BindOptions_BindsOptionsCorrectly_WhenNoServiceProvided()
    {
        // Arrange
        var args = CommandDefinition.Parse("");

        // Act
        var options = Command.BindOptions(args);

        // Assert
        Assert.NotNull(options);
        Assert.Null(options.Service);
    }

    [Fact]
    public void BindOptions_BindsOptionsCorrectly()
    {
        // Arrange
        var serviceName = "app-service";
        var args = CommandDefinition.Parse($"--service {serviceName}");

        // Act
        var options = Command.BindOptions(args);

        // Assert
        Assert.NotNull(options);
        Assert.Equal(serviceName, options.Service);
    }
}
