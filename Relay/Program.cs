using Together.Net;
using Together.Relay;

// Settings come from command-line flags or environment variables:
//   --port 7777            TOGETHER_PORT
//   --key  <shared secret> TOGETHER_KEY      (required; players enter the same key in the game)
//   --max-rooms 64         TOGETHER_MAX_ROOMS
string? Arg(string flag, string env)
{
    var i = Array.IndexOf(args, flag);
    if (i >= 0 && i + 1 < args.Length) return args[i + 1];
    return Environment.GetEnvironmentVariable(env);
}

if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine("together-relay --key <shared secret> [--port 7777] [--max-rooms 64]");
    return 0;
}

if (args.Contains("--selftest")) return SelfTest.Run();

var key = Arg("--key", "TOGETHER_KEY");
if (string.IsNullOrWhiteSpace(key))
{
    Console.Error.WriteLine("A relay key is required: pass --key <secret> or set TOGETHER_KEY.");
    return 2;
}

int port = int.TryParse(Arg("--port", "TOGETHER_PORT"), out var p) ? p : RelayProtocol.DefaultPort;
int maxRooms = int.TryParse(Arg("--max-rooms", "TOGETHER_MAX_ROOMS"), out var m) ? m : 64;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
AppDomain.CurrentDomain.ProcessExit += (_, _) => cts.Cancel();

var server = new RelayServer(key, port, maxRooms);
if (!server.Start())
{
    Console.Error.WriteLine($"Could not open UDP port {port}.");
    return 1;
}

Log.Info($"Together relay listening on UDP {port} (protocol {RelayProtocol.Version}, up to {maxRooms} rooms).");
server.Run(cts.Token);
Log.Info("Relay stopped.");
return 0;
