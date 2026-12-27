using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FocusRocket.Core;

namespace FocusRocket.App.Platform;

/// <summary>A Chrome window as the extension sees it. Sizes are in points, not pixels.</summary>
public sealed record ChromeWindow(int Peer, long Id, int X, int Y, int Width, int Height, long TabId, TabInfo Tab)
{
    /// <summary>The other tab of a split view: both are on the screen.</summary>
    public IReadOnlyList<(long Id, TabInfo Tab)> Beside { get; init; } = [];
    public bool Minimised { get; init; }
}

/// <summary>What Chrome is showing now. Pip is the tab of a picture-in-picture window, Sounding are tabs that play sound.</summary>
public sealed record ChromeScreen(bool Connected, IReadOnlyList<ChromeWindow> Windows, TabInfo? Pip, IReadOnlyList<TabInfo> Sounding)
{
    public static readonly ChromeScreen Off = new(false, [], null, []);
}

/// <summary>
/// Listens on 127.0.0.1 and accepts only our own extension. Everything it hears is handed over
/// to one queue (<paramref name="post"/>), so the rest of the program never meets two events at once.
/// </summary>
public sealed class ChromeLink(Action<Action> post) : IDisposable
{
    public const string ExtensionId = "jlgndekpkglekgonelmhbmnpcondmijo";
    static readonly TimeSpan Silence = TimeSpan.FromSeconds(10), ChannelWait = TimeSpan.FromSeconds(10);

    sealed class Peer(int number, WebSocket socket)
    {
        public readonly int Number = number;
        public readonly WebSocket Socket = socket;
        public readonly SemaphoreSlim Sending = new(1);
        public TimeSpan Heard;
        public string Version = "";
        public List<(ChromeWindow Window, string Url, string Title, List<(long Id, string Url, string Title)> Beside)> Windows = [];
        public (string Url, string Title)? Pip;
        public List<(string Url, string Title)> Sounding = [];
    }

    readonly record struct Channel(ChannelState State, string Id, string Handle, TimeSpan Asked);

    readonly CancellationTokenSource _stop = new();
    readonly List<Peer> _peers = [];
    readonly Dictionary<string, Channel> _channels = [];
    TcpListener? _listener;
    int _numbers;
    bool _watching, _renewed;

    /// <summary>The version that came with the program. An older extension is asked, once, to load its files again.</summary>
    public string Version { get; init; } = "";
    /// <summary>The files of the extension have just been replaced, even if the version is the same.</summary>
    public bool NewFiles { get; init; }
    public Action<string>? Trace { get; init; }
    /// <summary>Time since the start of the laptop: unlike the clock of Windows, nobody can move it.</summary>
    public Func<TimeSpan> Clock { get; init; } = () => TimeSpan.FromMilliseconds(Environment.TickCount64);
    /// <summary>The extension knows three ports in case some are taken by another program.</summary>
    public int FirstPort { get; init; } = 47811;

    public int Port { get; private set; }
    /// <summary>The last allowed tab of a window is closed: the window has to be minimised instead.</summary>
    public event Action<int, long>? TabGone;
    public event Action? Changed;

    public bool Start()
    {
        for (int port = FirstPort; port < FirstPort + 3; port++)
        {
            try { _listener = new TcpListener(IPAddress.Loopback, port); _listener.Start(); Port = port; _ = Accept(); return true; }
            catch (SocketException) { _listener = null; }
        }
        return false;
    }

