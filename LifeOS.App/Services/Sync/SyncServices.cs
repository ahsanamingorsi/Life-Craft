using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using LifeOS.MVC.Data;
using LifeOS.MVC.Sync;

namespace LifeOS.App.Services.Sync
{
    internal static class SyncPayload
    {
        public static byte[] Pack(JsonObject snapshot)
        {
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                gz.Write(Encoding.UTF8.GetBytes(snapshot.ToJsonString()));
            return ms.ToArray();
        }

        public static JsonObject Unpack(byte[] data)
        {
            using var gz = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
            using var reader = new StreamReader(gz, Encoding.UTF8);
            return JsonNode.Parse(reader.ReadToEnd())!.AsObject();
        }
    }

    /// <summary>PC side: waits for the phone on the local network. Only runs when switched on in Settings.</summary>
    public sealed class SyncServer : IDisposable
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly AppUi _ui;
        private readonly SemaphoreSlim _one = new(1, 1);
        private TcpListener? _tcp;
        private UdpClient? _udp;
        private CancellationTokenSource? _cts;

        public SyncServer(IServiceScopeFactory scopes, AppUi ui) { _scopes = scopes; _ui = ui; }

        public bool IsRunning { get; private set; }
        public string? LastMessage { get; private set; }
        public DateTime? LastSyncAt { get; private set; }
        public event Action? Changed;

