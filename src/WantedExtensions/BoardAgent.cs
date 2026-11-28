using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using WantedExtensions.Core;

namespace WantedExtensions
{
    internal sealed class Wire
    {
        public string Action = "";
        public string Id = "";
        public long PlayerUser;
        public uint PlayerObject;
        public string Character = "";
        public long World;
        public Transaction? Transaction;
        public string Message = "";
    }
    internal sealed class BoardState
    {
        public Transaction? Active;
        public List<Transaction> History = new List<Transaction>();
    }

    public sealed class BoardAgent : MonoBehaviour
    {
        internal const string WidthKey = "WantedExtensions.width", HeightKey = "WantedExtensions.height";
        private const string StateKey = "WantedExtensions.transactions.v1";
        private const string Rpc = Plugin.Guid + ".Board.v1";
        private ZNetView view = null!;
        private Container box = null!;
        private readonly System.Random random = new System.Random();
        private float nextTick;
        private float nextQuota;
        private string? quotaWarning;
        private bool registered;
        private readonly HashSet<string> compatibilityProblems = new HashSet<string>();

        private void Awake()
        {
            view = GetComponent<ZNetView>(); box = GetComponent<Container>();
            Plugin.Boards.Add(this);
            Register();
        }
        private void Register()
        {
            if (registered || view == null || !view.IsValid()) return;
            view.Register<string>(Rpc, OnRpc); registered = true; Resize();
        }
        private void OnDestroy()
        {
            Plugin.Boards.Remove(this);
            if (registered && view != null) view.Unregister(Rpc);
        }
        internal bool IsAvailable => view != null && view.IsValid();
        internal ZDOID Id => view.GetZDO().m_uid;
        internal long Owner => view.GetZDO().GetOwner();
        internal bool TryOpenReply(out string reply)
        {
            reply = "";
            if (!IsAvailable) return false;
            try { reply = Compatibility.OpenReply(box, view) ?? ""; }
            catch (Exception e) { ReportCompatibility("Could not inspect chest-open RPC: " + e.Message); }
            return reply.Length > 0;
        }
        internal bool CanPurchase(out string problem)
        {
            if (!IsAvailable) { problem = "Board is not ready."; return false; }
            var countProblem = Rules.RequestProblem(Compatibility.Count(Notices), Compatibility.MaxNotices());
            if (countProblem != null) { problem = countProblem; return false; }
            problem = InventoryApi.Problem ?? "";
            if (problem.Length == 0 && !TryOpenReply(out _)) problem = "Unrecognised chest-open response; check the BepInEx log.";
            if (problem.Length > 0) { ReportCompatibility(problem); return false; }
            return true;
        }
        private void ReportCompatibility(string problem)
        {
            if (compatibilityProblems.Add(problem)) Plugin.Warn("Wanted reroll compatibility: " + problem);
        }
        internal bool Busy
        {
            get
            {
                if (view == null || !view.IsValid()) return false;
                try { return State().Active?.Busy(Plugin.Now) == true; }
                catch { return true; } // Corrupt transaction state must not allow new purchases.
            }
        }
        private BoardState State()
        {
            string text = view.GetZDO().GetString(StateKey, "");
            return text.Length == 0 ? new BoardState() : Json.Read<BoardState>(text)
                ?? throw new InvalidOperationException("Invalid board transaction state.");
        }
        private void Save(BoardState state) => view.GetZDO().Set(StateKey, Json.Write(state));
        private string Notices => view.GetZDO().GetString(Compatibility.NoticeKey, "");
        internal void Resize()
        {
            if (box == null || view == null || !view.IsValid() || Plugin.Effective == null) return;
            var settings = Plugin.Effective;
            var inv = box.GetInventory();
            if (inv == null || box.IsInUse()) return;
            var items = inv.GetAllItems();
            int columns = settings.Columns, rows = settings.Rows;
            if (!Rules.Fits(columns, rows, items.Select(i => (i.m_gridPos.x, i.m_gridPos.y))))
            {
                columns = Math.Max(columns, inv.GetWidth()); rows = Math.Max(rows, inv.GetHeight());
            }
            if (inv.GetWidth() != columns || inv.GetHeight() != rows)
            {
                AccessTools.Field(typeof(Inventory), "m_width").SetValue(inv, columns);
                AccessTools.Field(typeof(Inventory), "m_height").SetValue(inv, rows);
                box.m_width = columns; box.m_height = rows;
                // Only dimensions changed; item contents were not mutated. The grid reads
                // dimensions on open, and the ZDO below persists them. Do not call Changed:
                // its reference-assembly signature is not available in all game versions.
            }
            if (view.IsOwner()) { view.GetZDO().Set(WidthKey, columns); view.GetZDO().Set(HeightKey, rows); }
        }
        private void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 0.5f;
            try
            {
                Register();
                if (!registered || !view.IsOwner()) return;
                var state = State();
                var active = state.Active;
                if (active == null) return;
                if ((active.State == "prepared" || active.State == "reserving") && Plugin.Now >= active.Expires)
                {
                    if (active.State=="reserving") active.CooldownUntil=0; // No payment was offered.
                    active.State="cancelled"; active.Reason="Reroll reservation expired. No reroll applied."; Save(state);
                }
                if (active.NeedsDailyQuota && !active.QuotaSettled && Time.unscaledTime>=nextQuota)
                {
                    nextQuota=Time.unscaledTime+2;
                    if (active.State=="reserving") DailyLimits.Send(this,active,"reserve");
                    else if (active.State=="committing") DailyLimits.Send(this,active,"commit");
                    else if (active.State=="cancelled") DailyLimits.Send(this,active,"release");
                }
            }
            catch (Exception e) { Plugin.Error(e); }
        }
        internal void Request()
        {
            if (!registered) { Plugin.Tell("Board is not ready."); return; }
            var settings = Plugin.Effective;
            if (settings == null) { Plugin.Tell("Waiting for Wanted Extensions on the server."); return; }
            if (!settings.Enabled) { Plugin.Tell("Paid rerolls are disabled by the server."); return; }
            if (!CanPurchase(out var problem)) { Plugin.Tell(problem + " No payment taken."); return; }
            if (Busy) { Plugin.Tell("Someone is rerolling this board. Please wait."); return; }
            if (box.IsInUse()) { Plugin.Tell("Someone is using this board's chest. Please wait."); return; }
            if (Payments.PendingFor(Id)) { Plugin.Tell("Your previous reroll is still being checked. Please wait."); return; }
            Payments.Begin(this, settings);
        }
        internal void SendToOwner(Wire message) => view.InvokeRPC(Rpc, Json.Write(message));
        private void Reply(long peer, string action, string id, Transaction? transaction = null, string message = "") =>
            view.InvokeRPC(peer, Rpc, Json.Write(new Wire { Action = action, Id = id, Transaction = transaction, Message = message }));
        internal void WarnPeer(long peer) => Reply(peer,"warning",System.Guid.NewGuid().ToString("N"),message:"Someone is rerolling this board. Please wait.");

