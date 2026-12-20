using System;
using System.Collections;
using System.Collections.Generic;
using Sest.RuntimeFixes;
class RegionalWatchTests {
    static void Check(bool ok) { if(!ok) throw new Exception("regional watch check failed"); }
    static void Main() {
        var now=new DateTime(2028,10,3);
        var q=new ArrayList();
        Action<string,string,string,int> add=(side,kind,body,age)=>q.Add(new {SideId=side,Kind=kind,Text=body,At=now.AddHours(-age),IntelWarning=false,Where=new {Lat=-54.0,Lon=295.0}});
        Func<object,string,object> field=(m,k)=>m.GetType().GetProperty(k).GetValue(m,null);
        add("blue","Supply","convoy",1);
        add("red","Supply","enemy",0);
        add("blue","Contact","stale",25);
        add("blue","Contact","future",-1);
        add("blue","Economy","other",0);
        var r=RegionalWatch.Read(q,"blue",now,field);
        Check(r.Length==1 && r[0].Contains("Drake") && r[0].Contains("convoy"));
        for(int i=0;i<6;i++) add("blue","Contact","contact "+i,0);
        r=RegionalWatch.Read(q,"blue",now,field);
        Check(r.Length==4 && r[0].Contains("contact 5"));
        Check(RegionalWatch.Read(q,"",now,field).Length==0);
        Check(RegionalWatch.Priority("StormRescue") && RegionalWatch.Priority("RunSupplies") && !RegionalWatch.Priority("Intercept"));
        Check(RegionalWatch.Area(-77,166)=="Southern Ocean");
        Console.WriteLine("Regional watch tests passed");
    }
}
