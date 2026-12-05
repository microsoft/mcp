// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Text.Json.Serialization;

namespace Azure.Mcp.Tools.Deploy.Options;

public class AppTopology
{
    public string? WorkspaceFolder { get; set; }

    public string? ProjectName { get; set; }

    public ServiceConfig[] Services { get; set; } = [];
}

public class ServiceConfig
{
    public string Name { get; set; } = "";

    public string Path { get; set; } = "";

    public string Language { get; set; } = "";

    public string Port { get; set; } = "";

    public string AzureComputeHost { get; set; } = "";

    public DependencyConfig[] Dependencies { get; set; } = [];

    public string[] Settings { get; set; } = [];

    public DockerSettings? DockerSettings { get; set; }
}

public class DockerSettings
{
    public string DockerFilePath { get; set; } = "";

    public string DockerContext { get; set; } = "";
}

public class DependencyConfig
{
    public string Name { get; set; } = "";

    public string ServiceType { get; set; } = "";

    public string ConnectionType { get; set; } = "";

    public string[] EnvironmentVariables { get; set; } = [];
}
