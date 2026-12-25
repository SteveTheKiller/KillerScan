using System.Net;
using KillerScan.Engine.SpeedTest;

/// <summary>
/// A speed test server whose certificate isn't trusted fails as a secure connection on every runtime, and one that
/// isn't there stays unreachable, so the app can tell its user which of the two it is.
/// </summary>
internal static class SpeedTestTlsTests
{
    internal static async Task Run()
    {
        using (var server = new HttpRedirectTests.Server(IPAddress.Loopback, _ => "", tls: true))
        {
            var kind = await FailureOf(new Uri("https://127.0.0.1:" + server.Port + "/"));
            Require(kind == SpeedTestFailureKind.TlsFailure, "An untrusted certificate is a failed secure connection; got " + kind + ".");
            Require(server.Requests == 0, "Nothing is asked of a server that isn't trusted.");
        }
        Console.WriteLine("ok - an untrusted certificate is a failed secure connection");

        int free;
        using (var gone = new HttpRedirectTests.Server(IPAddress.Loopback, _ => "")) free = gone.Port;
        var missing = await FailureOf(new Uri("https://127.0.0.1:" + free + "/"));
        Require(missing == SpeedTestFailureKind.EndpointUnavailable, "A server that isn't there is unreachable; got " + missing + ".");
        Console.WriteLine("ok - a server that isn't there is unreachable");
        Console.WriteLine("PASS: a speed test tells a bad certificate from a missing server.");
    }

    private static async Task<SpeedTestFailureKind> FailureOf(Uri endpoint)
    {
        try { await new SpeedTestEngine().RunAsync(new SpeedTestOptions { Endpoint = endpoint, RequestTimeout = TimeSpan.FromSeconds(10) }, null, CancellationToken.None); }
        catch (SpeedTestException failure) { return failure.Kind; }
        throw new InvalidOperationException("The speed test finished against " + endpoint + ".");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