        private bool Authentic(long sender, Wire message, bool requireNearby)
        {
            if (message.World != ZNet.instance.GetWorldUID() || message.Character.Length > 30) return false;
            var player = ZDOMan.instance.GetZDO(new ZDOID(message.PlayerUser, message.PlayerObject));
            return player != null && player.GetOwner() == sender && player.GetLong("playerID", 0).ToString(CultureInfo.InvariantCulture) == message.Character &&
                (!requireNearby || Vector3.Distance(player.GetPosition(), transform.position) <= 6f);
        }
        private void OnRpc(long sender, string json)
        {
            if (json.Length > 131072) return;
            try
            {
                var message = Json.Read<Wire>(json);
                if (message == null || !System.Guid.TryParseExact(message.Id, "N", out _)) return;
                if (message.Action == "warning")
                {
                    if (sender == view.GetZDO().GetOwner()) Plugin.Tell(message.Message);
                    return;
                }
                if (message.Action == "offer" || message.Action == "result" || message.Action == "rejected")
                {
                    if (sender == view.GetZDO().GetOwner()) Payments.OnReply(this, message);
                    return;
                }
                if (!view.IsOwner() || !Authentic(sender, message, message.Action == "request")) return;
                var state = State();
                if (message.Action == "request") Prepare(sender, message, state);
                else if (message.Action == "paid" || message.Action == "declined" || message.Action == "query") Finish(sender, message, state);
            }
            catch (Exception e) { Plugin.Error(e); }
        }
        private void Prepare(long sender, Wire message, BoardState state)
        {
            var previous = Find(state, message.Id);
            if (previous != null)
            {
                if (previous.PlayerId == message.Character) Reply(sender, previous.State == "prepared" ? "offer" : "result", message.Id, previous);
                return;
            }
            var settings = Plugin.Effective;
            if (settings == null || !settings.Enabled) { Reply(sender,"rejected",message.Id,message:"Rerolls are unavailable; waiting for valid server settings."); return; }
            if (!CanPurchase(out var problem)) { Reply(sender,"rejected",message.Id,message: problem + " No payment taken."); return; }
            if (state.Active?.Busy(Plugin.Now) == true) { Reply(sender,"rejected",message.Id,message:"Someone is rerolling this board. Please wait."); return; }
            if (state.Active?.NeedsDailyQuota==true && !state.Active.QuotaSettled)
            { Reply(sender,"rejected",message.Id,message:"The previous daily-limit reservation is still being settled. Please wait."); return; }
            if (box.IsInUse()) { Reply(sender,"rejected",message.Id,message:"Someone is using this board's chest. Please wait."); return; }
            var prefab = ZNetScene.instance.GetPrefab(settings.CostItem);
            if (prefab == null || prefab.GetComponent<ItemDrop>() == null)
            { Reply(sender,"rejected",message.Id,message:"The server's reroll payment item is invalid. Ask an admin to check CostItem."); return; }
            string before = Notices;
            int current = Compatibility.Count(before), maximum = Compatibility.MaxNotices();
            var countProblem = Rules.RequestProblem(current, maximum);
            if (countProblem != null)
            { Reply(sender,"rejected",message.Id,message: countProblem); return; }
            int count = Rules.RollCount(current, maximum, settings, random.Next(100));
            string after = Compatibility.Generate(count, random); // Generate before asking for payment.
            if (Compatibility.Count(after) != count || Rules.CountChangeProblem(current, count, maximum) != null)
            { Reply(sender,"rejected",message.Id,message:"Could not generate the requested notice count. No payment taken."); return; }
            if (state.Active != null)
            {
                if (state.Active.State == "prepared") state.Active.Decide(Plugin.Now, before, false, box.IsInUse());
                // Historical receipts need the outcome and price, not two full sets of contract data.
                state.Active.Before = ""; state.Active.After = "";
                state.History.Add(state.Active);
                // Keep recent definitive outcomes for duplicate and delayed client receipts.
                if (state.History.Count > 64) state.History.RemoveAt(0);
            }
            state.Active = new Transaction { Id = message.Id, PlayerPeer = sender, PlayerId = message.Character,
                Before = before, After = after, BeforeCount = current, AfterCount = count,
                CostItem = settings.CostItem, CostAmount = settings.CostAmount,
                // Always ask the server: a recently enabled cap must not be bypassed
                // while the area's owner still has an older settings snapshot.
                NeedsDailyQuota = true, State="reserving", PlayerObjectUser=message.PlayerUser, PlayerObjectId=message.PlayerObject,
                Expires = Plugin.Now + 15, CooldownUntil = Plugin.Now + settings.CooldownSeconds };
            Save(state);
            nextQuota=Time.unscaledTime+2; DailyLimits.Send(this,state.Active,"reserve");
        }
        private static Transaction? Find(BoardState state, string id) => state.Active?.Id == id ? state.Active : state.History.FirstOrDefault(t => t.Id == id);
        private void Finish(long sender, Wire message, BoardState state)
        {
            var tx = Find(state, message.Id);
            if (tx == null)
            { Reply(sender,"result",message.Id,message:"Outcome unavailable. Payment receipt retained; ask an admin to check before any refund."); return; }
            if (tx.PlayerId != message.Character) return;
            if (tx.State == "prepared" && message.Action != "query")
            {
                string result = tx.Decide(Plugin.Now, Notices, message.Action == "paid", box.IsInUse(),
                    Compatibility.MaxNotices(), Compatibility.Count);
                if (result == "committed")
                {
                    if (tx.NeedsDailyQuota)
                    {
                        tx.State="committing"; Save(state);
                        nextQuota=Time.unscaledTime+2; DailyLimits.Send(this,tx,"commit"); return;
                    }
                    // Persist one transaction record containing both snapshots before changing notices.
                    Save(state);
                    Publish(tx);
                }
                else
                {
                    Save(state);
                    if (tx.NeedsDailyQuota && !tx.QuotaSettled) DailyLimits.Send(this,tx,"release");
                }
            }
            else if (tx.State == "committed" && Notices == tx.Before && state.Active == tx)
            {
                // Recover the interruption between persisting the decision and publishing the new notices.
                Publish(tx);
            }
            if (tx.State=="committing") DailyLimits.Send(this,tx,"commit");
            else if (tx.State=="reserving") DailyLimits.Send(this,tx,"reserve");
            Reply(sender, "result", message.Id, tx);
        }

