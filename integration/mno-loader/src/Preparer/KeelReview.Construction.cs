// DCM Buildings, "Dynamic Campaign Construction Extension" (Workshop
// 3849094699), 0.9.2 of 20 Dec 2026 (368b3ffb), on Dynamic Campaign Mod 1.0.7.
//
// The add-on was built against Dynamic Campaign Mod 1.0.6. Version 1.0.7 of
// 24 Dec rebuilt the campaign's windows, and these parts of the add-on fail:
//  - every window of its own (Installations, Garrison, Economy ledger, Trade,
//    Supply, Power grid, Defence rules, Overview, Guide): StripWindowViewModel
//    got two more constructor arguments, the window's largest size, with
//    defaults a compiled caller does not get;
//  - the base window: four tabs have new names (AirTab is AircraftTab,
//    FleetTab ShipsTab, StocksTab SupplyTab, BaseTab OverviewTab);
//  - the Builder page of the options window: its tabs are now a TabStrip, the
//    comment its page was put before is gone, and so is a style it uses;
//  - its rows in the left bar name a style that is gone, so the game draws
//    them magenta.
// Two of its hooks look for methods 1.0.7 no longer has. OptionsViewModel.Select
// is not needed any more (the tab strip says when a page opens), and
// StartScreen.ShowSetup is covered by the add-on's own hook on Show, because
// 1.0.7 shows every start page in one window. They are left out, so the log
// does not call those features off.
//
// This is a fault between two mods, not of a game version, so the adapter does
// not ask for a reviewed game build. It asks for the campaign mod instead: the
// members it moves to must be in the DynamicCampaignMod.dll of the same
// Workshop folder. With an older campaign mod the image loads as published. A
// new version of the add-on has another hash and loads as published too.
//
// Nothing of the add-on is copied: its licence forbids that. The rewrite is
// made on the player's own computer, from the file the author published.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MNO.Compat;

namespace AnchorChain;

public static partial class BetaAssemblyPolicy
{
    internal const string ConstructionHash = "368b3ffbd97e6d440283027e65663a7b68b606475e157988b65e550f11b8e7d5";
    internal const string ConstructionAudit = "base-tabs=7, locations=1, old-hooks=2, options-page=1, options-tab=3, strip-rows=1, strip-window=9";
    private const string CampaignFolder = "3813157776", CampaignFile = "DynamicCampaignMod.dll";
    private const string StripWindow = "DynamicCampaignMod.UI.Strategy.StripWindowViewModel";
    private const string OptionsWindow = "DynamicCampaignMod.UI.Strategy.OptionsViewModel";
    private const string BaseWindow = "DynamicCampaignMod.UI.Base.BaseScreenViewModel";
    private const string BuilderPage = "DCMBuildings.BuilderOptions", ConstructionUi = "DCMBuildings.InstallationsUi";
    private const string OldPagePlace = "<!-- ===== Saves and log ===== -->";
    private const string NewPagePlace = "<!-- ===================== Battles, saves and log ===================== -->";

    private static readonly Dictionary<string, string> BaseTabNames = new(StringComparer.Ordinal) {
        ["get_AirTab"] = "get_AircraftTab", ["get_FleetTab"] = "get_ShipsTab",
        ["get_StocksTab"] = "get_SupplyTab", ["get_BaseTab"] = "get_OverviewTab",
    };

    private static ImageAdapter ConstructionAdapter() => new ImageAdapter {
        Name = "Construction", Hashes = new[] { ConstructionHash },
        AnyGameBuild = true,
        RequireOthers = ConstructionCampaign,
        RewriteMethod = ConstructionRewriteMethod,
        RewriteCall = ConstructionRewriteCall,
        ExpectedAudit = ConstructionAudit,
    };

