using System;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace WantedExtensions
{
    internal static class PreviewCompatibility
    {
        internal const string SeneaLGuid = "seneaL.valheim.ui";
        private static MethodInfo hoverObject = null!;
        private static Type paperType = null!;
        private static bool failed;

        internal static void Apply(Harmony harmony, Action<string> info)
        {
            if (!Chainloader.PluginInfos.TryGetValue(SeneaLGuid, out var plugin)) return;
            try
            {
                // SeneaL walks up to Container even when the nearer Hoverable is a
                // BoardFace or NoticePaper. Keep the original board hierarchy: Wanted
                // needs its Container on the root for hand-ins and network ownership.
                var type = plugin.Instance.GetType().Assembly.GetType("SeneaLUI.Hud.HoverView", true)!;
                var target = type.GetMethod("Previewable", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(Container) }, null);
                if (target == null || target.ReturnType != typeof(bool) || target.ContainsGenericParameters)
                    throw new MissingMethodException(type.FullName, "Boolean Previewable(Container)");
                paperType = Compatibility.FaceType.Assembly.GetType("Wanted.NoticePaper", true)!;
                hoverObject = AccessTools.Method(typeof(Humanoid), "GetHoverObject", Type.EmptyTypes);
                if (hoverObject == null || hoverObject.IsStatic || hoverObject.ReturnType != typeof(GameObject))
                    throw new MissingMethodException("Humanoid.GetHoverObject()");
                failed = false;
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(PreviewCompatibility), nameof(BeforePreview)));
                info("SeneaL chest preview compatibility enabled: previews use the Wanted chest, not the wood or notices.");
            }
            catch (Exception e)
            {
                Plugin.Warn("SeneaL chest preview compatibility unavailable; keeping its original preview behaviour. " + e);
            }
        }

        private static bool BeforePreview(Container __0, ref bool __result)
        {
            if (failed || __0 == null || !Compatibility.IsBoard(__0.gameObject)) return true;
            try
            {
                var player = Player.m_localPlayer;
                if (player == null) return true;
                var hover = hoverObject.Invoke(player, null) as GameObject;
                if (hover == null || hover.GetComponentInParent<Container>() != __0) return true;
                var surface = hover.GetComponentInParent<Hoverable>();
                if (surface == null || (!Compatibility.FaceType.IsInstanceOfType(surface) && !paperType.IsInstanceOfType(surface)))
                    return true;
                __result = false;
                return false;
            }
            catch (Exception e)
            {
                failed = true;
                Plugin.Warn("SeneaL chest preview compatibility stopped after an error; keeping its original preview behaviour. " + e);
                return true;
            }
        }
    }
}
