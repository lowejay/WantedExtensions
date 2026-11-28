using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using WantedExtensions.Core;

namespace WantedExtensions
{
    internal static class RewardDelivery
    {
        private const string PaidKey="Wanted.paid", PouchKey="Wanted.pouch";
        private static bool ready;
        private static OptionalMethod add=null!, save=null!, load=null!, bytes=null!;
        private static ConstructorInfo emptyPackage=null!, readPackage=null!;
        private static MethodInfo originalAdd=null!;
        [ThreadStatic] private static HashSet<Inventory>? active;

        internal sealed class Checkpoint
        {
            public Inventory Inventory=null!;
            public ZDO Data=null!;
            public byte[] Items=Array.Empty<byte>();
            public string Paid="", Pouch="";
        }
        private sealed class Recovery
        {
            public long World, BoardUser;
            public uint BoardObject;
            public byte[] Inventory=Array.Empty<byte>();
            public string Paid="", Pouch="", Error="";
        }

        internal static void Apply(Harmony harmony,Action<string> info)
        {
            MethodInfo? target=null;
            bool guarded=false;
            ready=false;
            try
            {
                var type=Compatibility.BoardType.Assembly.GetType("Wanted.HandIn",true)!;
                target=AccessTools.Method(type,"Process",new[] { typeof(Container) }) ??
                    throw new MissingMethodException("Wanted.HandIn.Process(Container)");
                // Install the guard first. If signature/IL binding fails, claims are
                // paused before Wanted can consume their papers or requirements.
                harmony.Patch(target,prefix:new HarmonyMethod(typeof(RewardDelivery),nameof(Before)),
                    finalizer:new HarmonyMethod(typeof(RewardDelivery),nameof(FinalizeHandIn)));
                guarded=true;
                originalAdd=typeof(Inventory).GetMethod("AddItem",BindingFlags.Public|BindingFlags.Instance,
                    null,new[] { typeof(GameObject),typeof(int) },null) ?? throw new MissingMethodException("Inventory.AddItem(GameObject, Int32)");
                if (originalAdd.ReturnType!=typeof(bool)) throw new MissingMethodException("Boolean Inventory.AddItem(GameObject, Int32)");
                add=OptionalMethod.Bind(typeof(Inventory),"AddItem",typeof(bool),typeof(GameObject),typeof(int));
                save=OptionalMethod.Bind(typeof(Inventory),"Save",typeof(void),typeof(ZPackage));
                load=OptionalMethod.Bind(typeof(Inventory),"Load",typeof(void),typeof(ZPackage));
                bytes=OptionalMethod.Bind(typeof(ZPackage),"GetArray",typeof(byte[]));
                emptyPackage=typeof(ZPackage).GetConstructor(Type.EmptyTypes) ?? throw new MissingMethodException("ZPackage()");
                readPackage=typeof(ZPackage).GetConstructor(new[] { typeof(byte[]) }) ?? throw new MissingMethodException("ZPackage(Byte[])");
                harmony.Patch(target,transpiler:new HarmonyMethod(typeof(RewardDelivery),nameof(SplitRewardCall)));
                ready=true;
                info("Wanted reward stack protection enabled: full multi-stack amounts, verified insertion and rollback on payout failure.");
            }
            catch (Exception e)
            {
                ready=false;
                // Remove an unsuccessful transpiler from Harmony's patch registry,
                // retaining the pre-mutation guard and its ordinary chest close.
                if (guarded && target!=null)
                {
                    try { harmony.Unpatch(target,AccessTools.Method(typeof(RewardDelivery),nameof(SplitRewardCall))); }
                    catch (Exception cleanup) { Plugin.Error(cleanup); }
                }
                Plugin.Warn((guarded ? "Wanted reward hand-ins paused; notices and materials will not be consumed. " :
                    "Wanted reward protection could not be installed; do not claim rewards until resolved. ")+e);
            }
        }

        private static IEnumerable<CodeInstruction> SplitRewardCall(IEnumerable<CodeInstruction> instructions)
        {
            var code=instructions.ToList();
            var calls=code.Where(i=>(i.opcode==OpCodes.Call || i.opcode==OpCodes.Callvirt) &&
                i.operand is MethodInfo method && method==originalAdd).ToArray();
            if (calls.Length!=1) throw new NotSupportedException("Expected exactly one Wanted reward AddItem call; found "+calls.Length);
            calls[0].opcode=OpCodes.Call;
            calls[0].operand=AccessTools.Method(typeof(RewardDelivery),nameof(AddReward));
            return code;
        }

