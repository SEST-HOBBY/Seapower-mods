using System;
using System.Collections.Generic;
using System.Text;

namespace MNO.Multiplayer
{
    /// <summary>One enabled mod as a player's game sees it.</summary>
    public sealed class ModEntry
    {
        /// <summary>Folder name: the Workshop id for a subscribed item.</summary>
        public string Id;
        /// <summary>What tells two versions apart: the Workshop update time for a
        /// subscribed item, else a digest of the mod's file names and sizes.</summary>
        public string Version;
        /// <summary>Position in the load order, 0 = first. Order decides which mod
        /// wins when two change the same value, so it is part of the match.</summary>
        public int Order;

        public ModEntry() { }
        public ModEntry(string id, string version, int order) { Id = id; Version = version; Order = order; }
    }

    public enum DifferenceKind : byte
    {
        GameBuild = 1,
        Protocol = 2,
        ModMissingHere = 3,
        ModMissingThere = 4,
        ModVersion = 5,
        ModOrder = 6,
        Setting = 7,
    }

    /// <summary>One thing that differs between the host's game and a guest's, in
    /// terms a player can act on.</summary>
    public sealed class Difference
    {
        public DifferenceKind Kind;
        public string Subject;
        public string Host;
        public string Guest;

        public override string ToString()
        {
            switch (Kind)
            {
                case DifferenceKind.GameBuild: return "Game version: host " + Host + ", guest " + Guest;
                case DifferenceKind.Protocol: return "Multiplayer mod version: host " + Host + ", guest " + Guest;
                case DifferenceKind.ModMissingHere: return "Mod " + Subject + ": the guest does not have it switched on";
                case DifferenceKind.ModMissingThere: return "Mod " + Subject + ": the host does not have it switched on";
                case DifferenceKind.ModVersion: return "Mod " + Subject + ": host has version " + Host + ", guest " + Guest;
                case DifferenceKind.ModOrder: return "Mod " + Subject + ": host loads it at place " + Host + ", guest at " + Guest;
                default: return "Setting " + Subject + ": host " + Host + ", guest " + Guest;
            }
        }
    }

    /// <summary>
    /// Everything that must be the same on two machines before they share a battle:
    /// game build, protocol, every enabled mod with its version and place in the load
    /// order, and the settings that change how a battle runs.
    ///
    /// The digest is a hash of a canonical text, so two machines that agree always
    /// produce the same digest whatever order their lists were built in, and the
    /// handshake carries 8 bytes rather than 215 mod names. When digests differ the
    /// full manifest is sent (in chunks) and <see cref="Compare"/> names each difference.
    /// </summary>
    public sealed class SessionManifest
    {
        public string GameBuild = "";
        public ushort Protocol = ProtocolInfo.Version;
        public readonly List<ModEntry> Mods = new List<ModEntry>();
        public readonly SortedDictionary<string, string> Settings = new SortedDictionary<string, string>(StringComparer.Ordinal);

        public const int MaxMods = 4096;
        public const int MaxSettings = 4096;
        public const int MaxText = 512;

        private static string Key(string id) { return (id ?? "").Trim().ToLowerInvariant(); }

        private List<ModEntry> SortedMods()
        {
            var list = new List<ModEntry>(Mods);
            list.Sort((a, b) =>
            {
                int c = a.Order.CompareTo(b.Order);
                return c != 0 ? c : string.CompareOrdinal(Key(a.Id), Key(b.Id));
            });
            return list;
        }

