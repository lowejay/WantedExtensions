using System;
using System.Linq;
using WantedExtensions.Core;

internal static class RerollFixtures
{
    private static int Count(string text) => Rules.CountNotices(text, s => s.StartsWith("contract:", StringComparison.Ordinal));
    private static string Snapshot(int count, string tag) => string.Join(";", Enumerable.Range(0, Rules.NoticeSlots)
        .Select(i => i < count ? $"contract:{tag}:{i}" : ""));
    private static Transaction Offer(int before, int after) => new()
    {
        Before = Snapshot(before, "old"), After = Snapshot(after, "new"),
        BeforeCount = before, AfterCount = after, Expires = 15, CooldownUntil = 2
    };

    public static void Run(Action<bool, string> check)
    {
        var settings = new RerollSettings();
        check(Rules.RequestProblem(0, 5)?.Contains("empty") == true,
            "empty board has an explicit decline before payment checks");
        check(Rules.RequestProblem(1, 5) == null && Rules.RequestProblem(5, 5) == null,
            "minimum and full boards still allow replacing their notices");
        check(Rules.RequestProblem(6, 5) != null && Rules.RequestProblem(1, 0) != null && Rules.RequestProblem(1, 11) != null,
            "invalid or exceeded configured limits cannot start a reroll");
        check(Rules.CountNotices(null, _ => true) == 0 && Count("") == 0 && Count(";;;;;;;;;") == 0 && Count("invalid;;;;;;;;;") == 0,
            "blank and invalid notice slots do not make an empty board eligible");
        check(Count(";;;;contract:last:0;;;;;") == 1,
            "a sparse board is counted by occupied notices, not slot position");
        check(Count(string.Join(";", Enumerable.Repeat("", Rules.NoticeSlots)) + ";contract:outside:0") == 0,
            "saved data outside Wanted's physical slots cannot make an empty board eligible");

        bool rejectsEmpty = false;
        try { Rules.RollCount(0, 5, settings, 99); }
        catch (ArgumentOutOfRangeException) { rejectsEmpty = true; }
        check(rejectsEmpty, "plus outcome cannot create notices by rerolling an empty board");
        var minusOnly = new RerollSettings { Same = 0, Minus = 100, Plus = 0 };
        var plusOnly = new RerollSettings { Same = 0, Minus = 0, Plus = 100 };
        check(Enumerable.Range(0, 100).All(r => Rules.RollCount(1, 5, minusOnly, r) == 1),
            "even 100 percent minus keeps a one-notice board at one");
        check(Enumerable.Range(0, 100).All(r => Rules.RollCount(5, 5, plusOnly, r) == 5),
            "even 100 percent plus keeps a full board at its configured cap");

        bool allBounded = true, allCommit = true;
        for (int maximum = 1; maximum <= Rules.NoticeSlots; maximum++)
            for (int before = 1; before <= maximum; before++)
                for (int roll = 0; roll < 100; roll++)
                {
                    int after = Rules.RollCount(before, maximum, settings, roll);
                    allBounded &= after >= 1 && after <= maximum && Math.Abs(after - before) <= 1;
                    var tx = Offer(before, after);
                    allCommit &= tx.Decide(1, tx.Before, true, false, maximum, Count) == "committed" && Count(tx.After) == after;
                }
        check(allBounded, "all 5500 roll/cap combinations respect the minimum, maximum and one-notice change");
        check(allCommit, "valid serialized rerolls commit at every configured cap from one through ten");

        var empty = Offer(0, 1);
        check(empty.Decide(1, empty.Before, true, false, 5, Count) == "cancelled",
            "a delayed paid offer cannot restock a board that started empty");
        var removedLast = Offer(1, 0);
        check(removedLast.Decide(1, removedLast.Before, true, false, 5, Count) == "cancelled",
            "commit refuses a proposal that would remove the last notice");
        var exceededCap = Offer(5, 6);
        check(exceededCap.Decide(1, exceededCap.Before, true, false, 5, Count) == "cancelled",
            "commit refuses a proposal above the configured notice cap");
        var jumped = Offer(2, 4);
        check(jumped.Decide(1, jumped.Before, true, false, 5, Count) == "cancelled",
            "commit refuses an invalid multiple-notice increase");
        var loweredCap = Offer(4, 5);
        check(loweredCap.Decide(1, loweredCap.Before, true, false, 4, Count) == "cancelled",
            "a lower cap arriving during payment cancels the uncommitted reroll");
        var wrongAfter = Offer(1, 1); wrongAfter.After = Snapshot(0, "new");
        check(wrongAfter.Decide(1, wrongAfter.Before, true, false, 5, Count) == "cancelled",
            "commit checks serialized output instead of trusting its claimed count");
        var wrongBefore = Offer(1, 1); wrongBefore.Before = Snapshot(0, "old");
        check(wrongBefore.Decide(1, wrongBefore.Before, true, false, 5, Count) == "cancelled",
            "a claimed nonempty count cannot hide an empty serialized board");
        var committed = Offer(5, 5);
        committed.Decide(1, committed.Before, true, false, 5, Count);
        check(committed.Decide(3, committed.After, true, false, 1, Count) == "committed",
            "later cap changes do not undo a completed purchase or turn duplicates into refunds");
    }
}
