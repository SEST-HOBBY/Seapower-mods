// SEST Menu Background - plays the SEST film behind Sea Power's main menu.
//
// The main menu's film is a VideoClip inside the game's Unity data
// (sharedassets1.resource), not a file a mod can stand in for. Anchor Chain
// (Workshop 3380210757, which SEST's SETUP installs) loads every DLL in every
// mod folder the game knows and starts each class marked [ACPlugin] that
// implements IAnchorChainMod - the SEST pack's plugins/ folder included. This
// one finds the Unity VideoPlayer that loops the menu's clip and points it at
// plugins/sest_menu.mp4 instead. No game code is patched for this and no game
// type is referenced, only Unity's own VideoPlayer.
//
// What it will and will not swap:
//   - the clip sest_menu.ini names (ClipName=main_menu: the 10 Oct 2026 test
//     showed the menu's player, 'MediaPlayer' in the 'background' scene,
//     playing the clip main_menu with loop off - the game restarts it
//     itself, so a looping-only rule never matched it). Without a name, only
//     a player already set to loop is taken, so a one-shot film the game may
//     wait on to finish (an intro) is never touched;
//   - the mission browser's films (the video tutorials) play from a file
//     and are always skipped;
//   - the menu clip plays its sound straight from the film (audio=Direct),
//     so the menu music may be its sound track: that keeps playing from the
//     game's clip on a second player with no picture;
//   - if the game sets its clip again, the SEST film goes back on; if Unity
//     cannot play the SEST film, the game's own clip is put back.
// Every player it sees is written to Player.log with "[SEST Menu]", which
// tools/capture-context.ps1 brings into the repo.
//
// Since 14 Oct 2026 it also keeps the stock-pictures log (Pictures=1 in the
// ini, on unless set to 0): a bounded record, on lines starting
// "[SEST Pictures]", of every picture the game has loaded and every UI
// element showing one, so a Player.log from the PC can say which texture the
// startup screen, the still between menu pages and the Mod Manager draw and
// what the UI binds each to (docs/workshop-refresh-20261013-review.md,
// section 9). It only reads; PictureLog below says what and when. The film
// swap runs as before with the log on or off. The log has not yet been run
// in the game.
//
// Since 15 Oct 2026 it also puts SEST photographs in place of every other
// picture the game draws as a backdrop (PictureSwap, Backdrops=1 in the ini,
// on unless set to 0). The 15 Oct log showed why a file cannot do it: the
// game pools every ui/backgrounds picture of the base game and of every mod
// and does not let a same-named file stand in for another (it showed the
// stock loading_screen_63 and The Royal Navy's loading_screen_17 though the
// pack ships both names). So the plugin finds each such picture once the game
// has loaded it - a Unity texture named by its file's path - and paints a
// SEST photograph into it, the same texture, so the loading screen, the menu
// backdrop behind the scenario and campaign pages and the Mod Manager show
// SEST's. Unit photos, flags, maps, briefing pictures, scenario and campaign
// pictures and the game's logos are not touched. (Until 24 Oct 2026,
// CampaignArt=1 also painted over every picture in any campaigns or missions
// folder outside the pack, which took stock scenario pictures, briefing
// images and maps with the title art; it is retired and the ini key ignored.)
//
// Since 17 Oct 2026 (1.3.0) it also guards the campaign map against the
// error box after a mission (TileGuard, TileGuard=1 in the ini, on unless
// 0): see TileGuard below. It and CatalogGuard (1.4.1) are the parts that patch
// game code, and they do so through the HarmonyX BepInEx has already loaded.
//
// 1.3.1 (17 Dec 2026) asked Keel to start it before the game's first load
// screen (Keel.BlockingStart). 1.3.2 (MNO 1.1.1) takes that back: Keel 0.9.0
// runs its compat packs while the game waits for a blocking start, and it
// cannot show its Trust question then, so a new MNO Loader (or a player who
// never trusted one) was never asked and MNO Loader did not run. Keel again
// starts the plugin with the other mods once the start-up load screen is
// done (about two minutes in on a 218-mod install): that screen and the
// first seconds of the menu show the game's own pictures and film, as in
// 1.0. A StartEarly start would not help: Keel would then run the compat
// packs during the splash, before the game can show a message box. Since
// 1.3.1 the pack's own Workshop folder (3849057685) counts as SEST's, like
// SEST_Integration, so its photographs are not painted over with other SEST
// photographs.
//
// 1.4.0 (31 Dec 2026, owner: only MNO pictures while the game loads) asks for
// the blocking start again, so the pack's photographs are on the first load
// screen and Keel runs MNO Loader during the splash instead of after the load
// screen. Run on Keel 0.10.0 that day: photo at +20 s, MNO Loader 4.4 s in
// place of 12.6 s, game ready 26 s sooner; and Keel still does not ask an
// untrusted player about MNO Loader on such a start (its log says "not
// trusted yet", the mods start without the pack, Trust stays in the report).
// So the plugin says it itself (TrustNotice, TrustNotice=1 in the ini, on
// unless 0): while MNO Loader's file is installed, switched on and not on
// Keel's trusted list, a line at the top of the screen sends the player to
// Keel's report, where Keel's own Trust button is. The plugin reads Keel's
// config and writes nothing: the answer stays the player's, given to Keel.
// The notice comes out again when Keel asks by itself on a blocking start.
//
// 1.4.1 (1 Jan 2027) keeps a full mod list under the game's limit of 4,032
// unit classes (CatalogGuard below). It is here because it must be in place
// before the first load screen, and this plugin is the one Keel starts then.
//
// Built by build_plugin.py against Unity's public API and Anchor Chain's
// two public types (stubs/AnchorChain.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AnchorChain;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

// Keel starts the plugin right before the game's first load screen and the
// game waits for it (about a second; see 1.4.0 above).
[assembly: AssemblyMetadata("Keel.BlockingStart", "true")]

namespace Sest.MenuBackground
{
    // Anchor Chain creates this with Activator.CreateInstance, which a Unity
    // component cannot be, so the entry point builds the component itself on
    // a GameObject that survives scene changes.
    [ACPlugin("io.github.sest-hobby.menu-background", "SEST Menu Background", "1.4.1")]
    public class MenuBackgroundMod : IAnchorChainMod
    {
        public void TriggerEntryPoint()
        {
            var host = new GameObject("SEST Menu Background");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<MenuFilmSwapper>();
        }
    }

    public class MenuFilmSwapper : MonoBehaviour
    {
        const string Tag = "[SEST Menu] ";
        const string IniName = "sest_menu.ini";
        // Modern Naval Operations, then the retired R16 item.
        static readonly string[] SestWorkshopIds = { "3849057685", "3812461539" };

        class Swapped
        {
            public VideoPlayer Player, Sound;
            public VideoClip Clip;
            public bool Loop;
            public VideoAudioOutputMode Audio;
        }

        readonly HashSet<int> seen = new HashSet<int>();
        readonly List<Swapped> swapped = new List<Swapped>();
        string film;          // the SEST film's full path; null when off, missing or failed
        string pinned;        // ClipName= in the ini: this clip is swapped whether or not it loops
        string menuClip;      // without a pin, the first looping clip seen
        float nextScan;
        int unmatchedLogged;  // players logged that are not the menu film's; capped
        bool picturesOn;      // Pictures= in the ini, read with the rest
        PictureLog pictures;  // the stock-pictures log; null when off or stopped
        PictureSwap backdrops; // SEST photos in place of other backdrops; null when off or stopped

        TrustNotice trust;    // the line about Keel's Trust question; null when off or not needed

        void Awake()
        {
            CatalogGuard.Install();   // first, and whatever the ini says: without it the game may not load
            try { Configure(); }
            catch (Exception e) { film = null; Debug.LogWarning(Tag + "not started: " + e.Message); }
            if (trust != null)
            {
                try { trust.Begin(gameObject, Time.realtimeSinceStartup); }
                catch (Exception e) { trust = null; Debug.LogWarning(TrustNotice.Tag + "not started: " + e.Message); }
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.onBeforeRender += OnBeforeRender;
            // The pictures log's periodic passes cover the first ten minutes.
            if (picturesOn) pictures = new PictureLog(Time.realtimeSinceStartup + 600f);
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            float now = Time.realtimeSinceStartup;
            if (trust != null && scene.name == "main-menu") trust.MenuUp(now);
            if (pictures != null)
            {
                pictures.Schedule(now + 2f, "scene '" + scene.name + "' +2s");
                pictures.Schedule(now + 20f, "scene '" + scene.name + "' +20s");
            }
        }

        void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now < nextScan) return;
            nextScan = now + 0.5f;
            if (trust != null)
            {
                try { if (!trust.Tick(now)) trust = null; }
                catch (Exception e) { trust = null; Debug.LogWarning(TrustNotice.Tag + "stopped: " + e.Message); }
            }
            if (film != null)
            {
                try
                {
                    Keep();
                    // Every half second for the whole session. The game builds
                    // the menu's player anew each time the main menu comes back
                    // (after a mission or a campaign, the Mod Manager, the
                    // editor) and coming back loads no scene, so a scan bounded
                    // to the first ten minutes and to scene loads left the
                    // stock film on after a long campaign (16 Oct 2026 test).
                    Scan();
                }
                catch (Exception e) { film = null; Debug.LogWarning(Tag + "stopped: " + e.Message); }
            }
            if (pictures != null)
            {
                try { pictures.Tick(now); }
                catch (Exception e) { pictures = null; Debug.LogWarning(PictureLog.Tag + "stopped: " + e.Message); }
            }
            if (backdrops != null)
            {
                try { backdrops.Tick(now); }
                catch (Exception e) { backdrops = null; Debug.LogWarning(PictureSwap.Tag + "stopped: " + e.Message); }
            }
        }

