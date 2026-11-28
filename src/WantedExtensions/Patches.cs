using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using WantedExtensions.Core;

namespace WantedExtensions
{
    internal static class Patches
    {
        // Load using at least the last saved dimensions before considering a shrink.
        internal static void BeforeContainer(Container __instance)
        {
            if (!Compatibility.IsBoard(__instance.gameObject)) return;
            var s = Plugin.Effective;
            var zdo = __instance.GetComponent<ZNetView>()?.GetZDO();
            __instance.m_width = Math.Max(s?.Columns ?? 5, zdo?.GetInt(BoardAgent.WidthKey, 5) ?? 5);
            __instance.m_height = Math.Max(s?.Rows ?? 2, zdo?.GetInt(BoardAgent.HeightKey, 2) ?? 2);
        }
        internal static void AfterContainer(Container __instance)
        {
            if (!Compatibility.IsBoard(__instance.gameObject)) return;
            if (__instance.GetComponent<BoardAgent>() == null) __instance.gameObject.AddComponent<BoardAgent>();
        }
        internal static void AfterRegister()
        {
            var prefab = AccessTools.Field(Compatibility.PrefabType, "Prefab")?.GetValue(null) as GameObject;
            if (prefab != null && Plugin.Effective != null)
            {
                var box = prefab.GetComponent<Container>();
                if (box != null) { box.m_width = Plugin.Effective.Columns; box.m_height = Plugin.Effective.Rows; }
            }
            if (ZNetScene.instance == null) return;
            foreach (var box in UnityEngine.Object.FindObjectsOfType<Container>())
                if (Compatibility.IsBoard(box.gameObject) && box.GetComponent<BoardAgent>() == null) box.gameObject.AddComponent<BoardAgent>();
        }
        internal static bool FaceInteract(Component __instance, Humanoid user, bool hold, bool alt, ref bool __result)
        {
            if (!alt || hold || user != Player.m_localPlayer) return true;
            var agent = __instance.GetComponentInParent<BoardAgent>();
            if (agent == null) return true;
            agent.Request(); __result = true; return false;
        }
        internal static void Hover(Component __instance, ref string __result)
        {
            if (__instance.GetComponentInParent<BoardAgent>() == null) return;
            var s = Plugin.Effective;
            if (s == null) { __result += "\nWanted Extensions: waiting for server settings."; return; }
            if (!s.Enabled) return;
            if (!__instance.GetComponentInParent<BoardAgent>().CanPurchase(out var problem))
            { __result += "\nReroll unavailable: " + problem; return; }
            __result += $"\n[Shift + Use] Reroll notices ({s.CostAmount} {s.CostItem})";
            if (s.BoardDailyLimitEnabled) __result += $"\nBoard limit: {s.BoardDailyLimit} successful rerolls per day.";
            if (s.PlayerDailyLimitEnabled) __result += $"\nYour limit: {s.PlayerDailyLimit} per day across all boards.";
        }
        internal static bool ContainerInteract(Container __instance, ref bool __result)
        {
            var agent = __instance.GetComponent<BoardAgent>();
            if (agent == null || !agent.Busy) return true;
            Plugin.Tell("Someone is rerolling this board. Please wait."); __result = false; return false;
        }
        internal static bool Take(Component __instance)
        {
            if (__instance.GetComponent<BoardAgent>()?.Busy != true) return true;
            Plugin.Tell("Someone is rerolling this board. Please wait."); return false;
        }
        internal static bool OpenOnOwner(Container __instance, long __0)
        {
            var agent = __instance.GetComponent<BoardAgent>();
            var view = __instance.GetComponent<ZNetView>();
            if (agent?.Busy != true || view == null || !view.IsOwner()) return true;
            if (!agent.TryOpenReply(out var reply)) return true;
            view.InvokeRPC(__0, reply, false);
            agent.WarnPeer(__0);
            return false;
        }
        internal static bool TakeOnOwner(Component __instance, long sender, int slot)
        {
            var agent = __instance.GetComponent<BoardAgent>();
            if (agent?.Busy != true) return true;
            // Clear Wanted's pending request through its normal reply, rather than leave the UI hanging.
            var view = __instance.GetComponent<ZNetView>();
            if (view.IsOwner()) { view.InvokeRPC(sender, "Wanted_Taken", slot, ""); agent.WarnPeer(sender); }
            return false;
        }
        internal static bool Post(Component __instance) => __instance.GetComponent<BoardAgent>()?.Busy != true;
    }
}
