using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using WantedExtensions.Core;

namespace WantedExtensions
{
    [BepInPlugin(Guid, "Wanted Extensions", PluginVersion)]
    [BepInDependency(Compatibility.WantedGuid, "1.0.2")]
    [BepInDependency(PreviewCompatibility.SeneaLGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "friends.valheim.wantedextensions";
        public const string PluginVersion = "0.1.9";
        internal static Plugin Instance = null!;
        internal static RerollSettings? Effective;
        internal static readonly HashSet<BoardAgent> Boards = new HashSet<BoardAgent>();
        private readonly List<ConfigEntry<int>> ints = new List<ConfigEntry<int>>();
        private ConfigEntry<string> costItem = null!;
        private ConfigEntry<bool> rerollEnabled = null!;
        private ConfigEntry<bool> boardLimitEnabled = null!, playerLimitEnabled = null!;
        private ConfigEntry<float> cooldown = null!;
        private Harmony? harmony;
        private ZRoutedRpc? registered;
        private ZNet? session;
        private float nextSync;
        private float nextConfigPoll;
        private readonly LiveConfig liveConfig = new LiveConfig();
        private string? lastConfigReadError;
        private static bool notificationWarningLogged;
        private string? lastSettingsProblem;
        private long? configServerPeer;
        private const string Ask = Guid + ".AskConfig", Send = Guid + ".Config";

        private void Awake()
        {
            Instance = this;
            bool saveOnSet = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            try
            {
                ints.Add(Config.Bind("Chest", "Columns", 5, "Server setting: 1–8 columns."));
                ints.Add(Config.Bind("Chest", "Rows", 8, "Server setting: 1–12 rows. Occupied cells prevent unsafe shrinking."));
                rerollEnabled = Config.Bind("Reroll", "Enabled", true, "Allow paid rerolls using Shift+Use on the board's wood.");
                costItem = Config.Bind("Reroll", "CostItem", "Coins", "Exact inventory-item prefab name, not a creature/building or translated label.");
                ints.Add(Config.Bind("Reroll", "CostAmount", 100, "Items consumed for a successful reroll: 1–100000."));
                ints.Add(Config.Bind("Reroll", "SameChance", 70, "Percent; three chances must total 100."));
                ints.Add(Config.Bind("Reroll", "MinusChance", 15, "Percent chance of one fewer notice, minimum one."));
                ints.Add(Config.Bind("Reroll", "PlusChance", 15, "Percent chance of one extra notice, capped at Wanted's maximum."));
                cooldown = Config.Bind("Reroll", "CooldownSeconds", 2f, "Minimum per-board lock in seconds, range 2–60; pending transactions stay locked longer.");
                boardLimitEnabled = Config.Bind("DailyLimits", "BoardEnabled", false, "Limit successful paid rerolls per board per in-game day. Resets at dawn; off by default.");
                ints.Add(Config.Bind("DailyLimits", "BoardLimit", 5, "Successful rerolls per board per in-game day when BoardEnabled is true: 1–1000."));
                playerLimitEnabled = Config.Bind("DailyLimits", "PlayerEnabled", false, "Limit successful paid rerolls per character across all boards in this world. Resets at dawn; off by default.");
                ints.Add(Config.Bind("DailyLimits", "PlayerLimit", 3, "Successful rerolls per character per in-game day when PlayerEnabled is true: 1–1000."));
            }
            finally { Config.SaveOnConfigSet = saveOnSet; }
            InitialiseSettings();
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
                RewardDelivery.Apply(harmony, text => Logger.LogInfo(text));
                PreviewCompatibility.Apply(harmony, text => Logger.LogInfo(text));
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

        private void ApplyEntries(RerollSettings s)
        {
            bool save = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            try
            {
                ints[0].Value=s.Columns; ints[1].Value=s.Rows; rerollEnabled.Value=s.Enabled;
                costItem.Value=s.CostItem; ints[2].Value=s.CostAmount; ints[3].Value=s.Same;
                ints[4].Value=s.Minus; ints[5].Value=s.Plus; cooldown.Value=(float)s.CooldownSeconds;
                boardLimitEnabled.Value=s.BoardDailyLimitEnabled; ints[6].Value=s.BoardDailyLimit;
                playerLimitEnabled.Value=s.PlayerDailyLimitEnabled; ints[7].Value=s.PlayerDailyLimit;
            }
            finally { Config.SaveOnConfigSet=save; }
        }
        private string ReadSettingsFile()
        {
            if (new FileInfo(Config.ConfigFilePath).Length > 65536) throw new IOException("Config exceeds 64 KiB.");
            return File.ReadAllText(Config.ConfigFilePath);
        }
        private void InitialiseSettings()
        {
            try
            {
                // Generate missing defaults once; never install an active .cfg over an existing file.
                if (!File.Exists(Config.ConfigFilePath)) Config.Save();
                string text=ReadSettingsFile();
                if (liveConfig.Prime(text,allowPartial:true)==ReloadResult.Rejected)
                { Logger.LogWarning("Config is invalid; new rerolls unavailable until corrected: " + liveConfig.Error); return; }
                ApplyEntries(liveConfig.LastGood!);
                bool complete;
                try { SettingsFile.Parse(text); complete=true; } catch { complete=false; }
                if (!complete) { Config.Save(); liveConfig.Prime(ReadSettingsFile()); }
                Logger.LogInfo("Config ready. Server file edits reload automatically; no configuration restart is required.");
            }
            catch (Exception e) { Logger.LogError("Could not initialise config; file left for correction: " + e.Message); }
        }
        private void PollSettings()
        {
            if (Time.unscaledTime < nextConfigPoll) return;
            nextConfigPoll=Time.unscaledTime+1;
            try
            {
                string text=ReadSettingsFile();
                lastConfigReadError=null;
                var result=liveConfig.Observe(text,Time.unscaledTime);
                if (result==ReloadResult.Rejected)
                    Logger.LogWarning("Config edit rejected; last valid settings retained: " + liveConfig.Error);
                else if (result==ReloadResult.Applied)
                {
                    ApplyEntries(liveConfig.LastGood!);
                    Effective=liveConfig.LastGood;
                    nextSync=0;
                    Logger.LogInfo("Server config reloaded; accepted settings will sync to clients.");
                }
            }
            catch (Exception e)
            {
                if (lastConfigReadError==e.Message) return;
                lastConfigReadError=e.Message;
                Logger.LogWarning("Cannot read config; last valid settings retained: " + e.Message);
            }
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
                lastSettingsProblem = null;
                configServerPeer = null;
                DailyLimits.ResetSession();
            }
            var rpc = ZRoutedRpc.instance;
            if (rpc == null || ZNet.instance == null) return;
            if (ZNet.instance.IsServer()) PollSettings();
            DailyLimits.Update();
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
                    if (ZNet.instance.IsServer()) Effective = liveConfig.LastGood;
                    else
                    {
                        long? peer = ServerConnection.CurrentPeerId(ZNet.instance);
                        if (peer != configServerPeer) Effective = null;
                        configServerPeer = peer;
                        if (!peer.HasValue) { Effective = null; return; } // Connection handshake is not finished yet.
                        rpc.InvokeRoutedRPC(peer.Value, Ask);
                    }
                },
                Boards.ToArray().Select<BoardAgent, Action>(board => () => { if (board != null) board.Resize(); }),
                Payments.Retry,
                SettingsFailure,
                e => Logger.LogError("Chest resize failed; server settings retained: " + e),
                e => Logger.LogError("Payment receipt retry failed; server settings retained: " + e));
        }
        private void OnAskConfig(long sender)
        {
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;
            try { ZRoutedRpc.instance.InvokeRoutedRPC(sender, Send, Json.Write(liveConfig.LastGood!)); }
            catch (Exception e)
            {
                ZRoutedRpc.instance.InvokeRoutedRPC(sender, Send, "null");
                Logger.LogWarning("Invalid server configuration: " + e.Message);
            }
        }
        private void OnConfig(long sender, string json)
        {
            if (ZNet.instance == null || ZNet.instance.IsServer() || json.Length > 4096) return;
            try { if (!ServerConnection.IsCurrentServer(ZNet.instance, sender)) return; }
            catch (Exception e) { SettingsFailure(e); return; }
            try
            {
                var s = Json.Read<RerollSettings>(json) ?? throw new ArgumentException("Empty settings");
                s.Validate(); Effective = s;
                configServerPeer = sender;
                lastSettingsProblem = null;
            }
            catch (Exception e) { SettingsFailure(e); }
        }
        private void SettingsFailure(Exception e)
        {
            Effective = null;
            string problem = e.GetType().FullName + ": " + e.Message;
            if (lastSettingsProblem == problem) return;
            lastSettingsProblem = problem;
            Logger.LogError("Server settings sync unavailable; retrying without accepting new rerolls: " + e);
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
