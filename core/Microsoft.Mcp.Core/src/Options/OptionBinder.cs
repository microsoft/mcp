// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System.Collections.Concurrent;
using System.CommandLine;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Reflection;
using Microsoft.Mcp.Core.Commands;

namespace Microsoft.Mcp.Core.Options;

/// <summary>
/// Provides static methods for registering System.CommandLine options from TOptions POCOs
/// and binding ParseResult values back to TOptions instances.
/// </summary>
public static class OptionBinder
{
    private const DynamicallyAccessedMemberTypes OptionBindingMembers =
        DynamicallyAccessedMemberTypes.PublicProperties |
        DynamicallyAccessedMemberTypes.PublicParameterlessConstructor;

    private static readonly ConcurrentDictionary<(Type OptionsType, string? SelectDescriptionSuffix), OptionTypeHandler[]> s_optionTypeHandlers = new();

    /// <summary>
    /// Registers System.CommandLine options on a command based on the public properties of <typeparamref name="TOptions"/>.
    /// </summary>
    /// <param name="command">The command to register options on.</param>
    public static void RegisterOptions<[DynamicallyAccessedMembers(OptionBindingMembers)] TOptions>(Command command)
        where TOptions : class => RegisterOptions<TOptions>(command, null);

    internal static void RegisterOptions<[DynamicallyAccessedMembers(OptionBindingMembers)] TOptions>(Command command, string? selectDescriptionSuffix)
        where TOptions : class
    {
        var handlers = s_optionTypeHandlers.GetOrAdd((typeof(TOptions), selectDescriptionSuffix), _ => GetOptionTypeHandlers<TOptions>(selectDescriptionSuffix));
        foreach (var handler in handlers)
        {
            command.Options.Add(handler.Option);
        }
    }

    private static OptionTypeHandler[] GetOptionTypeHandlers<[DynamicallyAccessedMembers(OptionBindingMembers)] TOptions>(string? selectDescriptionSuffix) where TOptions : class
    {
        var descriptors = OptionDescriptor.FromType<TOptions>();
        return [.. descriptors.Select(d =>
        {
            var handler = new OptionTypeHandler(d);
            if (selectDescriptionSuffix is not null && d.TargetProperty.Name == nameof(ISelectOption.Select))
            {
                handler.Option.Description += $" {selectDescriptionSuffix}";
            }
            return handler;
        })];
    }

    /// <summary>
    /// Creates a new <typeparamref name="TOptions"/> instance and populates its properties
    /// from the parsed command-line values.
    /// </summary>
    /// <param name="parseResult">The parsed command-line values.</param>
    public static TOptions BindOptions<[DynamicallyAccessedMembers(OptionBindingMembers)] TOptions>(ParseResult parseResult)
        where TOptions : class => BindOptions<TOptions>(parseResult, null);

    internal static TOptions BindOptions<[DynamicallyAccessedMembers(OptionBindingMembers)] TOptions>(ParseResult parseResult, string? selectDescriptionSuffix)
        where TOptions : class
    {
        var instance = (TOptions)CreateInstance(typeof(TOptions));
        List<string> missingOptions = [];
        List<string> errors = [.. parseResult.Errors.Select(e => e.Message)];
        Dictionary<PropertyInfo, object>? parentInstances = null;
        var handlers = s_optionTypeHandlers.GetOrAdd((typeof(TOptions), selectDescriptionSuffix), _ => GetOptionTypeHandlers<TOptions>(selectDescriptionSuffix));

        foreach (var handler in handlers)
        {
            object? value;
            try
            {
                value = handler.Binder.Invoke(parseResult);
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException or OverflowException or ArgumentException)
            {
                errors.Add($"Invalid value for '{handler.Option.Name}': {ex.Message}");
                continue;
            }

            if (value is null)
            {
                if (handler.Option.Required)
                {
                    missingOptions.Add(handler.Option.Name);
                }
                continue;
            }

            if (handler.Descriptor.ParentProperty is not null)
            {
                parentInstances ??= [];
                if (!parentInstances.TryGetValue(handler.Descriptor.ParentProperty, out var parent))
                {
                    var parentType = handler.Descriptor.ParentType
                        ?? throw new InvalidOperationException("Nested option descriptor is missing its parent type.");
                    parent = CreateInstance(parentType);
                    parentInstances[handler.Descriptor.ParentProperty] = parent;
                }
                handler.Descriptor.TargetProperty.SetValue(parent, value);
            }
            else
            {
                handler.Descriptor.TargetProperty.SetValue(instance, value);
            }
        }

        // Set any nested parent objects that had at least one child value provided
        if (parentInstances is not null)
        {
            foreach (var (parentProp, parentObj) in parentInstances)
            {
                parentProp.SetValue(instance, parentObj);
            }
        }

        // The generic string validator skips optional options. Omission starts a new request,
        // but a supplied blank cursor must not silently restart paging.
        if (instance is ICursorOption { Cursor: { } cursor } && string.IsNullOrWhiteSpace(cursor))
        {
            errors.Add(ICursorOption.BlankCursorError);
        }

        if (missingOptions.Count > 0 || errors.Count > 0)
        {
            var messages = new List<string>();
            if (missingOptions.Count > 0)
            {
                messages.Add($"Missing Required options: {string.Join(", ", missingOptions)}");
            }
            if (errors.Count > 0)
            {
                messages.AddRange(errors);
            }

            throw new CommandValidationException(
                string.Join('\n', messages),
                HttpStatusCode.BadRequest,
                missingOptions: missingOptions);
        }

        return instance;
    }

    private static object CreateInstance(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] Type type)
    {
        return Activator.CreateInstance(type)
            ?? throw new InvalidOperationException($"Failed to create instance of nested options type '{type.Name}'. Ensure it has a public parameterless constructor.");
    }
}
