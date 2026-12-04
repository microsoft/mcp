// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using VallyEvaluator.Hillclimb;
using Xunit;

namespace VallyEvaluator.Tests.Hillclimb;

public sealed class PacketSanitizerTests
{
    [Theory]
    [InlineData("subscription 00000000-1111-2222-3333-444444444444 missing", "subscription <redacted-id> missing")]
    [InlineData("Authorization: Bearer abc.def-ghi", "Authorization: Bearer <redacted-token>")]
    [InlineData("contact user@contoso.com", "contact <redacted-email>")]
    [InlineData("AccountKey=abcdef123456;", "AccountKey=<redacted-secret>;")]
    [InlineData("token eyJhbGciOiJIUzI1.eyJzdWIiOiIxMjM0.SflKxwRJSMeKKF2QT4", "token <redacted-token>")]
    [InlineData("status 401 Unauthorized", "status 401 Unauthorized")]
    public void Sanitize_RedactsSecretsAndIdentifiers(string input, string expected)
    {
        Assert.Equal(expected, PacketSanitizer.Sanitize(input));
    }
}
