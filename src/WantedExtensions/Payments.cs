using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;
using WantedExtensions.Core;

namespace WantedExtensions
{
    internal sealed class RefundItem
    {
        public string Prefab = "";
        public int Amount;
        public int Quality;
        public int Variant;
        public int WorldLevel;
        public float Durability;
        public long CrafterId;
        public string CrafterName = "";
        public Dictionary<string, string> Custom = new Dictionary<string, string>();

        internal static RefundItem Capture(ItemDrop.ItemData item, int amount) => new RefundItem {
            Prefab = Payments.Prefab(item), Amount = amount, Quality = item.m_quality, Variant = item.m_variant,
            WorldLevel = item.m_worldLevel, Durability = item.m_durability, CrafterId = item.m_crafterID,
            CrafterName = item.m_crafterName, Custom = new Dictionary<string, string>(item.m_customData)
        };
        internal ItemDrop.ItemData Restore(int amount)
        {
            var prefab = ZNetScene.instance.GetPrefab(Prefab);
            if (prefab == null || prefab.GetComponent<ItemDrop>() == null) throw new InvalidOperationException("Refund item unavailable: " + Prefab);
            var item = InventoryApi.Clone(prefab.GetComponent<ItemDrop>().m_itemData);
            item.m_dropPrefab = prefab; item.m_stack = amount; item.m_quality = Quality; item.m_variant = Variant;
            item.m_worldLevel = WorldLevel; item.m_durability = Durability; item.m_crafterID = CrafterId;
            item.m_crafterName = CrafterName; item.m_customData = new Dictionary<string, string>(Custom);
            return item;
        }
    }
    internal sealed class Receipt
    {
        public string Id = "";
        public long World;
        public string Character = "";
        public long BoardUser;
        public uint BoardObject;
        public string CostItem = "";
        public int CostAmount;
        public string State = "requested";
        public List<RefundItem> Items = new List<RefundItem>();
    }

