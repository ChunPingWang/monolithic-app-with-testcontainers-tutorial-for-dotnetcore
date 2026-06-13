using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace TestInfrastructure.Docker;

public static class DockerProbe
{
    private static readonly Lazy<bool> _available = new(Probe);
    public static bool IsAvailable => _available.Value;

    public const string SkipReason =
        "Container integration tests are opt-in. Set DOCKER_INTEGRATION_TESTS=1 (and ensure Docker/Podman + network access) to run them.";

    private static bool Probe()
    {
        // Container tests are opt-in (they need a working Docker/Podman + network to pull ryuk).
        // Set DOCKER_INTEGRATION_TESTS=1 to enable them locally or in CI.
        var optIn = Environment.GetEnvironmentVariable("DOCKER_INTEGRATION_TESTS");
        if (optIn is not "1" and not "true" and not "TRUE")
            return false;

        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return ProbeWindowsPipe();
            return ProbeUnixSocket();
        }
        catch
        {
            return false;
        }
    }

    private static bool ProbeUnixSocket()
    {
        var sockets = new[]
        {
            "/var/run/docker.sock",
            Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", ".colima/default/docker.sock"),
            Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", ".docker/run/docker.sock"),
        };

        foreach (var path in sockets)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                try
                {
                    using var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                    s.Connect(new UnixDomainSocketEndPoint(path));
                    return true;
                }
                catch { }
            }
        }
        return false;
    }

    private static bool ProbeWindowsPipe()
    {
        try
        {
            using var pipe = new System.IO.Pipes.NamedPipeClientStream(
                ".", "docker_engine", System.IO.Pipes.PipeDirection.InOut);
            pipe.Connect(500);
            return pipe.IsConnected;
        }
        catch { return false; }
    }
}