        /// <summary>The text the digest is taken over. One line per fact, '\n' only,
        /// fields escaped so no name can imitate another line.</summary>
        public string CanonicalText()
        {
            var sb = new StringBuilder();
            sb.Append("mno-multiplayer-manifest/1\n");
            sb.Append("game\t").Append(Esc(GameBuild)).Append('\n');
            sb.Append("protocol\t").Append(Protocol.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            int place = 0;
            foreach (var m in SortedMods())
            {
                sb.Append("mod\t").Append(place.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\t')
                  .Append(Esc(Key(m.Id))).Append('\t').Append(Esc(m.Version ?? "")).Append('\n');
                place++;
            }
            foreach (var kv in Settings)
                sb.Append("set\t").Append(Esc(kv.Key)).Append('\t').Append(Esc(kv.Value ?? "")).Append('\n');
            return sb.ToString();
        }

        private static string Esc(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");
        }

        public ulong Digest()
        {
            return StableHash.Fnv64(Encoding.UTF8.GetBytes(CanonicalText()));
        }

        public byte[] ToBytes()
        {
            var w = new WireWriter(4096);
            w.U8(1); // layout version
            w.Str(GameBuild);
            w.U16(Protocol);
            var mods = SortedMods();
            w.VarU32((uint)mods.Count);
            foreach (var m in mods) { w.Str(m.Id); w.Str(m.Version); }
            w.VarU32((uint)Settings.Count);
            foreach (var kv in Settings) { w.Str(kv.Key); w.Str(kv.Value); }
            return w.ToArray();
        }

        public static SessionManifest FromBytes(byte[] data)
        {
            var r = new WireReader(data);
            if (r.U8() != 1) throw new WireException("unknown manifest layout");
            var m = new SessionManifest();
            m.GameBuild = r.Str(MaxText);
            m.Protocol = r.U16();
            uint n = r.VarU32();
            if (n > MaxMods) throw new WireException("too many mods");
            for (int i = 0; i < n; i++)
            {
                string id = r.Str(MaxText);
                string ver = r.Str(MaxText);
                m.Mods.Add(new ModEntry(id, ver, i));
            }
            n = r.VarU32();
            if (n > MaxSettings) throw new WireException("too many settings");
            for (int i = 0; i < n; i++)
            {
                string k = r.Str(MaxText);
                string v = r.Str(MaxText);
                if (m.Settings.ContainsKey(k)) throw new WireException("setting listed twice");
                m.Settings[k] = v;
            }
            r.ExpectEnd();
            return m;
        }

        /// <summary>Every difference between the host's manifest and a guest's, in a
        /// fixed order: game, protocol, mods in the host's load order, then mods only
        /// the guest has, then settings. Empty means the two may share a battle.</summary>
        public static List<Difference> Compare(SessionManifest host, SessionManifest guest)
        {
            var diffs = new List<Difference>();
            if (!string.Equals(host.GameBuild, guest.GameBuild, StringComparison.Ordinal))
                diffs.Add(new Difference { Kind = DifferenceKind.GameBuild, Host = host.GameBuild, Guest = guest.GameBuild });
            if (host.Protocol != guest.Protocol)
                diffs.Add(new Difference { Kind = DifferenceKind.Protocol, Host = host.Protocol.ToString(), Guest = guest.Protocol.ToString() });

            var hostMods = host.SortedMods();
            var guestMods = guest.SortedMods();
            var guestPlace = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < guestMods.Count; i++) guestPlace[Key(guestMods[i].Id)] = i;
            var hostHas = new HashSet<string>(StringComparer.Ordinal);

            // Order is compared among the mods both sides have, and only the mods
            // that are really out of step are named: the longest run of mods in the
            // same relative order on both sides counts as in place, so one moved mod
            // is one line, not a line for every mod after it.
            var sharedHost = new List<string>();
            foreach (var m in hostMods) { hostHas.Add(Key(m.Id)); if (guestPlace.ContainsKey(Key(m.Id))) sharedHost.Add(Key(m.Id)); }
            var sharedGuest = new List<string>();
            foreach (var m in guestMods) if (hostHas.Contains(Key(m.Id))) sharedGuest.Add(Key(m.Id));
            var sharedGuestPlace = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < sharedGuest.Count; i++) sharedGuestPlace[sharedGuest[i]] = i;
            var inPlace = LongestRisingRun(sharedHost, sharedGuestPlace);

            int sharedIndex = 0;
            foreach (var m in hostMods)
            {
                string k = Key(m.Id);
                int gi;
                if (!guestPlace.TryGetValue(k, out gi))
                {
                    diffs.Add(new Difference { Kind = DifferenceKind.ModMissingHere, Subject = m.Id });
                    continue;
                }
                var g = guestMods[gi];
                if (!string.Equals(m.Version ?? "", g.Version ?? "", StringComparison.Ordinal))
                    diffs.Add(new Difference { Kind = DifferenceKind.ModVersion, Subject = m.Id, Host = m.Version ?? "", Guest = g.Version ?? "" });
                if (!inPlace.Contains(k))
                    diffs.Add(new Difference { Kind = DifferenceKind.ModOrder, Subject = m.Id, Host = (sharedIndex + 1).ToString(), Guest = (sharedGuestPlace[k] + 1).ToString() });
                sharedIndex++;
            }
            foreach (var g in guestMods)
                if (!hostHas.Contains(Key(g.Id)))
                    diffs.Add(new Difference { Kind = DifferenceKind.ModMissingThere, Subject = g.Id });

            var keys = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var kv in host.Settings) keys.Add(kv.Key);
            foreach (var kv in guest.Settings) keys.Add(kv.Key);
            foreach (var k in keys)
            {
                string hv, gv;
                host.Settings.TryGetValue(k, out hv);
                guest.Settings.TryGetValue(k, out gv);
                if (!string.Equals(hv, gv, StringComparison.Ordinal))
                    diffs.Add(new Difference { Kind = DifferenceKind.Setting, Subject = k, Host = hv ?? "(not set)", Guest = gv ?? "(not set)" });
            }
            return diffs;
        }

        /// <summary>The largest set of mods whose guest places rise in the host's
        /// order (longest increasing subsequence, O(n log n)).</summary>
        private static HashSet<string> LongestRisingRun(List<string> hostOrder, Dictionary<string, int> guestPlaceOf)
        {
            int n = hostOrder.Count;
            var tailIndex = new List<int>();
            var prev = new int[n];
            for (int i = 0; i < n; i++)
            {
                int v = guestPlaceOf[hostOrder[i]];
                int lo = 0, hi = tailIndex.Count;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (guestPlaceOf[hostOrder[tailIndex[mid]]] < v) lo = mid + 1; else hi = mid;
                }
                prev[i] = lo > 0 ? tailIndex[lo - 1] : -1;
                if (lo == tailIndex.Count) tailIndex.Add(i); else tailIndex[lo] = i;
            }
            var keep = new HashSet<string>(StringComparer.Ordinal);
            for (int i = tailIndex.Count > 0 ? tailIndex[tailIndex.Count - 1] : -1; i >= 0; i = prev[i]) keep.Add(hostOrder[i]);
            return keep;
        }
    }
}
