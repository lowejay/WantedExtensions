using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace WantedExtensions.Core
{
    public static class SettingsFile
    {
        private static readonly string[] Keys = { "Chest.Columns", "Chest.Rows", "Reroll.Enabled", "Reroll.CostItem",
            "Reroll.CostAmount", "Reroll.SameChance", "Reroll.MinusChance", "Reroll.PlusChance", "Reroll.CooldownSeconds",
            "DailyLimits.BoardEnabled", "DailyLimits.BoardLimit", "DailyLimits.PlayerEnabled", "DailyLimits.PlayerLimit" };

        public static RerollSettings Parse(string text, bool requireComplete = true)
        {
            if (text.Length > 65536) throw new FormatException("Config exceeds 64 KiB.");
            var values = new Dictionary<string,string>(StringComparer.Ordinal);
            string section = "";
            using (var reader = new StringReader(text))
            {
                string? raw;
                while ((raw = reader.ReadLine()) != null)
                {
                    string line = raw.Trim().TrimStart('\uFEFF');
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    if (line.StartsWith("["))
                    {
                        if (!line.EndsWith("]")) throw new FormatException("Incomplete config section header.");
                        section = line.Substring(1,line.Length-2).Trim(); continue;
                    }
                    int equals = line.IndexOf('=');
                    if (equals < 1) throw new FormatException("Config lines must be comments, sections or Key = Value.");
                    string key = section + "." + line.Substring(0,equals).Trim();
                    if (!Keys.Contains(key)) continue; // Preserve compatibility with unrelated/future keys.
                    if (values.ContainsKey(key)) throw new FormatException("Duplicate config setting: " + key);
                    values.Add(key,line.Substring(equals+1).Trim());
                }
            }
            if (requireComplete)
                foreach (var key in Keys)
                    if (!values.ContainsKey(key)) throw new FormatException("Incomplete config; missing " + key);
            var s = new RerollSettings();
            string Value(string key, string fallback) => values.TryGetValue(key,out var v) ? v : fallback;
            int Number(string key,int fallback)
            {
                if (!int.TryParse(Value(key,fallback.ToString(CultureInfo.InvariantCulture)),NumberStyles.Integer,CultureInfo.InvariantCulture,out int n))
                    throw new FormatException(key + " must be an integer.");
                return n;
            }
            s.Columns=Number("Chest.Columns",s.Columns); s.Rows=Number("Chest.Rows",s.Rows);
            if (!bool.TryParse(Value("Reroll.Enabled",s.Enabled.ToString()),out s.Enabled)) throw new FormatException("Reroll.Enabled must be true or false.");
            s.CostItem=Value("Reroll.CostItem",s.CostItem); s.CostAmount=Number("Reroll.CostAmount",s.CostAmount);
            s.Same=Number("Reroll.SameChance",s.Same); s.Minus=Number("Reroll.MinusChance",s.Minus); s.Plus=Number("Reroll.PlusChance",s.Plus);
            if (!double.TryParse(Value("Reroll.CooldownSeconds",s.CooldownSeconds.ToString(CultureInfo.InvariantCulture)),
                NumberStyles.Float,CultureInfo.InvariantCulture,out s.CooldownSeconds)) throw new FormatException("Reroll.CooldownSeconds must be a number.");
            if (!bool.TryParse(Value("DailyLimits.BoardEnabled",s.BoardDailyLimitEnabled.ToString()),out s.BoardDailyLimitEnabled) ||
                !bool.TryParse(Value("DailyLimits.PlayerEnabled",s.PlayerDailyLimitEnabled.ToString()),out s.PlayerDailyLimitEnabled))
                throw new FormatException("Daily limit toggles must be true or false.");
            s.BoardDailyLimit=Number("DailyLimits.BoardLimit",s.BoardDailyLimit);
            s.PlayerDailyLimit=Number("DailyLimits.PlayerLimit",s.PlayerDailyLimit);
            s.Validate(); return s;
        }
    }

    public enum ReloadResult { None, Applied, Rejected }

    public sealed class LiveConfig
    {
        public RerollSettings? LastGood { get; private set; }
        public string? Error { get; private set; }
        private string? observed, processed;
        private double changedAt;
        private readonly double debounceSeconds;
        public LiveConfig(double debounceSeconds = 0.75) { this.debounceSeconds=debounceSeconds; }

        public ReloadResult Prime(string text, bool allowPartial = false)
        {
            observed=processed=text;
            return Accept(text,!allowPartial);
        }
        public ReloadResult Observe(string text,double now)
        {
            if (text != observed) { observed=text; changedAt=now; return ReloadResult.None; }
            if (text == processed || now-changedAt < debounceSeconds) return ReloadResult.None;
            processed=text;
            return Accept(text,true);
        }
        private ReloadResult Accept(string text,bool complete)
        {
            try { var next=SettingsFile.Parse(text,complete); LastGood=next; Error=null; return ReloadResult.Applied; }
            catch (Exception e) { Error=e.Message; return ReloadResult.Rejected; }
        }
    }
}
