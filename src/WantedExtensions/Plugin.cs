using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using WantedExtensions.Core;

namespace WantedExtensions
{
    [BepInPlugin(Guid, "Wanted Extensions", PluginVersion)]
    [BepInDependency(Compatibility.WantedGuid, "1.0.2")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "friends.valheim.wantedextensions";
        public const string PluginVersion = "0.1.3";
        internal static Plugin Instance = null!;
        internal static RerollSettings? Effective;
        internal static readonly HashSet<BoardAgent> Boards = new HashSet<BoardAgent>();
        private readonly List<ConfigEntry<int>> ints = new List<ConfigEntry<int>>();
        private ConfigEntry<string> costItem = null!;
        private ConfigEntry<bool> rerollEnabled = null!;
        private ConfigEntry<float> cooldown = null!;
        private Harmony? harmony;
        private ZRoutedRpc? registered;
        private ZNet? session;
        private float nextSync;
        private static bool notificationWarningLogged;
        private const string Ask = Guid + ".AskConfig", Send = Guid + ".Config";

        private void Awake()
        {
            Instance = this;
            ints.Add(Config.Bind("Chest", "Columns", 5, "Server setting: 1–8 columns."));
            ints.Add(Config.Bind("Chest", "Rows", 8, "Server setting: 1–12 rows. Occupied cells prevent unsafe shrinking."));
            rerollEnabled = Config.Bind("Reroll", "Enabled", true, "Allow paid rerolls using Shift+Use on the board's wood.");
            costItem = Config.Bind("Reroll", "CostItem", "Coins", "Exact inventory-item prefab name, not a creature/building or translated label.");
            ints.Add(Config.Bind("Reroll", "CostAmount", 100, "Items consumed for a successful reroll: 1–100000."));
            ints.Add(Config.Bind("Reroll", "SameChance", 70, "Percent; three chances must total 100."));
            ints.Add(Config.Bind("Reroll", "MinusChance", 15, "Percent chance of one fewer notice, minimum one."));
            ints.Add(Config.Bind("Reroll", "PlusChance", 15, "Percent chance of one extra notice, capped at Wanted's maximum."));
            cooldown = Config.Bind("Reroll", "CooldownSeconds", 2f, "Minimum per-board lock in seconds, range 2–60; pending transactions stay locked longer.");
            try
            {
                Compatibility.Check();
                InventoryApi.Check();
                if (InventoryApi.Problem != null) Logger.LogWarning(InventoryApi.Problem + " New payments are disabled; receipt journals are retained.");
                Payments.Load();
                harmony = new Harmony(Guid);
                Patch(typeof(Container), "Awake", nameof(Patches.BeforeContainer), true);
                Patch(typeof(Container), "Awake", nameof(Patches.AfterContainer), false);
                Patch(typeof(Container), "Interact", nameof(Patches.ContainerInteract), true);
                Patch(typeof(Container), "RPC_RequestOpen", nameof(Patches.OpenOnOwner), true, HarmonyLib.Priority.First);
                Patch(Compatibility.PrefabType, "Register", nameof(Patches.AfterRegister), false);
                Patch(Compatibility.FaceType, "Interact", nameof(Patches.FaceInteract), true);
                Patch(Compatibility.FaceType, "GetHoverText", nameof(Patches.Hover), false);
                Patch(Compatibility.BoardType, "RequestTake", nameof(Patches.Take), true);
                Patch(Compatibility.BoardType, "RPC_Take", nameof(Patches.TakeOnOwner), true);
                Patch(Compatibility.BoardType, "Post", nameof(Patches.Post), true);
                Logger.LogInfo($"Wanted Extensions {PluginVersion} preview loaded for Wanted 1.0.2. Multiplayer acceptance tests are required before live use.");
            }
            catch (Exception e)
            {
                Compatibility.Ready = false;
                harmony?.UnpatchSelf();
                Logger.LogError("Extension disabled: " + e);
            }
        }

        private void Patch(Type type, string method, string patch, bool prefix, int priority = HarmonyLib.Priority.Normal)
        {
            var target = AccessTools.Method(type, method) ?? throw new MissingMethodException(type.FullName, method);
            var hook = new HarmonyMethod(typeof(Patches), patch);
            hook.priority = priority;
            harmony!.Patch(target, prefix: prefix ? hook : null, postfix: prefix ? null : hook);
        }

        private RerollSettings LocalSettings()
        {
            var s = new RerollSettings { Columns = ints[0].Value, Rows = ints[1].Value, Enabled = rerollEnabled.Value,
                CostItem = costItem.Value, CostAmount = ints[2].Value, Same = ints[3].Value,
                Minus = ints[4].Value, Plus = ints[5].Value, CooldownSeconds = cooldown.Value };
            s.Validate();
            return s;
        }

        private void Update()
        {
            if (!Compatibility.Ready) return;
            if (session != ZNet.instance)
            {
                session = ZNet.instance;
                Effective = null;
                nextSync = 0;
                Payments.ResetSession();
                notificationWarningLogged = false;
            }
            var rpc = ZRoutedRpc.instance;
            if (rpc == null || ZNet.instance == null) return;
            if (registered != rpc)
            {
                registered = rpc;
                rpc.Register(Ask, OnAskConfig);
                rpc.Register<string>(Send, OnConfig);
            }
            if (Time.unscaledTime < nextSync) return;
            nextSync = Time.unscaledTime + 5;
            Maintenance.Run(
                () =>
                {
                    if (ZNet.instance.IsServer()) Effective = LocalSettings();
                    else rpc.InvokeRoutedRPC(rpc.GetServerPeerID(), Ask);
                },
                Boards.ToArray().Select<BoardAgent, Action>(board => () => { if (board != null) board.Resize(); }),
                Payments.Retry,
                e => { Effective = null; Logger.LogError("Server settings check failed; new rerolls disabled: " + e); },
                e => Logger.LogError("Chest resize failed; server settings retained: " + e),
                e => Logger.LogError("Payment receipt retry failed; server settings retained: " + e));
        }
        private void OnAskConfig(long sender)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            try { ZRoutedRpc.instance.InvokeRoutedRPC(sender, Send, Json.Write(LocalSettings())); }
            catch (Exception e)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(sender, Send, "null");
                Logger.LogWarning("Invalid server configuration: " + e.Message);
            }
        }
        private void OnConfig(long sender, string json)
        {
            if (ZNet.instance == null || ZNet.instance.IsServer() || sender != ZRoutedRpc.instance.GetServerPeerID() || json.Length > 4096) return;
            try
            {
                var s = Json.Read<RerollSettings>(json) ?? throw new ArgumentException("Empty settings");
                s.Validate(); Effective = s;
            }
            catch (Exception e) { Effective = null; Logger.LogError("Invalid synced settings: " + e.Message); }
        }
        private void OnDestroy()
        {
            harmony?.UnpatchSelf(); Effective = null;
            foreach (var board in Boards.ToArray()) if (board != null) Destroy(board);
            Boards.Clear();
        }
        internal static double Now => ZNet.instance.GetTime().Ticks / (double)TimeSpan.TicksPerSecond;
        internal static void Tell(string text)
        {
            Instance.Logger.LogInfo(text);
            // A UI failure must never interrupt a payment, mark a sent request rejected,
            // or stop its receipt being written. The log above is always available.
            try
            {
                object? hud = AccessTools.Property(typeof(MessageHud), "instance")?.GetValue(null, null)
                    ?? AccessTools.Field(typeof(MessageHud), "instance")?.GetValue(null);
                if (Notification.TryShow(hud, "ShowMessage", MessageHud.MessageType.Center, text, out var hudError)) return;
                if (Notification.TryShow(Player.m_localPlayer, "Message", MessageHud.MessageType.Center, text, out var playerError)) return;
                if (hudError != null || playerError != null) WarnNotification(playerError ?? hudError!);
            }
            catch (Exception e) { WarnNotification(e); }
        }
        private static void WarnNotification(Exception e)
        {
            if (notificationWarningLogged) return;
            notificationWarningLogged = true;
            Instance.Logger.LogWarning("On-screen notification unavailable; messages remain in this log. " + e);
        }
        internal static void Error(Exception e) => Instance.Logger.LogError(e);
        internal static void Warn(string text) => Instance.Logger.LogWarning(text);
    }
}
