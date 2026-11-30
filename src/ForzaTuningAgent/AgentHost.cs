using System.Net;
using ForzaTuningAgent.Telemetry;

namespace ForzaTuningAgent;

/// <summary>Wires the agent together. Everything listens on 127.0.0.1 only.</summary>
public static class AgentHost
{
    private static readonly TimeSpan WatchdogInterval = TimeSpan.FromMilliseconds(250);

    public static WebApplication Build(AgentOptions options, Action<ILoggingBuilder>? configureLogging = null)
    {
        // Empty builder: no configuration files, environment variables or command line are read
        // by the web host, so nothing outside AgentOptions can change what the agent listens on.
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Listen(IPAddress.Loopback, options.WebSocketPort);
        });
        configureLogging?.Invoke(builder.Logging);

        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<TelemetryHub>();
        builder.Services.AddSingleton(new OriginValidator(options.AllowedOrigins));
        builder.Services.AddSingleton<Func<string?>>(_ => () => null);
        builder.Services.AddSingleton<WebSocketEndpoint>();
        builder.Services.AddSingleton<UdpListener>();
        builder.Services.AddHostedService(services => services.GetRequiredService<UdpListener>());
        builder.Services.AddHostedService<ReceivingWatchdog>();

        var app = builder.Build();
        app.UseWebSockets();
        app.Run(context => context.RequestServices.GetRequiredService<WebSocketEndpoint>().HandleAsync(context));
        return app;
    }

    private sealed class ReceivingWatchdog(TelemetryHub hub, TimeProvider time) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(WatchdogInterval, time);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                hub.CheckReceivingTimeout();
            }
        }
    }
}
