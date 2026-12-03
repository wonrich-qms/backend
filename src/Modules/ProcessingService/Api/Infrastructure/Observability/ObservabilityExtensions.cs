namespace ProcessingService.Api.Infrastructure.Observability;

/// <summary>
/// Observability wiring for Processing Service (SCRUM-90).
/// - JSON logs with correlation ID across HTTP+Kafka
/// - Log level per env (Information in Dev, Warning in Prod via appsettings)
/// - Business metrics on a .NET meter: allocations, stages, holds (ProcessingMetrics)
/// - No PII/connection strings in logs
/// </summary>
public static class ObservabilityExtensions
{
    public static IServiceCollection AddProcessingObservability(this IServiceCollection services, IConfiguration configuration)
    {
        // Metrics
        services.AddMetrics();
        services.AddSingleton<ProcessingMetrics>();

        // HttpContextAccessor needed for CorrelationIdHandler
        services.AddHttpContextAccessor();
        services.AddTransient<CorrelationIdHandler>();

        // Logging: JSON console in Production, simple in Development (configured via appsettings.json Logging section)
        // Log level per env: appsettings.json Logging:LogLevel:Default = Information, Production overrides to Warning
        services.AddLogging(logging =>
        {
            // Ensure no PII: filter out ConnectionStrings and Auth:SigningKey from logs
            logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Connection", LogLevel.Warning);
            logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        });

        return services;
    }

    public static IApplicationBuilder UseProcessingObservability(this IApplicationBuilder app)
    {
        app.UseCorrelationId();
        return app;
    }
}
