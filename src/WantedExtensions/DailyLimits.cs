using System;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;
using WantedExtensions.Core;

namespace WantedExtensions
{
    internal sealed class QuotaWire
    {
        public string Action = "", Id = "", Player = "", Message = "";
        public long World, BoardUser, PlayerUser, RequesterPeer;
        public uint BoardObject, PlayerObject;
        public double Expires;
    }
    internal sealed class QuotaSave
    {
        public long? World;
        public DailyQuota? Ledger;
    }

    internal static class DailyLimits
    {
        private const string Ask = Plugin.Guid + ".DailyQuota.v1", Answer = Ask + ".Reply";
        private static ZRoutedRpc? registered;
        private static DailyQuota? ledger;
        private static long? loadedWorld;
        private static string? path, lastError;

        internal static void ResetSession()
        { ledger=null; loadedWorld=null; path=null; lastError=null; }

        internal static void Update()
        {
            var rpc=ZRoutedRpc.instance;
            if (rpc==null || ZNet.instance==null || registered==rpc) return;
            rpc.Register<string>(Ask, OnAsk);
            rpc.Register<string>(Answer, OnAnswer);
            registered=rpc;
        }

        internal static void Send(BoardAgent board, Transaction tx, string action)
        {
            try
            {
                var net=ZNet.instance;
                if (net==null || ZRoutedRpc.instance==null) return;
                var wire=new QuotaWire { Action=action, Id=tx.Id, Player=tx.PlayerId,
                    World=net.GetWorldUID(), BoardUser=board.Id.UserID, BoardObject=board.Id.ID,
                    PlayerUser=tx.PlayerObjectUser, PlayerObject=tx.PlayerObjectId,
                    RequesterPeer=tx.PlayerPeer, Expires=tx.Expires };
                if (net.IsServer()) Handle(board.Owner,wire,board.QuotaReply);
                else
                {
                    long? server=ServerConnection.CurrentPeerId(net);
                    if (server.HasValue) ZRoutedRpc.instance.InvokeRoutedRPC(server.Value,Ask,Json.Write(wire));
                }
            }
            catch (Exception e) { Warn(e); } // Retain the board state/receipt for a safe retry.
        }

        private static void OnAsk(long sender,string text)
        {
            if (ZNet.instance==null || !ZNet.instance.IsServer() || text.Length>16384) return;
            try
            {
                var wire=Json.Read<QuotaWire>(text);
                if (wire!=null) Handle(sender,wire,reply=>ZRoutedRpc.instance.InvokeRoutedRPC(sender,Answer,Json.Write(reply)));
            }
            catch (Exception e) { Warn(e); }
        }
        private static void OnAnswer(long sender,string text)
        {
            if (ZNet.instance==null || ZNet.instance.IsServer() || text.Length>16384) return;
            try
            {
                if (!ServerConnection.IsCurrentServer(ZNet.instance,sender)) return;
                var wire=Json.Read<QuotaWire>(text);
                if (wire==null || wire.World!=ZNet.instance.GetWorldUID()) return;
                var board=Plugin.Boards.FirstOrDefault(b=>b!=null && b.IsAvailable &&
                    b.Id.UserID==wire.BoardUser && b.Id.ID==wire.BoardObject);
                board?.QuotaReply(wire);
            }
            catch (Exception e) { Warn(e); }
        }

        private static void Handle(long sender,QuotaWire wire,Action<QuotaWire> reply)
        {
            if (ZNet.instance==null || !ZNet.instance.IsServer() || ZDOMan.instance==null ||
                wire.World!=ZNet.instance.GetWorldUID() || !System.Guid.TryParseExact(wire.Id,"N",out _) ||
                wire.Player==null || wire.Player.Length>30 ||
                (wire.Action!="reserve" && wire.Action!="commit" && wire.Action!="release")) return;
            var board=ZDOMan.instance.GetZDO(new ZDOID(wire.BoardUser,wire.BoardObject));
            if (board==null || board.GetOwner()!=sender) return; // Only the current area owner may coordinate this board.
            string action=wire.Action;
            void Respond(string state,string message="")
            { wire.Action=state; wire.Message=message; reply(wire); }
            try
            {
                var settings=Plugin.Effective;
                if (settings==null) { Respond("retry","Waiting for valid server settings."); return; }
                if (action=="reserve")
                {
                    if (!DailyQuota.Enabled(settings)) { Respond("unlimited"); return; }
                    var player=ZDOMan.instance.GetZDO(new ZDOID(wire.PlayerUser,wire.PlayerObject));
                    if (player==null || player.GetOwner()!=wire.RequesterPeer ||
                        player.GetLong("playerID",0).ToString(CultureInfo.InvariantCulture)!=wire.Player ||
                        UnityEngine.Vector3.Distance(player.GetPosition(),board.GetPosition())>6f)
                    { Respond("denied","Player identity or distance changed. No payment taken."); return; }
                }
                if (EnvMan.instance==null) { Respond("retry","Waiting for the world's day clock."); return; }
                Load(wire.World);
                // Mutate a copy. A failed durable write must not silently spend or
                // release allowance in memory while the disk retains a different state.
                var next=ledger!.Copy();
                string boardKey=wire.BoardUser.ToString(CultureInfo.InvariantCulture)+":"+wire.BoardObject.ToString(CultureInfo.InvariantCulture);
                var result=next.Apply(action,wire.Id,boardKey,wire.Player,
                    EnvMan.instance.GetDay(),Plugin.Now,wire.Expires,settings);
                if (result.Changed) Save(wire.World,next);
                lastError=null;
                Respond(result.State,result.Message);
            }
            catch (Exception e)
            { Warn(e); Respond("retry","Server daily-limit storage is unavailable. Request retained; check the server log."); }
        }

        private static void Load(long world)
        {
            if (loadedWorld==world && ledger!=null) return;
            path=Path.Combine(Paths.ConfigPath,Plugin.Guid+".limits."+world.ToString(CultureInfo.InvariantCulture)+".json");
            DailyQuota next;
            if (File.Exists(path))
            {
                if (new FileInfo(path).Length>8*1024*1024) throw new IOException("Daily quota ledger exceeds 8 MiB.");
                var saved=Json.Read<QuotaSave>(File.ReadAllText(path));
                if (saved?.World!=world || saved.Ledger==null) throw new IOException("Invalid world quota ledger; preserve it for recovery.");
                next=saved.Ledger; next.Validate();
            }
            else
            {
                if (File.Exists(path+".bak") || File.Exists(path+".tmp"))
                    throw new IOException("Daily quota ledger is missing but recovery files exist. Preserve them for admin recovery.");
                next=new DailyQuota();
            }
            ledger=next; loadedWorld=world;
        }
        private static void Save(long world,DailyQuota next)
        {
            next.Validate();
            string text=Json.Write(new QuotaSave { World=world,Ledger=next },true);
            if (text.Length>8*1024*1024) throw new IOException("Daily quota ledger exceeds 8 MiB.");
            Directory.CreateDirectory(Paths.ConfigPath);
            string temporary=path+".tmp";
            File.WriteAllText(temporary,text);
            if (File.Exists(path)) File.Replace(temporary,path,path+".bak");
            else File.Move(temporary,path);
            ledger=next;
        }
        private static void Warn(Exception e)
        {
            string error=e.GetType().FullName+": "+e.Message;
            if (lastError==error) return;
            lastError=error; Plugin.Warn("Daily reroll limits unavailable; pending requests are retained. "+e);
        }
    }
}
