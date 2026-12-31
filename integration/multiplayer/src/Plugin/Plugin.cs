using System;
using System.Collections.Generic;
using System.Net;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace MNO.Multiplayer.Game
{
    /// <summary>
    /// MNO Multiplayer, stage 1: one player hosts the battle they are in, another
    /// joins it, receives the host's save, loads it and sees the host's units move.
    /// Guests cannot give orders yet. A plain BepInEx plugin; Keel loads it as it
    /// loads any other.
    /// </summary>
    [BepInPlugin(Id, "MNO Multiplayer", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "io.github.sest-hobby.mno-multiplayer";
        public const string Version = "0.1.0";

        internal static ManualLogSource Out;
        internal static Plugin Instance;

        private ConfigEntry<string> _address, _name;
        private ConfigEntry<int> _port;
        private ConfigEntry<bool> _lanHost;
        private ConfigEntry<KeyboardShortcut> _key, _hostKey, _joinKey, _leaveKey;
        private GuestState _lastGuestState = GuestState.Idle;
        private int _lastLive = -1, _lastUnits = -1;
        private bool _mouseSeen;

        private GameBridge _bridge;
        private UdpLink _link;
        private HostSession _host;
        private GuestSession _guest;
        private Puppets _puppets;
        private bool _show;
        private string _addressText, _note = "";
        private Rect _window = new Rect(40, 120, 430, 260);
        private Vector2 _scroll;

        /// <summary>True while this game is a guest inside a host's battle: its own
        /// AI stands down and its units are placed from the host's snapshots.</summary>
        internal static bool GuestInBattle;

        private void Awake()
        {
            Instance = this; Out = Logger;
            _key = Config.Bind("General", "Window key", new KeyboardShortcut(KeyCode.M, KeyCode.LeftControl, KeyCode.LeftShift), "Opens and closes the multiplayer window.");
            _name = Config.Bind("General", "Player name", "", "The name other players see. Empty = Player.");
            _address = Config.Bind("Join", "Host address", "127.0.0.1", "The host's IP address.");
            _port = Config.Bind("General", "Port", 27777, "UDP port the host listens on.");
            _lanHost = Config.Bind("Host", "Open to the network", false, "Off: only a second copy of the game on this PC can join. On: other PCs can reach the port.");
            _hostKey = Config.Bind("Keys", "Host key", new KeyboardShortcut(KeyCode.H, KeyCode.LeftControl, KeyCode.LeftShift), "Hosts the battle you are in, without the window.");
            _joinKey = Config.Bind("Keys", "Join key", new KeyboardShortcut(KeyCode.J, KeyCode.LeftControl, KeyCode.LeftShift), "Joins the host address from this file, without the window.");
            _leaveKey = Config.Bind("Keys", "Leave key", new KeyboardShortcut(KeyCode.L, KeyCode.LeftControl, KeyCode.LeftShift), "Stops hosting or leaves the host's battle.");
            _addressText = _address.Value;
            _bridge = new GameBridge(_name.Value);
            _puppets = new Puppets();
            GuestPatches.Apply();
            Logger.LogInfo("MNO Multiplayer " + Version + " ready, protocol " + ProtocolInfo.Version + ". Window: " + _key.Value);
        }

        private static double Now => Time.realtimeSinceStartupAsDouble;

        private void Update()
        {
            if (_key.Value.IsDown()) _show = !_show;
            if (_hostKey.Value.IsDown() && _host == null && _guest == null) { StartHost(); Logger.LogInfo("Host key: " + _note); }
            if (_joinKey.Value.IsDown() && _host == null && _guest == null) { StartJoin(); Logger.LogInfo("Join key: " + _note); }
            if (_leaveKey.Value.IsDown() && (_host != null || _guest != null)) { Stop("Stopped."); Logger.LogInfo("Leave key: stopped."); }
            try
            {
                if (_host != null)
                {
                    _host.Tick(Now);
                    if (_host != null && _host.ReadyGuests != _lastLive) { _lastLive = _host.ReadyGuests; Logger.LogInfo("Hosting. Players joined: " + _host.GuestCount + ", in the battle: " + _host.ReadyGuests); }
                }
                if (_guest != null && _link != null)
                {
                    _guest.Tick(Now);
                    if (_guest.State != _lastGuestState) { _lastGuestState = _guest.State; _lastUnits = -1; Logger.LogInfo("Guest: " + GuestLine()); }
                    if (_guest.State == GuestState.InBattle && _guest.Units.UnitCount != _lastUnits) { _lastUnits = _guest.Units.UnitCount; Logger.LogInfo("Guest: " + GuestLine()); }
                    GuestInBattle = _guest.State == GuestState.InBattle;
                    // Over: close the link, or it would go on answering the host as if
                    // someone were still there. The window keeps the reason on show.
                    if (_guest.State == GuestState.Lost || _guest.State == GuestState.Refused) { GuestInBattle = false; _puppets.Reset(); _link.Dispose(); _link = null; }
                }
            }
            catch (Exception e)
            {
                Logger.LogError("Session stopped after an error: " + e);
                Stop("The session stopped after an error; see the log.");
            }
        }

        private void LateUpdate()
        {
            if (!GuestInBattle || _guest == null) return;
            try { _puppets.Place(_guest.Units, Now); }
            catch (Exception e) { Logger.LogError("Placing units failed: " + e); Stop("The session stopped after an error; see the log."); }
        }

        private void OnDestroy() { Stop(""); }

        private void Stop(string note)
        {
            try { if (_guest != null && _link != null) { _guest.Leave(); _link.Pump(Now); } } catch (Exception) { }
            GuestInBattle = false;
            _host = null; _guest = null; _lastGuestState = GuestState.Idle; _lastLive = -1; _lastUnits = -1;
            if (_link != null) { _link.Dispose(); _link = null; }
            _puppets.Reset();
            if (note.Length > 0) _note = note;
        }

        private void StartHost()
        {
            if (!_bridge.BattleRunning) { _note = "Start or load a battle first, then host it."; return; }
            try
            {
                _link = UdpLink.Host(_lanHost.Value ? IPAddress.Any : IPAddress.Loopback, _port.Value);
                _host = new HostSession(_link, _bridge);
                _note = "Hosting on port " + _port.Value + (_lanHost.Value ? "." : ", this PC only.");
                Logger.LogInfo(_note);
            }
            catch (Exception e) { _link = null; _host = null; _note = "Could not open port " + _port.Value + ": " + e.Message; }
        }

        private void StartJoin()
        {
            IPAddress ip;
            if (!IPAddress.TryParse((_addressText ?? "").Trim(), out ip) || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            { _note = "Enter the host's address as four numbers, such as 192.168.1.20."; return; }
            try
            {
                var hostEp = new IPEndPoint(ip, _port.Value);
                _link = UdpLink.Guest(hostEp);
                _guest = new GuestSession(_link, hostEp, _bridge);
                _puppets.Reset();
                _guest.Join(Now);
                _address.Value = ip.ToString();
                _note = "Joining " + ip + "...";
                Logger.LogInfo(_note);
            }
            catch (Exception e) { _link = null; _guest = null; _note = "Could not join: " + e.Message; }
        }

        private void OnGUI()
        {
            if (!_show) return;
            if (!_mouseSeen && Event.current != null && Event.current.type == EventType.MouseDown) { _mouseSeen = true; Logger.LogInfo("The window sees mouse clicks (first at " + Event.current.mousePosition + ")."); }
            _window = GUILayout.Window(0x4D4E4F4D, _window, Draw, "MNO Multiplayer " + Version + " (test build)");
        }

        private void Draw(int id)
        {
            if (_host == null && _guest == null)
            {
                if (GUILayout.Button("Host the battle I am in")) StartHost();
                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Host address", GUILayout.Width(90));
                _addressText = GUILayout.TextField(_addressText ?? "", 15);
                if (GUILayout.Button("Join", GUILayout.Width(70))) StartJoin();
                GUILayout.EndHorizontal();
            }
            else if (_host != null)
            {
                GUILayout.Label("Hosting. Players joined: " + _host.GuestCount + ", in the battle: " + _host.ReadyGuests);
                if (GUILayout.Button("Stop hosting")) Stop("Stopped hosting.");
            }
            else
            {
                GUILayout.Label(GuestLine());
                if (_guest.State == GuestState.Refused && _guest.Differences.Count > 0)
                {
                    _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(120));
                    int shown = 0;
                    foreach (var d in _guest.Differences) { GUILayout.Label(d.ToString()); if (++shown >= 60) { GUILayout.Label("... and " + (_guest.Differences.Count - shown) + " more, all in the log."); break; } }
                    GUILayout.EndScrollView();
                }
                if (GUILayout.Button(_guest.State == GuestState.Refused || _guest.State == GuestState.Lost ? "Close" : "Leave")) Stop("");
            }
            if (_note.Length > 0) GUILayout.Label(_note);
            GUILayout.Label("Stage 1: guests watch the host's units; no orders, weapons or aircraft yet.");
            GUI.DragWindow();
        }

        private bool _differencesLogged;

        private string GuestLine()
        {
            switch (_guest.State)
            {
                case GuestState.Joining: return "Asking the host...";
                case GuestState.ReceivingSave: return "Receiving the battle: " + _guest.ChunksReceived + " of " + _guest.ChunksExpected + " parts";
                case GuestState.Loading: return "Loading the host's battle... If the briefing shows, press Play.";
                case GuestState.InBattle: return "In " + _guest.HostName + "'s battle, seat " + _guest.Seat + ". Units followed: " + _guest.Units.UnitCount;
                case GuestState.Refused:
                    if (!_differencesLogged) { _differencesLogged = true; Logger.LogWarning("Refused: " + _guest.Reason); foreach (var d in _guest.Differences) Logger.LogWarning("  " + d); }
                    return "The host refused: " + _guest.Reason;
                case GuestState.Lost: return "Session ended. " + _guest.Reason;
                default: return "";
            }
        }
    }
}
