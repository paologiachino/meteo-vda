using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using MeteoVda.Web.Api;
using MeteoVda.Web.Collector;
using MeteoVda.Web.Data;
using MeteoVda.Web.Events;
using MeteoVda.Web.Source;
using Npgsql;

namespace MeteoVda.Web;

/// <summary>The two commands of the container: "migrate", which applies the migrations and exits, and the service.</summary>
public static class Service
{
    /// <summary>For the whole service: behind a proxy every client has the same address.</summary>
    private const int RequestsPerMinute = 600;

    private const string Limited = "limited";

    /// <summary>The exit code: 0 when done, 1 when something stopped it.</summary>
    public static async Task<int> RunAsync(string[] args, Settings settings, TextWriter output)
    {
        try
        {
            switch (args)
            {
                case ["migrate"]:
                    await using (var database = settings.OpenDatabaseToMigrate())
                    {
                        var applied = await new Migrator(database, Migrator.Embedded).ApplyAsync(CancellationToken.None);
                        await output.WriteLineAsync($"Migrations applied: {applied}.");
                    }
                    return 0;

                // Anything else that is not an option would start the service where a one-off step was meant
                case [var command, ..] when !command.StartsWith('-'):
                    await output.WriteLineAsync($"Unknown command \"{command}\": use \"migrate\", or nothing to start the service.");
                    return 1;

                default:
                    await using (var app = Create(args, settings))
                    {
                        await app.RunAsync();
                    }
                    return 0;
            }
        }
        catch (InvalidSettingException e)
        {
            await output.WriteLineAsync(e.Message);
            return 1;
        }
        catch (Exception e) when (e is NpgsqlException or SocketException or TimeoutException)
        {
            await output.WriteLineAsync($"The migrations stopped: {e.Message}");
            return 1;
        }
    }

    /// <param name="configure">For the tests: a clock or a log of their own.</param>
    public static WebApplication Create(string[] args, Settings settings, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        var database = settings.OpenDatabase();
        // Through a function, so the container disposes of it at the end
        builder.Services.AddSingleton(_ => database);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<Archive>();
        builder.Services.AddSingleton<ArchiveQueries>();
        builder.Services.AddSingleton<ArchiveContents>();
        builder.Services.AddSingleton<EventArchive>();
        builder.Services.AddSingleton<EventCalculation>();
        builder.Services.AddHostedService<EventCalculationAtStart>();
        builder.Services.AddProblemDetails();
        builder.Services.AddOpenApi();
        builder.Services.AddRateLimiter(limits =>
        {
            limits.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limits.AddPolicy(Limited, _ => RateLimitPartition.GetFixedWindowLimiter("", _ =>
                new FixedWindowRateLimiterOptions { PermitLimit = RequestsPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });
        if (settings.Collect)
        {
            builder.Services.AddSingleton(services => new SourceClient(settings.Source, services.GetRequiredService<TimeProvider>()));
            builder.Services.AddSingleton<Collection>();
            builder.Services.AddSingleton<CollectionPlan>();
            builder.Services.AddHostedService<CollectorService>();
        }
        builder.Services.ConfigureHttpJsonOptions(o =>
        {
            o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
            // Or the description would say that every number can be a string
            o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        });

        configure?.Invoke(builder);
        var app = builder.Build();
        // A failure is a problem without its reason, which stays in the logs
        app.UseExceptionHandler();
        app.UsePages();
        app.UseRateLimiter();
        var api = app.MapGroup("/api/v1");
        api.MapHealth();
        var limited = api.MapGroup("").RequireRateLimiting(Limited)
            .WithMetadata(new ProducesResponseTypeMetadata(StatusCodes.Status429TooManyRequests, typeof(void)));
        limited.MapStations();
        limited.MapCollection();
        limited.MapArchive();
        limited.MapWebcams();
        limited.MapConditions();
        limited.MapEvents();
        limited.MapThresholds();
        limited.MapOpenApi("/openapi.json");
        return app;
    }
}
