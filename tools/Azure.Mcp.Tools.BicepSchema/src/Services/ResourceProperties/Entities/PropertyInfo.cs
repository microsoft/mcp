// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Diagnostics;
using System.Text.Json.Serialization;
using Azure.Bicep.Types.Concrete;
using Azure.Mcp.Tools.BicepSchema.Services.Support;

namespace Azure.Mcp.Tools.BicepSchema.Services.ResourceProperties.Entities;

// Information about an object or resource property
public record PropertyInfo
{
    public PropertyInfo(string name, string type, string? description, string? flags, string? modifiers)
    {
        Name = name;
        Type = type;
        Description = description;
        Flags = flags;
        Modifiers = modifiers;
    }

    public string Name { get; init; }

    public string Type { get; init; }

    private string? _description;
    public string? Description
    {
        get => _description.NullIfEmptyOrWhitespace();
        init => _description = value.NullIfEmptyOrWhitespace();
    }

    private string? _flags;
    public string? Flags
    {
        get
        {
            Debug.Assert(_flags?.EqualsOrdinalInsensitively(nameof(ObjectTypePropertyFlags.None)) != true);
            return _flags;
        }
        init
        {
            _flags = value?.EqualsOrdinalInsensitively(nameof(ObjectTypePropertyFlags.None)) == true
                ? null
                : value.NullIfEmptyOrWhitespace();
        }
    }

    private string? _modifiers;
    public string? Modifiers
    {
        get => _modifiers.NullIfEmptyOrWhitespace();
        init => _modifiers = value.NullIfEmptyOrWhitespace();
    }
}
