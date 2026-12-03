// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Xunit;

namespace Azure.Mcp.Tools.AppService.Tests.Commands;

public sealed class AppServiceJsonContextTests
{
    // Expected values were captured from the pre-migration result context at e94afd131.
    private static readonly Dictionary<string, (string Json, string RoundTrip)> PreMigrationOutput = new()
    {
        ["AppSettingsGet"] = ("""{"AppSettings":{"CUSTOM_SETTING":"","camelSetting":"value","NULL_SETTING":null}}""", """{"AppSettings":{"CUSTOM_SETTING":"","camelSetting":"value","NULL_SETTING":null}}"""),
        ["AppSettingsGetNull"] = ("""{"AppSettings":null}""", """{"AppSettings":null}"""),
        ["AppSettingsUpdate"] = ("""{"UpdateStatus":"Updated"}""", """{"UpdateStatus":"Updated"}"""),
        ["AppSettingsUpdateNull"] = ("""{"UpdateStatus":null}""", """{"UpdateStatus":null}"""),
        ["DatabaseAdd"] = ("""{"ConnectionInfo":{"databaseType":null,"databaseServer":"","databaseName":"","connectionString":"","connectionStringName":"","isConfigured":false,"configuredAt":"2026-01-02T03:04:05Z"}}""", """{"ConnectionInfo":{"databaseType":null,"databaseServer":"","databaseName":"","connectionString":"","connectionStringName":"","isConfigured":false,"configuredAt":"2026-01-02T03:04:05Z"}}"""),
        ["DatabaseAddNull"] = ("""{"ConnectionInfo":null}""", """{"ConnectionInfo":null}"""),
        ["DeploymentGet"] = ("""{"Deployments":[{"id":"id","type":null,"kind":"","active":false,"status":0,"author":null,"deployer":"deployer","startTime":null,"endTime":null},{"id":null,"type":"type","kind":"kind","active":true,"status":4,"author":"author","deployer":null,"startTime":"2026-01-02T03:04:05+00:00","endTime":"2026-01-02T03:04:05+00:00"}]}""", """{"Deployments":[{"id":"id","type":null,"kind":"","active":false,"status":0,"author":null,"deployer":"deployer","startTime":null,"endTime":null},{"id":null,"type":"type","kind":"kind","active":true,"status":4,"author":"author","deployer":null,"startTime":"2026-01-02T03:04:05+00:00","endTime":"2026-01-02T03:04:05+00:00"}]}"""),
        ["DeploymentGetNull"] = ("""{"Deployments":null}""", """{"Deployments":null}"""),
        ["DetectorList"] = ("""{"Detectors":[{"id":"id","name":"name","type":"type","description":null,"category":"","analysisTypes":[]},{"id":null,"name":null,"type":null,"description":"description","category":null,"analysisTypes":["availability",null]}]}""", """{"Detectors":[{"id":"id","name":"name","type":"type","description":null,"category":"","analysisTypes":[]},{"id":null,"name":null,"type":null,"description":"description","category":null,"analysisTypes":["availability",null]}]}"""),
        ["DetectorListNull"] = ("""{"Detectors":null}""", """{"Detectors":null}"""),
        ["DetectorDiagnose"] = ("""{"Diagnoses":{"datasets":[{"Table":{"TableName":"","Columns":[{"ColumnName":"column","DataType":null,"ColumnType":""},{"ColumnName":null,"DataType":null,"ColumnType":null}],"Rows":[["value",null,""],[]]},"RenderingProperties":{"RenderingType":0,"Title":null,"Description":""}},{"Table":{"TableName":null,"Columns":[],"Rows":[]},"RenderingProperties":{"RenderingType":null,"Title":"title","Description":null}},{"Table":null,"RenderingProperties":null}],"detector":{"id":"id","name":"name","type":"type","description":null,"category":null,"analysisTypes":null}}}""", """{"Diagnoses":{"datasets":[{"Table":{"TableName":"","Columns":[],"Rows":[]},"RenderingProperties":{"RenderingType":0,"Title":null,"Description":""}},{"Table":{"TableName":null,"Columns":[],"Rows":[]},"RenderingProperties":{"RenderingType":null,"Title":"title","Description":null}},{"Table":null,"RenderingProperties":null}],"detector":{"id":"id","name":"name","type":"type","description":null,"category":null,"analysisTypes":null}}}"""),
        ["DetectorDiagnoseEmptyDatasets"] = ("""{"Diagnoses":{"datasets":[],"detector":null}}""", """{"Diagnoses":{"datasets":[],"detector":null}}"""),
        ["DetectorDiagnoseNullDatasets"] = ("""{"Diagnoses":{"datasets":null,"detector":{"id":"id","name":"name","type":"type","description":null,"category":null,"analysisTypes":null}}}""", """{"Diagnoses":{"datasets":null,"detector":{"id":"id","name":"name","type":"type","description":null,"category":null,"analysisTypes":null}}}"""),
        ["DetectorDiagnoseNull"] = ("""{"Diagnoses":null}""", """{"Diagnoses":null}"""),
        ["WebappChangeState"] = ("""{"StateChangeStatus":"Started"}""", """{"StateChangeStatus":"Started"}"""),
        ["WebappChangeStateNull"] = ("""{"StateChangeStatus":null}""", """{"StateChangeStatus":null}"""),
        ["WebappGet"] = ("""{"Webapps":[{"name":"name","type":null,"location":"","kind":"kind","enabled":false,"state":"Stopped","resourceGroup":"rg","hostNames":[],"lastModifiedTimeUtc":null,"sku":null},{"name":null,"type":"type","location":"location","kind":null,"enabled":null,"state":null,"resourceGroup":null,"hostNames":null,"lastModifiedTimeUtc":"2026-01-02T03:04:05+00:00","sku":""}]}""", """{"Webapps":[{"name":"name","type":null,"location":"","kind":"kind","enabled":false,"state":"Stopped","resourceGroup":"rg","hostNames":[],"lastModifiedTimeUtc":null,"sku":null},{"name":null,"type":"type","location":"location","kind":null,"enabled":null,"state":null,"resourceGroup":null,"hostNames":null,"lastModifiedTimeUtc":"2026-01-02T03:04:05+00:00","sku":""}]}"""),
        ["WebappGetNull"] = ("""{"Webapps":null}""", """{"Webapps":null}"""),
    };

    public static TheoryData<string> FixtureNames => new(AppServiceJsonResultFixtures.All().Select(f => f.Name));

    [Theory]
    [MemberData(nameof(FixtureNames))]
    public void Results_PreservePreMigrationSerialization(string name)
    {
        var (typeInfo, result) = GetFixture(name);
        var expected = PreMigrationOutput[name];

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
