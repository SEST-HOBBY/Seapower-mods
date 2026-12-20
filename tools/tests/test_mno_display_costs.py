"""Exercise actual SyncWindow with a fake owner and cost surface, without Unity."""
from pathlib import Path
import subprocess
import tempfile
import unittest
from tools.tests.test_contacts_fix import mono_toolchain

RUNTIME = Path(__file__).resolve().parents[2] / "integration/beta-feature-parity/runtime"


class DisplayCosts(unittest.TestCase):
    def test_hidden_open_close_and_reopen(self):
        tools = mono_toolchain()
        if not tools:
            self.skipTest("needs Mono")
        compiler, mono, env = tools
        source = (RUNTIME / "F11CombatCosts.cs").read_text()
        methods = source[source.index("private static void SyncWindow("):]
        fixture = """
using System;
using System.Reflection;
class Owner {
    public Owner flags;
    public bool open;
    public Owner() { flags = this; }
}
class CampaignCosts {
    public class CostView {}
    public static int captures;
    public static bool TaskForceMenuAvailable() { return true; }
    public static string CurrentSource() { return "test"; }
    public static int SavedGames() { return 0; }
    public static int CaptureLive(string name) { captures++; return 0; }
    public static CostView CampaignView(int x) { return new CostView(); }
    public static CostView LiveView(int x) { return new CostView(); }
}
class NativeCombatSurface {
    public static Action action;
    public static void Tick(bool live, bool open, CampaignCosts.CostView v, string id, Action onClose, double t) {
        if (open != (onClose != null) || (open && v == null)) throw new Exception("callback or report");
        action = onClose;
    }
}
class Test {
    static FieldInfo visible = typeof(Owner).GetField("open"), visibility = typeof(Owner).GetField("flags");
    static bool menuShown;
    static double Now, nextLines;
    static string campaignScope;
    static CampaignCosts.CostView view;
    static void Main() {
        var a = new Owner(); var b = new Owner();
        for (int i=0; i<1000; i++) SyncWindow(a,true);
        if (CampaignCosts.captures!=0) throw new Exception("hidden work");
        a.open = b.open = true;
        SyncWindow(a,true); SyncWindow(b,true); NativeCombatSurface.action();
        if (!a.open || b.open || CampaignCosts.captures!=1) throw new Exception("stale owner or refresh");
        SyncWindow(b,true); Now=1; SyncWindow(a,true);
        if (CampaignCosts.captures!=2) throw new Exception("reopen");
        menuShown=true; SyncWindow(a,false); NativeCombatSurface.action();
        if (menuShown || !a.open) throw new Exception("menu close");
        SyncWindow(a,false);
    }
"""
        with tempfile.TemporaryDirectory() as t:
            src = Path(t) / "Test.cs"
            src.write_text(fixture + methods)
            exe = src.with_suffix(".exe")
            subprocess.run(compiler + ["-out:" + str(exe), str(src)], check=True, env=env, timeout=60)
            subprocess.run([mono, str(exe)], check=True, env=env, timeout=60)

    def test_registration_order_and_independent_late_binding(self):
        tick = (RUNTIME / "NativeCombatSurface.cs").read_text().split("internal static void Tick(")[1]
        self.assertLess(tick.index("PopOutBridge.EnsureBound()"), tick.index("if (!open"))
        self.assertLess(tick.index("if (!open"), tick.index("Register(PopOutBridge.Root)"))
        self.assertLess(tick.index("Register(PopOutBridge.Root)"), tick.index("PopOutBridge.HostOpening"))
        bridge = (RUNTIME / "PopOutBridge.cs").read_text().split("internal static void EnsureBound()")[1]
        self.assertIn("(screenType == null && !popRejected) || (!formationBound && !formationRejected)", bridge)
        self.assertLess(bridge.index("GetAssemblies()"), bridge.index("ContactWindowBridge.EnsureBound()"))
