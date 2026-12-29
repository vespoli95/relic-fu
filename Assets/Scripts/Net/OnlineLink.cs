using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Error;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

namespace RelicRumble.Net
{
    /// <summary>Where an online game lives: behind a Unity Relay server, or on this PC for tests.</summary>
    public sealed class OnlineRoute
    {
        public string Code;
        public RelayServerData? Relay;
        public ushort Port;
    }

    /// <summary>
    /// Carries messages between a host and its guests. Text arrives complete and in order. Packets start with a type
    /// byte, and can also be sent the fast way: newest only, with no second try for a lost one.
    /// Call Update once a frame, then read the Inbox and Packets. A null text means that peer has gone.
    /// </summary>
    public sealed class OnlineLink : IDisposable
    {
        public const int HostPeer = 1;
        /// <summary>For tests: a bad connection for every new link. It applies to what each end sends, so the delay counts both ways.</summary>
        public static (float lossPercent, uint delayMs, uint jitterMs)? TestLine;
        private const int MaxMessage = 32 * 1024, MaxPeers = 16;

        private sealed class Peer
        {
            public NetworkConnection Connection;
            public bool Open;
            public float CloseAt = float.MaxValue;
            public readonly Queue<byte[]> Outbox = new();
            public byte[] Fast;
        }

        public readonly Queue<(int peer, string text)> Inbox = new();
        public readonly Queue<(int peer, byte[] bytes)> Packets = new();
        /// <summary>True when the last peer to go closed the connection itself, rather than dropping out.</summary>
        public bool ClosedByPeer { get; private set; }
        /// <summary>True when Unity Relay has dropped this game.</summary>
        public bool Broken => _relay && _driver.IsCreated && _driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid;

        private readonly Dictionary<int, Peer> _peers = new();
        private readonly bool _relay, _hosting;
        private NetworkDriver _driver;
        private readonly NetworkPipeline _reliable, _fast;
        private readonly NetworkEndpoint _host;
        private int _nextPeer = HostPeer;

        public OnlineLink(OnlineRoute route, bool hosting)
        {
            _hosting = hosting;
            _relay = route.Relay.HasValue;
            var settings = new NetworkSettings();
            settings.WithNetworkConfigParameters(maxConnectAttempts: 10, disconnectTimeoutMS: 10000);
            settings.WithFragmentationStageParameters(MaxMessage);
            var server = route.Relay.GetValueOrDefault();
            if (_relay) settings.WithRelayParameters(ref server);
            if (TestLine is { } line)
                settings.WithNetworkSimulatorParameters(sendPacketLossPercent: line.lossPercent, sendDelayMS: line.delayMs, sendJitterMS: line.jitterMs);
            _driver = NetworkDriver.Create(settings);
            // Both ends must create the same pipelines in the same order.
            _reliable = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
            _fast = _driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(UnreliableSequencedPipelineStage));

            var here = NetworkEndpoint.LoopbackIpv4.WithPort(route.Port);
            if (!hosting)
            {
                _host = _relay ? server.Endpoint : here;
                _peers.Add(_nextPeer++, new Peer { Connection = _driver.Connect(_host) });
            }
            else if (_driver.Bind(_relay ? NetworkEndpoint.AnyIpv4 : here) != 0 || _driver.Listen() != 0)
            {
                _driver.Dispose();
                throw new InvalidOperationException("Could not open a network port.");
            }
        }

        public void Send(int peer, string text) => Send(peer, Encoding.UTF8.GetBytes(text));

        /// <summary>Replaces any fast packet that hasn't left yet.</summary>
        public void SendFast(int peer, byte[] bytes)
        {
            if (_peers.TryGetValue(peer, out var to) && bytes.Length <= MaxMessage - 64) to.Fast = bytes;
        }

        public void Send(int peer, byte[] bytes)
        {
            if (!_peers.TryGetValue(peer, out var to)) return;
            if (bytes.Length > MaxMessage - 64) Debug.LogError($"[RelicRumble] Online message too long: {bytes.Length} bytes");
            else to.Outbox.Enqueue(bytes);
        }

        /// <summary>Disconnects a peer after its last messages have had time to arrive.</summary>
        public void Close(int peer)
        {
            if (_peers.TryGetValue(peer, out var to)) to.CloseAt = Mathf.Min(to.CloseAt, Time.realtimeSinceStartup + 1f);
        }

        public void Update()
        {
            if (!_driver.IsCreated) return;
            _driver.ScheduleUpdate().Complete();

            if (_hosting)
                for (var c = _driver.Accept(); c != default; c = _driver.Accept())
                {
                    if (_peers.Count >= MaxPeers) _driver.Disconnect(c);
                    else _peers.Add(_nextPeer++, new Peer { Connection = c, Open = true });
                }

            foreach (int id in _peers.Keys.ToArray())
            {
                var peer = _peers[id];
                Receive(id, peer);
                // When the host's first answer gets lost, Unity Transport can drop a new connection without any event. Knock again.
                if (!_hosting && !peer.Open && _peers.ContainsKey(id) && _driver.GetConnectionState(peer.Connection) == NetworkConnection.State.Disconnected)
                    peer.Connection = _driver.Connect(_host);
                while (peer.Open && peer.Outbox.Count > 0 && Transmit(peer, _reliable, peer.Outbox.Peek())) peer.Outbox.Dequeue();
                if (peer.Open && peer.Fast != null) Transmit(peer, _fast, peer.Fast);
                peer.Fast = null;
                if (Time.realtimeSinceStartup < peer.CloseAt || !_peers.Remove(id)) continue;
                _driver.Disconnect(peer.Connection);
                Inbox.Enqueue((id, null));
            }
            _driver.ScheduleFlushSend().Complete();
        }

        private void Receive(int id, Peer peer)
        {
            NetworkEvent.Type what;
            while ((what = _driver.PopEventForConnection(peer.Connection, out var stream)) != NetworkEvent.Type.Empty)
            {
                if (what == NetworkEvent.Type.Connect) peer.Open = true;
                if (what == NetworkEvent.Type.Data)
                {
                    var bytes = new NativeArray<byte>(stream.Length, Allocator.Temp);
                    stream.ReadBytes(bytes);
                    // Text is always JSON.
                    if (bytes.Length > 0 && bytes[0] == '{') Inbox.Enqueue((id, Encoding.UTF8.GetString(bytes.ToArray())));
                    else if (bytes.Length > 0 && Packets.Count < 2000) Packets.Enqueue((id, bytes.ToArray()));
                }
                if (what != NetworkEvent.Type.Disconnect) continue;
                ClosedByPeer = (DisconnectReason)stream.ReadByte() == DisconnectReason.ClosedByRemote;
                peer.Open = false;
                if (_peers.Remove(id)) Inbox.Enqueue((id, null));
                return;
            }
        }

        // False means the queue is full, so try again next frame.
        private bool Transmit(Peer peer, NetworkPipeline pipeline, byte[] bytes)
        {
            if (_driver.BeginSend(pipeline, peer.Connection, out var writer) != 0) return false;
            var data = new NativeArray<byte>(bytes, Allocator.Temp);
            writer.WriteBytes(data);
            return _driver.EndSend(writer) >= 0;
        }

        public void Dispose()
        {
            if (!_driver.IsCreated) return;
            foreach (var peer in _peers.Values) _driver.Disconnect(peer.Connection);
            _peers.Clear();
            // The goodbyes only leave on an update.
            _driver.ScheduleUpdate().Complete();
            _driver.Dispose();
        }
    }
}