    async Task Accept()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener!.AcceptTcpClientAsync(_stop.Token); } catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or SocketException) { return; }
            _ = Serve(client);
        }
    }

    async Task Serve(TcpClient client)
    {
        using (client)
        {
            Peer? peer = null;
            try
            {
                client.NoDelay = true;
                var stream = client.GetStream();
                if (!await Handshake(stream)) return;
                using var socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true, KeepAliveInterval = TimeSpan.FromSeconds(20) });
                peer = new Peer(Interlocked.Increment(ref _numbers), socket) { Heard = Clock() };
                var p = peer;
                post(() => { _peers.Add(p); if (_watching) Send(p, new { type = "watch", on = true }); Changed?.Invoke(); });
                var buffer = new byte[16 * 1024];
                var whole = new MemoryStream();
                while (socket.State == WebSocketState.Open)
                {
                    var r = await socket.ReceiveAsync(buffer, _stop.Token);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    whole.Write(buffer, 0, r.Count);
                    if (whole.Length > 4_000_000) break;
                    if (!r.EndOfMessage) continue;
                    var message = JsonDocument.Parse(whole.ToArray());
                    whole.SetLength(0);
                    post(() => { using (message) Hear(p, message.RootElement); });
                }
            }
            catch (Exception e) when (e is IOException or WebSocketException or OperationCanceledException or JsonException or SocketException or ObjectDisposedException) { }
            finally { if (peer is { } gone) post(() => { _peers.Remove(gone); Changed?.Invoke(); }); }
        }
    }

    // Web pages can also try 127.0.0.1, so anything but our extension is turned away
    async Task<bool> Handshake(NetworkStream stream)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        var head = new StringBuilder();
        var one = new byte[1];
        while (head.Length < 8192 && !(head.Length >= 4 && head[^1] == '\n' && head[^2] == '\r' && head[^3] == '\n'))
        {
            if (await stream.ReadAsync(one, limit.Token) == 0) return false;
            head.Append((char)one[0]);
        }
        string[] lines = head.ToString().Split("\r\n");
        string Header(string name) => lines.FirstOrDefault(l => l.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase))?[(name.Length + 1)..].Trim() ?? "";
        string key = Header("Sec-WebSocket-Key");
        if (!lines[0].StartsWith("GET /chrome ", StringComparison.Ordinal) || key.Length == 0 || Header("Origin") != "chrome-extension://" + ExtensionId)
        {
            await stream.WriteAsync("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), limit.Token);
            return false;
        }
        string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n"), limit.Token);
        return true;
    }

    // A message that makes no sense is passed over: it must not stop a flight
    void Hear(Peer p, JsonElement m) { try { Understand(p, m); } catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException) { } }

    void Understand(Peer p, JsonElement m)
    {
        p.Heard = Clock();
        Trace?.Invoke($"peer {p.Number}: {m.GetRawText()}");
        static string Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        static long Number(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? (long)v.GetDouble() : 0;
        switch (Text(m, "type"))
        {
            case "hello":
                p.Version = Text(m, "version");
                if ((NewFiles || Version.Length > 0 && p.Version != Version) && !_watching && !_renewed) { _renewed = true; Send(p, new { type = "reload" }); }
                break;
            case "windows":
                p.Windows = [.. m.GetProperty("windows").EnumerateArray().Select(w => (new ChromeWindow(p.Number, Number(w, "id"), (int)Number(w, "x"), (int)Number(w, "y"), (int)Number(w, "w"), (int)Number(w, "h"), Number(w, "tab"), new TabInfo("", "")) { Minimised = Text(w, "state") == "minimized" }, Text(w, "url"), Text(w, "title"),
                    w.TryGetProperty("beside", out var b) ? b.EnumerateArray().Select(t => (Number(t, "tab"), Text(t, "url"), Text(t, "title"))).ToList() : []))];
                p.Sounding = m.TryGetProperty("sound", out var s) ? [.. s.EnumerateArray().Select(t => (Text(t, "url"), Text(t, "title")))] : [];
                p.Pip = m.TryGetProperty("pip", out var pip) && pip.ValueKind == JsonValueKind.Object ? (Text(pip, "url"), Text(pip, "title")) : null;
                break;
            case "channel":
                string id = Text(m, "id"), handle = Text(m, "handle"), video = Text(m, "video");
                bool done = m.TryGetProperty("done", out var d) && d.GetBoolean();
                _channels[video] = new(!done ? ChannelState.Pending : id.Length + handle.Length > 0 ? ChannelState.Known : ChannelState.Failed, id, handle, _channels.TryGetValue(video, out var before) ? before.Asked : Clock());
                break;
            case "gone": TabGone?.Invoke(p.Number, Number(m, "window")); return;
            default: return;
        }
        Changed?.Invoke();
    }

    public bool Connected => _peers.Exists(Alive);
    bool Alive(Peer p) => Clock() - p.Heard < Silence;

    public ChromeScreen Screen()
    {
        var alive = _peers.Where(Alive).ToList();
        if (alive.Count == 0) return ChromeScreen.Off;
        return new(true, [.. alive.SelectMany(p => p.Windows.Select(w => w.Window with { Tab = Tab(w.Url, w.Title), Beside = [.. w.Beside.Select(b => (b.Id, Tab(b.Url, b.Title)))] }))],
            alive.Select(p => p.Pip).FirstOrDefault(p => p is not null) is { } pip ? Tab(pip.Url, pip.Title) : null,
            [.. alive.SelectMany(p => p.Sounding).Select(s => Tab(s.Url, s.Title))]);
    }

    TabInfo Tab(string url, string title)
    {
        var yt = YouTubePage.From(WebAddress.Parse(url));
        if (yt.Place != YouTubePlace.Video) return new(url, title);
        if (!_channels.TryGetValue(yt.Id, out var c)) _channels[yt.Id] = c = new(ChannelState.Pending, "", "", Clock());
        var state = c.State == ChannelState.Pending && Clock() - c.Asked > ChannelWait ? ChannelState.Failed : c.State;
        return new(url, title, state, c.Id, c.Handle);
    }

    /// <summary>Outside a flight the extension sends no addresses at all.</summary>
    public void Watch(bool on)
    {
        _watching = on;
        foreach (var p in _peers) { Send(p, new { type = "watch", on }); if (!on) { p.Windows = []; p.Pip = null; p.Sounding = []; } }
        if (!on) _channels.Clear();
    }

    /// <summary>Asks for a fresh report: Chrome may have opened a window without an event about it.</summary>
    public void Ask() { if (_watching) foreach (var p in _peers) Send(p, new { type = "watch", on = true }); }

    public void ShowTab(ChromeWindow w, long tab) { if (_peers.Find(p => p.Number == w.Peer) is { } p) Send(p, new { type = "show", window = w.Id, tab }); }

    static async void Send(Peer p, object message)
    {
        await p.Sending.WaitAsync();
        try { if (p.Socket.State == WebSocketState.Open) await p.Socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message), WebSocketMessageType.Text, true, CancellationToken.None); }
        catch (Exception e) when (e is IOException or WebSocketException or ObjectDisposedException or InvalidOperationException) { }
        finally { p.Sending.Release(); }
    }

    public void Dispose() { _stop.Cancel(); _listener?.Stop(); }
}