        // The loading screen's picture, every frame after the game's own
        // Update and again just before the frame is drawn, for a picture set
        // in a LateUpdate that runs after this one (PictureSwap.Watch; a
        // second look in the same frame finds nothing new and costs one read).
        bool watchStopped;
        void LateUpdate() { WatchLoadScreen(); }
        void OnBeforeRender() { WatchLoadScreen(); }
        void OnDestroy() { Application.onBeforeRender -= OnBeforeRender; }

        void WatchLoadScreen()
        {
            if (backdrops == null || watchStopped) return;
            try { backdrops.Watch(Time.realtimeSinceStartup); }
            catch (Exception e) { watchStopped = true; Debug.LogWarning(PictureSwap.Tag + "loading screen watch stopped: " + e.Message); }
        }

        void Scan()
        {
            VideoPlayer[] players = UnityEngine.Object.FindObjectsByType<VideoPlayer>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (VideoPlayer vp in players)
            {
                // A player found before the game gives it its clip is looked at
                // again next time rather than written off for the session.
                if (vp == null || (vp.source == VideoSource.VideoClip && vp.clip == null)) continue;
                if (!seen.Add(vp.GetInstanceID())) continue;
                string clip = vp.clip != null ? vp.clip.name : "";
                bool menus = vp.source == VideoSource.VideoClip && vp.clip != null
                             && (!string.IsNullOrEmpty(pinned) ? clip == pinned : vp.isLooping);
                // Scanning all session, a mission that makes video players over
                // and over must not fill Player.log: the menu's own are always
                // written, the others up to fifty.
                if (!menus && ++unmatchedLogged > 50) continue;
                Debug.Log(Tag + "video player '" + PathOf(vp.transform) + "' in scene '" + vp.gameObject.scene.name
                          + "': source=" + vp.source + " clip='" + clip + "' url='" + vp.url + "' render="
                          + vp.renderMode + " loop=" + vp.isLooping + " playing=" + vp.isPlaying
                          + " audio=" + vp.audioOutputMode
                          + " tracks=" + (vp.clip != null ? vp.clip.audioTrackCount : 0));
                if (vp.source != VideoSource.VideoClip || vp.clip == null) continue;
                if (!string.IsNullOrEmpty(pinned))
                {
                    if (clip == pinned) Swap(vp);
                    continue;
                }
                if (!vp.isLooping) continue;
                if (string.IsNullOrEmpty(menuClip))
                {
                    menuClip = clip;
                    Debug.Log(Tag + "taking the looping clip '" + clip + "' as the main menu film");
                }
                if (clip == menuClip) Swap(vp);
            }
        }

        void Swap(VideoPlayer vp)
        {
            var s = new Swapped { Player = vp, Clip = vp.clip, Loop = vp.isLooping, Audio = vp.audioOutputMode };
            if (vp.audioOutputMode == VideoAudioOutputMode.Direct && vp.clip.audioTrackCount > 0)
            {
                // The menu's music may be the clip's own sound track: it goes on
                // playing from the game's clip on a second player with no picture.
                var go = new GameObject("SEST Menu sound");
                go.transform.SetParent(vp.transform, false);
                VideoPlayer snd = go.AddComponent<VideoPlayer>();
                snd.playOnAwake = false;
                snd.source = VideoSource.VideoClip;
                snd.clip = vp.clip;
                snd.renderMode = VideoRenderMode.APIOnly;
                snd.audioOutputMode = VideoAudioOutputMode.Direct;
                snd.isLooping = true;
                for (ushort i = 0; i < vp.clip.audioTrackCount; i++)
                    snd.SetDirectAudioVolume(i, vp.GetDirectAudioVolume(i));
                s.Sound = snd;
                seen.Add(snd.GetInstanceID());   // a later scan must not take it for the menu's player
            }
            swapped.Add(s);
            Point(vp);
            Debug.Log(Tag + "menu film now " + film + (s.Sound != null ? "; the game's sound track kept" : ""));
        }

        void Point(VideoPlayer vp)
        {
            bool play = vp.isPlaying || vp.playOnAwake;
            vp.Stop();
            vp.source = VideoSource.Url;
            vp.url = film;
            vp.isLooping = true;
            vp.audioOutputMode = VideoAudioOutputMode.None;
            vp.errorReceived -= OnError;
            vp.errorReceived += OnError;
            if (play) vp.Play();
        }

        // After the swap: a player gone with its scene is forgotten, one the
        // game has pointed back at its clip gets the SEST film again, and the
        // kept sound track plays and pauses with the picture.
        void Keep()
        {
            for (int i = swapped.Count - 1; i >= 0; i--)
            {
                Swapped s = swapped[i];
                if (s.Player == null)
                {
                    if (s.Sound != null) Destroy(s.Sound.gameObject);
                    swapped.RemoveAt(i);
                    continue;
                }
                if (s.Player.source != VideoSource.Url || s.Player.url != film)
                {
                    Debug.Log(Tag + "the game set its clip again; back to the SEST film");
                    Point(s.Player);
                }
                if (s.Sound != null)
                {
                    if (s.Player.isPlaying && !s.Sound.isPlaying) s.Sound.Play();
                    else if (!s.Player.isPlaying && s.Sound.isPlaying) s.Sound.Pause();
                }
            }
        }

        // Unity could not play the SEST film: every swapped player gets the
        // game's clip back as it was, and the plugin stands down.
        void OnError(VideoPlayer vp, string message)
        {
            Debug.LogWarning(Tag + "the SEST film did not play (" + message + "); the game's own film is back");
            film = null;
            foreach (Swapped s in swapped)
            {
                if (s.Sound != null) Destroy(s.Sound.gameObject);
                if (s.Player == null) continue;
                s.Player.errorReceived -= OnError;
                s.Player.Stop();
                s.Player.source = VideoSource.VideoClip;
                s.Player.clip = s.Clip;
                s.Player.isLooping = s.Loop;
                s.Player.audioOutputMode = s.Audio;
                s.Player.Play();
            }
            swapped.Clear();
        }

        void Configure()
        {
            string dir = PluginDir();
            if (dir == null) throw new Exception(IniName + " not found beside the plugin, in StreamingAssets or the Workshop folder");
            var ini = ReadIni(Path.Combine(dir, IniName));
            string v;
            if (ini.TryGetValue("Enabled", out v) && v.Trim() == "0")
            {
                Debug.Log(Tag + "off (Enabled=0 in " + IniName + ")");
                return;
            }
            // The line about Keel's Trust question is on unless TrustNotice=0;
            // it needs nothing else of the pack.
            if (!(ini.TryGetValue("TrustNotice", out v) && v.Trim() == "0")) trust = new TrustNotice(dir);
            else Debug.Log(TrustNotice.Tag + "off (TrustNotice=0 in " + IniName + ")");
            // The campaign map's tile guard is on unless TileGuard=0; it needs
            // nothing else of the pack.
            if (!(ini.TryGetValue("TileGuard", out v) && v.Trim() == "0")) TileGuard.Install();
            else Debug.Log(TileGuard.Tag + "off (TileGuard=0 in " + IniName + ")");
            // The pictures log is on unless Pictures=0; a missing film below
            // stops the swap, not the log.
            picturesOn = !(ini.TryGetValue("Pictures", out v) && v.Trim() == "0");
            if (!picturesOn) Debug.Log(Tag + "pictures log off (Pictures=0 in " + IniName + ")");
            // The backdrop swap is on unless Backdrops=0; it needs the pack's
            // own photographs, not the film.
            if (!(ini.TryGetValue("Backdrops", out v) && v.Trim() == "0"))
            {
                // CampaignArt is retired (24 Oct 2026): scenario, campaign and
                // briefing pictures and maps stay the game's and their mods'.
                if (ini.TryGetValue("CampaignArt", out v) && v.Trim() != "0")
                    Debug.Log(PictureSwap.Tag + "CampaignArt is retired and ignored; scenario pictures are left as they are");
                try { backdrops = PictureSwap.Create(dir); }
                catch (Exception e) { backdrops = null; Debug.LogWarning(PictureSwap.Tag + "not started: " + e.Message); }
            }
            else Debug.Log(PictureSwap.Tag + "off (Backdrops=0 in " + IniName + ")");
            string name = ini.TryGetValue("Film", out v) && v.Trim().Length > 0 ? v.Trim() : "sest_menu.mp4";
            string path = Path.Combine(dir, name);
            if (!File.Exists(path)) throw new Exception("film not found: " + path);
            if (ini.TryGetValue("ClipName", out v) && v.Trim().Length > 0) pinned = v.Trim();
            film = path;
            Debug.Log(Tag + "ready: " + film + (pinned != null ? " for clip '" + pinned + "'" : ""));
        }