    // The campaign mod beside this add-on in the Workshop folder.
    internal static string CampaignImageBeside(string source)
    {
        string mods = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(source)));
        if (mods == null) return null;
        string usual = Path.Combine(mods, CampaignFolder, CampaignFile);
        if (File.Exists(usual)) return usual;
        return Directory.GetDirectories(mods).OrderBy(d => d, StringComparer.Ordinal)
            .Select(d => Path.Combine(d, CampaignFile)).FirstOrDefault(File.Exists);
    }

    private static string ConstructionCampaign(string source)
    {
        string path = CampaignImageBeside(source) ?? throw new InvalidOperationException("no " + CampaignFile + " in the same mods folder");
        using var campaign = ModuleDefinition.ReadModule(path, new ReaderParameters { InMemory = true, ReadingMode = ReadingMode.Deferred });
        void Need(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("the installed Dynamic Campaign Mod has no " + what + ", which this adapter was made for (1.0.7)");
        }
        var constructor = campaign.GetType(StripWindow)?.Methods.Where(m => m.IsConstructor && !m.IsStatic).ToList();
        Need(constructor?.Count == 1 && ParameterTypes(constructor[0], "System.String", "System.String", "System.String",
            "DynamicCampaignMod.UI.Kit.IStripPanel", "System.Double", "System.Double") &&
            Equals(constructor[0].Parameters[4].Constant, 1824.0) && Equals(constructor[0].Parameters[5].Constant, 900.0),
            "strip window with a largest size of 1824 by 900");
        var screen = campaign.GetType(BaseWindow);
        foreach (string name in BaseTabNames.Values) Need(screen?.Methods.Any(m => m.Name == name) == true, BaseWindow + "." + name);
        var options = campaign.GetType(OptionsWindow);
        var strip = campaign.GetType("DynamicCampaignMod.UI.Kit.TabStrip");
        Need(options?.Properties.SingleOrDefault(p => p.Name == "Header")?.PropertyType.FullName == "DynamicCampaignMod.UI.Kit.PanelHeader", "options window header");
        Need(strip != null && strip.Methods.Any(m => m.Name == "Choose" && m.Parameters.Count == 1) &&
            strip.Properties.Any(p => p.Name == "Items") && strip.Fields.Any(f => f.Name == "Chosen" && f.FieldType.FullName == "System.Action"), "tab strip");
        var window = campaign.Resources.OfType<EmbeddedResource>().SingleOrDefault(r => r.Name == "StandingOrders.xaml");
        var bar = campaign.Resources.OfType<EmbeddedResource>().SingleOrDefault(r => r.Name == "StrategyBar.xaml");
        string Read(EmbeddedResource resource) => resource == null ? "" : System.Text.Encoding.UTF8.GetString(resource.GetResourceData());
        Need(Read(window).Contains(NewPagePlace) && Read(window).Contains("x:Key=\"PageScroll\""), "place for the Builder page");
        Need(Read(bar).Contains("x:Key=\"BarRow\""), "BarRow style in the left bar");
        return Path.GetDirectoryName(path);
    }

    private static MethodReference AddOnCall(AdapterScope scope, string name) =>
        scope.Module.ImportReference(typeof(CampaignAddOns).GetMethod(name) ?? throw new InvalidOperationException("Missing add-on bridge " + name));

    private static bool ConstructionRewriteMethod(AdapterScope scope, TypeDefinition type, MethodDefinition method)
    {
        var code = method.Body.Instructions;
        var il = method.Body.GetILProcessor();
        // The page or the rows, right after the add-on reads them from itself.
        void AfterRead(string resource, string reader, string bridge)
        {
            var read = code.Single(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, resource)).Next;
            if (read.Operand is not MethodReference call || call.Name != reader) throw new InvalidOperationException("Uninspected read of " + resource);
            il.InsertAfter(read, Instruction.Create(OpCodes.Call, AddOnCall(scope, bridge)));
            scope.Count(bridge == nameof(CampaignAddOns.OptionsPage) ? "options-page" : "strip-rows");
        }
        if (type.FullName == BuilderPage && method.Name == "AddTab") {
            // _index = CampaignAddOns.AddOptionsTab(vm, "Builder", new Action<OptionsViewModel, int>(Selected), typeof(Relay));
            var options = method.Parameters.Single().ParameterType;
            var selected = type.Methods.Single(m => m.Name == "Selected" && m.IsStatic && ParameterTypes(m, OptionsWindow, "System.Int32"));
            var relay = scope.Module.GetType("DCMBuildings.Relay");
            if (relay == null || !relay.Methods.Any(m => m.IsConstructor && ParameterTypes(m, "System.Action")))
                throw new InvalidOperationException("DCMBuildings.Relay(Action) is not in the image");
            var action = scope.Module.ImportReference(typeof(Action<,>));
            var typed = new GenericInstanceType(action);
            typed.GenericArguments.Add(options); typed.GenericArguments.Add(scope.Module.TypeSystem.Int32);
            var make = new MethodReference(".ctor", scope.Module.TypeSystem.Void, typed) { HasThis = true };
            make.Parameters.Add(new ParameterDefinition(scope.Module.TypeSystem.Object));
            make.Parameters.Add(new ParameterDefinition(scope.Module.TypeSystem.IntPtr));
            code.Clear(); method.Body.Variables.Clear(); method.Body.ExceptionHandlers.Clear();
            il.Append(Instruction.Create(OpCodes.Ldarg_0));
            il.Append(Instruction.Create(OpCodes.Ldstr, "Builder"));
            il.Append(Instruction.Create(OpCodes.Ldnull));
            il.Append(Instruction.Create(OpCodes.Ldftn, selected));
            il.Append(Instruction.Create(OpCodes.Newobj, make));
            il.Append(Instruction.Create(OpCodes.Ldtoken, relay));
            il.Append(Instruction.Create(OpCodes.Call, scope.Module.ImportReference(typeof(Type).GetMethod("GetTypeFromHandle"))));
            il.Append(Instruction.Create(OpCodes.Call, AddOnCall(scope, nameof(CampaignAddOns.AddOptionsTab))));
            il.Append(Instruction.Create(OpCodes.Stsfld, type.Fields.Single(f => f.Name == "_index" && f.IsStatic)));
            il.Append(Instruction.Create(OpCodes.Ret));
            scope.Count("options-tab");
            return true;
        }
        if (type.DeclaringType?.FullName == BuilderPage && method.Name == "<AddTab>b__0") {
            // The old tab's press; nothing calls it any more.
            code.Clear();
            il.Append(Instruction.Create(OpCodes.Ret));
            scope.Count("options-tab");
            return true;
        }
        if (type.FullName == BuilderPage && method.Name == "Opened") {
            var read = code.Single(i => i.OpCode == OpCodes.Ldfld && i.Operand is FieldReference f && f.Name == "_tab" && f.DeclaringType.FullName == OptionsWindow);
            read.OpCode = OpCodes.Call; read.Operand = AddOnCall(scope, nameof(CampaignAddOns.OptionsTab));
            scope.Count("options-tab");
        }
        else if (type.FullName == BuilderPage && method.Name == "Inject") {
            code.Single(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, OldPagePlace)).Operand = NewPagePlace;
            AfterRead("BuilderOptions", "Window", nameof(CampaignAddOns.OptionsPage));
        }
        else if (type.FullName == ConstructionUi && method.Name == "InjectButton")
            AfterRead("DCMBuildings.InstallationsButton.xaml", "Embedded", nameof(CampaignAddOns.StripRows));
        else if (type.FullName == "DCMBuildings.Patches" && method.Name == "Apply") {
            RemoveHook(scope, method, "options: Builder page shown", "Select");
            RemoveHook(scope, method, "construction options (campaign start screen)", "ShowSetup");
        }
        return false;
    }

    // Takes one "Hook(what, AccessTools.Method(...), ...)" statement out of the
    // add-on's list of hooks. Each one runs straight from the end of the hook
    // before it to its own call, and no branch goes into it.
    private static void RemoveHook(AdapterScope scope, MethodDefinition method, string what, string target)
    {
        static bool IsHook(Instruction i) => i.Operand is MethodReference m && m.Name.StartsWith("<Apply>g__Hook", StringComparison.Ordinal);
        var code = method.Body.Instructions;
        var name = code.Single(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, what));
        Instruction first = name, last = name;
        while (first.Previous != null && !IsHook(first.Previous)) first = first.Previous;
        while (last != null && !IsHook(last)) last = last.Next;
        if (first.Previous == null || last == null) throw new InvalidOperationException("Uninspected hook list around " + what);
        var range = new HashSet<Instruction>();
        for (var i = first; ; i = i.Next) { range.Add(i); if (i == last) break; }
        bool straight = range.All(i => i.OpCode.FlowControl == FlowControl.Next || i.OpCode.FlowControl == FlowControl.Call) &&
            range.Any(i => i.OpCode == OpCodes.Ldstr && Equals(i.Operand, target)) &&
            !code.Any(i => i.Operand is Instruction to && range.Contains(to) || i.Operand is Instruction[] many && many.Any(range.Contains)) &&
            !method.Body.ExceptionHandlers.Any(h => new[] { h.TryStart, h.TryEnd, h.HandlerStart, h.HandlerEnd, h.FilterStart }.Any(i => i != null && range.Contains(i)));
        if (!straight) throw new InvalidOperationException("Uninspected hook " + what);
        foreach (var i in range) code.Remove(i);
        scope.Count("old-hooks");
    }

    private static bool ConstructionRewriteCall(AdapterScope scope, TypeDefinition type, MethodDefinition method, Instruction instruction, MethodReference call)
    {
        string owner = call.DeclaringType.FullName;
        if (owner == StripWindow && call.Name == ".ctor" && call.Parameters.Count == 4) {
            if (instruction.OpCode != OpCodes.Newobj) throw new InvalidOperationException("Uninspected strip window in " + type.FullName + "::" + method.Name);
            var wider = new MethodReference(".ctor", call.ReturnType, call.DeclaringType) { HasThis = true };
            foreach (var parameter in call.Parameters) wider.Parameters.Add(new ParameterDefinition(parameter.ParameterType));
            wider.Parameters.Add(new ParameterDefinition(scope.Module.TypeSystem.Double));
            wider.Parameters.Add(new ParameterDefinition(scope.Module.TypeSystem.Double));
            scope.Replace(method, instruction, Instruction.Create(OpCodes.Ldc_R8, 1824.0), Instruction.Create(OpCodes.Ldc_R8, 900.0),
                Instruction.Create(OpCodes.Newobj, wider));
            scope.Count("strip-window");
            return true;
        }
        if (owner == BaseWindow && call.Parameters.Count == 0 && BaseTabNames.TryGetValue(call.Name, out string now)) {
            instruction.Operand = new MethodReference(now, call.ReturnType, call.DeclaringType) { HasThis = true };
            scope.Count("base-tabs");
            return true;
        }
        return false;
    }
}
