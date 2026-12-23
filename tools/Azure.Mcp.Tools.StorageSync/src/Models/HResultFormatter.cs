// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

namespace Azure.Mcp.Tools.StorageSync.Models;

/// <summary>
/// Formats HRESULT values the way Azure File Sync documents them, for example 0x80C83096.
/// </summary>
internal static class HResultFormatter
{
    public static string? ToHex(int? hresult) => hresult is int value ? $"0x{unchecked((uint)value):X8}" : null;
}