        // The folder holding sest_menu.ini: beside this DLL when the loader
        // reports its path, else the pack's copy in StreamingAssets, else its
        // Workshop copy (any subscribed item carrying plugins/sest_menu.ini).
        static string PluginDir()
        {
            var tries = new List<string>();
            try
            {
                string loc = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(loc)) tries.Add(Path.GetDirectoryName(loc));
            }
            catch (Exception) { }
            tries.Add(Path.Combine(Path.Combine(Application.streamingAssetsPath, "SEST_Integration"), "plugins"));
            try
            {
                DirectoryInfo steamapps = new DirectoryInfo(Application.dataPath).Parent.Parent.Parent;
                string content = Path.Combine(Path.Combine(Path.Combine(steamapps.FullName, "workshop"), "content"), "1286220");
                foreach (string id in SestWorkshopIds) tries.Add(Path.Combine(Path.Combine(content, id), "plugins"));
                if (Directory.Exists(content))
                    foreach (string d in Directory.GetDirectories(content)) tries.Add(Path.Combine(d, "plugins"));
            }
            catch (Exception) { }
            foreach (string d in tries)
                if (File.Exists(Path.Combine(d, IniName))) return d;
            return null;
        }

        static Dictionary<string, string> ReadIni(string path)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[') continue;
                int eq = line.IndexOf('=');
                if (eq > 0) d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1);
            }
            return d;
        }

        internal static string PathOf(Transform t)
        {
            string p = t.name;
            for (Transform u = t.parent; u != null; u = u.parent) p = u.name + "/" + p;
            return p;
        }
    }

    // What the Trust notice decides, without Unity (tools/tests/
    // test_menu_trust_notice.py runs it): Keel's trusted list as its config
    // file holds it, and the game's mod list.
    public static class TrustNoticeRules
    {
        public const string PackId = "io.github.sest-hobby.mno-loader";
        public const string LoaderWorkshopId = "3857664985";
        public const string LoaderFile = "MNO.Preparer.dll";
        public const string Title = "MNO Loader is waiting for your OK";
        public const string Body = "Press Ctrl+Shift+K to open Keel's report, choose Trust beside MNO Loader, "
            + "then exit and start the game again. Until then some mods run without MNO's fixes.";

        // Keel's config line "TrustedCompatPacks = id=sha256, id=sha256": true
        // when it lists this pack with this exact file. A commented line, no
        // line, another hash or another pack is not trust.
        public static bool Trusted(string[] keelConfig, string packId, string sha256)
        {
            if (keelConfig == null || string.IsNullOrEmpty(sha256)) return false;
            foreach (string raw in keelConfig)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';' || line[0] == '[') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0 || line.Substring(0, eq).Trim() != "TrustedCompatPacks") continue;
                foreach (string entry in line.Substring(eq + 1).Split(','))
                {
                    int at = entry.IndexOf('=');
                    if (at <= 0) continue;
                    if (string.Equals(entry.Substring(0, at).Trim(), packId, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(entry.Substring(at + 1).Trim(), sha256, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            return false;
        }

        // The game's usersettings.ini, [LoadOrder]: true when the folder is
        // listed there and unticked ("ModNDirectory=folder,False,id"). Not
        // listed, no flag or no file is not "switched off": on the first
        // start after subscribing the list is empty, which is when the
        // notice is needed. Rows past NumberOfModFiles are leftovers the
        // game ignores.
        public static bool SwitchedOff(string[] userSettings, string folder)
        {
            if (userSettings == null) return false;
            bool inside = false, off = false, listed = false;
            int count = int.MaxValue;
            var rows = new List<KeyValuePair<int, string>>();
            foreach (string raw in userSettings)
            {
                string line = raw.Trim();
                if (line.StartsWith("[", StringComparison.Ordinal))
                {
                    // The first [LoadOrder] wins, as in the game.
                    if (inside) break;
                    inside = string.Equals(line, "[LoadOrder]", StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                int eq = line.IndexOf('=');
                if (!inside || eq <= 0) continue;
                string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                int n;
                if (key == "NumberOfModFiles") { if (int.TryParse(value, out n)) count = n; continue; }
                if (!key.StartsWith("Mod", StringComparison.Ordinal) || !key.EndsWith("Directory", StringComparison.Ordinal)) continue;
                if (!int.TryParse(key.Substring(3, key.Length - 12), out n)) continue;
                rows.Add(new KeyValuePair<int, string>(n, value));
            }
            foreach (KeyValuePair<int, string> row in rows)
            {
                if (row.Key > count) continue;
                string[] parts = row.Value.Split(',');
                if (!string.Equals(parts[0].Trim(), folder, StringComparison.OrdinalIgnoreCase)) continue;
                listed = true;
                off = parts.Length > 1 && string.Equals(parts[1].Trim(), "False", StringComparison.OrdinalIgnoreCase);
            }
            return listed && off;
        }

        public static string Sha256(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }

    // The line about Keel's Trust question (see 1.4.0 at the top). It looks
    // at three files and writes none: MNO Loader's MNO.Preparer.dll (its
    // SHA-256 is what Keel trusts), Keel's config and the game's mod list.
    // Shown from the first load screen until 90 s after the main menu is up,
    // ten minutes at most, and gone within five seconds of the player's
    // Trust; the next start looks again.
    public class TrustNotice
    {
        public const string Tag = "[SEST Trust] ";
        readonly string loader, keelConfig, userSettings;
        string sha; long shaLength; DateTime shaTime;
        TrustNoticeView view;
        GameObject host;
        float until, nextLook;
        bool said;

        public TrustNotice(string pluginDir)
        {
            var tries = new List<string>();
            // Beside the pack's own Workshop folder, else as a local mod.
            try { tries.Add(Path.Combine(Path.Combine(Directory.GetParent(pluginDir).Parent.FullName, TrustNoticeRules.LoaderWorkshopId), TrustNoticeRules.LoaderFile)); }
            catch (Exception) { }
            try
            {
                DirectoryInfo steamapps = new DirectoryInfo(Application.dataPath).Parent.Parent.Parent;
                tries.Add(Path.Combine(Path.Combine(Path.Combine(Path.Combine(Path.Combine(steamapps.FullName, "workshop"), "content"), "1286220"),
                    TrustNoticeRules.LoaderWorkshopId), TrustNoticeRules.LoaderFile));
            }
            catch (Exception) { }
            tries.Add(Path.Combine(Path.Combine(Application.streamingAssetsPath, "MNO-Loader"), TrustNoticeRules.LoaderFile));
            foreach (string t in tries) if (File.Exists(t)) { loader = t; break; }
            keelConfig = Path.Combine(Path.Combine(Path.Combine(new DirectoryInfo(Application.dataPath).Parent.FullName, "BepInEx"), "config"),
                "dev.sewerlabs.seapowerkeel.cfg");
            userSettings = Path.Combine(Application.persistentDataPath, "usersettings.ini");
        }

        public void Begin(GameObject on, float now)
        {
            host = on;
            until = now + 600f;
            if (loader == null) { Debug.Log(Tag + "MNO Loader is not installed; nothing to say"); until = 0f; return; }
            Look(now);
        }

        public void MenuUp(float now) { if (until > now + 90f) until = now + 90f; }

        // False when there is nothing more to do in this start.
        public bool Tick(float now)
        {
            if (now >= until)
            {
                Hide();
                return false;
            }
            if (now >= nextLook) Look(now);
            return true;
        }

        void Look(float now)
        {
            nextLook = now + 5f;
            bool waiting = Waiting();
            if (waiting && view == null)
            {
                view = host.AddComponent<TrustNoticeView>();
                if (!said) Debug.Log(Tag + "Keel's trusted list does not hold this MNO Loader (" + loader + ", SHA-256 " + sha
                    + "): telling the player where Keel's Trust button is");
                said = true;
            }
            else if (!waiting)
            {
                if (view != null) Debug.Log(Tag + "MNO Loader is trusted or switched off now; the line is gone");
                else if (!said) Debug.Log(Tag + "MNO Loader is trusted or switched off; nothing to say");
                Hide();
                if (!said) until = 0f;
                said = true;
            }
        }

        bool Waiting()
        {
            var file = new FileInfo(loader);
            if (!file.Exists) return false;
            if (sha == null || file.Length != shaLength || file.LastWriteTimeUtc != shaTime)
            {
                sha = TrustNoticeRules.Sha256(File.ReadAllBytes(loader));
                shaLength = file.Length;
                shaTime = file.LastWriteTimeUtc;
            }
            string[] settings = File.Exists(userSettings) ? File.ReadAllLines(userSettings) : null;
            if (TrustNoticeRules.SwitchedOff(settings, Path.GetFileName(Path.GetDirectoryName(loader)))) return false;
            string[] config = File.Exists(keelConfig) ? File.ReadAllLines(keelConfig) : null;
            return !TrustNoticeRules.Trusted(config, TrustNoticeRules.PackId, sha);
        }

        void Hide()
        {
            if (view != null) UnityEngine.Object.Destroy(view);
            view = null;
        }
    }

    // Draws the line; it exists only while there is something to say.
    public class TrustNoticeView : MonoBehaviour
    {
        GUIStyle title, body;
        Texture2D back;

        void Awake() { useGUILayout = false; }

        void OnDestroy() { if (back != null) Destroy(back); }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            float k = Mathf.Max(1f, Screen.height / 1080f);
            if (title == null)
            {
                back = new Texture2D(1, 1);
                back.SetPixel(0, 0, new Color(0.10f, 0.11f, 0.12f, 0.92f));
                back.Apply();
                title = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, wordWrap = true };
                title.normal.textColor = new Color(0.98f, 0.76f, 0.30f);
                body = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
                body.normal.textColor = new Color(0.92f, 0.92f, 0.92f);
            }
            title.fontSize = Mathf.RoundToInt(17f * k);
            body.fontSize = Mathf.RoundToInt(14f * k);
            float w = Mathf.Min(Screen.width * 0.5f, 820f * k), pad = 12f * k;
            float h1 = title.CalcHeight(new GUIContent(TrustNoticeRules.Title), w - 2f * pad);
            float h2 = body.CalcHeight(new GUIContent(TrustNoticeRules.Body), w - 2f * pad);
            var box = new Rect((Screen.width - w) / 2f, 14f * k, w, h1 + h2 + 2.5f * pad);
            GUI.DrawTexture(box, back);
            GUI.Label(new Rect(box.x + pad, box.y + pad, w - 2f * pad, h1), TrustNoticeRules.Title, title);
            GUI.Label(new Rect(box.x + pad, box.y + pad * 1.5f + h1, w - 2f * pad, h2), TrustNoticeRules.Body, body);
        }
    }

    // The campaign map's tile guard (TileGuard=1 in the ini, on unless 0).
    // Returning to a linear campaign's map from a finished mission, the map
    // recentres on the next mission while the mission scene is still
    // unloading, and drawing a tile then throws NullReferenceException in
    // SeapowerTileMap.RenderTileFromHeightmap, called from LoadTile. Noesis
    // catches it and the game puts up its error box; the rest of the
    // return-to-map step (selecting the next event) is cut short with it. Seen
    // on 16 Oct 2026 under Dynamic Campaign Mod 0.25.0, whose Harmony patch on
    // LoadTiles is in the stack; whether the game alone does it is not known.
    // The guard puts a Harmony finalizer on SeapowerTileMap.LoadTile: a
    // NullReferenceException there is logged and dropped, so that one tile is
    // skipped instead of the whole step failing; any other exception goes on
    // as before. HarmonyX is the copy BepInEx has already loaded, found by
    // name at run time, so nothing is referenced at compile time and the
    // guard installs nothing if it, the type or the method is missing. No
    // file of any other mod is touched. Not yet seen in game.
    public static class TileGuard
    {
        public const string Tag = "[SEST TileGuard] ";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                 BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        static int skipped;

        public static void Install()
        {
            try
            {
                Type harmonyType = null, methodType = null, mapType = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (harmonyType == null) harmonyType = asm.GetType("HarmonyLib.Harmony", false);
                    if (methodType == null) methodType = asm.GetType("HarmonyLib.HarmonyMethod", false);
                    if (mapType == null) mapType = asm.GetType("Seapower.SceneEditor.SeapowerTileMap", false);
                }
                if (harmonyType == null || methodType == null)
                {
                    Debug.Log(Tag + "not installed: HarmonyX is not loaded");
                    return;
                }
                if (mapType == null)
                {
                    Debug.Log(Tag + "not installed: no Seapower.SceneEditor.SeapowerTileMap in this game build");
                    return;
                }
                var targets = new List<MethodInfo>();
                foreach (var m in mapType.GetMethods(Any))
                    if (m.Name == "LoadTile" && !m.IsAbstract && !m.ContainsGenericParameters) targets.Add(m);
                if (targets.Count == 0)
                {
                    Debug.Log(Tag + "not installed: SeapowerTileMap has no LoadTile in this game build");
                    return;
                }
                // Harmony.Patch(MethodBase original, ..., HarmonyMethod finalizer, ...):
                // the overload with a finalizer parameter, every other argument null.
                MethodInfo patch = null;
                foreach (var m in harmonyType.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (m.Name != "Patch") continue;
                    var ps = m.GetParameters();
                    if (ps.Length < 2 || ps[0].ParameterType != typeof(MethodBase)) continue;
                    foreach (var p in ps)
                        if (p.Name == "finalizer" && p.ParameterType == methodType) { patch = m; break; }
                    if (patch != null) break;
                }
                var ctor = methodType.GetConstructor(new[] { typeof(MethodInfo) });
                if (patch == null || ctor == null)
                {
                    Debug.Log(Tag + "not installed: this HarmonyX has no Patch(..., finalizer) or HarmonyMethod(MethodInfo)");
                    return;
                }
                object harmony = Activator.CreateInstance(harmonyType, "io.github.sest-hobby.tile-guard");
                object finalizer = ctor.Invoke(new object[] {
                    typeof(TileGuard).GetMethod("Finalizer", BindingFlags.Static | BindingFlags.NonPublic) });
                foreach (var target in targets)
                {
                    var ps = patch.GetParameters();
                    var args = new object[ps.Length];
                    args[0] = target;
                    for (int i = 1; i < ps.Length; i++) args[i] = ps[i].Name == "finalizer" ? finalizer : null;
                    patch.Invoke(harmony, args);
                    Debug.Log(Tag + "guarding " + Describe(target));
                }
            }
            catch (Exception e)
            {
                if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
                Debug.LogWarning(Tag + "not installed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        // Harmony runs this after LoadTile with whatever it threw: null means
        // it is dropped, the exception itself that it goes on as before.
        static Exception Finalizer(Exception __exception)
        {
            if (!(__exception is NullReferenceException)) return __exception;
            skipped++;
            if (skipped <= 3)
                Debug.LogWarning(Tag + "map tile skipped (" + skipped + "): " + __exception.Message +
                                 "\n" + __exception.StackTrace);
            else if (skipped == 4)
                Debug.LogWarning(Tag + "further skipped tiles are counted, not logged");
            return null;
        }

        static string Describe(MethodInfo m)
        {
            var names = new List<string>();
            foreach (var p in m.GetParameters()) names.Add(p.ParameterType.Name);
            return m.DeclaringType.FullName + "." + m.Name + "(" + string.Join(", ", names.ToArray()) +
                   ") -> " + m.ReturnType.Name;
        }
    }

    // The game's limit on unit classes (1.4.1, 1 Jan 2027). While it loads, the
    // game numbers every unit file and, for each warship with more than one
    // loadout, one more class per named loadout (the "USS X, 1985 fit" rows of
    // its unit lists). Its contact classification holds 4,032 numbers; one more
    // and it stops on the loading screen ("The unit catalog contains 4040
    // classes, but classification supports at most 4032"). That happened to the
    // full MNO mod list on 1 Jan 2027, when one Required Item added destroyers.
    //
    // Under the limit this changes nothing. When the whole catalog would go
    // over, the last warships in the list get no rows of their own for their
    // named loadouts, as many as it takes. The ships stay, and so do their
    // loadouts, chosen on the ship as for any ship without such rows. The
    // numbers stay without gaps: the game indexes an array with them.
    public static class CatalogRules
    {
        public const int GameLimit = 4032;
        // Numbers left free.
        public const int Spare = 4;

        // next: the number this ship's first loadout would get. loadouts: how
        // many it has (the plain ones included, so at most too many). filesLeft:
        // unit files still to be numbered after this ship.
        public static bool Fits(int next, int loadouts, int filesLeft, int limit)
        {
            return next + loadouts + filesLeft <= limit - Spare;
        }
    }

    // Counts the unit files as the game lists them (GetIniNames) and decides
    // ship by ship (AppendLoadoutUnits). If the list could not be counted, the
    // rows are left out altogether rather than risk the limit.
    public static class CatalogGuard
    {
        public const string Tag = "[SEST Catalog] ";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                                 BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        static int limit = CatalogRules.GameLimit;
        static int files, seen, ships, rows;
        static bool numbering;
        static FieldInfo loadoutsField;

        public static void Install()
        {
            try
            {
                Type harmonyType = null, methodType = null, provider = null, utils = null, unit = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (harmonyType == null) harmonyType = asm.GetType("HarmonyLib.Harmony", false);
                    if (methodType == null) methodType = asm.GetType("HarmonyLib.HarmonyMethod", false);
                    if (provider == null) provider = asm.GetType("SeaPower.UnitMetadataProvider", false);
                    if (utils == null) utils = asm.GetType("SeaPower.ClassInfoUtils", false);
                    if (unit == null) unit = asm.GetType("SeaPower.SimpleObjectParameters", false);
                }
                MethodInfo list = provider == null ? null : provider.GetMethod("GetIniNames", Any);
                MethodInfo append = provider == null ? null : provider.GetMethod("AppendLoadoutUnits", Any);
                loadoutsField = unit == null ? null : unit.GetField("_loadouts", Any);
                if (harmonyType == null || methodType == null || list == null || append == null || loadoutsField == null
                    || list.ReturnType != typeof(IEnumerable<string>) || append.ReturnType != typeof(int)
                    || !HasParameters(append, "folder", "objectIni", "simpleParams", "unitId"))
                {
                    Debug.Log(Tag + "not installed: this game build numbers its units another way");
                    return;
                }
                var capacity = utils == null ? null : utils.GetProperty("BitCapacity", Any);
                if (capacity != null) limit = (int)capacity.GetValue(null, null);

                MethodInfo patch = null;
                foreach (var m in harmonyType.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                {
                    if (m.Name != "Patch") continue;
                    var ps = m.GetParameters();
                    if (ps.Length >= 3 && ps[0].ParameterType == typeof(MethodBase) && ps[1].Name == "prefix"
                        && ps[2].Name == "postfix") { patch = m; break; }
                }
                var ctor = methodType.GetConstructor(new[] { typeof(MethodInfo) });
                if (patch == null || ctor == null)
                {
                    Debug.Log(Tag + "not installed: this HarmonyX has no Patch(original, prefix, postfix)");
                    return;
                }
                object harmony = Activator.CreateInstance(harmonyType, "io.github.sest-hobby.catalog-guard");
                // The ship rule first: without the count it still keeps the game under its limit.
                Patch(harmony, patch, ctor, append, 1, "BeforeAppend");
                Patch(harmony, patch, ctor, list, 2, "AfterList");
                Debug.Log(Tag + "ready: the game numbers at most " + limit + " unit classes");
            }
            catch (Exception e)
            {
                if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
                Debug.LogWarning(Tag + "not installed: " + e.GetType().Name + ": " + e.Message);
            }
        }

        static bool HasParameters(MethodInfo m, params string[] names)
        {
            var ps = m.GetParameters();
            if (ps.Length != names.Length) return false;
            for (int i = 0; i < names.Length; i++) if (ps[i].Name != names[i]) return false;
            return true;
        }

        static void Patch(object harmony, MethodInfo patch, ConstructorInfo ctor, MethodInfo target, int slot, string mine)
        {
            var args = new object[patch.GetParameters().Length];
            args[0] = target;
            args[slot] = ctor.Invoke(new object[] { typeof(CatalogGuard).GetMethod(mine, BindingFlags.Static | BindingFlags.NonPublic) });
            patch.Invoke(harmony, args);
        }

        // The game lists four folders, then numbers what it listed. A list after
        // numbering began is a new load.
        static void AfterList(ref IEnumerable<string> __result)
        {
            if (__result != null) __result = Counted(__result);
        }

        static IEnumerable<string> Counted(IEnumerable<string> names)
        {
            if (numbering) { numbering = false; files = seen = ships = rows = 0; }
            foreach (string name in names) { files++; yield return name; }
        }

        // Called once for every unit file, in the order of the list.
        static bool BeforeAppend(string folder, object simpleParams, int unitId, ref int __result)
        {
            try
            {
                numbering = true;
                seen++;
                if (!string.Equals(folder, "vessels", StringComparison.OrdinalIgnoreCase))
                {
                    if (rows > 0 && string.Equals(folder, "biologic", StringComparison.OrdinalIgnoreCase)) Report();
                    return true;
                }
                var loadouts = simpleParams == null ? null : loadoutsField.GetValue(simpleParams) as System.Collections.ICollection;
                int n = loadouts == null ? 0 : loadouts.Count;
                if (n <= 1 || (files > 0 && CatalogRules.Fits(unitId, n, Math.Max(0, files - seen), limit))) return true;
                ships++;
                rows += n;
                __result = unitId;
                return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning(Tag + "a ship was left to the game: " + e.Message);
                return true;
            }
        }

        static void Report()
        {
            Debug.Log(Tag + files + " unit files, limit " + limit + ": the last " + ships + " warships with several loadouts have no rows of their own for them in the unit lists (up to "
                      + rows + " rows); the ships and their loadouts are all there");
            rows = 0;
        }
    }

    // The stock-pictures log. One pass writes, each line starting
    // "[SEST Pictures]":
    //   (a) every loaded Texture2D, RenderTexture and Sprite at least 256
    //       pixels each way (Resources.FindObjectsOfTypeAll), largest first:
    //       name, size, format;
    //   (b) every UnityEngine.UI Image or RawImage showing a texture. Those
    //       types are not in the reference package build_plugin.py compiles
    //       against (UnityEngine.Modules has no UnityEngine.UI), so they are
    //       found by name at run time;
    //   (c) NoesisGUI, the game's UI: from each NoesisView component's content
    //       down through Noesis' VisualTreeHelper, every Image or MediaElement
    //       and every element whose Background or Fill is an ImageBrush - the
    //       element's type and Name, the view it belongs to (the nearest
    //       ancestor that is a game class, say LoadScreenView), the Source
    //       (a BitmapImage's UriSource, a TextureSource's Unity texture), the
    //       property's binding path where BindingOperations.GetBinding has one
    //       (the review expects "BackgroundImage"), whether it is visible, its
    //       Opacity and its DataContext's type. Noesis is not referenced at
    //       compile time: all of it goes by reflection, and a member the
    //       game's build lacks is logged once ("skipped: ...") and passed over.
    // When: the first Update after start, 15 s later, every two minutes while
    // the ten-minute start window is open, 2 s and 20 s after each scene load
    // (scenes loading together share one pass), and once each time the Mod
    // Manager comes on screen - a Noesis element whose type or Name says
    // ModMenu or ModManager, looked for every 3 s while a scene named like
    // the menu's is loaded ('background', player.log 10 Oct 2026); at most
    // five such passes. Each part of a pass
    // writes at most 300 lines, then one "... N more" line; a pass walks at
    // most 20,000 Noesis elements. One part failing writes one line and the
    // others still run. Nothing is changed.
    public class PictureLog
    {
        public const string Tag = "[SEST Pictures] ";
        const int MinSize = 256;
        const int MaxLines = 300;
        const int MaxElements = 20000;
        const int ProbeElements = 3000;
        const int MaxModManagerPasses = 5;
        static readonly string[] BrushProps = { "Background", "Fill" };
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        class Due { public float At; public string Why; }
        struct Node { public object Element; public string Owner; }

        readonly List<Due> due = new List<Due>();
        readonly HashSet<string> skipped = new HashSet<string>();
        readonly Dictionary<string, Type> types = new Dictionary<string, Type>();
        readonly HashSet<string> absent = new HashSet<string>();   // component types not found; looked for again each pass
        readonly float periodicUntil;
        float nextPeriodic, nextProbe;
        bool started, modManagerUp;
        int passes, modManagerPasses, lines, dropped;

        public PictureLog(float startWindowEnd) { periodicUntil = startWindowEnd; }

        // A pass at the given time; scenes loading together share one.
        public void Schedule(float at, string why)
        {
            foreach (Due d in due) if (Mathf.Abs(d.At - at) < 1f) return;
            due.Add(new Due { At = at, Why = why });
        }

        // Called every half second by the swapper's Update: at most one pass
        // per call, else the Mod Manager probe.
        public void Tick(float now)
        {
            if (!started)
            {
                started = true;
                Schedule(now + 15f, "start +15s");
                nextPeriodic = now + 120f;
                Run("start", now);
                return;
            }
            for (int i = 0; i < due.Count; i++)
            {
                if (now < due[i].At) continue;
                string why = due[i].Why;
                due.RemoveAt(i);
                Run(why, now);
                return;
            }
            if (now <= periodicUntil && now >= nextPeriodic)
            {
                nextPeriodic = now + 120f;
                Run("periodic", now);
                return;
            }
            if (now >= nextProbe)
            {
                nextProbe = now + 3f;
                Probe(now);
            }
        }

        void Run(string why, float now)
        {
            passes++;
            absent.Clear();
            string head = "pass " + passes + " (" + why + ", " + now.ToString("F0") + " s after start)";
            Debug.Log(Tag + head + ":");
            int textures = 0, images = 0, views = 0, elements = 0, pictures = 0;
            string modManager = null;
            try { textures = LogTextures(); }
            catch (Exception e) { Debug.LogWarning(Tag + "textures not listed: " + e.Message); }
            try { images = LogUiImages(); }
            catch (Exception e) { Debug.LogWarning(Tag + "UI images not listed: " + e.Message); }
            try { views = LogNoesis(out elements, out pictures, out modManager); }
            catch (Exception e) { Debug.LogWarning(Tag + "Noesis views not listed: " + e.Message); }
            Debug.Log(Tag + head + " done: " + textures + " texture(s) of " + MinSize + " px or more, " + images + " UI image(s), "
                      + views + " Noesis view(s), " + elements + " element(s) walked, " + pictures + " picture element(s); Mod Manager "
                      + (modManager != null ? "on screen (" + modManager + ")" : "not seen"));
        }

        // (a) loaded textures, largest first.
        int LogTextures()
        {
            var items = new List<KeyValuePair<long, string>>();
            foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (t != null && t.width >= MinSize && t.height >= MinSize)
                    items.Add(Item(t.width, t.height, "texture2d '" + t.name + "' " + t.width + "x" + t.height + " " + t.format));
            foreach (RenderTexture t in Resources.FindObjectsOfTypeAll<RenderTexture>())
                if (t != null && t.width >= MinSize && t.height >= MinSize)
                    items.Add(Item(t.width, t.height, "rendertexture '" + t.name + "' " + t.width + "x" + t.height + " " + t.format));
            foreach (Sprite s in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (s == null) continue;
                int w = (int)s.rect.width, h = (int)s.rect.height;
                if (w >= MinSize && h >= MinSize)
                    items.Add(Item(w, h, "sprite '" + s.name + "' " + w + "x" + h + " of texture '" + (s.texture != null ? s.texture.name : "") + "'"));
            }
            items.Sort((a, b) => b.Key.CompareTo(a.Key));
            Begin();
            foreach (KeyValuePair<long, string> kv in items) Line(kv.Value);
            End("textures");
            return items.Count;
        }

        static KeyValuePair<long, string> Item(int w, int h, string line)
        {
            return new KeyValuePair<long, string>((long)w * h, line);
        }

        // (b) UnityEngine.UI images, by type name.
        int LogUiImages()
        {
            int n = 0;
            Begin();
            foreach (string typeName in new[] { "UnityEngine.UI.Image", "UnityEngine.UI.RawImage" })
            {
                Type t = FindType(typeName);
                if (t == null) { Skip(typeName + " (no such type is loaded)"); continue; }
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var c = o as Component;
                    var tex = Get(o, "mainTexture") as Texture;
                    if (c == null || tex == null) continue;
                    var sprite = Get(o, "sprite") as Sprite;
                    n++;
                    Line("ui " + t.Name + " '" + MenuFilmSwapper.PathOf(c.transform) + "' in scene '" + c.gameObject.scene.name
                         + "': texture '" + tex.name + "' " + tex.width + "x" + tex.height
                         + (sprite != null ? " sprite '" + sprite.name + "'" : "") + " active=" + c.gameObject.activeInHierarchy);
                }
            }
            End("UI images");
            return n;
        }

        // (c) the Noesis visual trees.
        int LogNoesis(out int elements, out int pictures, out string modManager)
        {
            elements = 0; pictures = 0; modManager = null;
            Type viewType; MethodInfo count, child;
            if (!NoesisApi(out viewType, out count, out child)) return 0;
            int views = 0;
            Begin();
            foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsByType(viewType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var c = o as Component;
                object root = Root(o);
                views++;
                Line("noesis view '" + (c != null ? MenuFilmSwapper.PathOf(c.transform) : o.name) + "' in scene '"
                     + (c != null ? c.gameObject.scene.name : "") + "': content "
                     + (root != null ? root.GetType().Name + " '" + Name(root) + "' DataContext=" + TypeName(Get(root, "DataContext")) : "null"));
                if (root == null) continue;
                var stack = new Stack<Node>();
                stack.Push(new Node { Element = root, Owner = root.GetType().Name });
                while (stack.Count > 0 && elements < MaxElements)
                {
                    Node n = stack.Pop();
                    elements++;
                    string type = n.Element.GetType().Name;
                    string owner = IsGameType(n.Element) ? type : n.Owner;
                    if (modManager == null && LooksLikeModManager(n.Element, type)) modManager = type + " '" + Name(n.Element) + "'";
                    if (Inspect(n.Element, type, owner)) pictures++;
                    foreach (object ch in Children(n.Element, count, child)) stack.Push(new Node { Element = ch, Owner = owner });
                }
                if (elements >= MaxElements) Debug.Log(Tag + "walk stopped at " + MaxElements + " elements");
            }
            End("Noesis elements");
            return views;
        }

        // Writes the element when it shows a picture: an Image or MediaElement,
        // or a Background or Fill that is an ImageBrush.
        bool Inspect(object el, string type, string owner)
        {
            bool hit = false;
            if (Derives(el, "Image") || Derives(el, "MediaElement"))
            {
                Line("noesis " + type + " '" + Name(el) + "' in " + owner + ": Source=" + Describe(Need(el, "Source"))
                     + Binding(el, "Source") + State(el));
                hit = true;
            }
            foreach (string prop in BrushProps)
            {
                object brush = Get(el, prop);
                if (brush == null || brush.GetType().Name != "ImageBrush") continue;
                Line("noesis " + type + " '" + Name(el) + "' in " + owner + ": " + prop + "=ImageBrush ImageSource="
                     + Describe(Need(brush, "ImageSource")) + Binding(brush, "ImageSource") + Binding(el, prop) + State(el));
                hit = true;
            }
            return hit;
        }

        // An ImageSource: a BitmapImage by its UriSource, a TextureSource by
        // its Unity texture, anything else by its ToString and size.
        string Describe(object src)
        {
            if (src == null) return "null";
            string t = src.GetType().Name;
            object uri = Get(src, "UriSource");
            if (uri != null) return t + " '" + uri + "'";
            var tex = Get(src, "Texture") as Texture;
            if (tex != null) return t + " texture '" + tex.name + "' " + tex.width + "x" + tex.height;
            object w = Get(src, "Width"), h = Get(src, "Height");
            return t + " '" + src + "'" + (w != null && h != null ? " " + w + "x" + h : "");
        }

        // " <prop> bound to '<path>'" when the dependency property has a
        // binding, "" when it has none or Noesis cannot be asked.
        string Binding(object target, string prop)
        {
            try
            {
                object dp = DependencyProperty(target.GetType(), prop + "Property");
                if (dp == null) { Skip(target.GetType().Name + "." + prop + "Property (no such dependency property)"); return ""; }
                Type ops = FindType("Noesis.BindingOperations");
                MethodInfo get = ops != null ? Method(ops, "GetBinding", 2) : null;
                if (get == null) { Skip("Noesis.BindingOperations.GetBinding (no such method)"); return ""; }
                object b = get.Invoke(null, new object[] { target, dp });
                if (b == null) return "";
                object path = Get(b, "Path");
                object text = path != null ? Get(path, "Path") : null;
                return " " + prop + " bound to '" + (text ?? path ?? b) + "'";
            }
            catch (Exception e) { Skip("GetBinding " + target.GetType().Name + "." + prop + ": " + Inner(e)); return ""; }
        }

        string State(object el)
        {
            return " visible=" + Str(Get(el, "IsVisible")) + " opacity=" + Str(Get(el, "Opacity"))
                   + " DataContext=" + TypeName(Get(el, "DataContext"));
        }

        // The element's visual children through VisualTreeHelper, last first
        // so a stack walks them in order.
        List<object> Children(object el, MethodInfo count, MethodInfo child)
        {
            var list = new List<object>();
            int k;
            try { k = (int)count.Invoke(null, new object[] { el }); }
            catch (Exception e) { Skip("VisualTreeHelper.GetChildrenCount on " + el.GetType().Name + ": " + Inner(e)); return list; }
            for (int i = k - 1; i >= 0; i--)
            {
                try
                {
                    object ch = child.Invoke(null, new object[] { el, i });
                    if (ch != null) list.Add(ch);
                }
                catch (Exception e) { Skip("VisualTreeHelper.GetChild on " + el.GetType().Name + ": " + Inner(e)); break; }
            }
            return list;
        }

        // A NoesisView's content: its Content, else its View's Content.
        object Root(object view)
        {
            object root = Get(view, "Content");
            if (root == null)
            {
                object v = Get(view, "View");
                if (v != null) root = Get(v, "Content");
            }
            if (root == null && Prop(view.GetType(), "Content") == null && Prop(view.GetType(), "View") == null)
                Skip(view.GetType().Name + ".Content and .View (no such members)");
            return root;
        }

        bool NoesisApi(out Type viewType, out MethodInfo count, out MethodInfo child)
        {
            count = null; child = null;
            viewType = FindComponentType("NoesisView");
            Type helper = FindType("Noesis.VisualTreeHelper");
            if (viewType == null) Skip("NoesisView (no such component type is loaded)");
            if (helper == null) Skip("Noesis.VisualTreeHelper (no such type is loaded)");
            if (viewType == null || helper == null) return false;
            count = Method(helper, "GetChildrenCount", 1);
            child = Method(helper, "GetChild", 2);
            if (count == null) Skip("Noesis.VisualTreeHelper.GetChildrenCount (no such method)");
            if (child == null) Skip("Noesis.VisualTreeHelper.GetChild (no such method)");
            return count != null && child != null;
        }

        // Every 3 s while a scene named like the menu's is loaded: a
        // breadth-first look through the Noesis views for a Mod Manager
        // element, and one pass when it has just appeared.
        void Probe(float now)
        {
            if (!MenuSceneLoaded()) { modManagerUp = false; return; }
            Type viewType; MethodInfo count, child;
            if (!NoesisApi(out viewType, out count, out child)) return;
            string found = null;
            int seen = 0;
            foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsByType(viewType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                object root = Root(o);
                if (root == null) continue;
                var queue = new Queue<object>();
                queue.Enqueue(root);
                while (queue.Count > 0 && found == null && seen < ProbeElements)
                {
                    object el = queue.Dequeue();
                    seen++;
                    string type = el.GetType().Name;
                    if (LooksLikeModManager(el, type)) { found = type + " '" + Name(el) + "'"; break; }
                    foreach (object ch in Children(el, count, child)) queue.Enqueue(ch);
                }
                if (found != null) break;
            }
            if (found == null) { modManagerUp = false; return; }
            if (modManagerUp) return;
            modManagerUp = true;
            if (modManagerPasses < MaxModManagerPasses) { modManagerPasses++; Run("Mod Manager on screen: " + found, now); }
            else Skip("further Mod Manager passes (" + MaxModManagerPasses + " written)");
        }

        static bool MenuSceneLoaded()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                string n = SceneManager.GetSceneAt(i).name;
                if (n == null) continue;
                n = n.ToLowerInvariant();
                if (n.Contains("background") || n.Contains("menu")) return true;
            }
            return false;
        }

        // The Mod Manager's own view, by type or Name; the main menu's button
        // to it (ButtonModManager_Click in the XAML) does not count.
        static bool LooksLikeModManager(object el, string type)
        {
            string t = type.ToLowerInvariant();
            if (t.Contains("modmenu") || t.Contains("modmanager")) return true;
            if (t.Contains("button") || t.Contains("text") || t == "run") return false;
            string n = Name(el).ToLowerInvariant();
            return n.Contains("modmenu") || n.Contains("modmanager");
        }

        // --- line budget and the once-per-run notes ---------------------------
        void Begin() { lines = 0; dropped = 0; }
        void Line(string s) { if (++lines <= MaxLines) Debug.Log(Tag + s); else dropped++; }
        void End(string what) { if (dropped > 0) Debug.Log(Tag + "... " + dropped + " more " + what); }
        void Skip(string what) { if (skipped.Add(what)) Debug.Log(Tag + "skipped: " + what); }

        // --- reflection, every call guarded -----------------------------------
        static string Name(object el) { return (Get(el, "Name") as string) ?? ""; }
        static string TypeName(object o) { return o == null ? "null" : o.GetType().Name; }
        static string Str(object o) { return o == null ? "?" : o.ToString(); }

        static string Inner(Exception e)
        {
            return e is TargetInvocationException && e.InnerException != null ? e.InnerException.Message : e.Message;
        }

        // A game class, as against one of Noesis' own: the view a picture
        // belongs to.
        static bool IsGameType(object el)
        {
            string ns = el.GetType().Namespace;
            return ns == null || !ns.StartsWith("Noesis");
        }

        static bool Derives(object el, string noesisType)
        {
            for (Type t = el.GetType(); t != null; t = t.BaseType)
                if (t.Name == noesisType && t.Namespace == "Noesis") return true;
            return false;
        }

        // A property by name; the most derived one when a type hides another's.
        static PropertyInfo Prop(Type t, string name)
        {
            try { return t.GetProperty(name, Any); }
            catch (AmbiguousMatchException)
            {
                foreach (PropertyInfo p in t.GetProperties(Any)) if (p.Name == name) return p;
                return null;
            }
        }

        // A property's value, null when the object has no such property or
        // reading it throws.
        static object Get(object o, string prop)
        {
            if (o == null) return null;
            try
            {
                PropertyInfo p = Prop(o.GetType(), prop);
                return p != null && p.CanRead ? p.GetValue(o, null) : null;
            }
            catch (Exception) { return null; }
        }

        // The same, for a member the pass counts on: missing or failing, it is
        // noted once.
        object Need(object o, string prop)
        {
            if (o == null) return null;
            PropertyInfo p = Prop(o.GetType(), prop);
            if (p == null || !p.CanRead) { Skip(o.GetType().Name + "." + prop + " (no such member)"); return null; }
            try { return p.GetValue(o, null); }
            catch (Exception e) { Skip(o.GetType().Name + "." + prop + ": " + Inner(e)); return null; }
        }

        static object DependencyProperty(Type t, string name)
        {
            const BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy;
            PropertyInfo p = t.GetProperty(name, f);
            if (p != null) return p.GetValue(null, null);
            FieldInfo fi = t.GetField(name, f);
            return fi != null ? fi.GetValue(null) : null;
        }

        static MethodInfo Method(Type t, string name, int args)
        {
            foreach (MethodInfo m in t.GetMethods(Any))
                if (m.Name == name && m.GetParameters().Length == args) return m;
            return null;
        }

        Type FindType(string fullName)
        {
            Type t;
            if (types.TryGetValue(fullName, out t)) return t;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { t = a.GetType(fullName, false); }
                catch (Exception) { t = null; }
                if (t != null) { types[fullName] = t; return t; }
            }
            return null;
        }

        // A MonoBehaviour by its bare name, any namespace, any assembly but
        // the runtime's own. Reading every assembly's types is the one costly
        // lookup here, so a miss is remembered until the next pass.
        Type FindComponentType(string name)
        {
            Type t;
            if (types.TryGetValue(name, out t)) return t;
            if (absent.Contains(name)) return null;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string an = a.GetName().Name ?? "";
                if (an.StartsWith("System") || an.StartsWith("mscorlib") || an.StartsWith("UnityEngine") || an.StartsWith("Unity.")) continue;
                Type[] all;
                try { all = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { all = e.Types; }
                catch (Exception) { continue; }
                foreach (Type c in all)
                    if (c != null && c.Name == name && typeof(MonoBehaviour).IsAssignableFrom(c)) { types[name] = c; return c; }
            }
            absent.Add(name);
            return null;
        }
    }

    // SEST photographs in place of every other backdrop picture. The game
    // names a texture it loads from a file by the file's full path; one whose
    // path runs through a ui/backgrounds folder and not through the SEST
    // pack is a
    // backdrop from the base game or another mod. Each is painted over once
    // with one of the pack's own photographs (its ui/backgrounds pictures),
    // picked by the texture's name so the same picture always gets the same
    // photo, cropped to its shape and scaled to its size, and written back
    // into the same texture: whatever the game's UI shows it in shows the
    // photo. A texture that cannot be written (not readable, compressed) is
    // left as it is and named once in the log. Looked for every second for
    // the whole session: the game loads a backdrop when it first shows it.
    // The loading screen's own picture is also watched every frame (Watch):
    // found only by the one-second look it was on screen first, for as long
    // as a load held the game (16 Oct 2026: stock pictures while a saved
    // campaign loaded).
    public class PictureSwap
    {
        public const string Tag = "[SEST Backdrops] ";
        const int MaxLogged = 200;

        readonly List<string> photos = new List<string>();
        readonly HashSet<int> done = new HashSet<int>();
        float next;
        int swappedCount, logged;

        PictureSwap(List<string> files) { photos = files; }

        // The pack's photographs: ui/backgrounds beside the plugins folder.
        public static PictureSwap Create(string pluginDir)
        {
            string pack = Directory.GetParent(pluginDir).FullName;
            string dir = Path.Combine(Path.Combine(pack, "ui"), "backgrounds");
            var files = new List<string>();
            if (Directory.Exists(dir))
                foreach (string f in Directory.GetFiles(dir))
                {
                    string e = Path.GetExtension(f).ToLowerInvariant();
                    if (e == ".png" || e == ".jpg" || e == ".jpeg") files.Add(f);
                }
            files.Sort(StringComparer.OrdinalIgnoreCase);
            if (files.Count == 0) throw new Exception("no SEST photographs in " + dir);
            Debug.Log(Tag + "ready: " + files.Count + " SEST photographs from " + dir
                      + "; backdrops only, campaign and mission pictures left alone");
            return new PictureSwap(files);
        }

        public void Tick(float now)
        {
            if (now < next) return;
            next = now + 1f;
            ScanAll();
        }

        void ScanAll()
        {
            foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
            {
                if (t == null || !done.Add(t.GetInstanceID())) continue;
                if (!Wanted(t.name)) continue;
                Paint(t);
            }
        }

        // The game shows a loading picture by setting the LoadScreen view
        // model's BackgroundImage (the loading screen's Grid binds its
        // background to it), and draws it in the same frame, often just
        // before a long load holds the next one. Read here in LateUpdate,
        // after the game's Update and before the frame is drawn, a new
        // picture is painted before it is ever on screen. The view model is
        // found by reflection from the NoesisView whose content is the
        // LoadScreenView; nothing of the game's is referenced or patched.
        object loadScreen;
        PropertyInfo backgroundProp;
        object lastBackground;
        float nextFind, changeWindow;
        int changes;
        Type viewType;
        bool viewTypeMissing, watchNoted, missingNoted;

        public void Watch(float now)
        {
            // Looked for again every two seconds, so a new view model the game
            // gives a later loading screen is followed, not a stale one.
            if (loadScreen == null || now >= nextFind)
            {
                if (loadScreen == null && now < nextFind) return;
                nextFind = now + 2f;
                if (!FindLoadScreen()) { loadScreen = null; return; }
            }
            object bg;
            try { bg = backgroundProp.GetValue(loadScreen, null); }
            catch (Exception) { loadScreen = null; return; }
            if (ReferenceEquals(bg, lastBackground)) return;
            lastBackground = bg;
            // A getter that builds a new object on every read would look like a
            // new picture every frame and run the full look every frame: more
            // than ten in a second and the watch stands down.
            if (now - changeWindow >= 1f) { changeWindow = now; changes = 0; }
            if (++changes > 10)
            {
                loadScreen = null; viewType = null; viewTypeMissing = true;
                Note("loading screen watch off: BackgroundImage gives a new object on every read; left to the one-second look");
                return;
            }
            if (bg == null) return;
            // A new picture: its texture is loaded by now. A TextureSource does
            // not hand its texture back in this game (the 16 Oct log describes
            // it by size only), so every texture is looked at now, in this
            // frame, rather than at the next one-second look.
            Texture2D t = Member(bg, "Texture") as Texture2D;
            if (t != null)
            {
                if (done.Add(t.GetInstanceID()) && Wanted(t.name)) Paint(t);
                return;
            }
            ScanAll();
        }

        bool FindLoadScreen()
        {
            if (viewType == null)
            {
                if (viewTypeMissing) return false;
                viewType = ComponentType("NoesisView");
                if (viewType == null) { viewTypeMissing = true; Note("loading screen not watched: no NoesisView component type is loaded"); return false; }
            }
            foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsByType(viewType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                object root = Member(o, "Content") ?? Member(Member(o, "View"), "Content");
                if (root == null || root.GetType().Name != "LoadScreenView") continue;
                object dc = Member(root, "DataContext");
                if (dc == null) continue;
                PropertyInfo p = PropertyOf(dc.GetType(), "BackgroundImage");
                if (p == null || !p.CanRead)
                {
                    if (!missingNoted) { missingNoted = true; Note("loading screen not watched: " + dc.GetType().Name + " has no BackgroundImage"); }
                    continue;
                }
                if (!ReferenceEquals(dc, loadScreen)) lastBackground = null;
                loadScreen = dc;
                backgroundProp = p;
                if (!watchNoted)
                {
                    watchNoted = true;
                    var names = new List<string>();
                    foreach (PropertyInfo q in dc.GetType().GetProperties(AnyMember)) names.Add(q.Name + ":" + q.PropertyType.Name);
                    Note("watching the loading screen's picture (" + dc.GetType().Name + ".BackgroundImage) every frame; its members: "
                         + string.Join(", ", names.ToArray()));
                }
                return true;
            }
            return false;
        }

        const BindingFlags AnyMember = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static PropertyInfo PropertyOf(Type t, string name)
        {
            try { return t.GetProperty(name, AnyMember); }
            catch (AmbiguousMatchException)
            {
                foreach (PropertyInfo p in t.GetProperties(AnyMember)) if (p.Name == name) return p;
                return null;
            }
        }

        static object Member(object o, string name)
        {
            if (o == null) return null;
            try
            {
                PropertyInfo p = PropertyOf(o.GetType(), name);
                return p != null && p.CanRead ? p.GetValue(o, null) : null;
            }
            catch (Exception) { return null; }
        }

        // A MonoBehaviour type by its bare name in any assembly but the
        // runtime's and Unity's own; looked up once.
        static Type ComponentType(string name)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string an = a.GetName().Name ?? "";
                if (an.StartsWith("System") || an.StartsWith("mscorlib") || an.StartsWith("UnityEngine") || an.StartsWith("Unity.")) continue;
                Type[] all;
                try { all = a.GetTypes(); }
                catch (ReflectionTypeLoadException e) { all = e.Types; }
                catch (Exception) { continue; }
                foreach (Type c in all)
                    if (c != null && c.Name == name && typeof(MonoBehaviour).IsAssignableFrom(c)) return c;
            }
            return null;
        }

        // A file path through a backdrop folder, not the SEST pack's.
        bool Wanted(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < 8) return false;
            string n = name.Replace('\\', '/').ToLowerInvariant();
            if (n.IndexOf(":/", StringComparison.Ordinal) < 0 && !n.StartsWith("/")) return false;   // not a file
            if (!(n.EndsWith(".png") || n.EndsWith(".jpg") || n.EndsWith(".jpeg"))) return false;
            if (n.Contains("/sest_integration/") || n.Contains("/3849057685/") || n.Contains("/3812461539/")) return false;
            // Menu backdrops and loading screens only. Anything in a campaigns
            // or missions folder (title art, briefing pictures, maps) is the
            // scenario's own and is never painted over.
            if (n.Contains("/campaigns/") || n.Contains("/missions/")) return false;
            return n.Contains("/ui/backgrounds/");
        }

        void Paint(Texture2D target)
        {
            string photo = photos[(int)((uint)StableHash(target.name) % (uint)photos.Count)];
            try
            {
                if (!target.isReadable) { Note("left as it is (not readable): " + target.name); return; }
                var src = new Texture2D(2, 2, TextureFormat.RGB24, false);
                try
                {
                    if (!ImageConversion.LoadImage(src, File.ReadAllBytes(photo), false))
                    { Note("photo not read: " + photo); return; }
                    Color32[] pixels = Fit(src.GetPixels32(), src.width, src.height, target.width, target.height);
                    target.SetPixels32(pixels);
                    target.Apply(false);
                }
                finally { UnityEngine.Object.Destroy(src); }
                swappedCount++;
                Note("SEST photo " + Path.GetFileName(photo) + " in place of " + target.name
                     + " (" + target.width + "x" + target.height + "); " + swappedCount + " so far");
            }
            catch (Exception e) { Note("left as it is (" + e.Message + "): " + target.name); }
        }

        // The photo cropped to the target's shape around its centre, then
        // scaled to its size (nearest pixel; rows bottom-up, as Unity's are).
        static Color32[] Fit(Color32[] src, int sw, int sh, int tw, int th)
        {
            double want = (double)tw / th, have = (double)sw / sh;
            int cw = sw, ch = sh, cx = 0, cy = 0;
            if (have > want) { cw = Math.Max(1, (int)Math.Round(sh * want)); cx = (sw - cw) / 2; }
            else if (have < want) { ch = Math.Max(1, (int)Math.Round(sw / want)); cy = (sh - ch) / 2; }
            var dst = new Color32[tw * th];
            for (int y = 0; y < th; y++)
            {
                int sy = cy + (int)((long)y * ch / th);
                int row = sy * sw, drow = y * tw;
                for (int x = 0; x < tw; x++)
                    dst[drow + x] = src[row + cx + (int)((long)x * cw / tw)];
            }
            return dst;
        }

        // FNV-1a of the lower-case name: the same picture gets the same photo
        // in every session.
        static int StableHash(string s)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in s.ToLowerInvariant()) { h ^= c; h *= 16777619; }
                return (int)h;
            }
        }

        void Note(string s)
        {
            if (logged < MaxLogged) Debug.Log(Tag + s);
            else if (logged == MaxLogged) Debug.Log(Tag + "further lines not written");
            logged++;
        }
    }
}
