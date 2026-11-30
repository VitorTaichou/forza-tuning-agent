using System.Net.Sockets;
using ForzaTuningAgent;

// Exit codes: 0 stopped normally, 1 could not start, 2 invalid configuration.
const int CouldNotStart = 1;
const int InvalidConfiguration = 2;

if (args.Contains("--version"))
{
    Console.WriteLine(AgentInfo.Version);
    return 0;
}

// On Windows the agent runs with no console window; the log file is the only place to look.
using var fileLog = OperatingSystem.IsWindows()
    ? new FileLoggerProvider(Path.Combine(AppContext.BaseDirectory, FileLoggerProvider.FileName))
    : null;

void ConfigureLogging(ILoggingBuilder logging)
{
    logging.SetMinimumLevel(LogLevel.Information);
    logging.AddFilter("Microsoft", LogLevel.Warning);
    logging.AddSimpleConsole(console =>
    {
        console.SingleLine = true;
        console.TimestampFormat = "HH:mm:ss ";
    });
    if (fileLog is not null)
    {
        logging.AddProvider(fileLog);
    }
}

using var startupLogging = LoggerFactory.Create(ConfigureLogging);
var log = startupLogging.CreateLogger("ForzaTuningAgent");

AgentOptions options;
try
{
    options = AgentOptions.Load(args, AppContext.BaseDirectory);
}
catch (AgentConfigException error)
{
    log.LogError("Invalid configuration. {Reason}", error.Message);
    return InvalidConfiguration;
}

log.LogInformation("Forza Tuning Agent {Version}.", AgentInfo.Version);
log.LogInformation("Sites allowed to connect: {Origins}.", string.Join(", ", options.AllowedOrigins));

var app = AgentHost.Build(options, ConfigureLogging);
try
{
    await app.StartAsync();
}
catch (Exception error) when (error is IOException or SocketException)
{
    log.LogError(
        "Could not open udp://127.0.0.1:{UdpPort} and ws://127.0.0.1:{WebSocketPort}. Is the agent already running? {Reason}",
        options.UdpPort,
        options.WebSocketPort,
        error.Message);
    await app.DisposeAsync();
    return CouldNotStart;
}

log.LogInformation("Serving the site on ws://127.0.0.1:{Port}.", options.WebSocketPort);
await app.WaitForShutdownAsync();
await app.DisposeAsync();
return 0;
