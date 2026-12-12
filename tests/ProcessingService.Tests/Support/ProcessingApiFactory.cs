using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ProcessingService.Tests.Support;

/// <summary>
/// Hosts the real Processing pipeline: the Wonrich.Api host with only this module. The host needs a connection string to start, but these
/// tests never need the database to answer: nothing listens on port 1, so the health check reports
/// the database unreachable at once.
/// </summary>
public sealed class ProcessingApiFactory : WebApplicationFactory<Program>
{
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=processing_tests;Username=tests";

    /// <summary>The shared authentication refuses to start without a signing key of at least 32 characters.</summary>
    private const string TestSigningKey = "processing-tests-signing-key-0123456789";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // The host with only this module: the other modules' controllers and services are not loaded.
        builder.UseSetting("Modules:Enabled", ProcessingModule.Name);
        builder.UseSetting("ConnectionStrings:Wonrich", UnreachableDatabase);
        builder.UseSetting("Auth:SigningKey", TestSigningKey);
    }
}
