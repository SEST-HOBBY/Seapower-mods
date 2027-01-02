using System;
using System.Collections.Generic;

namespace Sest.RuntimeFixes;

// The eight settings that change the war of Global Command Operations (how
// strong the enemy's action zones are, whether he has to find our ships, how
// often troops are sent) are chosen once and then stay (owner, 2 Jan 2027, on
// the F11 menu: "maybe limited in terms of what you can do and change", and
// then "New layout, settings locked"). A campaign, new or begun before this,
// leaves them open for its first three days of campaign time; the player can
// fix them sooner. What is only a matter of comfort stays free. The date is
// kept with the score (CampaignScoreRules.cs). WorldRulesFixed=0 in
// sest_runtime.ini: everything stays free, as before.
internal static class WorldRules
{
    internal const double OpenHours = 72;
    internal static bool On;

    internal const double Reminder = 12;      // hours before they are fixed

    private static bool Applies(object state) => On && state != null && WorldScore.ScoreOf(state) != null && !WorldNuclear.InTutorial(state);

    // Until when they can be changed; null where they are fixed, and where they always can be.
    internal static DateTime? Until(object state)
    {
        if (!Applies(state)) return null;
        DateTime at = WorldScore.Now(state), until = WorldScore.ScoreOf(state).RulesUntil;
        return until == default ? at.AddHours(OpenHours) : at < until ? until : (DateTime?)null;
    }

    internal static bool Free(object state) => !Applies(state) || Until(state) != null;

    internal static void Fix(object state)
    {
        if (Until(state) == null) return;
        DateTime at = WorldScore.Now(state);
        WorldScore.Change(state, s => s.RulesUntil = at);
    }

    // With the clock (WorldScore.AfterAdvance): the three days begin with its
    // first step. What to tell the player, or null. The reminder ends a
    // "Forward a week", so that the days cannot pass unseen.
    internal static string Turn(object state, CampaignScore score, DateTime at)
    {
        if (!Applies(state)) return null;
        if (score.RulesUntil == default)
        {
            score.RulesUntil = at.AddHours(OpenHours);
            return "The rules of this campaign can be set until " + MissileSite.At(score.RulesUntil) + ": press F11, Campaign. After that they stay as they are.";
        }
        if (score.RulesTold || at >= score.RulesUntil || at < score.RulesUntil.AddHours(-Reminder)) return null;
        score.RulesTold = true;
        WorldNeutrals.StopForward();
        return "The rules of this campaign are fixed on " + MissileSite.At(score.RulesUntil) + ". This is the last chance to set them: press F11, Campaign.";
    }

    // One such setting: buttons or a list while it is open, its value and a lock after that.
    internal static void Row(CampaignCosts.CostView v, object state, string label, IList<string> words, int value, Action<int> set)
    {
        bool free = Free(state);
        v.AddChoice(new PageChoice { Label = label, Value = words[value], Locked = !free, Names = free ? words : null, Now = value, Set = i => { if (Free(state)) set(i); v.Changed(); } });
    }
}
