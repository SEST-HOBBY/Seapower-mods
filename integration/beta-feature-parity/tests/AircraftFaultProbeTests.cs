// Standalone Mono fixture. Compile with AircraftFaultProbe.cs and Harmony only.
// Run under a disposable HOME, first with no opt-in, then with the flag set to 1.
using System;
using System.Runtime.CompilerServices;
using Sest.RuntimeFixes;
namespace UnityEngine { public class AnimationCurve {} }
namespace SeaPower
{
    public class ObjectBaseParameters { public string _objectIniName; }
    public class AircraftParameters : ObjectBaseParameters { public UnityEngine.AnimationCurve _machLimitCurve; }
    public class Aircraft {
        public ObjectBaseParameters _obp;
        public Exception fault;
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void setTelegraph(int telegraph) { if (fault != null) throw fault; }
    }
}
namespace Sest.RuntimeFixes
{
    static class Api
    {
        public static string last;
        public static int count;
        public static void Log(string s) { last = s; count++; }
        public static void LogFailure(string s, Exception e) { throw new Exception(s, e); }
    }
}
static class AircraftFaultProbeTests
{
    static void Check(bool ok) { if (!ok) throw new Exception(Api.last); }
    static void Main(string[] args)
    {
        bool enabled = args.Length > 0;
        AircraftFaultProbe.Install();
        var ac = new SeaPower.Aircraft();
        ac.setTelegraph(3);
        Check(Api.count == (enabled ? 1 : 0));
        ac.fault = new NullReferenceException();
        for (int i=0; i<10; i++)
        {
            if (i==1) ac._obp = new SeaPower.AircraftParameters { _objectIniName = "demo" };
            if (i==2) ((SeaPower.AircraftParameters)ac._obp)._machLimitCurve = new UnityEngine.AnimationCurve();
            try { ac.setTelegraph(3); Check(false); }
            catch (NullReferenceException e) { Check(ReferenceEquals(e, ac.fault)); }
            if (!enabled) continue;
            Check(Api.last.Contains("mach_curve=" + (i==0 ? "unknown" : i==1 ? "missing" : "present")));
            if (i>0) Check(Api.last.Contains("ini=demo;"));
        }
        Check(Api.count == (enabled ? 9 : 0));
        Console.WriteLine("PASS opted in=" + enabled + ", exception identity, no successful call noise, missing/present and cap");
    }
}
