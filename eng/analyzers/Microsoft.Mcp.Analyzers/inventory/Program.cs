// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Build.Locator;

if (args.Length < 2 || args.Length > 3 || (args.Length == 3 && args[2] != "--fix"))
{
    Console.Error.WriteLine("Usage: inventory <repository-root> <report-path> [--fix]");
    return 1;
}

MSBuildLocator.RegisterDefaults();
return await Inventory.RunAsync(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), args.Length == 3 ? args[2] : null);
