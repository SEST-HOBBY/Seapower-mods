using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SeaPower;
using UnityEngine;

namespace MNO.Multiplayer.Game
{
    /// <summary>Every call into the game that the session logic needs, in one
    /// place. The session logic itself (MNO.Multiplayer.Core) has no game code.</summary>
    internal sealed class GameBridge : IHostGame, IGuestGame
    {
        private const string HostSaveName = "MNO-Multiplayer-Host.sav";
        private const string GuestSaveName = "MNO-Multiplayer-Guest.sav";

        private readonly string _name;
        private SessionManifest _manifest;
        private string _savePath;
        private long _saveSize = -1;
        private double _saveSizeSince;
        private bool _loadStarted;
        private int _loadStartedFrame;

        public GameBridge(string name) { _name = name; }

        public string PlayerName => _name;
        public void Log(string line) { Plugin.Out.LogInfo(line); }

        // ---- what must match -------------------------------------------------

        public SessionManifest Manifest()
        {
            var m = new SessionManifest { GameBuild = Application.version ?? "" };
            int order = 0;
            if (Singleton<FileManager>.InstanceExists())
            {
                var fm = Singleton<FileManager>.Instance;
                foreach (var d in fm.Directories)
                {
                    if (d == null || !d.IsChecked || d.DirectoryInfo == null) continue;
                    if (fm.specialDirectories != null && Array.IndexOf(fm.specialDirectories, d.DirectoryInfo) >= 0) continue;
                    // Only mods count. A loaded mission mounts its own _data and _briefing
                    // folders into the same list; they come and go with the mission.
                    if (d.Kind != LayerKind.Mod || d.IsRuntimeMount) continue;
                    m.Mods.Add(new ModEntry(d.DirectoryInfo.Name, ModVersions.Of(d.DirectoryInfo), order++));
                }
            }
            Plugin.Out.LogInfo("Session check: game " + m.GameBuild + ", " + m.Mods.Count + " mods, digest " + m.Digest().ToString("x16"));
            _manifest = m;
            return m;
        }

        // ---- host --------------------------------------------------------------

        public bool BattleRunning
        {
            get
            {
                return InBattle() && !Plugin.GuestInBattle;
            }
        }

        /// <summary>A real battle is loaded and on screen: not the menu's
        /// background scene, the encyclopedia or the mission editor.</summary>
        private static bool InBattle()
        {
            return Singleton<Session>.InstanceExists() && Singleton<Session>.Instance.SessionMode == SessionMode.Game
                && Singleton<SceneCreator>.InstanceExists() && Singleton<SceneCreator>.Instance.IsLoadingDone
                && Singleton<ObjectsManager>.InstanceExists() && Singleton<MissionManager>.InstanceExists()
                && Globals._playerTaskforce != null && !Globals._inToolMission;
        }

        public double GameSeconds => GameTime.missionElapsedTime;

        public void BeginSave()
        {
            _saveSize = -1;
            _savePath = SaveLoadManager.SaveGame(HostSaveName);
            if (string.IsNullOrEmpty(_savePath)) Plugin.Out.LogWarning("The game did not start a save (another save or load is running).");
        }

