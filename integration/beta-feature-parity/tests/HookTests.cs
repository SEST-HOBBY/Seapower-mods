using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

static class HookTests
{
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool ok, string why) { checks++; if (!ok) throw new Exception(why); }
    static List<CodeInstruction> Body(MethodInfo m) { return PatchProcessor.GetOriginalInstructions(m, (ILGenerator)null); }
    static MethodInfo M(Assembly a, string type, string name) { return a.GetType(type, true).GetMethod(name, All); }
    static string Sha(string path)
    {
        using (var stream = File.OpenRead(path)) using (var sha = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
    // The UI accepts the reviewed Pop-Out images (data/author-images.json:
    // 2.0.1, 2.1.0), the captured one among them. Its pop-out
    // control is the "popout" entry of a shared title menu; the stock Formation
    // Manager must recognise that entry. 1.3.0's TitleMenu.Set also skips other
    // mods' windows (TitleMenu.Ours), so the runtime answers Ours for F11.
    static void PopOutTitleMenu(Assembly runtime, Assembly ui, Assembly pop)
    {
        const string PopOut123 = "6f3668aaebe366f4fecc3de5af6a1479f1765d50f176b2bd68b3434191ce3ce5";
        string actual = Sha(pop.Location);
        var surface = ui.GetType("Sest.UiFixes.ContactsSurfaceFix", true);
        var accepted = (string[])surface.GetField("PopOutHashes", All).GetValue(null);
        Check(accepted.Contains(actual) && accepted.All(h => h.Length == 64),
            "UI accepts the captured Pop-Out Windows image, one of the reviewed images");
        Check((string)surface.GetMethod("RequirePopOut", All).Invoke(null, new object[] { pop }) == actual, "Contacts surface, Formation UI and compass gates admit the captured Pop-Out image");
        bool rejected = false;
        try { ui.GetType("Sest.UiFixes.ContactsFix", true).GetMethod("RequireAny", All).Invoke(null, new object[] { pop, new[] { PopOut123 } }); }
        catch (TargetInvocationException e) when (e.InnerException is InvalidOperationException) { rejected = true; }
        Check(rejected, "Any other Pop-Out image (here the former 1.2.3 pin) is refused");
        var known = (string[][])ui.GetType("Sest.UiFixes.DiagnosticModules", true).GetField("Known", All).GetValue(null);
        Check(known.Single(k => k[0] == "SeaPowerPopOut").Skip(1).SequenceEqual(accepted), "Timing observations accept the same Pop-Out image");

        var formation = ui.GetType("Sest.UiFixes.FormationUiMode", true);
        formation.GetMethod("BindTitleMenu", All).Invoke(null, new object[] { pop });
        Check(formation.GetField("titleEntries", All).GetValue(null) != null && formation.GetField("titleEntryId", All).GetValue(null) != null &&
            formation.GetField("titleLookup", All).GetValue(null) != null, "Formation UI mode binds Pop-Out's title-menu entries");
        var add = Body(M(pop, "SeaPowerPopOut.PopOutScreen", "AddButton"));
        Check(add.Count(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "popout") == 1 &&
            add.Count(i => (i.operand as MethodInfo)?.DeclaringType.FullName == "SeaPowerPopOut.SmartWindows.TitleMenu" && ((MethodInfo)i.operand).Name == "Set") == 1 &&
            !add.Any(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "PopOutButton"),
            "Pop-Out (2.0.1 and later) adds its control as the 'popout' title-menu entry, not as a PopOutButton");
        var set = Body(M(pop, "SeaPowerPopOut.SmartWindows.TitleMenu", "Set"));
        Check(set.Count(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "SmartWindowsMenuButton") == 2 &&
            set.Any(i => (i.operand as FieldInfo)?.Name == "Entries") && set.Any(i => i.opcode == OpCodes.Stfld && (i.operand as FieldInfo)?.Name == "Id"),
            "TitleMenu reuses one SmartWindowsMenuButton and records entries by Id in TitleMenu.Entries");
        Check(set.Take(8).Any(i => (i.operand as MethodInfo)?.Name == "Ours"), "1.3.0 TitleMenu.Set skips other mods' windows via Ours");
        // 1.3.0 removed PopOutScreen.FindButtonsPanel; the Formation UI now reads
        // the TitleBar copy, the same one TitleMenu.Set uses.
        var titleBar = M(pop, "SeaPowerPopOut.SmartWindows.TitleBar", "FindButtonsPanel");
        Check(titleBar != null && titleBar.IsStatic && set.Any(i => Equals(i.operand, titleBar)),
            "TitleMenu uses the same static title-bar panel lookup the Formation UI reads");

        // F11: the prefix on TitleMenu.Ours(Window) claims SEST's cost window
        // before Ours runs (and logs its "another mod's window" line).
        var ours = M(pop, "SeaPowerPopOut.SmartWindows.TitleMenu", "Ours");
        Check(ours != null && ours.IsStatic && ours.ReturnType == typeof(bool) && ours.GetParameters().Length == 1 &&
            ours.GetParameters()[0].ParameterType.FullName == "SeapowerUI.Window", "TitleMenu.Ours(SeapowerUI.Window) is the hooked target");
        var bridge = runtime.GetType("Sest.RuntimeFixes.PopOutBridge", true);
        var prefix = bridge.GetMethods(All).Single(m => m.Name == "OursForCosts");
        Check(prefix.ReturnType == typeof(bool) && prefix.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "__0", "__result" }) &&
            prefix.GetParameters()[0].ParameterType == ours.GetParameters()[0].ParameterType && prefix.GetParameters()[1].ParameterType == typeof(bool).MakeByRefType(),
            "OursForCosts is a Harmony prefix over Ours' window argument and result");
        var costs = runtime.GetType("Sest.RuntimeFixes.CumulativeCombatCostsViewModel", true);
        var prefixBody = Body(prefix);
        Check(prefixBody.Any(i => i.opcode == OpCodes.Isinst && Equals(i.operand, costs)) &&
            prefixBody.Any(i => (i.operand as MethodInfo)?.Name == "get_DataContext"),
            "OursForCosts claims only windows whose DataContext is SEST's CumulativeCombatCostsViewModel or Strike carrier model");
        var args = new object[] { null, false };
        Check((bool)prefix.Invoke(null, args) && !(bool)args[1], "Any other window runs the original Ours and keeps its answer");
    }
    // The Coordinated Strike F8 panel is IMGUI. Pop-Out 2.0.1 has no IMGUI or
    // monitor path, so SEST floats a Noesis carrier window through Pop-Out's
    // own Move: it takes only a model already in its MainHost, moves it to the
    // pop-out host and records the choice; Return moves it back to MainHost and
    // closing removes it from the pop-out host.
    static void StrikeWindow(Assembly runtime, Assembly pop)
    {
        var screen = pop.GetType("SeaPowerPopOut.PopOutScreen", true);
        var cut = pop.GetType("SeaPowerPopOut.ScreenCutOut", true);
        Check(!pop.GetReferencedAssemblies().Any(r => r.Name == "UnityEngine.IMGUIModule"), "Pop-Out Windows (2.0.1 and later) has no IMGUI path, so SEST carries the F8 panel itself");
        Check(screen.GetField("screenDisplay", All) == null && screen.GetField("hint", All) == null && cut.GetMethod("Collect", All) == null &&
            pop.GetType("SeaPowerPopOut.MonitorWindow", false) == null, "Pop-Out Windows (2.0.1 and later) has no monitor surface (screenDisplay, hint, Collect, MonitorWindow)");
        var mainHost = screen.GetProperty("MainHost", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(mainHost != null && mainHost.PropertyType.FullName == "SeapowerUI.WindowHost" && mainHost.GetGetMethod(true) != null, "PopOutScreen.MainHost is the private WindowHost property SEST reads");
        var move = Body(screen.GetMethod("Move", All));
        int main = move.FindIndex(i => (i.operand as MethodInfo)?.Name == "get_MainHost"), index = move.FindIndex(i => (i.operand as MethodInfo)?.Name == "IndexOf"),
            removeAt = move.FindIndex(i => (i.operand as MethodInfo)?.Name == "RemoveAt"), addTo = move.FindIndex(i => (i.operand as MethodInfo)?.Name == "AddTo"),
            popped = move.FindIndex(i => (i.operand as MethodInfo)?.Name == "SetPopped");
        Check(main >= 0 && index > main && removeAt > index && addTo > removeAt && popped > addTo, "Move takes the model out of MainHost by index, adds it to the pop-out host and records the choice");
        var closing = Body(screen.GetMethod("HostClosing", All));
        Check(closing.Any(i => (i.operand as MethodInfo)?.Name == "HoldsFor") && closing.Any(i => (i.operand as MethodInfo)?.Name == "Remove"),
            "Closing a popped window removes its model from the pop-out host, which SEST reads as closed");
        var bridge = runtime.GetType("Sest.RuntimeFixes.PopOutBridge", true);
        Check(bridge.GetMethod("EnsureScreenBound", All) == null && bridge.GetField("strikeSurface", All) == null && bridge.GetField("collect", All) == null &&
            bridge.GetMethod("AfterCollect", All) == null && bridge.GetMethod("AfterUpdateScreen", All) == null, "No monitor-surface member is left in the runtime bridge");
        var popOut = Body(bridge.GetMethod("PopOut", All));
        int add = popOut.FindIndex(i => (i.operand as MethodInfo)?.Name == "Add"), invoke = popOut.FindIndex(i => (i.operand as MethodInfo)?.Name == "Invoke");
        Check(add >= 0 && invoke > add && popOut.Any(i => (i.operand as MethodInfo)?.Name == "OpenStandalone") && popOut.Any(i => (i.operand as MethodInfo)?.Name == "Remove"),
            "SEST adds the carrier model to MainHost before Pop-Out's Move, and takes it back out if Move declined it");
        var ours = Body(bridge.GetMethod("OursForCosts", All));
        Check(ours.Any(i => i.opcode == OpCodes.Isinst && ((Type)i.operand).Name == "StrikePanelViewModel") && ours.Any(i => i.opcode == OpCodes.Isinst && ((Type)i.operand).Name == "CumulativeCombatCostsViewModel"),
            "The carrier window and the F11 window keep Pop-Out's title-menu entry");
    }
    // Lambdas the compiler made for a method (its closures and cached delegates).
    static IEnumerable<MethodInfo> Lambdas(Type owner, string method)
    {
        return owner.GetNestedTypes(All).SelectMany(t => t.GetMethods(All)).Where(m => m.Name.StartsWith("<" + method + ">b__"));
    }
    static bool Calls(List<CodeInstruction> body, string name) { return body.Any(i => (i.operand as MethodBase)?.Name == name); }
    // A floating window's clicks reach the Pop-Out board's Noesis view from the
    // desktop window's message handler. On 0.9.3-261204b with 2.1.0, moving the
    // Contacts window from that board to the game view inside such a click
    // crashed the game in Noesis View.Update. So a pop-out button only records
    // the switch; the next Update runs it, and Contacts (one window moved
    // between two views) leaves one view and joins the other frames later.
    static void ScreenSwitches(Assembly runtime, Assembly pop)
    {
        var leftUp = Body(M(pop, "SeaPowerPopOut.FloatingWindow", "LeftUp"));
        Check(leftUp.Any(i => (i.operand as MethodInfo)?.DeclaringType.Name == "NoesisView" && ((MethodInfo)i.operand).Name == "MouseButtonUp"),
            "Pop-Out passes a floating window's left-button release to the board's NoesisView from its message handler");
        var contacts = runtime.GetType("Sest.RuntimeFixes.ContactWindowBridge", true);
        var clicks = Lambdas(contacts, "AfterTick").ToList();
        Check(clicks.Count >= 1 && clicks.All(m => { var b = Body(m); return !Calls(b, "Move") && !Calls(b, "Leave") && !Calls(b, "Add") && !Calls(b, "Remove"); }),
            "The Contacts button only records the switch: no move and no change to any view inside the click");
        var settle = contacts.GetField("SettleFrames", All);
        Check(settle != null && settle.IsLiteral && (int)settle.GetRawConstantValue() >= 1, "A Contacts switch waits at least one frame between leaving a view and joining the other");
        var leave = Body(contacts.GetMethod("Leave", All));
        int release = leave.FindIndex(i => (i.operand as MethodInfo)?.Name == "ReleaseInput"), removed = leave.FindIndex(i => (i.operand as MethodInfo)?.Name == "Remove");
        Check(release >= 0 && removed > release && !Calls(leave, "Add") && leave.Count(i => (i.operand as MethodInfo)?.Name == "Remove") == 1,
            "Leave gives back input held in the window, then only takes it out of its view");
        var input = Body(contacts.GetMethod("ReleaseInput", All));
        Check(Calls(input, "ReleaseMouseCapture") && Calls(input, "ClearFocus") && Calls(input, "MouseMove"),
            "Leaving releases mouse capture and keyboard focus, and moves the board's pointer off the window");
        var move = Body(contacts.GetMethod("Move", All));
        int added = move.FindIndex(i => (i.operand as MethodInfo)?.Name == "Add"), firstRemove = move.FindIndex(i => (i.operand as MethodInfo)?.Name == "Remove");
        Check(added >= 0 && move.Count(i => (i.operand as MethodInfo)?.Name == "Add") == 1 && (firstRemove < 0 || firstRemove > added),
            "Move only adds the window to its destination; its one removal is the rollback after a failed add");
        var step = Body(contacts.GetMethod("Step", All));
        Check(Calls(step, "Move") && Calls(step, "Leave") && Calls(step, "get_frameCount"), "Step runs a recorded switch and its second step by frame count");
        var ensure = contacts.GetMethod("BeforeEnsureWindow", All);
        Check(ensure != null && ensure.ReturnType == typeof(bool) && ensure.GetParameters().Any(p => p.Name == "__result" && p.ParameterType.IsByRef),
            "Contact Log does not build a second window while its window is between views");
        var bridge = runtime.GetType("Sest.RuntimeFixes.PopOutBridge", true);
        var formationClicks = Lambdas(bridge, "AfterFormation").ToList();
        Check(formationClicks.Count >= 1 && formationClicks.All(m => !Calls(Body(m), "Move") && !Calls(Body(m), "Invoke")),
            "The Group Manager button only records its switch");
        Check(Calls(Body(bridge.GetMethod("BeforeFormation", All)), "Move"), "The Group Manager switch runs at the start of its next tick");
    }
    // Contact Log 1.0.1 puts Contacts back at the end of the game's window
    // panel whenever a window follows it. On 0.9.3-261204b a game window opened
    // after Contacts follows it again, so the two swapped every 0.25 s. The
    // runtime adds one test to that move and leaves the rest of UpdateStacking.
    static void StackOrder(Assembly runtime, string workshop)
    {
        var log = Assembly.LoadFrom(Path.Combine(workshop, "3819427362/ContactLog.dll"));
        var reviewed = (string[])runtime.GetType("Sest.RuntimeFixes.AuthorImages", true).GetField("ContactLog", All).GetValue(null);
        Check(reviewed.Contains(Sha(log.Location)), "Captured Contact Log " + log.GetName().Version.ToString(3) + " is a reviewed image (data/author-images.json)");
        var original = Body(M(log, "ContactLog.NativeWindow", "UpdateStacking"));
        var contacts = runtime.GetType("Sest.RuntimeFixes.ContactWindowBridge", true);
        var patched = ((IEnumerable<CodeInstruction>)contacts.GetMethod("HoldStackOrder", All).Invoke(null, new object[] { original })).ToList();
        int hold = patched.FindIndex(i => (i.operand as MethodInfo)?.Name == "HoldStackMove");
        int remove = patched.FindIndex(i => (i.operand as MethodInfo)?.Name == "RemoveChild");
        Check(patched.Count == original.Count + 3 && patched.Count(i => (i.operand as MethodInfo)?.Name == "HoldStackMove") == 1,
            "Contact Log's stacking gets exactly one window-order test (three instructions)");
        Check(hold >= 2 && patched[hold - 1].opcode == OpCodes.Ldarg_0 && (patched[hold - 2].opcode == OpCodes.Bge || patched[hold - 2].opcode == OpCodes.Bge_S) &&
            patched[hold + 1].opcode == OpCodes.Brtrue && Equals(patched[hold + 1].operand, patched[hold - 2].operand),
            "The test joins 'index < count - 1' and skips to the same place, the window-order bookkeeping after the move");
        Check(remove > hold && original.Count(i => (i.operand as MethodInfo)?.Name == "RemoveChild") == 1 &&
            original.Any(i => (i.operand as MethodInfo)?.DeclaringType.FullName == "ContactLog.NativeWindow" && ((MethodInfo)i.operand).Name == "ApplyStacking"),
            "The test sits before Contact Log's one move of Contacts; its Z-order stacking (ApplyStacking) still runs");
        var guard = contacts.GetMethod("HoldStackMove", All);
        Check(guard != null && guard.IsStatic && guard.ReturnType == typeof(bool) && guard.GetParameters().Single().ParameterType == typeof(object),
            "HoldStackMove(object) takes Contact Log's window instance and answers whether to keep the order");
        var allowed = contacts.GetField("StackMovesAllowed", All);
        Check(allowed != null && allowed.IsLiteral && (int)allowed.GetRawConstantValue() >= 1, "Contact Log's own put-back still runs at least once before the order is held");
    }
    // Contact Log 1.0.1 moves its Contacts button left of Standing Orders by its
    // own width. From 0.9.3-261216 nothing is free there, so the runtime gives
    // the button a slot of its own (ContactBarSlot) through two of its methods.
    static void BarSlot(Assembly runtime, string workshop)
    {
        var log = Assembly.LoadFrom(Path.Combine(workshop, "3819427362/ContactLog.dll"));
        var bar = log.GetType("ContactLog.NoesisBar", true);
        var shift = bar.GetMethod("ApplyShift", All, null, new[] { typeof(object), typeof(float) }, null);
        var add = bar.GetMethod("Add", All, null, new[] { typeof(object), typeof(object), typeof(object), typeof(double) }, null);
        var tpl = bar.GetField("_tpl", All);
        Check(shift != null && add != null && tpl != null && tpl.FieldType == typeof(object),
            "Contact Log's bar keeps ApplyShift(object, float), Add(template, parent, children, width) and its _tpl template field");
        var body = Body(add);
        int shifted = body.FindIndex(i => (i.operand as MethodInfo)?.Name == "ApplyShift");
        int joined = body.FindLastIndex(i => (i.operand as MethodInfo)?.Name == "Invoke");
        Check(shifted >= 0 && joined > shifted, "Add shifts the new button before it joins the panel, so the runtime places it after Add");
        Check(Calls(Body(bar.GetMethod("Step", All)), "ApplyShift"), "Each later step applies the shift again, where the runtime keeps the button in its slot");
        var slot = runtime.GetType("Sest.RuntimeFixes.ContactBarSlot", true);
        var before = slot.GetMethod("BeforeApplyShift", All);
        Check(before != null && before.ReturnType == typeof(bool) && before.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "__instance", "__0" }),
            "BeforeApplyShift(__instance, __0) answers whether Contact Log's own shift runs");
        var after = slot.GetMethod("AfterAdd", All);
        Check(after != null && after.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "__0", "__1" }), "AfterAdd(__0, __1) takes Add's template and parent");
        var menuScene = runtime.GetType("Sest.RuntimeFixes.ContactWindowBridge", true).GetMethod("IsReturnScene", All);
        Func<string,bool> menu = scene => (bool)menuScene.Invoke(null, new object[] { scene });
        Check(menu("background") && menu("linear-campaign") && !menu("mission") && !menu(null),
            "Both captured return scenes close Contacts without suppressing live missions");
        var trackerEvent = Body(runtime.GetType("Sest.RuntimeFixes.F11CombatCosts", true).GetMethod("TrackerLoaded", All));
        Check(Calls(trackerEvent, "Exchange") && !Calls(trackerEvent, "Poll") && !Calls(trackerEvent, "Bind"),
            "AssemblyLoad signals the update loop without executing game UI or tracker binding");
        var hostPoll = Body(runtime.GetType("Sest.RuntimeFixes.ContactWindowBridge", true).GetMethod("InstallHostPoll", All));
        var f11Install = Body(runtime.GetType("Sest.RuntimeFixes.F11CombatCosts", true).GetMethod("Install", All));
        Check(f11Install.Any(i => i.operand as string == "PollMenus") && f11Install.Any(i => i.operand as string == "SeapowerUI.ViewModels.MenuSystemViewModel"),
            "F11 attaches from the main menu, so a campaign map has it before the first mission");
        var menuPoll = Body(runtime.GetType("Sest.RuntimeFixes.F11CombatCosts", true).GetMethod("PollMenus", All));
        Check(Calls(menuPoll, "Poll") && Calls(menuPoll, "AttachTracker"), "The menus' update brings World Operations and the cost tracker");
        var startup = Body(runtime.GetType("Sest.RuntimeFixes.RuntimeFixesMod", true).GetMethod("TriggerEntryPoint", All));
        int hostAt = startup.FindIndex(i => (i.operand as MethodBase)?.Name == "InstallHostPoll");
        int f11At = startup.FindIndex(i => (i.operand as MethodBase)?.Name == "Install" && (i.operand as MethodBase).DeclaringType.Name == "F11CombatCosts");
        Check(Calls(hostPoll, "Postfix") && !f11Install.Any(i => i.operand as string == "PollHost") && hostAt >= 0 && f11At > hostAt,
            "Contacts' GameMain poll is its own hook, installed before (and apart from) the F11 features");
        var chord = runtime.GetType("Sest.RuntimeFixes.F11CombatCosts", true).GetMethod("DetailsChord", All);
        Func<bool,bool,bool,bool,bool> shortcut = (heldShift, ctrl, alt, own) => (bool)chord.Invoke(null, new object[] { heldShift, ctrl, alt, own });
        Check(shortcut(true,false,false,false) && !shortcut(false,false,false,false) && !shortcut(true,true,false,false) && !shortcut(true,false,true,false),
            "Beside a known tracker only Shift+F11 opens the companion window");
        Check(shortcut(false,false,false,true) && !shortcut(true,false,false,true) && !shortcut(false,true,false,true) && !shortcut(false,false,true,true),
            "Without one, F11 alone opens MNO's own window");
        var covers = slot.GetMethod("Covers", All);
        Func<int,int,int,bool> occupied = (start, span, index) =>
            (bool)covers.Invoke(null, new object[] { start, span, index });
        Check(occupied(2,1,2) && occupied(1,2,2) && !occupied(3,1,2) && !occupied(1,1,2),
            "Flight Orders occupies the adjacent cell even through a span");
        var keeps = slot.GetMethod("KeepsShift", All);
        Check((bool)keeps.Invoke(null, new object[] { true }) && !(bool)keeps.Invoke(null, new object[] { false }),
            "Contact Log's shift stays where a star column left of Standing Orders leaves room (column 7 up to 261204b), and only there");
        var bump = slot.GetMethod("Bump", All);
        Func<int, int, int, int, string> b = (column, span, at, by) =>
        {
            var args = new object[] { column, span, at, by, 0, 0 };
            bump.Invoke(null, args);
            return args[4] + "/" + args[5];
        };
        Check(b(0, 1, 0, 1) == "1/1" && b(3, 1, 2, 1) == "4/1" && b(1, 1, 2, 1) == "1/1" && b(1, 3, 2, 1) == "1/4",
            "Inserting a column moves the children at or right of it and widens a span that crosses it");
        Check(b(3, 1, 2, -1) == "2/1" && b(1, 3, 2, -1) == "1/2" && b(1, 1, 2, -1) == "1/1" && b(0, 0, 0, 1) == "1/1",
            "Taking the column out again undoes that; a span is never below one");
    }
    // The standalone Contacts window and the Group Manager float because 2.0.1
    // passes ScreenCutOut.Current() (tracked windows that still have a visual
    // parent) to FloatingBoard.Update each LateUpdate.
    static void FloatingWindows(Assembly pop)
    {
        var late = Body(M(pop, "SeaPowerPopOut.PopOutScreen", "LateUpdate"));
        int current = late.FindIndex(i => (i.operand as MethodInfo)?.DeclaringType.FullName == "SeaPowerPopOut.ScreenCutOut" && ((MethodInfo)i.operand).Name == "Current"),
            update = late.FindIndex(i => (i.operand as MethodInfo)?.DeclaringType.FullName == "SeaPowerPopOut.FloatingBoard" && ((MethodInfo)i.operand).Name == "Update");
        Check(current >= 0 && update > current, "LateUpdate floats ScreenCutOut.Current() through FloatingBoard.Update");
        var cur = Body(M(pop, "SeaPowerPopOut.ScreenCutOut", "Current"));
        Check(cur.Any(i => (i.operand as MethodInfo)?.Name == "RemoveAll") && cur.Any(i => (i.operand as MethodInfo)?.Name == "get_Windows"),
            "ScreenCutOut.Current prunes the tracked Windows list (windows without a visual parent) and returns it");
        var xaml = (string)pop.GetType("SeaPowerPopOut.PopOutScreen", true).GetField("RootXaml", All).GetRawConstantValue();
        Check(xaml.Contains("x:Name='Items'") && xaml.Contains("x:Name='PopOutHost'") && xaml.Contains("ScalableUserControl"),
            "The pop-out root keeps its 'Items' ItemsControl in a scaled panel, which the Contacts surface uses");
        var screen = pop.GetType("SeaPowerPopOut.PopOutScreen", true);
        Check(screen.GetMethod("Remember", All)?.IsStatic == true && screen.GetMethod("Remember", All).GetParameters().Single().ParameterType.FullName == "SeapowerUI.Window",
            "PopOutScreen.Remember(Window) remains static, for the Contacts placement prefix");
        Check(M(pop, "SeaPowerPopOut.PopOutScreen", "Open").ReturnType == typeof(bool) && screen.GetProperty("DisplayAvailable", All) == null,
            "Open reports whether the off-screen host is built; there is no display gate any more");
    }
    // MNO's ground-unit and base filters sit in Group Manager's filter row.
    // Its SquadRow.ApplyWindowState shows every LandUnit row whatever the mask
    // says, through the row's _filtered override; MNO hides a land row through
    // that same override and skips the author's method for it.
    static void FormationLandFilters(Assembly native, Assembly ui, string workshop)
    {
        var group = Assembly.LoadFrom(Path.Combine(workshop, "3818251045/SeaPowerSquadPanel.dll"));
        var reviewed = (string[])ui.GetType("Sest.UiFixes.AuthorImages", true).GetField("SeaPowerSquadPanel", All).GetValue(null);
        Check(reviewed.Contains(Sha(group.Location)), "Captured Group Manager is a reviewed image (data/author-images.json)");
        var filter = ui.GetType("Sest.UiFixes.FormationLandFilter", true);
        var targets = (MethodInfo[])filter.GetMethod("Bind", All).Invoke(null, new object[] {
            group.GetType("SeaPowerSquadPanel.SquadManagerController", true), group.GetType("SeaPowerSquadPanel.SquadBarController", true),
            group.GetType("SeaPowerSquadPanel.SquadBarTools", true) });
        Check(targets.Length == 2 && targets[0].Name == "ApplyWindowState" && targets[1].Name == "OnRightFilter",
            "The filters bind Group Manager's row filter step and its right-click handler");
        var apply = Body(targets[0]);
        int land = apply.FindIndex(i => i.opcode == OpCodes.Isinst && ((Type)i.operand).FullName == "SeaPower.LandUnit");
        int restore = apply.FindIndex(i => (i.operand as MethodInfo)?.Name == "Restore" && ((MethodInfo)i.operand).DeclaringType.Name == "PropertyOverride");
        int set = apply.FindIndex(i => (i.operand as MethodInfo)?.Name == "Set" && ((MethodInfo)i.operand).DeclaringType.Name == "PropertyOverride");
        Check(land > 0 && set > land && restore > set && apply.Count(i => i.opcode == OpCodes.Isinst && ((Type)i.operand).FullName == "SeaPower.LandUnit") == 1,
            "Group Manager's row filter step has one LandUnit test, before its one collapse and its restore");
        Check(apply[land + 1].Branches(out var shown) && shown.HasValue && apply[restore - 1].operand is FieldInfo f && f.Name == "_filtered" &&
            apply.Skip(land).Take(restore - land).Any(i => i.labels.Contains(shown.Value)),
            "A LandUnit row goes straight to _filtered.Restore(): the author never filters it");
        var visibility = apply[set - 1].operand as Type;
        Check(apply[set - 1].opcode == OpCodes.Box && visibility?.FullName == "Noesis.Visibility" && apply[set - 2].opcode == OpCodes.Ldc_I4_0 &&
            (int)Enum.Parse(visibility, "Collapsed") == 0, "The author's filter collapses a row: the value MNO passes to the same override");
        Check(apply.Take(4).Any(i => (i.operand as MethodInfo)?.Name == "get_IsMember"), "Member rows are left alone by the author's filter step, as by MNO's");
        var over = group.GetType("SeaPowerSquadPanel.PropertyOverride", true);
        Check(Body(over.GetMethod("Restore", All)).Take(4).Any(i => (i.operand as FieldInfo)?.Name == "_active") &&
            Body(over.GetMethod("Set", All)).Any(i => (i.operand as MethodInfo)?.Name == "Equals"),
            "The override restores only what it set, and setting the same value again changes nothing");
        Check(Body(group.GetType("SeaPowerSquadPanel.SquadRow", true).GetMethod("Restore", All)).Any(i => (i.operand as FieldInfo)?.Name == "_filtered"),
            "A row's own Restore puts back its filter override, so a row MNO hid returns with the author's clean-up");
        var glyph = (string)((MethodInfo)filter.GetField("glyph", All).GetValue(null)).Invoke(null, new[] { filter.GetField("groundGlyph", All).GetValue(null) });
        Check(glyph != null && glyph.StartsWith("M ") && glyph.Length > 20, "The ground-unit button draws Group Manager's own Ground glyph");
        var right = Body(targets[1]);
        Check(right.Any(i => i.opcode == OpCodes.Ldc_I4_S && Convert.ToInt32(i.operand) == 15) && right.Any(i => (i.operand as MethodInfo)?.Name == "set_FilterMask") &&
            right.Any(i => (i.operand as MethodInfo)?.Name == "SetFilters") && right.Any(i => (i.operand as FieldInfo)?.Name == "_updatingFilters"),
            "The author's right click sets one bit or the other three of 15, under _updatingFilters, and saves it: what MNO's right click repeats");
        var prefix = filter.GetMethod("BeforeRowFilter", All);
        Check(prefix.ReturnType == typeof(bool) && prefix.GetParameters().Single().Name == "__instance", "The row prefix can skip the author's method for a hidden land row");

        var state = ui.GetType("Sest.UiFixes.FormationLandFilterState", true);
        var kind = state.GetMethod("Kind", All);
        var subTypes = Enum.GetNames(native.GetType("SeaPower.LandUnitParameters+LandUnitSubType", true));
        string[] bases = { "AirBase", "Installation", "Port", "Bridge", "OilRig" }, ground = { "MobileUnit", "AAA", "SAM", "MissileSite", "Radar" };
        Check(subTypes.OrderBy(n => n).SequenceEqual(bases.Concat(ground).OrderBy(n => n)), "The game's land unit sub-types are the ten MNO sorts into bases and ground units");
        Check(bases.All(n => (int)kind.Invoke(null, new object[] { n, false }) == 2) && ground.All(n => (int)kind.Invoke(null, new object[] { n, false }) == 1),
            "Airbases, ports, installations, bridges and oil rigs are bases; the rest are ground units");
        Check(bases.All(n => (int)kind.Invoke(null, new object[] { n, true }) == 1) && (int)kind.Invoke(null, new object[] { null, false }) == 1,
            "A land unit that can move is a ground unit whatever its sub-type (an unread sub-type loads as AirBase)");
        var land0 = native.GetType("SeaPower.LandUnit", true);
        Check(land0.GetProperty("LandUnitParams", All)?.PropertyType.GetField("_landUnitSubType", All) != null && land0.GetField("_isMobile", All)?.FieldType == typeof(bool),
            "The game exposes a land unit's sub-type and whether it can move");
        object s = Activator.CreateInstance(state);
        Func<int> mask = () => (int)state.GetProperty("Mask").GetValue(s, null);
        Func<string, object[], object> call = (name, a) => state.GetMethod(name).Invoke(s, a);
        Check(mask() == 3 && !(bool)state.GetProperty("HidesAny").GetValue(s, null), "Both shown by default");
        Check((bool)call("Set", new object[] { 1, false }) && mask() == 2 && !(bool)call("Shows", new object[] { 1 }) && (bool)call("Shows", new object[] { 2 }) &&
            (bool)call("Shows", new object[] { 0 }), "Left click hides ground units only; ships and aircraft rows are never MNO's to hide");
        call("Restore", new object[] { (string)call("Encode", null) + "\r\n" });
        Check(mask() == 2, "The choice is kept between sessions");
        call("Restore", new object[] { "7" }); Check(mask() == 3, "An unreadable saved choice shows both");
        Check((int)call("Only", new object[] { 2, 15 }) == 0 && mask() == 2, "Right click: only bases, the author's four off");
        Check((int)call("Only", new object[] { 2, 0 }) == 15 && mask() == 1, "The same right click again: every other one");
        Check((bool)call("FollowAuthor", new object[] { 4 }) && mask() == 0, "Right click on one of the author's four (only aircraft) turns MNO's two off");
        Check((bool)call("FollowAuthor", new object[] { 11 }) && mask() == 3, "Its repeat (all others) turns both on");
        Check(!(bool)call("FollowAuthor", new object[] { 5 }) && mask() == 3, "Any other author mask leaves MNO's two as they are");
        Check((bool)call("SetAll", new object[] { false }) && mask() == 0 && (bool)call("SetAll", new object[] { true }) && mask() == 3 && !(bool)call("SetAll", new object[] { true }),
            "The Layers entry and Ctrl+Alt+G switch both at once");
    }
    // MNO 1.2.2's one switch for every land row lives in the Runtime (the
    // Layers entry "Group Manager - Ground units" and Ctrl+Alt+G, a postfix
    // on the same row method). The buttons and that entry follow each other
    // through two Runtime members; the Runtime's postfix collapses through the
    // same override, so a row both hide is set once.
    static void GroundRowsSwitch(Assembly runtime, Assembly ui)
    {
        var switches = runtime.GetType("Sest.RuntimeFixes.MapPreferences", true);
        var get = switches.GetProperty("GroundRows", All)?.GetGetMethod(true);
        var set = switches.GetMethod("SetGroundRows", All, null, new[] { typeof(bool) }, null);
        Check(get != null && get.IsStatic && get.ReturnType == typeof(bool?) && set != null && set.IsStatic && set.ReturnType == typeof(void),
            "The Runtime offers the ground rows switch to the UI's two buttons");
        Check(get.Invoke(null, null) == null, "Before Group Manager's rows have run there is no switch to follow");
        set.Invoke(null, new object[] { false });
        Check(get.Invoke(null, null) == null, "Setting it before then changes nothing");
        var filter = Body(switches.GetMethod("Filter", All));
        Check(filter.Any(i => i.opcode == OpCodes.Isinst && ((Type)i.operand).FullName == "SeaPower.LandUnit") && filter.Any(i => (i.operand as FieldInfo)?.Name == "filtered"),
            "The Runtime's own filter still collapses land rows through the row's override when the Layers entry is off");
        var install = Body(ui.GetType("Sest.UiFixes.FormationLandFilter", true).GetMethod("Install", All));
        Check(install.Any(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "GroundRows") && install.Any(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "SetGroundRows") &&
            install.Any(i => i.opcode == OpCodes.Ldstr && (string)i.operand == "Sest.RuntimeFixes.MapPreferences"), "The UI's buttons bind those two members by name");
        var follow = Body(ui.GetType("Sest.UiFixes.FormationLandFilter", true).GetMethod("FollowLayer", All));
        Check(follow.Any(i => (i.operand as MethodInfo)?.Name == "SetAll") && follow.Any(i => (i.operand as MethodInfo)?.Name == "PushLayer"),
            "A change of the Layers entry sets both buttons; a change of the buttons sets the entry");
    }
    static void Main(string[] args)
    {
        string refs = Path.GetFullPath(args[0]), workshop = Path.GetFullPath(args[3]);
        AppDomain.CurrentDomain.AssemblyResolve += (s,e) => {
            string p = Path.Combine(refs, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        var native = Assembly.LoadFrom(Path.Combine(refs, "Seapower-Scripts.dll"));
        var runtime = Assembly.LoadFrom(Path.GetFullPath(args[1]));
        var ui = Assembly.LoadFrom(Path.GetFullPath(args[2]));
        var guard = runtime.GetType("Sest.RuntimeFixes.TowedSensorGuard", true);
        guard.GetMethod("Bind", All).Invoke(null, new object[] { native });
        var original = Body(M(native, "SeaPower.TowedSystem", "OnFixedUpdate"));
        var replaced = ((IEnumerable<CodeInstruction>)guard.GetMethod("Transpile", All).Invoke(null, new object[] { original })).ToArray();
        Check(replaced.Count(i => (i.operand as MethodInfo)?.Name == "ClearActiveSonar") == 1, "Actual beta towed-system retraction sequence patched once");
        var contacts = runtime.GetType("Sest.RuntimeFixes.ContactWindowBridge", true);
        var input = Body(contacts.GetMethod("AfterTick", All));
        var patched = ((IEnumerable<CodeInstruction>)M(ui, "Sest.UiFixes.ContactsFix", "LogicalParents").Invoke(null, new object[] { input })).ToArray();
        Check(patched.Count(i => (i.operand as MethodInfo)?.Name == "UiParent") == 3, "Actual beta runtime Contacts tick has all three parent lookups patched");
        var bridge = runtime.GetType("Sest.RuntimeFixes.PopOutBridge", true);
        var surface = ui.GetType("Sest.UiFixes.ContactsSurfaceFix", true);
        surface.GetField("getRoot", All).SetValue(null, bridge.GetProperty("Root", All).GetGetMethod(true));
        patched = ((IEnumerable<CodeInstruction>)surface.GetMethod("MoveSurface", All).Invoke(null, new object[] { Body(contacts.GetMethod("Move", All)) })).ToArray();
        Check(patched.Count(i => (i.operand as MethodInfo)?.Name == "Surface") == 1, "Actual Contacts move uses the scaled pop-out surface once");
        Check(patched.Count(i => (i.operand as MethodInfo)?.Name == "UiParent") == 2, "Actual Contacts move retains two corrected parent lookups");
        var pop = Assembly.LoadFrom(Path.Combine(workshop, "3826396311/SeaPowerPopOut.dll"));
        var reviewed = (string[])ui.GetType("Sest.UiFixes.AuthorImages", true).GetField("SeaPowerPopOut", All).GetValue(null);
        Check(reviewed.Contains(Sha(pop.Location)), "Captured Pop-Out Windows " + pop.GetName().Version.ToString(3) + " is a reviewed image (data/author-images.json)");
        var screen = pop.GetType("SeaPowerPopOut.PopOutScreen", true);
        Check(screen.GetField("root", All).FieldType.FullName == "SeapowerUI.ScalableUserControl", "Updated Pop-Out root remains ScalableUserControl");
        foreach (string method in new[] { "HostOpening", "Decorate", "Move", "Place", "Open", "Remember", "UpdateScreen", "LateUpdate" })
            Check(screen.GetMethod(method, All) != null, "Updated Pop-Out method: " + method);
        Check(pop.GetType("SeaPowerPopOut.SmartWindows.TitleBar", true).GetMethod("FindButtonsPanel", All)?.IsStatic == true &&
            pop.GetType("SeaPowerPopOut.ScreenResources", true).GetMethod("Flatten", All)?.IsStatic == true, "1.3.0 moved FindButtonsPanel/Flatten");
        Check(pop.GetType("SeaPowerPopOut.ScreenCutOut", true).GetProperty("Windows", All)?.PropertyType.FullName.StartsWith("System.Collections.Generic.List`1[[SeapowerUI.Window,") == true,
            "1.3.0 tracks pop-out windows in ScreenCutOut.Windows");
        foreach (string field in new[] { "host", "cutOut", "root", "board" })
            Check(screen.GetField(field, All) != null, "Updated Pop-Out field: " + field);
        Check(screen.GetProperty("Instance", All) != null, "Updated Pop-Out singleton accessor");
        PopOutTitleMenu(runtime, ui, pop);
        FloatingWindows(pop);
        StrikeWindow(runtime, pop);
        ScreenSwitches(runtime, pop);
        StackOrder(runtime, workshop);
        BarSlot(runtime, workshop);
        FormationLandFilters(native, ui, workshop);
        GroundRowsSwitch(runtime, ui);
        Console.WriteLine("Native/plugin hook checks passed: " + checks + " assertions using beta IL and current Pop-Out metadata; no Unity gameplay execution.");
    }
}
