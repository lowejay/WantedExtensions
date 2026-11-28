using System;
using System.Globalization;
using WantedExtensions.Core;

internal static class ConfigFixtures
{
    public static void Run(Action<bool,string> check,string template)
    {
        var defaults=SettingsFile.Parse(template);
        check(defaults.Columns==5 && defaults.Rows==8 && defaults.CostAmount==100 && defaults.CostItem=="Coins" && defaults.Enabled &&
            defaults.Same==70 && defaults.Minus==15 && defaults.Plus==15 && defaults.CooldownSeconds==2 &&
            !defaults.BoardDailyLimitEnabled && !defaults.PlayerDailyLimitEnabled && defaults.BoardDailyLimit==5 && defaults.PlayerDailyLimit==3,
            "shipped template matches every plug-and-play default");
        var partial=SettingsFile.Parse("[Chest]\nColumns = 6",requireComplete:false);
        check(partial.Columns==6 && partial.Rows==8 && partial.CostAmount==100,"pre-launch partial config preserves custom values and fills defaults");
        bool Invalid(string text)
        {
            try { SettingsFile.Parse(text); return false; }
            catch (Exception e) when (e is FormatException || e is ArgumentException) { return true; }
        }
        check(Invalid("[Chest]\nColumns = 6"),"incomplete live save is not applied as defaults");
        check(Invalid(template.Replace("CostAmount = 100","CostAmount = nope")),"invalid number rejected instead of silently resetting cost");
        check(Invalid(template.Replace("Enabled = true","Enabled = sometimes")),"invalid boolean rejected");
        check(Invalid(template.Replace("SameChance = 70","SameChance = 80")),"invalid probability total rejected as one snapshot");
        check(Invalid(template.Replace("Rows = 8","Rows = 0")),"out-of-range dimensions rejected");
        check(Invalid(template+"\n[Reroll]\nCostAmount = 200\n"),"duplicate settings are rejected as ambiguous");
        var comments=SettingsFile.Parse("\uFEFF; extra comment\r\n"+template+"\r\n[Future]\r\nExtra = value\r\n");
        check(comments.CostAmount==100,"BepInEx comments, BOM, CRLF and unknown future keys are supported");
        var culture=CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("fr-FR");
            var decimalConfig=SettingsFile.Parse(template.Replace("CooldownSeconds = 2","CooldownSeconds = 2.5"));
            check(decimalConfig.CooldownSeconds==2.5,"config numbers parse invariantly across server locales");
        }
        finally { CultureInfo.CurrentCulture=culture; }
        check(Invalid(template.Replace("CooldownSeconds = 2","CooldownSeconds = NaN")),"non-finite cooldown rejected on reload");

        var live=new LiveConfig();
        check(live.Prime(template)==ReloadResult.Applied && live.LastGood!.CostAmount==100,"first launch accepts a complete default config immediately");
        string update=template.Replace("CostAmount = 100","CostAmount = 200");
        var before=live.LastGood;
        check(live.Observe(update,1)==ReloadResult.None && live.Observe(update,1.5)==ReloadResult.None && live.LastGood!.CostAmount==100,
            "config edits debounce before changing live settings");
        check(live.Observe(update,2)==ReloadResult.Applied && live.LastGood!.CostAmount==200 && before!.CostAmount==100,
            "valid reload atomically swaps snapshot without changing an earlier quote");
        string bad=update.Replace("MinusChance = 15","MinusChance = 20");
        live.Observe(bad,3);
        check(live.Observe(bad,4)==ReloadResult.Rejected && live.LastGood!.CostAmount==200 && live.Error!=null,
            "invalid live file retains the last accepted settings");
        check(live.Observe(bad,5)==ReloadResult.None,"unchanged invalid file does not generate repeated reload failures");
        live.Observe("",6);
        check(live.Observe("",7)==ReloadResult.Rejected && live.LastGood!.CostAmount==200,"empty/truncated save cannot erase last-good config");
        string fixedConfig=template.Replace("CostAmount = 100","CostAmount = 300");
        live.Observe(fixedConfig,8);
        check(live.Observe(fixedConfig,9)==ReloadResult.Applied && live.LastGood!.CostAmount==300 && live.Error==null,
            "correcting a rejected file recovers without restarting");
        check(live.Observe(fixedConfig,10)==ReloadResult.None,"accepted unchanged file is not reapplied in a loop");
        live.Observe(update,11); live.Observe(template,11.5);
        check(live.Observe(template,12)==ReloadResult.None && live.Observe(template,12.5)==ReloadResult.Applied && live.LastGood!.CostAmount==100,
            "rapid successive saves apply only the latest stable content");
        var invalidStartup=new LiveConfig();
        check(invalidStartup.Prime("[Reroll]\nCostAmount = nope",allowPartial:true)==ReloadResult.Rejected && invalidStartup.LastGood==null,
            "invalid startup config does not silently enable a default-price purchase");
        string old=template.Substring(0,template.IndexOf("[DailyLimits]",StringComparison.Ordinal)).Replace("CostAmount = 100","CostAmount = 250");
        var migrated=SettingsFile.Parse(old,requireComplete:false);
        check(migrated.CostAmount==250 && !migrated.BoardDailyLimitEnabled && !migrated.PlayerDailyLimitEnabled,
            "old configs preserve price and default both new limits to disabled during startup migration");
        check(Invalid(old),"incomplete live saves cannot remove daily-limit settings and silently disable caps");
        var limits=SettingsFile.Parse(template.Replace("BoardEnabled = false","BoardEnabled = true").Replace("PlayerEnabled = false","PlayerEnabled = true"));
        check(limits.BoardDailyLimitEnabled && limits.PlayerDailyLimitEnabled && limits.BoardDailyLimit==5 && limits.PlayerDailyLimit==3,
            "board and player daily limits are parsed as independent server settings");
        check(Invalid(template.Replace("BoardEnabled = false","BoardEnabled = maybe")),"invalid daily-limit toggle is rejected");
        check(Invalid(template.Replace("BoardLimit = 5","BoardLimit = 0")) && Invalid(template.Replace("PlayerLimit = 3","PlayerLimit = 1001")),
            "invalid daily-cap amounts are rejected even when their toggles are off");
        var liveLimits=new LiveConfig(); liveLimits.Prime(template);
        var enabled=template.Replace("PlayerEnabled = false","PlayerEnabled = true");
        liveLimits.Observe(enabled,1); liveLimits.Observe(enabled,2);
        liveLimits.Observe(old,3);
        check(liveLimits.Observe(old,4)==ReloadResult.Rejected && liveLimits.LastGood!.PlayerDailyLimitEnabled,
            "truncated live edit retains an enabled daily limit instead of resetting it");
    }
}
