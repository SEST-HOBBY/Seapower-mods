using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace Sest.RuntimeFixes;

// Read only the player's recent dispatches while the Overview is open.
// Use coarse geographic captions, never the registry's unverified trigger polygons.
internal static class RegionalWatch
{
    internal static bool Priority(string kind)
    {
        switch (kind)
        {
            case "RunSupplies": case "CoverConvoy": case "CoverLane":
            case "StormRescue": case "Rescue": case "Splashdown": case "Evacuate": return true;
            default: return false;
        }
    }

    internal static string Area(double lat, double lon)
    {
        if (double.IsNaN(lat) || double.IsNaN(lon) || Math.Abs(lat)>90 || Math.Abs(lon)>360) return "";
        lon = ((lon+540)%360)-180;
        if (lat <= -60) return "Southern Ocean";
        if (lat < -48 && lon >= -80 && lon <= -52) return "Patagonia / Drake";
        if (lat < -25 && lon >= 12 && lon <= 37) return "Southern Africa";
        if (lat < -9 && lat >= -26 && lon >= 32 && lon <= 49) return "Mozambique Channel";
        if (lat < 6 && lat >= -48 && lon >= -85 && lon <= -32) return "South America";
        if (lat < 0 && lon >= -32 && lon < 12) return "South Atlantic";
        if (lat < -25 && lon >= 148 && lon <= 179) return "Tasman region";
        return lat.ToString("0.0",CultureInfo.InvariantCulture) + ", " + lon.ToString("0.0",CultureInfo.InvariantCulture);
    }

    internal static string[] Read(IList messages, string side, DateTime now, Func<object,string,object> field)
    {
        if (messages == null || string.IsNullOrEmpty(side)) return new string[0];
        var lines = new List<string>();
        int end = messages.Count;
        for (int i=end-1; i>=Math.Max(0,end-128) && lines.Count<4; i--)
        {
            object m = messages[i];
            if (m == null || side != (field(m,"SideId") as string)) continue;
            if (!(field(m,"At") is DateTime at) || at>now || (now-at).TotalHours>24) continue;
            string kind = Convert.ToString(field(m,"Kind"));
            if (kind!="Supply" && kind!="Contact" && !Equals(field(m,"IntelWarning"),true)) continue;
            string text = (field(m,"Text") as string ?? "").Replace('\r',' ').Replace('\n',' ').Trim();
            if (text.Length==0) continue;
            object pos = field(m,"Where");
            string area = pos == null ? "" : Area(Convert.ToDouble(field(pos,"Lat")),Convert.ToDouble(field(pos,"Lon")));
            if (area.Length>0) area += " | ";
            lines.Add(at.ToString("dd MMM HH:mm",CultureInfo.InvariantCulture)+" | "+area+(text.Length>168 ? text.Substring(0,165)+"..." : text));
        }
        return lines.ToArray();
    }
}
