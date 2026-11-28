using System;
using System.Collections.Generic;

namespace WantedExtensions.Core
{
    public sealed class RerollSettings
    {
        public int Columns = 5;
        public int Rows = 8;
        public bool Enabled = true;
        public string CostItem = "Coins";
        public int CostAmount = 100;
        public int Same = 70;
        public int Minus = 15;
        public int Plus = 15;
        public double CooldownSeconds = 2;
        public bool BoardDailyLimitEnabled;
        public int BoardDailyLimit = 5;
        public bool PlayerDailyLimitEnabled;
        public int PlayerDailyLimit = 3;

        public void Validate()
        {
            if (Columns < 1 || Columns > 8 || Rows < 1 || Rows > 12)
                throw new ArgumentException("Chest dimensions must be 1–8 columns and 1–12 rows.");
            if (string.IsNullOrWhiteSpace(CostItem) || CostItem.Length > 128 || CostAmount < 1 || CostAmount > 100000)
                throw new ArgumentException("Use an item prefab name and a cost between 1 and 100000.");
            if (Same < 0 || Minus < 0 || Plus < 0 || (long)Same + Minus + Plus != 100)
                throw new ArgumentException("Reroll chances must be non-negative and total 100.");
            if (double.IsNaN(CooldownSeconds) || double.IsInfinity(CooldownSeconds) || CooldownSeconds < 2 || CooldownSeconds > 60)
                throw new ArgumentException("Cooldown must be 2–60 seconds.");
            if (BoardDailyLimit < 1 || BoardDailyLimit > 1000 || PlayerDailyLimit < 1 || PlayerDailyLimit > 1000)
                throw new ArgumentException("Daily limits must be between 1 and 1000; disable their toggles for unlimited rerolls.");
        }
    }

    public static class Rules
    {
        public const int NoticeSlots = 10; // Wanted 1.0.2's physical board slots.

        public static int CountNotices(string? notices, Func<string, bool> isContract)
        {
            var slots = (notices ?? "").Split(';');
            int count = 0;
            for (int i = 0; i < Math.Min(slots.Length, NoticeSlots); i++)
                if (!string.IsNullOrEmpty(slots[i]) && isContract(slots[i])) count++;
            return count;
        }

        public static string? RequestProblem(int current, int maximum)
        {
            if (maximum < 1 || maximum > NoticeSlots) return "The board's notice limit is invalid. Check Wanted's settings.";
            if (current < 1) return "This board is empty. Wait for dawn restocking.";
            if (current > maximum) return "The board exceeds its configured maximum. Take notices before rerolling.";
            return null;
        }

        public static string? CountChangeProblem(int before, int after, int maximum)
        {
            string? problem = RequestProblem(before, maximum);
            if (problem != null) return problem;
            if (after < 1 || after > maximum || Math.Abs(after - before) > 1)
                return "The reroll would exceed the allowed notice counts. Please try again.";
            return null;
        }

        // Boundary outcomes remain unchanged: don't redistribute the 15% elsewhere.
        public static int RollCount(int current, int maximum, RerollSettings settings, int roll)
        {
            settings.Validate();
            if (RequestProblem(current, maximum) != null || roll < 0 || roll >= 100)
                throw new ArgumentOutOfRangeException();
            if (roll < settings.Same) return current;
            if (roll < settings.Same + settings.Minus) return current > 1 ? current - 1 : current;
            return current < maximum ? current + 1 : current;
        }

        public static bool Fits(int columns, int rows, IEnumerable<(int x, int y)> positions)
        {
            foreach (var p in positions)
                if (p.x < 0 || p.y < 0 || p.x >= columns || p.y >= rows) return false;
            return true;
        }
    }

    // Persist this record on the board, so a new area owner can finish/reject a delayed payment.
    public sealed class Transaction
    {
        public string Id = "";
        public long PlayerPeer;
        public string PlayerId = "";
        public string Before = "";
        public string After = "";
        public int BeforeCount;
        public int AfterCount;
        public string CostItem = "";
        public int CostAmount;
        public double Expires;
        public double CooldownUntil;
        public string State = "prepared";
        public string Reason = "";
        public bool NeedsDailyQuota;
        public bool QuotaSettled;
        public long PlayerObjectUser;
        public uint PlayerObjectId;

        public bool Busy(double now) => State == "committing" ||
            (State == "prepared" || State == "reserving") && now < Expires || now < CooldownUntil;

        public string Decide(double now, string currentNotices, bool paid, bool chestInUse,
            int maximum = Rules.NoticeSlots, Func<string, int>? countNotices = null)
        {
            if (State != "prepared") return State;
            if (!paid || now >= Expires || chestInUse || currentNotices != Before)
            {
                State = "cancelled";
                Reason = !paid ? "Payment unavailable." : now >= Expires ? "Reroll reservation expired." :
                    chestInUse ? "Someone is using this board's chest." : "The board changed; please try again.";
                return State;
            }
            string? countProblem = Rules.CountChangeProblem(BeforeCount, AfterCount, maximum);
            if (countProblem == null && countNotices != null &&
                (countNotices(Before) != BeforeCount || countNotices(After) != AfterCount))
                countProblem = "The reroll's notice data does not match its count. Please try again.";
            if (countProblem != null)
            {
                State = "cancelled";
                Reason = countProblem;
            }
            else State = "committed";
            return State;
        }
    }
}
