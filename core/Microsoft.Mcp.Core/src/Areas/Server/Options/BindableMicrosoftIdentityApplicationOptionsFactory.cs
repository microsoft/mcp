// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Abstractions;

namespace Microsoft.Mcp.Core.Areas.Server.Options;

/// <summary>
/// Creates <see cref="BindableMicrosoftIdentityApplicationOptions"/> for the JWT bearer scheme, so its
/// <c>AzureAd</c> configuration can be bound by the configuration binding source generator.
/// </summary>
internal sealed class BindableMicrosoftIdentityApplicationOptionsFactory(
    IEnumerable<IConfigureOptions<MicrosoftIdentityApplicationOptions>> setups,
    IEnumerable<IPostConfigureOptions<MicrosoftIdentityApplicationOptions>> postConfigures,
    IEnumerable<IValidateOptions<MicrosoftIdentityApplicationOptions>> validations)
    : OptionsFactory<MicrosoftIdentityApplicationOptions>(setups, postConfigures, validations)
{
    protected override MicrosoftIdentityApplicationOptions CreateInstance(string name) =>
        name == JwtBearerDefaults.AuthenticationScheme
            ? new BindableMicrosoftIdentityApplicationOptions()
            : base.CreateInstance(name);
}