    internal static class Payments
    {
        private static readonly string FileName = Path.Combine(Paths.ConfigPath, Plugin.Guid + ".receipts.json");
        private static List<Receipt> receipts = new List<Receipt>();
        private static readonly HashSet<string> announced = new HashSet<string>();
        internal static void ResetSession() => announced.Clear();
        internal static void Load()
        {
            if (File.Exists(FileName)) receipts = Json.Read<List<Receipt>>(File.ReadAllText(FileName))
                ?? throw new IOException("Invalid receipts journal; preserve it for recovery.");
        }
        private static void Save()
        {
            Directory.CreateDirectory(Paths.ConfigPath);
            string temporary = FileName + ".tmp";
            File.WriteAllText(temporary, Json.Write(receipts, true));
            if (File.Exists(FileName)) File.Replace(temporary, FileName, FileName + ".bak");
            else File.Move(temporary, FileName);
        }
        private static bool ThisPlayer(Receipt r) => Player.m_localPlayer != null && ZNet.instance != null &&
            r.World == ZNet.instance.GetWorldUID() && r.Character == Player.m_localPlayer.GetPlayerID().ToString(CultureInfo.InvariantCulture);
        private static bool Outstanding(Receipt r) => r.State != "committed" && r.State != "refunded" && r.State != "rejected";
        internal static bool PendingFor(ZDOID board) => receipts.Any(r => ThisPlayer(r) && r.BoardUser == board.UserID && r.BoardObject == board.ID && Outstanding(r));
        internal static string Prefab(ItemDrop.ItemData item) => item.m_dropPrefab != null ? item.m_dropPrefab.name : "";
        internal static Wire Message(Receipt r, string action)
        {
            ZDOID player = Player.m_localPlayer.GetZDOID();
            return new Wire { Action = action, Id = r.Id, Character = r.Character, World = r.World,
                PlayerUser = player.UserID, PlayerObject = player.ID };
        }
        internal static void Begin(BoardAgent board, RerollSettings settings)
        {
            if (!board.CanPurchase(out var problem)) { Plugin.Tell(problem + " No payment taken."); return; }
            var player = Player.m_localPlayer;
            if (player == null || player.IsDead()) return;
            int count = player.GetInventory().GetAllItems().Where(i => Prefab(i) == settings.CostItem && !i.m_equipped).Sum(i => i.m_stack);
            if (count < settings.CostAmount) { Plugin.Tell($"Need {settings.CostAmount} {settings.CostItem} in your inventory (equipped items excluded)."); return; }
            var r = new Receipt { Id = System.Guid.NewGuid().ToString("N"), World = ZNet.instance.GetWorldUID(),
                Character = player.GetPlayerID().ToString(CultureInfo.InvariantCulture), BoardUser = board.Id.UserID, BoardObject = board.Id.ID,
                CostItem = settings.CostItem, CostAmount = settings.CostAmount };
            receipts.Add(r);
            try { Save(); board.SendToOwner(Message(r,"request")); Plugin.Tell("Reroll requested. Please wait."); }
            catch (Exception e) { r.State = "rejected"; Plugin.Error(e); Plugin.Tell("Could not start reroll; no payment taken."); }
        }
        internal static void OnReply(BoardAgent board, Wire wire)
        {
            var receipt = receipts.FirstOrDefault(r => r.Id == wire.Id && ThisPlayer(r) && r.BoardUser == board.Id.UserID && r.BoardObject == board.Id.ID);
            if (receipt == null || !Outstanding(receipt)) return;
            if (wire.Action == "rejected" && receipt.State == "requested")
            {
                receipt.State = "rejected"; Save(); Plugin.Tell(wire.Message); return;
            }
            var tx = wire.Transaction;
            if (tx == null)
            {
                if (receipt.State == "requested") { receipt.State = "rejected"; Save(); Plugin.Tell("Reroll request was not recorded. No payment taken; try again."); }
                else Announce(receipt,"Reroll outcome unavailable. Receipt retained; do not retry payment or refund until an admin checks it.");
                return;
            }
            if (tx.Id != receipt.Id || tx.PlayerId != receipt.Character || tx.CostItem != receipt.CostItem || tx.CostAmount != receipt.CostAmount) return;
            if (tx.State == "prepared")
            {
                if (receipt.State == "requested") Charge(board, receipt);
                else if (receipt.State == "charged") board.SendToOwner(Message(receipt,"paid"));
                return;
            }
            if (tx.State == "committed")
            {
                if (receipt.State != "charged") { Announce(receipt,"Reroll outcome needs manual review; receipt retained."); return; }
                receipt.State = "committed"; Save();
                Plugin.Tell($"Board rerolled: {tx.BeforeCount} → {tx.AfterCount} notices. Paid {tx.CostAmount} {tx.CostItem}.");
            }
            else if (tx.State == "cancelled")
            {
                if (receipt.State == "requested") { receipt.State = "rejected"; Save(); Plugin.Tell(tx.Reason); }
                else if (receipt.State == "charged" || receipt.State == "refunding")
                {
                    receipt.State = "refunding"; Save(); Refund(receipt);
                }
                else Announce(receipt,"Payment was interrupted during inventory mutation. Receipt retained for manual reconciliation; no automatic refund.");
            }
        }
        private static void Charge(BoardAgent board, Receipt receipt)
        {
            if (!board.CanPurchase(out var problem))
            { board.SendToOwner(Message(receipt,"declined")); Plugin.Tell(problem + " No payment taken."); return; }
            var player = Player.m_localPlayer;
            if (player == null || player.IsDead()) { board.SendToOwner(Message(receipt,"declined")); return; }
            var items = player.GetInventory().GetAllItems().Where(i => Prefab(i) == receipt.CostItem && !i.m_equipped).ToList();
            if (items.Sum(i => i.m_stack) < receipt.CostAmount)
            { board.SendToOwner(Message(receipt,"declined")); return; }
            int remaining = receipt.CostAmount;
            var removals = new List<(ItemDrop.ItemData item, int count)>();
            foreach (var item in items)
            {
                int take = Math.Min(remaining,item.m_stack);
                if (take == 0) break;
                removals.Add((item,take)); receipt.Items.Add(RefundItem.Capture(item,take)); remaining -= take;
            }
            // Never replay a charge after a crash between journal persistence and client inventory mutation.
            receipt.State = "charging"; Save();
            try
            {
                foreach (var removal in removals)
                    if (!InventoryApi.Remove(player.GetInventory(),removal.item,removal.count)) throw new InvalidOperationException("Inventory changed during payment.");
                receipt.State = "charged"; Save(); board.SendToOwner(Message(receipt,"paid"));
            }
            catch (Exception e)
            {
                Plugin.Error(e);
                Announce(receipt,"Payment needs manual review. No further charge will be attempted; keep your receipts journal.");
            }
        }
        private static void Refund(Receipt receipt)
        {
            if (InventoryApi.Problem != null) { Announce(receipt, InventoryApi.Problem + " Refund receipt retained."); return; }
            var inventory = Player.m_localPlayer.GetInventory();
            foreach (var saved in receipt.Items)
            {
                while (saved.Amount > 0)
                {
                    var item = saved.Restore(saved.Amount);
                    int amount = Math.Min(saved.Amount,Math.Max(1,item.m_shared.m_maxStackSize));
                    item.m_stack = amount;
                    if (!InventoryApi.CanAdd(inventory,item,amount))
                    { Announce(receipt,"Reroll cancelled. Make room in your inventory for the pending refund; it will retry automatically."); return; }
                    // An interruption here is explicitly uncertain; don't risk duplicating a refund on restart.
                    receipt.State = "refund-writing"; Save();
                    if (!InventoryApi.Add(inventory,item))
                    { Announce(receipt,"Refund insertion needs manual review; receipt retained."); return; }
                    saved.Amount -= amount; receipt.State = "refunding"; Save();
                }
            }
            receipt.State = "refunded"; Save(); Plugin.Tell("Reroll cancelled. Your payment was returned.");
        }
        private static void Announce(Receipt r, string text)
        {
            if (announced.Add(r.Id + ":" + r.State)) Plugin.Tell(text + " Transaction: " + r.Id);
        }
        internal static void Retry()
        {
            if (InventoryApi.Problem != null) return; // Preserve existing records until inventory APIs are supported.
            if (Player.m_localPlayer == null || Player.m_localPlayer.IsDead() || ZNet.instance == null) return;
            foreach (var r in receipts.Where(r => ThisPlayer(r) && Outstanding(r)).ToArray())
            {
                if (r.State == "charging" || r.State == "refund-writing")
                { Announce(r,"Interrupted inventory operation; automatic replay disabled. Ask an admin to reconcile the receipt and inventory."); continue; }
                var board = Plugin.Boards.FirstOrDefault(b => b != null && b.IsAvailable && b.Id.UserID == r.BoardUser && b.Id.ID == r.BoardObject);
                if (board == null) continue; // Approach the original board to resolve an interrupted transaction.
                if (r.State == "refunding") Refund(r);
                else board.SendToOwner(Message(r,r.State == "charged" ? "paid" : "query"));
            }
        }
    }
}
