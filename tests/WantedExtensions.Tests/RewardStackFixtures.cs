using System;
using System.Collections.Generic;
using System.Linq;
using WantedExtensions.Core;

internal static class RewardStackFixtures
{
    // A clamping prefab-insertion backend: one Add call can insert no more
    // than one item's maximum stack, even when it reports success.
    private sealed class Chest
    {
        internal readonly List<(string item,int amount)> Stacks=new();
        internal readonly Dictionary<string,int> Limits=new() { ["Coins"]=999,["Eitr"]=20,["Marble"]=50 };
        internal int Capacity=40, Calls;
        internal long Count(string item) => Stacks.Where(s=>s.item==item).Sum(s=>(long)s.amount);
        internal bool Add(string item,int amount)
        {
            Calls++;
            amount=Math.Min(amount,Limits[item]);
            for (int i=0;i<Stacks.Count && amount>0;i++)
            {
                var s=Stacks[i];
                if (s.item!=item) continue;
                int take=Math.Min(amount,Limits[item]-s.amount);
                Stacks[i]=(item,s.amount+take); amount-=take;
            }
            if (amount==0) return true;
            if (Stacks.Count>=Capacity) return false;
            Stacks.Add((item,amount)); return true;
        }
        internal void Pay(string item,int amount) => RewardStacks.Deliver(amount,Limits[item],()=>Count(item),n=>Add(item,n));
    }

    public static void Run(Action<bool,string> check)
    {
        var legacy=new Chest(); bool accepted=legacy.Add("Coins",1600);
        check(accepted && legacy.Count("Coins")==999,"regression backend reproduces one-call 1600-coin payout silently clamped to 999");
        var chest=new Chest(); chest.Pay("Coins",1600);
        check(chest.Count("Coins")==1600 && chest.Stacks.Select(s=>s.amount).SequenceEqual(new[] { 999,601 }),
            "1600-coin reward delivers exactly 999 plus 601");
        chest=new Chest(); chest.Pay("Eitr",55);
        check(chest.Count("Eitr")==55 && chest.Stacks.Select(s=>s.amount).SequenceEqual(new[] { 20,20,15 }),
            "small-stack reward keeps every item including the final partial stack");
        chest=new Chest(); chest.Pay("Marble",1600);
        check(chest.Count("Marble")==1600 && chest.Stacks.Count==32 && chest.Stacks.All(s=>s.amount==50),
            "1600 materials with stack size 50 pay all 32 stacks");
        chest=new Chest(); chest.Limits["Eitr"]=7; chest.Pay("Eitr",25);
        check(chest.Count("Eitr")==25 && chest.Stacks.Select(s=>s.amount).SequenceEqual(new[] { 7,7,7,4 }),
            "payout respects a modded runtime stack limit rather than assuming a vanilla limit");
        chest=new Chest(); chest.Stacks.Add(("Coins",990)); chest.Pay("Coins",1600);
        check(chest.Count("Coins")==2590 && chest.Stacks.All(s=>s.amount<=999),
            "existing partial stacks merge without losing any of the new reward");
        chest=new Chest(); chest.Pay("Coins",999);
        check(chest.Calls==1 && chest.Count("Coins")==999,"exactly one full stack is inserted once");
        chest=new Chest(); chest.Pay("Eitr",1);
        check(chest.Calls==1 && chest.Count("Eitr")==1,"one-item reward keeps ordinary payout behaviour");
        chest=new Chest(); chest.Limits["Eitr"]=1; chest.Pay("Eitr",7);
        check(chest.Stacks.Count==7 && chest.Count("Eitr")==7,"nonstackable rewards can occupy several slots");
        chest=new Chest(); chest.Pay("Coins",1600); chest.Pay("Marble",1600); chest.Pay("Eitr",55);
        check(chest.Count("Coins")==1600 && chest.Count("Marble")==1600 && chest.Count("Eitr")==55 && chest.Stacks.Count==37,
            "mixed coin/material/eitr rewards all retain their complete totals");
        bool Failed(Action action)
        {
            try { action(); return false; }
            catch (RewardDeliveryException) { return true; }
        }
        chest=new Chest { Capacity=1 };
        check(Failed(()=>chest.Pay("Coins",1600)) && chest.Count("Coins")==999,
            "insufficient room aborts a partial payout instead of reporting it fully paid");
        chest=new Chest { Capacity=1 }; chest.Stacks.Add(("Coins",990));
        check(Failed(()=>chest.Pay("Coins",1600)) && chest.Count("Coins")==999,
            "partial merge followed by failed insertion also aborts for hand-in rollback");
        long total=0;
        check(Failed(()=>RewardStacks.Deliver(1600,999,()=>total,n=>{ total+=Math.Min(n,500); return true; })),
            "success return with silently truncated quantity is detected");
        total=0;
        check(Failed(()=>RewardStacks.Deliver(10,20,()=>total,n=>{ total+=n; return false; })),
            "false return after inventory mutation is detected for rollback");
        total=0;
        check(Failed(()=>RewardStacks.Deliver(10,20,()=>total,n=>{ total+=2*n; return true; })),
            "unexpected extra insertion is not silently accepted as an exact payout");
        bool wrapped=false;
        try { RewardStacks.Deliver(10,20,()=>0,_=>throw new MissingMethodException("runtime hook failed")); }
        catch (RewardDeliveryException e) { wrapped=e.InnerException is MissingMethodException; }
        check(wrapped,"runtime insertion exception becomes a hand-in rollback signal");
        int calls=0;
        check(Failed(()=>RewardStacks.Deliver(0,20,()=>0,n=>{ calls++; return true; })) &&
            Failed(()=>RewardStacks.Deliver(1,0,()=>0,n=>{ calls++; return true; })) && calls==0,
            "invalid amounts and limits fail before attempting insertion");
        total=0; var chunks=new List<int>();
        RewardStacks.Deliver(int.MaxValue,int.MaxValue-1,()=>total,n=>{ total+=n; chunks.Add(n); return true; });
        check(total==int.MaxValue && chunks.SequenceEqual(new[] { int.MaxValue-1,1 }),
            "large reward remainder calculation does not overflow integer totals");
    }
}
