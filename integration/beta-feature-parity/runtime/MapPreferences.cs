using System;
using System.IO;
using System.Reflection;
using UnityEngine;


namespace Sest.RuntimeFixes;

// These keys affect map presentation only. Keep simulation time and illumination untouched.
internal static class MapPreferences
{
    private static Assembly game;
    private static int topo;
    private static string save;
    private static MethodInfo unit, set;
    private static FieldInfo filtered;
    private static object layer;
    private static bool groupOff, topoAttached, groupAttached, links, failed;
    private static float next;
    private static int tries;
    private static bool visible=true;
    private static int lastFrame=-1;
    private static bool Reviewed(Assembly a,string[] known) =>
        Array.IndexOf(known, Api.FileSha256Hex(AnchorChain.BetaAssemblyPolicy.OriginalLocation(a))) >= 0;
    internal static void Install(Assembly native)
    {
        game = native;
        save = Path.Combine(Application.persistentDataPath,"SEST","map-style-122.txt");
        if (File.Exists(save) && new FileInfo(save).Length < 12)
            topo = Parse(File.ReadAllText(save).Trim());
        Api.Postfix(Api.Method(Api.Type(game,"SeaPower.GameMain"),"Update",typeof(void)), typeof(MapPreferences), nameof(Tick), "io.github.sest-hobby.map-style");
    }
    internal static int Parse(string s) => s=="Light" ? 1 : s=="Dark" ? 2 : 0;
    private static void Stock(string mode)
    {
        Type settings = game.GetType("SeaPower.LiveMap.MapThemeSettings", true);
        MethodInfo get = settings.GetMethod("Shared",Api.All);
        foreach (string id in new[]{"Tactical","LinearCampaign","InstantAction","Editor"})
        {
            var key = settings.GetField(id,Api.All)?.GetValue(null) as string;
            if (string.IsNullOrEmpty(key)) continue;
            object model = get.Invoke(null,new object[]{key});
            PropertyInfo prop = model.GetType().GetProperty("Theme",Api.All);
            prop.SetValue(model,Enum.Parse(prop.PropertyType,mode),null);
        }
        Api.Log("Stock map theme " + mode);
    }
    internal static void Tick()
    {
        MenuFit.Tick();
        if (failed || NoesisTeardown.InProgress) return;
        try
        {
            float now = Time.realtimeSinceStartup;
            if (tries < 60 && now >= next && (!links || !topoAttached || !groupAttached))
            {
                next=now+3; tries++;
                Bind();
            }
            if (!(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl))) return;
            bool alt=Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt);
            bool shift=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            if (alt==shift) return;
            // Ctrl+Alt+G from 1.2.3: Pop-Out Windows 2.1 uses Ctrl+Shift+G (the key of 1.2.2) for its glass mode.
            if (alt && Input.GetKeyDown(KeyCode.G) && layer!=null)
            {
                layer.GetType().GetProperty("Visible",Api.All).SetValue(layer,!TacticalMapHost.Visible(layer),null);
                return;
            }
            string mode=Input.GetKeyDown(KeyCode.D)?"Light":Input.GetKeyDown(KeyCode.N)?"Dark":Input.GetKeyDown(KeyCode.A)?"Auto":null;
            if (mode==null) return;
            if (shift) Stock(mode);
            else if(topoAttached)
            {
                topo=Parse(mode);
                Directory.CreateDirectory(Path.GetDirectoryName(save));
                File.WriteAllText(save,mode);
                Api.Log("Topographic map theme " + mode);
            }
        }
        catch(Exception ex) { failed=true; Api.LogFailure("Map shortcuts paused",ex); }
    }
    private static void Bind()
    {
        if (!links && typeof(Noesis.GUI).GetField("_initialized",Api.All)?.GetValue(null) is bool ready && ready)
        {
            links=true;
            try { StoresLinks.Install(); } catch(Exception ex) { Api.LogFailure("Stores links unavailable",ex); }
            try { MenuFit.Install(); } catch(Exception ex) { Api.LogFailure("menu fit unavailable",ex); }
        }
        if (groupAttached && topoAttached) return;
        foreach(var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if(a.IsDynamic) continue;
            var name=a.GetName().Name;
            if (!topoAttached && name=="SeaPowerTopo")
            {
                topoAttached=true;
                try {
                    if (!Reviewed(a,AuthorImages.SeaPowerTopo)) throw new InvalidOperationException("Unknown Topographic Map build");
                    foreach (string type in new[]{"MapSceneRef","FlatMapRef"})
                    {
                        var m=a.GetType("SeaPowerTopo.Render."+type,true).GetMethod("get_Dark",Api.All);
                        if(m==null||m.ReturnType!=typeof(bool)||m.GetParameters().Length!=0) continue;
                        Api.Postfix(m,typeof(MapPreferences),nameof(Shade),"io.github.sest-hobby.topo-style");
                    }
                } catch(Exception ex){Api.LogFailure("Topo style unavailable",ex);}
            }
            if(!groupAttached && name=="SeaPowerSquadPanel")
            {
                groupAttached=true;
                try {
                    if (!Reviewed(a,AuthorImages.SeaPowerSquadPanel)) throw new InvalidOperationException("Unknown Group Manager build");
                    var t=a.GetType("SeaPowerSquadPanel.SquadRow",true);
                    var m=t.GetMethod("ApplyWindowState",Api.All,null,new[]{typeof(bool),typeof(int)},null);
                    unit=t.GetMethod("get_Unit",Api.All);
                    filtered=t.GetField("_filtered",Api.All);
                    set=filtered.FieldType.GetMethod("Set",Api.All,null,new[]{typeof(object)},null);
                    if(m==null||unit==null||set==null) throw new MissingMemberException("Group Manager rows");
                    TacticalMapHost.Bind(game);
                    Api.Postfix(m,typeof(MapPreferences),nameof(Filter),"io.github.sest-hobby.ground-rows");
                } catch(Exception ex){Api.LogFailure("Ground filter unavailable",ex);}
            }
        }
    }
    // SEST UI Follow-up's ground-unit and base buttons in Group Manager's filter
    // row (1.2.3) keep this Layers entry in step with them: off when both are
    // off, on otherwise, and both follow it when it or Ctrl+Alt+G changes.
    // Null until Group Manager's rows have run once on a reviewed image.
    internal static bool? GroundRows => layer == null || groupOff ? (bool?)null : TacticalMapHost.Visible(layer);
    internal static void SetGroundRows(bool shown)
    {
        if (layer == null || groupOff || TacticalMapHost.Visible(layer) == shown) return;
        layer.GetType().GetProperty("Visible",Api.All).SetValue(layer,shown,null);
    }
    internal static void Shade(ref bool __result)
    {
        if(topo!=0) __result=topo==2;
    }
    internal static void Filter(object __instance)
    {
        if(groupOff || NoesisTeardown.InProgress) return;
        try
        {
            if(layer==null) layer=TacticalMapHost.EnsureLayer("MNO_GROUND_ROWS","Group Manager - Ground units",615,out _);
            // The author's normal refresh restores ground visibility before this postfix.
            if(layer==null) return;
            if(lastFrame!=Time.frameCount) { lastFrame=Time.frameCount; visible=TacticalMapHost.Visible(layer); }
            if(visible) return;
            object target=filtered.GetValue(__instance);
            if(target!=null && unit.Invoke(__instance,null) is SeaPower.LandUnit)
                set.Invoke(target,new object[]{Noesis.Visibility.Collapsed});
        }
        catch(Exception ex){groupOff=true;Api.LogFailure("Ground filter disabled",ex);}
    }
}
