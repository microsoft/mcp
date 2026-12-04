// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Xunit;

namespace Azure.Mcp.Tools.AppService.Tests.Commands;

public sealed class AppServiceJsonContextTests
{
    // Expected values were captured from the pre-migration result context at e94afd131. Runtime nulls in properties
    // declared non-nullable are now omitted by WhenWritingNull; declared-nullable properties and SDK datasets are unchanged.
    private static readonly Dictionary<string, (string Json, string RoundTrip)> ExpectedOutput = new()
    {
        ["AppSettingsGet"] = ("""{"AppSettings":{"CUSTOM_SETTING":"","camelSetting":"value","NULL_SETTING":null}}""", """{"AppSettings":{"CUSTOM_SETTING":"","camelSetting":"value","NULL_SETTING":null}}"""),
        ["AppSettingsGetNull"] = ("""{}""", """{}"""),
        ["AppSettingsUpdate"] = ("""{"UpdateStatus":"Updated"}""", """{"UpdateStatus":"Updated"}"""),
        ["AppSettingsUpdateNull"] = ("""{}""", """{}"""),
        ["DatabaseAdd"] = ("""{"ConnectionInfo":{"databaseServer":"","databaseName":"","connectionString":"","connectionStringName":"","isConfigured":false,"configuredAt":"2026-01-02T03:04:05Z"}}""", """{"ConnectionInfo":{"databaseType":"","databaseServer":"","databaseName":"","connectionString":"","connectionStringName":"","isConfigured":false,"configuredAt":"2026-01-02T03:04:05Z"}}"""),
        ["DatabaseAddNull"] = ("""{}""", """{}"""),
        ["DeploymentGet"] = ("""{"Deployments":[{"id":"id","kind":"","active":false,"status":0,"deployer":"deployer","startTime":null,"endTime":null},{"type":"type","kind":"kind","active":true,"status":4,"author":"author","startTime":"2026-01-02T03:04:05+00:00","endTime":"2026-01-02T03:04:05+00:00"}]}""", """{"Deployments":[{"id":"id","kind":"","active":false,"status":0,"deployer":"deployer","startTime":null,"endTime":null},{"type":"type","kind":"kind","active":true,"status":4,"author":"author","startTime":"2026-01-02T03:04:05+00:00","endTime":"2026-01-02T03:04:05+00:00"}]}"""),
        ["DeploymentGetNull"] = ("""{}""", """{}"""),
        ["DetectorList"] = ("""{"Detectors":[{"id":"id","name":"name","type":"type","description":null,"category":"","analysisTypes":[]},{"description":"description","category":null,"analysisTypes":["availability",null]}]}""", """{"Detectors":[{"id":"id","name":"name","type":"type","description":null,"category":"","analysisTypes":[]},{"description":"description","category":null,"analysisTypes":["availability",null]}]}"""),
        ["DetectorListNull"] = ("""{}""", """{}"""),
        ["DetectorDiagnose"] = ("""{"Diagnoses":{"datasets":[{"Table":{"TableName":"","Columns":[{"ColumnName":"column","DataType":null,"ColumnType":""},{"ColumnName":null,"DataType":null,"ColumnType":null}],"Rows":[["value",null,""],[]]},"RenderingProperties":{"RenderingType":0,"Title":null,"Description":""}},{"Table":{"TableName":null,"Columns":[],"Rows":[]},"RenderingProperties":{"RenderingType":null,"Title":"title","Description":null}},{"Table":null,"RenderingProperties":null}],"detector":{"id":"id","name":"name","type":"type","description":null,"category":null,"analysisTypes":null}}}""", """{"Diagnoses":{"datasets":[{"Table":{"TableName":"","Columns":[],"Rows":[]},"RenderingProperties":{"RenderingType":0,"Title":null,"Description":""}},{"Table":{"TableName":null,"Columns":[],"Rows":[]},"RenderingProperties":{"RenderingType":null,"Title":"title","Description":null}},{"Table":null,"RenderingProperties":null}],"detector":{"id":"id","name":"name","type":"type","description":null,"category":null,"analysisTypes":null}}}"""),
        ["DetectorDiagnoseEmptyDatasets"] = ("""{"Diagnoses":{"datasets":[]}}""", """{"Diagnoses":{"datasets":[]}}"""),
        ["DetectorDiagnoseNullDatasets"] = ("""{"Diagnoses":{"detector":{"id":"id","name":"name","type":"type","description":null,"category":null,"analysisTypes":null}}}""", """{"Diagnoses":{"detector":{"id":"id","name":"name","type":"type","description":null,"category":null,"analysisTypes":null}}}"""),
        ["DetectorDiagnoseNull"] = ("""{}""", """{}"""),
        ["WebappChangeState"] = ("""{"StateChangeStatus":"Started"}""", """{"StateChangeStatus":"Started"}"""),
        ["WebappChangeStateNull"] = ("""{}""", """{}"""),
        ["WebappGet"] = ("""{"Webapps":[{"name":"name","location":"","kind":"kind","enabled":false,"state":"Stopped","resourceGroup":"rg","hostNames":[],"lastModifiedTimeUtc":null},{"type":"type","location":"location","enabled":null,"lastModifiedTimeUtc":"2026-01-02T03:04:05+00:00","sku":""}]}""", """{"Webapps":[{"name":"name","location":"","kind":"kind","enabled":false,"state":"Stopped","resourceGroup":"rg","hostNames":[],"lastModifiedTimeUtc":null},{"type":"type","location":"location","enabled":null,"lastModifiedTimeUtc":"2026-01-02T03:04:05+00:00","sku":""}]}"""),
        ["WebappGetNull"] = ("""{}""", """{}"""),
    };

    public static TheoryData<string> FixtureNames => new(AppServiceJsonResultFixtures.All().Select(f => f.Name));

    [Theory]
    [MemberData(nameof(FixtureNames))]
    public void Results_SerializeExpectedOutput(string name)
    {
        var (typeInfo, result) = GetFixture(name);
        var expected = ExpectedOutput[name];

        var json = JsonSerializer.Serialize(result, typeInfo);
        Assert.Equal(expected.Json, json);

        var roundTrip = JsonSerializer.Serialize(JsonSerializer.Deserialize(json, typeInfo), typeInfo);
        Assert.Equal(expected.RoundTrip, roundTrip);
    }

    private static (JsonTypeInfo TypeInfo, object Result) GetFixture(string name)
    {
        var fixture = AppServiceJsonResultFixtures.All().Single(f => f.Name == name);
        return (fixture.TypeInfo, fixture.Result);
    }
}
