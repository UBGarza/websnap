using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace WebSnap.Tests;

/// Local web server that serves fixed pages and records the URLs requested.
public sealed class TestSite : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly ConcurrentQueue<string> _requests = new();

    public TestSite()
    {
        Port = GetFreePort();
        _listener.Prefixes.Add($"http://localhost:{Port}/");
        _listener.Start();
        _ = ServeAsync();
    }

    public int Port { get; }

    public IReadOnlyCollection<string> Requests => _requests;

    public string UrlFor(string pathAndQuery) => $"http://localhost:{Port}{pathAndQuery}";

    public void Dispose() => _listener.Close();

    public static int GetFreePort()
    {
        using var socket = new TcpListener(IPAddress.Loopback, 0);
        socket.Start();
        return ((IPEndPoint)socket.LocalEndpoint).Port;
    }

    private async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            try
            {
                var context = await _listener.GetContextAsync();
                _requests.Enqueue(context.Request.RawUrl!);
                var body = Encoding.UTF8.GetBytes(BodyFor(context.Request.Url!.AbsolutePath));
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.OutputStream.WriteAsync(body);
                context.Response.Close();
            }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException)
            {
                // The browser disconnected mid-response, or the test is finished.
            }
        }
    }

    private static string BodyFor(string path) => path switch
    {
        // Never reaches network idle.
        "/busy" => "<h1>Busy</h1><script>setInterval(() => fetch('/poll'), 50)</script>",
        "/consent" => "<button onclick=\"fetch('/accepted')\">Accept all</button>",
        _ => "<h1>Hello</h1>",
    };
}
