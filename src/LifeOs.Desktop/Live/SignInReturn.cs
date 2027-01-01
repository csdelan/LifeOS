using System.Net;
using System.Net.Sockets;
using System.Text;

namespace LifeOs.Desktop.Live;

/// <summary>
/// Waits on this computer for the browser to come back from Google with the sign-in's code.
/// </summary>
internal static class SignInReturn
{
    /// <summary>
    /// The address Supabase already allows for the web's dev server (deploy.md, "Redirect URLs"), so
    /// signing in here needs no setup. It can't run at the same moment as that server.
    /// </summary>
    public const string Address = "http://localhost:5173";

    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(3);

    /// <summary>Opens the sign-in page with <paramref name="open"/> and answers the code it comes back with.</summary>
    public static async Task<string> WaitAsync(Uri start, Action<Uri> open, CancellationToken cancellationToken, int port = 5173)
    {
        using CancellationTokenSource patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        patience.CancelAfter(Patience);

        // A browser tries localhost as IPv6 first on some computers and IPv4 first on others.
        List<TcpListener> listeners = [];
        try
        {
            try
            {
                foreach (IPAddress address in Socket.OSSupportsIPv6 ? new[] { IPAddress.Loopback, IPAddress.IPv6Loopback } : [IPAddress.Loopback])
                {
                    TcpListener listener = new(address, port);
                    listener.Start();
                    listeners.Add(listener);
                }
            }
            catch (SocketException ex)
            {
                throw new LifeOsException($"Something else is using port {port}, such as the web dev server. Close it and sign in again.", ex);
            }

            TaskCompletionSource<string> code = new(TaskCreationOptions.RunContinuationsAsynchronously);
            foreach (TcpListener listener in listeners)
            {
                _ = AcceptAsync(listener, code, patience.Token);
            }

            open(start);
            return await code.Task.WaitAsync(patience.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new LifeOsException("The browser never came back from the sign-in. Try again.", ex);
        }
        finally
        {
            listeners.ForEach(l => l.Stop());
        }
    }

    private static async Task AcceptAsync(TcpListener listener, TaskCompletionSource<string> code, CancellationToken cancellationToken)
    {
        try
        {
            while (!code.Task.IsCompleted)
            {
                // Each on its own: a browser opens spare connections and sends nothing on them.
                _ = AnswerAsync(await listener.AcceptTcpClientAsync(cancellationToken), code, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // The wait is over.
        }
    }

    private static async Task AnswerAsync(TcpClient client, TaskCompletionSource<string> code, CancellationToken cancellationToken)
    {
        using (client)
        {
            try
            {
                NetworkStream stream = client.GetStream();
                byte[] buffer = new byte[8192];
                int read = await stream.ReadAsync(buffer, cancellationToken);
                string[] line = Encoding.ASCII.GetString(buffer, 0, read).Split("\r\n")[0].Split(' ');
                string target = line is ["GET", _, _] ? line[1] : "";
                string? got = Query(target, "code");
                string? refused = Query(target, "error_description") ?? Query(target, "error");

                string page = got is not null ? "You can close this tab and go back to LifeOS."
                    : refused is not null ? "The sign-in was refused. Go back to LifeOS and try again."
                    : "";
                byte[] body = Encoding.UTF8.GetBytes(
                    $"<!doctype html><html lang=\"en\"><title>LifeOS</title><body style=\"font:18px system-ui;padding:3rem\">{page}</body></html>");
                string head = $"HTTP/1.1 {(page.Length > 0 ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\n"
                    + $"Content-Length: {body.Length}\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), cancellationToken);
                await stream.WriteAsync(body, cancellationToken);
                await stream.FlushAsync(cancellationToken);

                if (got is not null)
                {
                    code.TrySetResult(got);
                }
                else if (refused is not null)
                {
                    code.TrySetException(new LifeOsException($"The sign-in was refused: {refused}"));
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException or System.IO.IOException or SocketException or ObjectDisposedException)
            {
                // That connection went away; the sign-in's own may still come.
            }
        }
    }

    private static string? Query(string target, string key)
    {
        int at = target.IndexOf('?', StringComparison.Ordinal);
        return at < 0
            ? null
            : target[(at + 1)..].Split('&')
                .Select(p => p.Split('=', 2))
                .Where(p => p.Length == 2 && p[0] == key && p[1].Length > 0)
                .Select(p => Uri.UnescapeDataString(p[1].Replace('+', ' ')))
                .FirstOrDefault();
    }
}
