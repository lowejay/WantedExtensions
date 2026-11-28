using System;
using Newtonsoft.Json;
using WantedExtensions.Core;

internal static class DailyQuotaFixtures
{
    private static string Id(int value) => value.ToString("x32");
    private static QuotaResult Run(DailyQuota book,string action,int id,string board="board-a",string player="player-a",
        int day=10,double now=100,double expires=115,RerollSettings? settings=null) =>
        book.Apply(action,Id(id),board,player,day,now,expires,settings ?? new RerollSettings
            { BoardDailyLimitEnabled=true,BoardDailyLimit=1,PlayerDailyLimitEnabled=true,PlayerDailyLimit=1 });

    public static void Run(Action<bool,string> check)
    {
        check(!DailyQuota.Enabled(new RerollSettings()),"daily limits are entirely opt-in by default");
        check(DailyQuota.Enabled(new RerollSettings { BoardDailyLimitEnabled=true }) &&
            DailyQuota.Enabled(new RerollSettings { PlayerDailyLimitEnabled=true }),"either daily cap can be enabled independently");
        var boardOnly=new RerollSettings { BoardDailyLimitEnabled=true,BoardDailyLimit=1 };
        var playerOnly=new RerollSettings { PlayerDailyLimitEnabled=true,PlayerDailyLimit=1 };
        var book=new DailyQuota();
        check(Run(book,"reserve",1,settings:boardOnly).State=="reserved","server grants an available board allowance before payment");
        check(Run(book,"reserve",2,player:"player-b",settings:boardOnly).State=="denied",
            "competing players cannot reserve the same board's final allowance");
        check(Run(book,"reserve",3,board:"board-b",settings:boardOnly).State=="reserved",
            "a board-only cap leaves other boards independent");
        check(Run(book,"release",1,settings:boardOnly).State=="cancelled" &&
            Run(book,"reserve",2,player:"player-b",settings:boardOnly).State=="reserved",
            "cancelled or failed payment releases the allowance for another player");
        check(Run(book,"commit",2,player:"player-b",settings:boardOnly).State=="committed" &&
            Run(book,"reserve",4,player:"player-c",settings:boardOnly).State=="denied",
            "a successful paid reroll consumes the board's daily allowance");
        check(Run(book,"release",2,player:"player-b",settings:boardOnly).State=="committed",
            "late release cannot erase a successful reroll from daily usage");
        check(Run(book,"reserve",5,day:11,now:120,expires:135,settings:boardOnly).State=="reserved",
            "the board gets fresh allowance at the next in-game dawn");

        book=new DailyQuota();
        Run(book,"reserve",10,settings:playerOnly);
        check(Run(book,"reserve",11,board:"board-b",settings:playerOnly).State=="denied",
            "one player's simultaneous requests on different boards share a single daily cap");
        check(Run(book,"reserve",12,player:"player-b",settings:playerOnly).State=="reserved",
            "player-only caps do not block a different player on the same board");
        Run(book,"commit",10,settings:playerOnly);
        check(Run(book,"reserve",13,board:"board-c",settings:playerOnly).State=="denied",
            "moving boards or reconnecting with the same character does not reset player usage");
        check(Run(book,"reserve",14,board:"board-c",day:11,now:120,expires:135,settings:playerOnly).State=="reserved",
            "player allowance also resets at in-game dawn");

        var both=new RerollSettings { BoardDailyLimitEnabled=true,BoardDailyLimit=2,PlayerDailyLimitEnabled=true,PlayerDailyLimit=1 };
        book=new DailyQuota(); Run(book,"reserve",20,settings:both);
        check(Run(book,"reserve",21,player:"player-b",settings:both).State=="reserved" &&
            Run(book,"reserve",22,player:"player-c",settings:both).State=="denied" &&
            Run(book,"reserve",23,board:"board-b",settings:both).State=="denied",
            "both toggles enforce the tighter applicable board or player allowance");
        Run(book,"commit",20,settings:both); Run(book,"commit",21,player:"player-b",settings:both);
        int entries=book.Entries.Count;
        check(Run(book,"commit",20,now:999,expires:1014,settings:both).State=="committed" && book.Entries.Count==entries,
            "duplicate or delayed commit is idempotent even after its reservation deadline");
        var restored=WantedExtensions.Json.Read<DailyQuota>(WantedExtensions.Json.Write(book))!;
        restored.Validate();
        check(Run(restored,"reserve",24,player:"player-c",settings:both).State=="denied" &&
            Run(restored,"commit",20,settings:both).State=="committed",
            "ledger field serialization preserves usage and duplicate decisions across restart");
        check(Run(new DailyQuota(),"reserve",20,settings:both).State=="reserved",
            "a separate world's ledger has independent usage");

        book=new DailyQuota(); Run(book,"reserve",30);
        check(Run(book,"reserve",30,expires:1000).State=="reserved" && book.Entries[Id(30)].Expires==115,
            "duplicate reserve neither consumes another place nor extends its deadline");
        check(Run(book,"reserve",31,now:115,expires:130).State=="reserved" &&
            Run(book,"commit",30,now:115,expires:130).State=="denied",
            "expired reservations release capacity and cannot later commit");
        check(Run(book,"reserve",30,now:116,expires:131).State=="denied",
            "a cancelled reservation cannot be revived with a new expiry");
        check(Run(book,"commit",999).State=="denied","a quota commit requires a recorded reservation");
        check(Run(book,"commit",31,player:"someone-else",now:116,expires:131).State=="denied" &&
            Run(book,"commit",31,board:"another-board",now:116,expires:131).State=="denied",
            "an existing quota reservation cannot be claimed by another player or board");

        book=new DailyQuota(); Run(book,"reserve",40);
        check(Run(book,"commit",40,day:11,now:101,expires:115).State=="committed" && book.Entries[Id(40)].Day==11,
            "a pending reroll crossing dawn is counted on the day it succeeds");
        book=new DailyQuota(); Run(book,"reserve",41);
        Run(book,"reserve",42,day:11,now:101,expires:116);
        check(Run(book,"commit",41,day:11,now:102,expires:115).State=="denied" &&
            Run(book,"commit",42,day:11,now:102,expires:116).State=="committed",
            "cross-dawn commits recheck new-day reservations instead of overspending the new cap");

        var two=new RerollSettings { PlayerDailyLimitEnabled=true,PlayerDailyLimit=2 };
        book=new DailyQuota(); Run(book,"reserve",50,settings:two); Run(book,"reserve",51,board:"board-b",settings:two);
        check(Run(book,"commit",50,settings:playerOnly).State=="denied" &&
            Run(book,"commit",51,board:"board-b",settings:playerOnly).State=="committed",
            "lowering a live cap cancels excess pending work without overspending the new limit");
        book=new DailyQuota(); Run(book,"reserve",52,settings:playerOnly);
        check(Run(book,"commit",52,settings:new RerollSettings()).State=="committed" &&
            Run(book,"reserve",53,board:"board-b",settings:playerOnly).State=="denied",
            "turning caps off does not lose an existing paid reservation or erase recorded usage");
        check(Run(book,"reserve",54,day:9).State=="denied" && Run(book,"commit",52,day:9).State=="committed",
            "world-clock rollback does not reset allowance or reverse a committed outcome");

        book=new DailyQuota(); Run(book,"reserve",60);
        var candidate=book.Copy(); Run(candidate,"commit",60);
        check(book.Entries[Id(60)].State=="reserved" && candidate.Entries[Id(60)].State=="committed",
            "discarding a failed persistence candidate leaves the live ledger unchanged");
        book=new DailyQuota(); Run(book,"reserve",61,expires:1000);
        check(book.Entries[Id(61)].Expires==115,"server bounds reservation lifetime to fifteen seconds");
        book=new DailyQuota();
        check(book.Apply("reserve","not-a-guid","b","p",10,100,115,boardOnly).State=="denied" &&
            Run(book,"reserve",62,now:double.NaN).State=="denied",
            "invalid quota identifiers and clocks cannot reserve allowance");
        book.Version=2;
        bool bad=false; try { book.Validate(); } catch (InvalidOperationException) { bad=true; }
        check(bad,"unsupported saved quota data is rejected instead of resetting daily usage");
        bool MissingRejected(string text)
        {
            try { WantedExtensions.Json.Read<DailyQuota>(text); return false; }
            catch (JsonSerializationException) { return true; }
        }
        check(MissingRejected("{}") && MissingRejected("{\"Version\":1,\"LatestDay\":10}"),
            "production JSON reader rejects missing ledger fields instead of accepting an empty quota book");
        string incomplete="{\"Version\":1,\"LatestDay\":10,\"Entries\":{\""+Id(1)+"\":{\"Id\":\""+Id(1)+"\"}}}";
        check(MissingRejected(incomplete),"production JSON reader requires complete quota entry identity, state and clock fields");

        var pending=new Transaction { State="reserving",Expires=15,CooldownUntil=2 };
        check(pending.Busy(10) && !pending.Busy(15),"quota preparation holds the board until its reservation expires");
        pending.State="committing";
        check(pending.Busy(1000),"a paid quota confirmation holds the board while its durable result is recovered");
    }
}
