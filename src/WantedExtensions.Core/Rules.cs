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
        }
    }

    public static class Rules
    {
        // Boundary outcomes remain unchanged: don't redistribute the 15% elsewhere.
        public static int RollCount(int current, int maximum, RerollSettings settings, int roll)
        {
            settings.Validate();
            if (current < 1 || maximum < 1 || current > maximum || roll < 0 || roll >= 100)
                throw new ArgumentOutOfRangeException();
            int delta = roll < settings.Same ? 0 : roll < settings.Same + settings.Minus ? -1 : 1;
            return Math.Max(1, Math.Min(maximum, current + delta));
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

        public bool Busy(double now) => State == "prepared" && now < Expires || now < CooldownUntil;

        public string Decide(double now, string currentNotices, bool paid, bool chestInUse)
        {
            if (State != "prepared") return State;
            if (!paid || now >= Expires || chestInUse || currentNotices != Before)
            {
                State = "cancelled";
                Reason = !paid ? "Payment unavailable." : now >= Expires ? "Reroll reservation expired." :
                    chestInUse ? "Someone is using this board's chest." : "The board changed; please try again.";
            }
            else State = "committed";
            return State;
        }
    }
}