        public async Task<string> GetCodeAsync()
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var code = await SettingsStore.GetAsync(db, "sync.code", "");
            if (!SyncProtocol.IsValidCode(code))
            {
                code = SyncProtocol.NewCode();
                await SettingsStore.SetAsync(db, "sync.code", code);
            }
            return code;
        }

        /// <summary>A new code: every paired phone has to enter it again.</summary>
        public async Task<string> NewCodeAsync()
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var code = SyncProtocol.NewCode();
            await SettingsStore.SetAsync(db, "sync.code", code);
            return code;
        }

        public async Task StartIfEnabledAsync()
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (await SettingsStore.GetAsync(db, "sync.server", "0") == "1") await StartAsync();
        }

        public async Task StartAsync()
        {
            if (IsRunning) return;
            await GetCodeAsync();
            _cts = new CancellationTokenSource();
            try
            {
                _tcp = new TcpListener(IPAddress.Any, SyncProtocol.TcpPort);
                _tcp.Start();
                _udp = new UdpClient(new IPEndPoint(IPAddress.Any, SyncProtocol.DiscoveryPort)) { EnableBroadcast = true };
            }
            catch (Exception ex)
            {
                LastMessage = "Could not start sync: " + ex.Message;
                _tcp?.Stop(); _udp?.Dispose(); _tcp = null; _udp = null;
                Changed?.Invoke();
                return;
            }
            IsRunning = true;
            LastMessage = "Waiting for your phone…";
            var token = _cts.Token;
            _ = Task.Run(() => AcceptLoopAsync(token));
            _ = Task.Run(() => DiscoveryLoopAsync(token));
            Changed?.Invoke();
        }

        public void Stop()
        {
            _cts?.Cancel();
            _tcp?.Stop(); _udp?.Dispose();
            _tcp = null; _udp = null;
            IsRunning = false;
            Changed?.Invoke();
        }

        private async Task DiscoveryLoopAsync(CancellationToken ct)
        {
            try
            {
                var reply = Encoding.ASCII.GetBytes("LIFEOS-HERE");
                while (!ct.IsCancellationRequested)
                {
                    var res = await _udp!.ReceiveAsync(ct);
                    if (Encoding.ASCII.GetString(res.Buffer) == "LIFEOS-DISCOVER")
                        await _udp.SendAsync(reply, reply.Length, res.RemoteEndPoint);
                }
            }
            catch { }
        }

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var client = await _tcp!.AcceptTcpClientAsync(ct);
                    _ = Task.Run(() => HandleAsync(client, ct));
                }
            }
            catch { }
        }

        private async Task HandleAsync(TcpClient client, CancellationToken serverToken)
        {
            await _one.WaitAsync(serverToken);
            try
            {
                using (client)
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
                    cts.CancelAfter(TimeSpan.FromMinutes(3));
                    var ct = cts.Token;
                    using var stream = client.GetStream();

                    var chan = await SyncProtocol.ServerHandshakeAsync(stream, await GetCodeAsync(), ct);
                    var first = await chan.ReceiveAsync(ct);

                    // A one-byte first message: 'P' = "did anything change?", 'S' = full sync follows.
                    // (A longer first message is the older protocol: the snapshot itself.)
                    bool legacy = first.Length > 1;
                    if (!legacy && first[0] == (byte)'P')
                    {
                        using var pingScope = _scopes.CreateScope();
                        var fp = await SyncEngine.FingerprintAsync(pingScope.ServiceProvider.GetRequiredService<AppDbContext>());
                        await chan.SendAsync(Encoding.ASCII.GetBytes(fp), ct);
                        return; // quick check only: not a sync, so do not touch the status text
                    }
                    var theirs = SyncPayload.Unpack(legacy ? first : await chan.ReceiveAsync(ct));

                    SyncStats stats;
                    JsonObject mine;
                    string fingerprint;
                    using (var scope = _scopes.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        await SyncEngine.EnsureStampsAsync(db);
                        stats = await SyncEngine.MergeAsync(db, theirs);
                        mine = await SyncEngine.ExportAsync(db);
                        fingerprint = await SyncEngine.FingerprintAsync(db);
                    }
                    await chan.SendAsync(SyncPayload.Pack(mine), ct);
                    if (!legacy) await chan.SendAsync(Encoding.ASCII.GetBytes(fingerprint), ct);

                    LastSyncAt = DateTime.Now;
                    LastMessage = $"Phone synced at {LastSyncAt:HH:mm} ({stats})";
                    if (stats.Total > 0) _ui.NotifyDataChanged();
                    Changed?.Invoke();
                }
            }
            catch (Exception ex)
            {
                LastMessage = "A sync attempt failed: " + ex.Message;
                Changed?.Invoke();
            }
            finally { _one.Release(); }
        }

        public void Dispose() => Stop();
    }


    /// <summary>
    /// Phone side (works on PC too): keeps the data of this device and your PC in step, by itself.
    /// Every 15 seconds (and 2 seconds after any change here) it asks the PC "did anything change?" with a tiny message,
    /// and runs a full sync only when something did, on either side.
    /// </summary>
    public sealed class SyncClient : IDisposable
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly AppUi _ui;
        private readonly SemaphoreSlim _one = new(1, 1);
        private System.Threading.Timer? _timer, _debounce;
        private string? _lastLocalFp, _lastServerFp;
        private int _skip;

        public SyncClient(IServiceScopeFactory scopes, AppUi ui)
        {
            _scopes = scopes; _ui = ui;
            _ui.DataChanged += OnLocalChange;
        }

        public bool Busy { get; private set; }
        /// <summary>null = not known yet.</summary>
        public bool? PcReachable { get; private set; }
        public string? LastMessage { get; private set; }
        public DateTime? LastSyncAt { get; private set; }
        public event Action? Changed;

        public void StartAuto() =>
            _timer ??= new System.Threading.Timer(_ => _ = TickAsync(), null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15));

        private void OnLocalChange()
        {
            if (Busy) return;
            _skip = 0;
            _debounce?.Dispose();
            _debounce = new System.Threading.Timer(_ => _ = TickAsync(), null, TimeSpan.FromSeconds(2), Timeout.InfiniteTimeSpan);
        }

        public async Task<(string? Host, string? Code)> GetPeerAsync()
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var host = await SettingsStore.GetAsync(db, "sync.peer", "");
            var code = await SettingsStore.GetAsync(db, "sync.peerCode", "");
            return (host.Length == 0 ? null : host, code.Length == 0 ? null : code);
        }

        public async Task SavePeerAsync(string host, string code)
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await SettingsStore.SetAsync(db, "sync.peer", host.Trim());
            await SettingsStore.SetAsync(db, "sync.peerCode", SyncProtocol.NormalizeCode(code));
            _lastLocalFp = _lastServerFp = null; _skip = 0;
        }

        public async Task ForgetPeerAsync()
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await SettingsStore.SetAsync(db, "sync.peer", "");
            await SettingsStore.SetAsync(db, "sync.peerCode", "");
            PcReachable = null; _lastLocalFp = _lastServerFp = null;
            Changed?.Invoke();
        }

        // ── one connection to the PC ──────────────────────────────────────
        private sealed class Session : IDisposable
        {
            public TcpClient Tcp = null!;
            public NetworkStream Stream = null!;
            public SecureChannel Chan = null!;
            public void Dispose() { Stream?.Dispose(); Tcp?.Dispose(); }
        }

        private static async Task<Session> OpenAsync(string host, string code, int connectSeconds, CancellationToken ct)
        {
            // The address can be a list ("192.168.1.5:5198,10.0.0.7:5198", from the QR code): the first one that answers is used.
            var tcp = new TcpClient();
            bool connected = false;
            foreach (var candidate in host.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                connectCts.CancelAfter(TimeSpan.FromSeconds(connectSeconds));
                string address = candidate; int port = SyncProtocol.TcpPort; // "ip" or "ip:port"
                int colon = candidate.LastIndexOf(':');
                if (colon > 0 && candidate.Count(ch => ch == ':') == 1 && int.TryParse(candidate[(colon + 1)..], out var parsedPort))
                { address = candidate[..colon]; port = parsedPort; }
                try
                {
                    await tcp.ConnectAsync(address, port, connectCts.Token);
                    connected = true;
                    break;
                }
                catch (Exception e) when (e is OperationCanceledException or SocketException)
                {
                    tcp.Dispose();
                    tcp = new TcpClient();
                }
            }
            if (!connected) { tcp.Dispose(); throw new TimeoutException("PC not found. Is Life Craft open on the PC, and are you on the same Wi-Fi?"); }
            var session = new Session { Tcp = tcp, Stream = tcp.GetStream() };
            try { session.Chan = await SyncProtocol.ClientHandshakeAsync(session.Stream, code, ct); }
            catch { session.Dispose(); throw; }
            return session;
        }

        private async Task<string> LocalFingerprintAsync()
        {
            using var scope = _scopes.CreateScope();
            return await SyncEngine.FingerprintAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }

        // ── the automatic part ────────────────────────────────────────────
        private async Task TickAsync()
        {
            if (Busy) return;
            if (_skip > 0) { _skip--; return; }
            var (host, code) = await GetPeerAsync();
            if (host == null || code == null) return;
            try
            {
                bool need = await LocalFingerprintAsync() != _lastLocalFp;
                if (!need)
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                    using var session = await OpenAsync(host, code, 3, cts.Token);
                    await session.Chan.SendAsync(new[] { (byte)'P' }, cts.Token);
                    var serverFp = Encoding.ASCII.GetString(await session.Chan.ReceiveAsync(cts.Token));
                    SetReachable(true);
                    need = serverFp != _lastServerFp;
                }
                if (need)
                {
                    var result = await SyncNowAsync(silent: true);
                    if (!result.Ok) _skip = 2;
                }
            }
            catch (UnauthorizedAccessException ex) { LastMessage = ex.Message; SetReachable(true); _skip = 20; Changed?.Invoke(); }
            catch { SetReachable(false); _skip = 2; }
        }

        private void SetReachable(bool value)
        {
            if (PcReachable == value) return;
            PcReachable = value;
            Changed?.Invoke();
        }

        /// <summary>A full sync right now (the automatic part calls this too).</summary>
        public async Task<(bool Ok, string Message)> SyncNowAsync(bool silent = false)
        {
            var (host, code) = await GetPeerAsync();
            if (host == null || code == null) return (false, "No PC saved yet.");
            if (!await _one.WaitAsync(0)) return (false, "A sync is already running.");
            Busy = true; Changed?.Invoke();
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                var ct = cts.Token;
                using var session = await OpenAsync(host, code, 4, ct);
                var chan = session.Chan;

                JsonObject mine;
                using (var scope = _scopes.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    await SyncEngine.EnsureStampsAsync(db);
                    mine = await SyncEngine.ExportAsync(db);
                }
                await chan.SendAsync(new[] { (byte)'S' }, ct);
                await chan.SendAsync(SyncPayload.Pack(mine), ct);
                var theirs = SyncPayload.Unpack(await chan.ReceiveAsync(ct));
                string? serverFp = null;
                try { serverFp = Encoding.ASCII.GetString(await chan.ReceiveAsync(ct)); }
                catch (EndOfStreamException) { } // an older PC version does not send it

                SyncStats stats;
                using (var scope = _scopes.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    stats = await SyncEngine.MergeAsync(db, theirs);
                    _lastLocalFp = await SyncEngine.FingerprintAsync(db);
                }
                _lastServerFp = serverFp;

                SetReachable(true);
                LastSyncAt = DateTime.Now;
                LastMessage = $"Synced at {LastSyncAt:HH:mm} ({stats})";
                if (stats.Total > 0) _ui.NotifyDataChanged();
                return (true, LastMessage);
            }
            catch (Exception ex)
            {
                var msg = ex is UnauthorizedAccessException or TimeoutException ? ex.Message : "Sync failed: " + ex.Message;
                if (ex is TimeoutException or SocketException or IOException) SetReachable(false);
                if (!silent || LastMessage == null) LastMessage = msg;
                return (false, msg);
            }
            finally { Busy = false; _one.Release(); Changed?.Invoke(); }
        }

        public void Dispose()
        {
            _ui.DataChanged -= OnLocalChange;
            _timer?.Dispose(); _debounce?.Dispose();
        }
    }
}
