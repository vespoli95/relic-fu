using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RelicRumble.Net
{
    // No Unity calls on the networking threads. Only two embedded HTML pages
    // are served, and the optional WebRTC host page is local to this machine.
    public sealed class ControllerServer : IDisposable
    {
        public sealed class Client
        {
            private readonly WebSocket _socket;
            private readonly SemaphoreSlim _write = new(1);
            private int _pending;
            internal Client(WebSocket socket) => _socket = socket;

            public async void Send(string text, bool close = false)
            {
                if (Interlocked.Increment(ref _pending) > 12)
                {
                    Interlocked.Decrement(ref _pending);
                    return;
                }
                await _write.WaitAsync().ConfigureAwait(false);
                try
                {
                    var bytes = new ArraySegment<byte>(Encoding.UTF8.GetBytes(text));
                    await _socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None).ConfigureAwait(false);
                    if (close) await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception e) when (e is WebSocketException || e is InvalidOperationException || e is IOException || e is OperationCanceledException) { }
                finally { _write.Release(); Interlocked.Decrement(ref _pending); }
            }
        }

        public readonly ConcurrentQueue<(Client client, string text)> Inbox = new();
        private readonly ConcurrentDictionary<TcpClient, byte> _connections = new();
        private readonly TcpListener _listener;
        private readonly byte[] _bridge;
        private volatile byte[] _controller;
        /// <summary>The compressed page that phones get.</summary>
        public byte[] Controller { set => _controller = value; }
        private readonly string _room;
        private volatile bool _closed;
        public int Port { get; }

        public ControllerServer(byte[] controller, byte[] bridge, string room, int port = 8787)
        {
            _controller = controller;
            _bridge = bridge;
            _room = room;
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start(16);
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _ = Task.Run(Accept);
        }

        private async Task Accept()
        {
            while (!_closed)
            {
                try
                {
                    var tcp = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    if (_closed || _connections.Count >= 24) { tcp.Dispose(); continue; }
                    _connections.TryAdd(tcp, 0);
                    _ = Task.Run(() => Serve(tcp));
                }
                catch (Exception e) when (e is ObjectDisposedException || e is SocketException) { return; }
            }
        }

        private async Task Serve(TcpClient tcp)
        {
            Client client = null;
            try
            {
                tcp.NoDelay = true;
                tcp.ReceiveTimeout = tcp.SendTimeout = 5000;
                using var stream = tcp.GetStream();
                var bytes = new byte[8192];
                int n = 0;
                while (true)
                {
                    int b = stream.ReadByte();
                    if (b < 0 || n >= bytes.Length) return;
                    bytes[n++] = (byte)b;
                    if (n >= 4 && b == 10 && bytes[n-2] == 13 && bytes[n-3] == 10 && bytes[n-4] == 13) break;
                }
                var lines = Encoding.ASCII.GetString(bytes, 0, n).Split(new[] { "\r\n" }, StringSplitOptions.None);
                var req = lines[0].Split(' ');
                if (req.Length != 3 || req[0] != "GET") { _listener.Stop(); return; }
                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string line in lines)
                {
                    int sep = line.IndexOf(':');
                    if (sep > 0) headers[line.Substring(0, sep)] = line.Substring(sep + 1).Trim();
                }
                string host = ((IPEndPoint)tcp.Client.LocalEndPoint).ToString();
                if (!headers.TryGetValue("Host", out var requested) || requested != host) return;
                void Reply(string s)
                {
                    var data = Encoding.ASCII.GetBytes(s + "\r\n\r\n");
                    stream.Write(data, 0, data.Length);
                }
                string path = req[1].Split('?')[0];
                if (path == "/" || path == "/controller.html" || (path == "/bridge" && host.StartsWith("127.")))
                {
                    byte[] page = path == "/bridge" ? _bridge : _controller;
                    Reply($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Encoding: gzip\r\nCache-Control: no-store\r\nConnection: close\r\nContent-Length: {page.Length}");
                    stream.Write(page, 0, page.Length);
                    return;
                }
                string endpoint = "/ws-relay?room=" + _room;
                if ((req[1] != endpoint && !req[1].StartsWith(endpoint + "&", StringComparison.Ordinal)) ||
                    !headers.TryGetValue("Origin", out var origin) || origin != "http://" + host ||
                    !headers.TryGetValue("Sec-WebSocket-Key", out var key) || key.Length != 24)
                {
                    Reply("HTTP/1.1 403 Forbidden\r\nConnection: close\r\nContent-Length: 0");
                    return;
                }
                using var hash = SHA1.Create();
                var accept = Convert.ToBase64String(hash.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                Reply($"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}");
                using var socket = WebSocket.CreateFromStream(stream, true, null, TimeSpan.FromSeconds(15));
                client = new Client(socket);
                while (!_closed && socket.State == WebSocketState.Open)
                {
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                    int length = 0;
                    WebSocketReceiveResult msg;
                    do
                    {
                        msg = await socket.ReceiveAsync(new ArraySegment<byte>(bytes, length, 2048 - length), timeout.Token).ConfigureAwait(false);
                        if (msg.MessageType != WebSocketMessageType.Text) return;
                        length += msg.Count;
                        if (length >= 2048 || Inbox.Count > 1024) return;
                    } while (!msg.EndOfMessage);
                    Inbox.Enqueue((client, Encoding.UTF8.GetString(bytes, 0, length)));
                }
            }
            catch (Exception e) when (e is IOException || e is WebSocketException || e is OperationCanceledException ||
                                      e is SocketException || e is ObjectDisposedException) { }
            finally
            {
                if (client != null) Inbox.Enqueue((client, null));
                _connections.TryRemove(tcp, out _);
                tcp.Dispose();
            }
        }

        public void Dispose()
        {
            _closed = true;
            _listener.Stop();
            foreach (var tcp in _connections.Keys) tcp.Dispose();
        }
    }
}
