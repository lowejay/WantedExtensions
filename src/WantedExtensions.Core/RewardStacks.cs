using System;

namespace WantedExtensions.Core
{
    public sealed class RewardDeliveryException : Exception
    {
        public RewardDeliveryException(string message, Exception? inner = null) : base(message,inner) { }
    }

    public static class RewardStacks
    {
        // The caller checkpoints the complete hand-in, including consumed inputs
        // and paid IDs. A failure must abort that hand-in, never report partial pay.
        public static void Deliver(int amount,int stackLimit,Func<long> count,Func<int,bool> add)
        {
            if (amount<1 || stackLimit<1) throw new RewardDeliveryException("Invalid reward amount or stack limit.");
            int remaining=amount;
            try
            {
                while (remaining>0)
                {
                    int chunk=Math.Min(remaining,stackLimit);
                    long before=count();
                    bool accepted=add(chunk);
                    long added=count()-before;
                    if (!accepted || added!=chunk)
                        throw new RewardDeliveryException($"Reward insertion expected {chunk} items but added {added} (accepted: {accepted}).");
                    remaining-=chunk;
                }
            }
            catch (RewardDeliveryException) { throw; }
            catch (Exception e) { throw new RewardDeliveryException("Reward insertion failed before the complete amount was delivered.",e); }
        }
    }
}
