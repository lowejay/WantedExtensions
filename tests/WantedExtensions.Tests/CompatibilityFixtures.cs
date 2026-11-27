using System;
using System.Collections;
using System.Collections.Generic;
using WantedExtensions.Core;

internal static class CompatibilityFixtures
{
    public static void Run(Action<bool,string> check)
    {
        int Hash(string name) => name.GetHashCode(StringComparison.Ordinal);
        var chest = new FakeChest();
        var other = new FakeChest();
        IDictionary Map(string name, object callback) => new Dictionary<int,object> { [Hash(name)] = callback };
        Action<long,bool> modern = chest.RPC_OpenResponse, old = chest.RPC_OpenRespons;
        check(ChestReply.Resolve(chest, Map("RPC_OpenResponse",modern),Hash)=="RPC_OpenResponse", "modern registered chest-open route selected");
        check(ChestReply.Resolve(chest, Map("OpenRespons",old),Hash)=="OpenRespons", "legacy registered chest-open route selected");
        check(ChestReply.Resolve(chest, new Dictionary<int,object>(),Hash)==null, "method presence alone cannot establish RPC registration");
        check(ChestReply.Resolve(chest, Map("RPC_OpenResponse",(Action<long,bool>)chest.Unrelated),Hash)==null, "known RPC hash with unrelated handler rejected");
        check(ChestReply.Resolve(chest, Map("RPC_OpenResponse",(Action<long,bool>)other.RPC_OpenResponse),Hash)==null, "response for another chest rejected");
        check(ChestReply.Resolve(chest, Map("RPC_OpenResponse",(Action<long,string>)chest.RPC_OpenResponse),Hash)==null, "wrong response argument signature rejected");
        check(ChestReply.Resolve(chest, Map("RPC_OpenResponse",new WrappedHandler(modern)),Hash)=="RPC_OpenResponse", "private delegate field in routed-handler base is supported");
        check(ChestReply.Resolve(chest,null,Hash)==null, "missing registry disables purchase compatibility");
        check(ChestReply.Resolve(chest,Map("RPC_OpenRespons",old),Hash)=="RPC_OpenRespons", "verified legacy nameof route supported");
        var both = Map("OpenRespons",old); both[Hash("RPC_OpenResponse")]=modern;
        check(ChestReply.Resolve(chest,both,Hash)=="RPC_OpenResponse", "modern route preferred when both valid routes exist");

        var item = new FakeItem();
        var legacy = new LegacyInventory();
        var remove = OptionalMethod.Bind(typeof(LegacyInventory),"RemoveItem",typeof(bool),typeof(FakeItem),typeof(int));
        check((bool)remove.Invoke(legacy,item,3)! && legacy.Removed==3, "legacy inventory method invoked with supplied count");
        var current = new CurrentInventory();
        var currentRemove = OptionalMethod.Bind(typeof(CurrentInventory),"RemoveItem",typeof(bool),typeof(FakeItem),typeof(int));
        check((bool)currentRemove.Invoke(current,item,4)! && current.Removed==4 && current.Save,
            "extended inventory API uses its runtime optional default");
        var overloaded = new OverloadedInventory();
        var preferred = OptionalMethod.Bind(typeof(OverloadedInventory),"RemoveItem",typeof(bool),typeof(FakeItem),typeof(int));
        preferred.Invoke(overloaded,item,1);
        check(overloaded.Exact,"exact inventory overload preferred over optional extension");
        bool Refused(Type type) { try { OptionalMethod.Bind(type,"RemoveItem",typeof(bool),typeof(FakeItem),typeof(int)); return false; } catch (MissingMethodException) { return true; } }
        check(Refused(typeof(RequiredArgumentInventory)),"unknown required inventory parameter rejected before payment");
        check(Refused(typeof(VoidInventory)),"changed inventory return type rejected before payment");
        check(Refused(typeof(PrivateInventory)),"private-only inventory API rejected");
        var throwing = OptionalMethod.Bind(typeof(BrokenInventory),"RemoveItem",typeof(bool),typeof(FakeItem),typeof(int));
        try { throwing.Invoke(new BrokenInventory(),item,1); check(false,"expected inventory exception"); }
        catch (InvalidOperationException e) { check(e.Message=="mutation failed","inventory mutation failure reaches existing receipt recovery logic"); }
        try { remove.Invoke(legacy,item); check(false,"expected argument-count exception"); }
        catch (ArgumentException) { check(true,"incorrect adapter argument count rejected"); }
        var clone = OptionalMethod.Bind(typeof(FakeItem),"Clone",typeof(FakeItem));
        check(clone.Invoke(item) is FakeItem copy && !ReferenceEquals(copy,item),"item cloning binds runtime optional arguments");
    }

    public sealed class FakeChest
    {
        public void RPC_OpenResponse(long sender, bool granted) { }
        public void RPC_OpenRespons(long sender, bool granted) { }
        public void RPC_OpenResponse(long sender, string invalid) { }
        public void Unrelated(long sender, bool granted) { }
    }
    private class HandlerBase { private readonly Action<long,bool> action; public HandlerBase(Action<long,bool> action) { this.action=action; } }
    private sealed class WrappedHandler : HandlerBase { public WrappedHandler(Action<long,bool> action) : base(action) { } }
    public sealed class FakeItem { public FakeItem Clone(bool copyCustomData=true) => new(); }
    public sealed class LegacyInventory { public int Removed; public bool RemoveItem(FakeItem item,int count) { Removed=count; return true; } }
    public sealed class CurrentInventory { public int Removed; public bool Save; public bool RemoveItem(FakeItem item,int count,bool save=true) { Removed=count; Save=save; return true; } }
    public sealed class OverloadedInventory
    {
        public bool Exact;
        public bool RemoveItem(FakeItem item,int count) { Exact=true; return true; }
        public bool RemoveItem(FakeItem item,int count,bool save=true) => false;
    }
    public sealed class RequiredArgumentInventory { public bool RemoveItem(FakeItem item,int count,DateTime required) => true; }
    public sealed class VoidInventory { public void RemoveItem(FakeItem item,int count) { } }
    public sealed class PrivateInventory { private bool RemoveItem(FakeItem item,int count) => true; }
    public sealed class BrokenInventory { public bool RemoveItem(FakeItem item,int count) => throw new InvalidOperationException("mutation failed"); }
}
