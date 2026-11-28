using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace WantedExtensions.Core
{
    [DataContract]
    public sealed class QuotaEntry
    {
        [DataMember(IsRequired=true)] public string Id = "";
        [DataMember(IsRequired=true)] public string Board = "";
        [DataMember(IsRequired=true)] public string Player = "";
        [DataMember(IsRequired=true)] public string State = "reserved";
        [DataMember(IsRequired=true)] public int Day;
        [DataMember(IsRequired=true)] public double Expires;
        public QuotaEntry Copy() => (QuotaEntry)MemberwiseClone();
    }

    public sealed class QuotaResult
    {
        public string State, Message;
        public bool Changed;
        public QuotaResult(string state, string message = "", bool changed = false)
        { State=state; Message=message; Changed=changed; }
    }

    // Server-owned, world-scoped data. A pending reservation holds a place in
    // both applicable caps; only a successful commit becomes daily usage.
    [DataContract]
    public sealed class DailyQuota
    {
        [DataMember(IsRequired=true)] public int Version = 1;
        [DataMember(IsRequired=true)] public int LatestDay = -1;
        [DataMember(IsRequired=true)] public Dictionary<string, QuotaEntry> Entries = new Dictionary<string, QuotaEntry>();
        public static bool Enabled(RerollSettings s) => s.BoardDailyLimitEnabled || s.PlayerDailyLimitEnabled;

        public void Validate()
        {
            if (Version != 1 || LatestDay < -1 || Entries == null || Entries.Count > 50000)
                throw new InvalidOperationException("Invalid or oversized daily quota ledger.");
            foreach (var pair in Entries)
            {
                var e=pair.Value;
                if (e == null || pair.Key != e.Id || !Guid.TryParseExact(e.Id,"N",out _) ||
                    string.IsNullOrEmpty(e.Board) || e.Board.Length>80 || string.IsNullOrEmpty(e.Player) || e.Player.Length>30 ||
                    e.Day<0 || e.Day>LatestDay || double.IsNaN(e.Expires) || double.IsInfinity(e.Expires) ||
                    (e.State!="reserved" && e.State!="committed" && e.State!="cancelled"))
                    throw new InvalidOperationException("Invalid daily quota entry; preserve the ledger for recovery.");
            }
        }

        public DailyQuota Copy() => new DailyQuota { Version=Version, LatestDay=LatestDay,
            Entries=Entries.ToDictionary(p=>p.Key,p=>p.Value.Copy()) };

        public QuotaResult Apply(string action, string id, string board, string player,
            int day, double now, double expires, RerollSettings settings)
        {
            Validate(); settings.Validate();
            if (!Guid.TryParseExact(id,"N",out _) || string.IsNullOrEmpty(board) || board.Length>80 ||
                string.IsNullOrEmpty(player) || player.Length>30 || day<0 ||
                double.IsNaN(now) || double.IsInfinity(now) || double.IsNaN(expires) || double.IsInfinity(expires))
                return new QuotaResult("denied","Invalid daily reroll request.");
            Entries.TryGetValue(id,out var entry);
            if (entry != null && (entry.Board!=board || entry.Player!=player))
                return new QuotaResult("denied","Daily reroll reservation identity mismatch.");
            if (action=="release")
            {
                if (entry==null || entry.State=="cancelled") return new QuotaResult("cancelled");
                if (entry.State=="committed") return new QuotaResult("committed");
                entry.State="cancelled"; return new QuotaResult("cancelled",changed:true);
            }
            if (action!="reserve" && action!="commit") return new QuotaResult("denied","Unknown daily reroll operation.");
            if (entry?.State=="committed") return new QuotaResult("committed");
            if (entry?.State=="cancelled") return new QuotaResult("denied","Daily reroll reservation was cancelled.");
            if (day<LatestDay) return new QuotaResult("denied","The world day moved backwards. Daily limits need an admin review.");
            if (entry==null && action=="commit") return new QuotaResult("denied","Daily reroll reservation is unavailable.");
            if ((entry?.Expires ?? expires)<=now)
            {
                if (entry!=null) entry.State="cancelled";
                return new QuotaResult("denied","Daily reroll reservation expired. Please try again.",entry!=null);
            }
            // A duplicate reserve keeps its original deadline and consumes no extra place.
            if (action=="reserve" && entry!=null) return new QuotaResult("reserved");
            string? problem=Problem(board,player,id,day,now,settings);
            if (problem!=null)
            {
                if (entry!=null) entry.State="cancelled";
                return new QuotaResult("denied",problem,entry!=null);
            }
            LatestDay=Math.Max(LatestDay,day);
            if (entry==null)
            {
                entry=new QuotaEntry { Id=id, Board=board, Player=player, Day=day, Expires=Math.Min(expires,now+15) };
                Entries.Add(id,entry);
            }
            entry.Day=day;
            if (action=="commit") entry.State="committed";
            // Recent outcomes preserve retry idempotence across dawn. A completed
            // board receipt remains authoritative after old quota records are pruned.
            foreach (var old in Entries.Where(p=>p.Value.Day<day-2 && p.Key!=id).Select(p=>p.Key).ToArray()) Entries.Remove(old);
            Validate();
            return new QuotaResult(entry.State,changed:true);
        }

        private string? Problem(string board,string player,string ownId,int day,double now,RerollSettings settings)
        {
            var used=Entries.Values.Where(e=>e.Id!=ownId && e.Day==day &&
                (e.State=="committed" || e.State=="reserved" && e.Expires>now)).ToArray();
            if (settings.BoardDailyLimitEnabled && used.Count(e=>e.Board==board)>=settings.BoardDailyLimit)
                return "This board's daily reroll limit is reached or reserved. Try again after a pending reroll finishes or at dawn.";
            if (settings.PlayerDailyLimitEnabled && used.Count(e=>e.Player==player)>=settings.PlayerDailyLimit)
                return "Your daily reroll limit across all boards is reached or reserved. Try again after a pending reroll finishes or at dawn.";
            return null;
        }
    }
}
