using System;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;
using WantedExtensions.Core;

namespace WantedExtensions
{
    internal static class Compatibility
    {
        internal const string WantedGuid = "nick.valheim.wanted";
        internal const string PrefabName = "nick_wanted_board";
        internal const string NoticeKey = "Wanted.notices";
        internal static Type BoardType = null!;
        internal static Type FaceType = null!;
        internal static Type PrefabType = null!;
        internal static MethodInfo Make = null!, Write = null!, Read = null!, Show = null!;
        internal static FieldInfo Maximum = null!;
        internal static bool Ready;

        internal static void Check()
        {
            var info = Chainloader.PluginInfos[WantedGuid];
            if (info.Metadata.Version != new System.Version(1, 0, 2))
                throw new NotSupportedException("This preview targets Wanted 1.0.2; found " + info.Metadata.Version);
            var asm = info.Instance.GetType().Assembly;
            Type Need(string name) => asm.GetType("Wanted." + name, true)!;
            BoardType = Need("NoticeBoard"); FaceType = Need("BoardFace"); PrefabType = Need("Board");
            var contract = Need("Contract");
            Make = AccessTools.Method(Need("Contracts"), "Make", new[] { typeof(System.Random) }) ?? throw new MissingMethodException("Contracts.Make(Random)");
            Write = AccessTools.Method(contract, "Write", Type.EmptyTypes) ?? throw new MissingMethodException("Contract.Write");
            Read = AccessTools.Method(contract, "Read", new[] { typeof(string) }) ?? throw new MissingMethodException("Contract.Read");
            Show = AccessTools.Method(BoardType, "Show", new[] { typeof(bool) }) ?? throw new MissingMethodException("NoticeBoard.Show");
            Maximum = AccessTools.Field(info.Instance.GetType(), "MaxNotices") ?? throw new MissingFieldException("Plugin.MaxNotices");
            foreach (string field in new[] { "m_width", "m_height" })
                if (AccessTools.Field(typeof(Inventory), field) == null) throw new MissingFieldException("Inventory." + field);
            foreach (string method in new[] { "Post", "RPC_Take", "RequestTake" })
                if (AccessTools.Method(BoardType, method) == null) throw new MissingMethodException(method);
            Ready = true;
        }

        internal static bool IsBoard(GameObject go) => go != null && go.name.Replace("(Clone)", "") == PrefabName;
        internal static string? OpenReply(Container box, ZNetView view)
        {
            var functions = AccessTools.Field(typeof(ZNetView), "m_functions")?.GetValue(view) as System.Collections.IDictionary;
            return ChestReply.Resolve(box, functions, name => name.GetStableHashCode());
        }
        internal static int MaxNotices()
        {
            object config = Maximum.GetValue(null);
            return Math.Max(1, Math.Min(Rules.NoticeSlots, (int)config.GetType().GetProperty("Value")!.GetValue(config, null)));
        }
        internal static int Count(string notices) => Rules.CountNotices(notices, n => Read.Invoke(null, new object[] { n }) != null);
        internal static string Generate(int count, System.Random random)
        {
            if (count < 1 || count > Rules.NoticeSlots) throw new ArgumentOutOfRangeException(nameof(count));
            var slots = new string[Rules.NoticeSlots];
            var indices = Enumerable.Range(0, Rules.NoticeSlots).OrderBy(_ => random.Next()).Take(count).ToArray();
            foreach (int slot in indices)
            {
                var contract = Make.Invoke(null, new object[] { random });
                if (contract == null) throw new InvalidOperationException("Wanted could not generate enough notices; no payment taken.");
                slots[slot] = (string)Write.Invoke(contract, Array.Empty<object>());
            }
            return string.Join(";", slots);
        }
        internal static void Redraw(GameObject go)
        {
            var board = go.GetComponent(BoardType);
            if (board != null) Show.Invoke(board, new object[] { true });
        }
    }
}
