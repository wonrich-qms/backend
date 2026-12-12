using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wonrich.Auth;
using Wonrich.Auth.Tokens;

namespace Wonrich.AuthService.Tests.Tokens;

/// <summary>
/// The signing key guard every module shares through AddWonrichAuthentication: start-up fails
/// rather than a module coming up with a key anyone could guess or brute-force.
/// </summary>
public class WonrichAuthenticationTests
{
    // HS256 needs a key of at least 32 bytes; these sit either side of that limit.
    private const string Key31Bytes = "0123456789abcdef0123456789abcde";
    private const string Key32Bytes = "0123456789abcdef0123456789abcdef";

    private static WonrichJwtOptions ResolveOptions(string? signingKey)
    {
        var values = new Dictionary<string, string?>();
        if (signingKey is not null)
        {
            values["Auth:SigningKey"] = signingKey;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddWonrichAuthentication(configuration);

        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<WonrichJwtOptions>>().Value;
    }

    [Theory]
    [InlineData(null)]          // not configured at all
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(Key31Bytes)]
    public void A_missing_blank_or_short_signing_key_is_refused(string? signingKey)
    {
        var ex = Assert.Throws<OptionsValidationException>(() => ResolveOptions(signingKey));

        Assert.Contains("Auth:SigningKey", ex.Message);
    }

    [Fact]
    public void A_32_byte_signing_key_is_accepted()
    {
        Assert.Equal(Key32Bytes, ResolveOptions(Key32Bytes).SigningKey);
    }
}