        /// <summary>The game returns from SaveGame before the file is whole: it
        /// finishes on another thread. The save is taken once the file has kept
        /// one size for a second and can be opened for reading alone.</summary>
        public bool TryTakeSave(out byte[] save)
        {
            save = null;
            if (string.IsNullOrEmpty(_savePath) || !File.Exists(_savePath)) return false;
            long size = new FileInfo(_savePath).Length;
            double now = Time.realtimeSinceStartupAsDouble;
            if (size != _saveSize || size == 0) { _saveSize = size; _saveSizeSince = now; return false; }
            if (now - _saveSizeSince < 1.0) return false;
            try
            {
                using (var f = new FileStream(_savePath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    if (f.Length > Chunker.MaxItem) { Plugin.Out.LogError("The save is too large to send."); _savePath = null; return false; }
                    save = new byte[f.Length];
                    int at = 0;
                    while (at < save.Length) { int n = f.Read(save, at, save.Length - at); if (n <= 0) break; at += n; }
                }
            }
            catch (IOException) { save = null; return false; } // still being written
            _savePath = null;
            return true;
        }

        public void CollectUnits(List<UnitState> into)
        {
            var units = Singleton<ObjectsManager>.Instance._listOfAllUnits;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null) continue;
                var geo = u._geoPosition;
                var flags = UnitFlags.None;
                if (u.IsDestroyed) flags |= UnitFlags.Destroyed;
                if (u._type == ObjectBase.ObjectType.Submarine && geo._height < -1) flags |= UnitFlags.Submerged;
                if (u._type == ObjectBase.ObjectType.Aircraft || u._type == ObjectBase.ObjectType.Helicopter) flags |= UnitFlags.Airborne;
                into.Add(new UnitState
                {
                    UnitId = u.UniqueID,
                    Latitude = geo._latitude,
                    Longitude = geo._longitude,
                    Height = (float)geo._height,
                    Course = Utils.UnityYawToTrueHeading(u.getHeading(), geo),
                    Speed = Mathf.Abs(u.getVelocityInKnots()),
                    Flags = flags,
                });
            }
        }

        public void Apply(byte seat, Order order)
        {
            // Stage 2. Until then a guest's order is counted and dropped.
            Plugin.Out.LogInfo("Order from seat " + seat + " for unit " + order.UnitId + " (" + order.What + ") not carried out: orders come in stage 2.");
        }

        // ---- guest -------------------------------------------------------------

        public void LoadSave(byte[] save)
        {
            string dir = SaveLoadManager.DefaultSaveDir;
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, GuestSaveName);
            File.WriteAllBytes(path, save);
            Plugin.Out.LogInfo("Host's battle written to " + path + ", loading it.");

            IniHandler.invalidateCache();
            Globals.OpenMission(path);
            _loadStarted = true; _loadStartedFrame = Time.frameCount;
            // The same two calls the game makes itself: quick load when a battle is
            // open, the Scenarios menu's Load when none is.
            if (InBattle()) Singleton<MissionManager>.Instance.UnloadMissionAndReload();
            else MissionManager.DoLoad();
        }

        public bool BattleLoaded
        {
            get
            {
                // A few frames must pass first: when a battle was already open, its
                // own "loading done" flag stays up until the unload begins.
                return _loadStarted && Time.frameCount - _loadStartedFrame > 30 && InBattle();
            }
        }
    }

    /// <summary>What tells two versions of a mod apart.</summary>
    internal static class ModVersions
    {
        public static string Of(DirectoryInfo dir)
        {
            ulong id;
            if (ulong.TryParse(dir.Name, out id))
            {
                try
                {
                    if (SteamManager.Initialized)
                    {
                        ulong size; string folder; uint time;
                        if (Steamworks.SteamUGC.GetItemInstallInfo(new Steamworks.PublishedFileId_t(id), out size, out folder, 1024, out time) && time != 0)
                            return "steam-" + time.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    }
                }
                catch (Exception) { /* Steam not running: fall through to the files */ }
            }
            return "files-" + FileDigest(dir).ToString("x16");
        }

        /// <summary>A digest of every file's relative path and size. Cheap (no file
        /// is opened) and it changes whenever a mod update adds, removes or resizes
        /// a file.</summary>
        private static ulong FileDigest(DirectoryInfo dir)
        {
            var lines = new List<string>();
            try
            {
                int cut = dir.FullName.Length;
                foreach (var f in dir.GetFiles("*", SearchOption.AllDirectories))
                    lines.Add(f.FullName.Substring(cut).Replace('\\', '/').ToLowerInvariant() + "\t" + f.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            catch (Exception) { }
            lines.Sort(StringComparer.Ordinal);
            return StableHash.Fnv64(Encoding.UTF8.GetBytes(string.Join("\n", lines.ToArray())));
        }
    }
}
