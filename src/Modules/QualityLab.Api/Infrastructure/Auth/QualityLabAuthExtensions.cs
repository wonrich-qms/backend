namespace QualityLab.Api.Infrastructure.Auth;

/// <summary>
/// CORS for Quality Lab. Tokens are validated by the shared Wonrich setup
/// (AddWonrichAuthentication), and every endpoint names its roles in [Authorize(Roles = ...)].
/// </summary>
public static class QualityLabAuthExtensions
{
    public static IServiceCollection AddQualityLabCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
                      ?? ["http://localhost:5173", "http://127.0.0.1:5173"];

        services.AddCors(options =>
        {
            options.AddPolicy("QualityLabCors", policy =>
            {
                policy.WithOrigins(origins)
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials()
                      // SCRUM-25: the CSV export's file name (filters + date) lives in this header
                      .WithExposedHeaders("Content-Disposition");
            });
        });

        return services;
    }

    public static IApplicationBuilder UseQualityLabCors(this IApplicationBuilder app)
    {
        return app.UseCors("QualityLabCors");
    }
}