        private void Publish(Transaction tx)
        {
            if (Notices!=tx.Before) return; // A later legitimate take must not be overwritten during recovery.
            view.GetZDO().Set(Compatibility.NoticeKey,tx.After);
            Compatibility.Redraw(gameObject);
        }

        internal void QuotaReply(QuotaWire wire)
        {
            if (!IsAvailable || !view.IsOwner()) return;
            var state=State();
            var tx=Find(state,wire.Id);
            if (tx==null || tx.PlayerId!=wire.Player || !tx.NeedsDailyQuota) return;
            if (wire.Action=="retry")
            {
                if (tx.State=="committing" && quotaWarning!=tx.Id)
                {
                    quotaWarning=tx.Id;
                    Reply(tx.PlayerPeer,"warning",tx.Id,message:"Daily limit confirmation is pending. Do not repeat payment; keep your receipt.");
                }
                return;
            }
            if (tx.State=="cancelled")
            {
                if (wire.Action=="reserved") { DailyLimits.Send(this,tx,"release"); return; }
                tx.QuotaSettled=true; Save(state); return;
            }
            if (tx.State=="reserving")
            {
                if (wire.Action=="reserved" || wire.Action=="unlimited")
                {
                    if (wire.Action=="unlimited") { tx.NeedsDailyQuota=false; tx.QuotaSettled=true; }
                    if (Plugin.Now>=tx.Expires || Notices!=tx.Before || box.IsInUse())
                    {
                        tx.State="cancelled"; tx.Reason="The board changed or the reservation expired. No payment taken.";
                        tx.CooldownUntil=0;
                        Save(state);
                        if (tx.NeedsDailyQuota) DailyLimits.Send(this,tx,"release");
                        Reply(tx.PlayerPeer,"result",tx.Id,tx); return;
                    }
                    tx.State="prepared"; Save(state); Reply(tx.PlayerPeer,"offer",tx.Id,tx); return;
                }
                tx.State="cancelled"; tx.QuotaSettled=true; tx.CooldownUntil=0;
                tx.Reason=wire.Message.Length>0 ? wire.Message : "Daily allowance could not be reserved. No payment taken.";
                Save(state); Reply(tx.PlayerPeer,"result",tx.Id,tx); return;
            }
            if (tx.State=="committing")
            {
                if (wire.Action=="committed")
                {
                    tx.State="committed"; tx.QuotaSettled=true; Save(state); Publish(tx);
                    Reply(tx.PlayerPeer,"result",tx.Id,tx);
                }
                else if (wire.Action=="denied" || wire.Action=="cancelled")
                {
                    tx.State="cancelled"; tx.QuotaSettled=true; tx.Reason=wire.Message;
                    Save(state); Reply(tx.PlayerPeer,"result",tx.Id,tx);
                }
            }
        }
    }
}