        private static bool Before(Container __0,out Checkpoint? __state)
        {
            __state=null;
            if (!ready)
            { Plugin.Tell("Wanted reward hand-in is paused for safety. Your notice and items are kept; check the BepInEx log."); return false; }
            if (Player.m_localPlayer==null) return false;
            var data=__0.GetComponent<ZNetView>()?.GetZDO();
            var inventory=__0.GetInventory();
            if (data==null || inventory==null) return false;
            var processing=active ?? (active=new HashSet<Inventory>());
            if (!processing.Add(inventory)) return false; // Inventory callbacks must not re-enter the same hand-in.
            try
            {
                var snapshot=Capture(inventory);
                __state=new Checkpoint { Inventory=inventory,Data=data,Items=snapshot,
                    Paid=data.GetString(PaidKey,"") ?? "",Pouch=data.GetString(PouchKey,"") ?? "" };
                return true;
            }
            catch (Exception e)
            {
                processing.Remove(inventory);
                ready=false; Plugin.Error(e);
                Plugin.Tell("Could not checkpoint Wanted's chest. Hand-in paused; no notice or materials consumed.");
                return false;
            }
        }

        private static byte[] Capture(Inventory inventory)
        {
            object package=emptyPackage.Invoke(Array.Empty<object>());
            save.Invoke(inventory,package);
            var snapshot=(byte[])bytes.Invoke(package)!;
            if (snapshot.Length==0) throw new InvalidOperationException("Empty inventory checkpoint.");
            return snapshot;
        }

        private static bool AddReward(Inventory inventory,GameObject prefab,int amount)
        {
            try
            {
                var item=prefab?.GetComponent<ItemDrop>();
                if (item==null) throw new InvalidOperationException("Reward prefab has no item data.");
                long Count() => inventory.GetAllItems().Where(i=>i.m_dropPrefab!=null && i.m_dropPrefab.name==prefab!.name)
                    .Sum(i=>(long)i.m_stack);
                RewardStacks.Deliver(amount,item.m_itemData.m_shared.m_maxStackSize,Count,
                    chunk=>(bool)add.Invoke(inventory,prefab,chunk)!);
                return true;
            }
            catch (RewardDeliveryException) { throw; }
            catch (Exception e) { throw new RewardDeliveryException("Could not deliver the complete Wanted reward.",e); }
        }

        private static Exception? FinalizeHandIn(Exception? __exception,Checkpoint? __state)
        {
            if (__state==null) return __exception;
            try
            {
                if (!(__exception is RewardDeliveryException)) return __exception;
                try
                {
                    load.Invoke(__state.Inventory,readPackage.Invoke(new object[] { __state.Items }));
                    if (!Capture(__state.Inventory).SequenceEqual(__state.Items))
                        throw new InvalidOperationException("Restored inventory does not match its reward checkpoint.");
                    // Restore paid markers only after inventory restoration succeeds.
                    __state.Data.Set(PaidKey,__state.Paid);
                    __state.Data.Set(PouchKey,__state.Pouch);
                    Plugin.Warn("Incomplete Wanted reward payout rolled back: "+__exception);
                    Plugin.Tell("Wanted reward could not be fully added. Chest, notices and requirements restored; check the log before retrying.");
                }
                catch (Exception restoreError)
                {
                    ready=false;
                    Plugin.Error(restoreError);
                    PreserveRecovery(__state,restoreError);
                    Plugin.Tell("Wanted reward recovery needs an admin. Do not retry; keep the recovery file and check the log.");
                }
                return null; // The original close continues; the failed hand-in is not reported as paid.
            }
            finally { active?.Remove(__state.Inventory); }
        }

        private static void PreserveRecovery(Checkpoint state,Exception error)
        {
            try
            {
                Directory.CreateDirectory(Paths.ConfigPath);
                string path=Path.Combine(Paths.ConfigPath,Plugin.Guid+".reward-recovery."+System.Guid.NewGuid().ToString("N")+".json");
                File.WriteAllText(path,Json.Write(new Recovery { World=ZNet.instance?.GetWorldUID() ?? 0,
                    BoardUser=state.Data.m_uid.UserID,BoardObject=state.Data.m_uid.ID,
                    Inventory=state.Items,Paid=state.Paid,Pouch=state.Pouch,Error=error.ToString() },true));
                Plugin.Warn("Saved Wanted reward recovery checkpoint: "+path);
            }
            catch (Exception e) { Plugin.Error(e); }
        }
    }
}
