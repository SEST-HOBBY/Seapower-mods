using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace MNO.Multiplayer
{
    public struct Incoming
    {
        public IPEndPoint From;
        public byte[] Payload;
    }

    /// <summary>What a session needs from a transport. UDP implements it today;
    /// Steam's relay implements the same four calls at the release stage. A peer
    /// is whatever the transport uses to tell players apart.</summary>
    public interface ILink
    {
        void Send(object peer, IMessage m, bool reliable);
        /// <summary>Reliable messages to this peer not yet confirmed as arrived.</summary>
        int Backlog(object peer);
        /// <summary>Time a packet last arrived from this peer; negative infinity if never.</summary>
        double LastHeard(object peer);
        void Forget(object peer);
        void Pump(double now, List<KeyValuePair<object, byte[]>> incoming);
    }

    /// <summary>
    /// The plain UDP transport, for a LAN and for two copies of the game on one PC.
    /// It never blocks: the game calls <see cref="Pump"/> once a frame from its own
    /// thread. A host hears from many players; a guest talks to one host.
    /// </summary>
    public sealed class UdpLink : IDisposable, ILink
    {
        private readonly Socket _socket;
        private readonly Dictionary<string, ReliableEndpoint> _peers = new Dictionary<string, ReliableEndpoint>();
        private readonly Dictionary<string, IPEndPoint> _addresses = new Dictionary<string, IPEndPoint>();
        private readonly byte[] _buffer = new byte[2048];
        private readonly bool _acceptNewPeers;

        /// <summary>Most players a host keeps links to. Packets from anyone past
        /// this are dropped unread.</summary>
        public int MaxPeers = 16;

        private UdpLink(Socket socket, bool acceptNewPeers) { _socket = socket; _acceptNewPeers = acceptNewPeers; }

        public int LocalPort => ((IPEndPoint)_socket.LocalEndPoint).Port;

        public static UdpLink Host(IPAddress address, int port)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            s.Bind(new IPEndPoint(address, port));
            return new UdpLink(s, true);
        }

        public static UdpLink Guest(IPEndPoint host)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false };
            s.Bind(new IPEndPoint(host.Address.Equals(IPAddress.Loopback) ? IPAddress.Loopback : IPAddress.Any, 0));
            var link = new UdpLink(s, false);
            link.Peer(host, true);
            return link;
        }

        private ReliableEndpoint Peer(IPEndPoint ep, bool create)
        {
            string key = ep.ToString();
            ReliableEndpoint p;
            if (_peers.TryGetValue(key, out p)) return p;
            if (!create || _peers.Count >= MaxPeers) return null;
            p = new ReliableEndpoint();
            _peers[key] = p; _addresses[key] = ep;
            return p;
        }

        public void Send(IPEndPoint to, IMessage m, bool reliable)
        {
            var p = Peer(to, true);
            if (p == null) throw new InvalidOperationException("too many players");
            p.Send(m, reliable);
        }

        public int Backlog(IPEndPoint peer)
        {
            var p = Peer(peer, false);
            return p == null ? 0 : p.Backlog;
        }

        public void Forget(IPEndPoint peer)
        {
            string key = peer.ToString();
            _peers.Remove(key); _addresses.Remove(key);
        }

        /// <summary>Reads what has arrived, sends what is due, and returns the
        /// messages that came in.</summary>
        public List<Incoming> Pump(double now)
        {
            var incoming = new List<Incoming>();
            EndPoint from = new IPEndPoint(IPAddress.Any, 0);
            for (int guard = 0; guard < 4096 && _socket.Available > 0; guard++)
            {
                int n;
                try { n = _socket.ReceiveFrom(_buffer, ref from); }
                catch (SocketException) { continue; } // e.g. the other side's port closed
                var ep = (IPEndPoint)from;
                var p = Peer(ep, _acceptNewPeers);
                if (p == null) continue;
                p.Receive(_buffer, n, now);
            }
            foreach (var kv in _peers)
            {
                byte[] msg;
                while ((msg = kv.Value.NextDelivered()) != null)
                    incoming.Add(new Incoming { From = _addresses[kv.Key], Payload = msg });
                foreach (var packet in kv.Value.Poll(now))
                {
                    try { _socket.SendTo(packet, _addresses[kv.Key]); }
                    catch (SocketException) { /* resent later if reliable */ }
                }
            }
            return incoming;
        }

        public double LastHeard(IPEndPoint peer)
        {
            var p = Peer(peer, false);
            return p == null ? double.NegativeInfinity : p.LastHeardAt;
        }

        void ILink.Send(object peer, IMessage m, bool reliable) { Send((IPEndPoint)peer, m, reliable); }
        int ILink.Backlog(object peer) { return Backlog((IPEndPoint)peer); }
        double ILink.LastHeard(object peer) { return LastHeard((IPEndPoint)peer); }
        void ILink.Forget(object peer) { Forget((IPEndPoint)peer); }
        void ILink.Pump(double now, List<KeyValuePair<object, byte[]>> incoming)
        {
            foreach (var i in Pump(now)) incoming.Add(new KeyValuePair<object, byte[]>(i.From, i.Payload));
        }

        public void Dispose() { _socket.Close(); }
    }
}
