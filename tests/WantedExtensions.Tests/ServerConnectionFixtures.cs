using System;
using WantedExtensions.Core;

internal static class ServerConnectionFixtures
{
    public static void Run(Action<bool,string> check)
    {
        var network = new Network { Peer = new Peer { m_uid = 42 } };
        check(ServerConnection.CurrentPeerId(network)==42,"config request resolves the actual connected server peer");
        check(ServerConnection.IsCurrentServer(network,42),"config from the connected server is accepted");
        check(!ServerConnection.IsCurrentServer(network,99),"settings from an unrelated peer are rejected");
        check(network.PrivateLookupCalls==0,"private routed-RPC helper is never called");
        network.Peer=null;
        check(ServerConnection.CurrentPeerId(network)==null && !ServerConnection.IsCurrentServer(network,42),
            "handshake with no server peer neither requests nor accepts settings");
        check(ServerConnection.CurrentPeerId(null)==null && !ServerConnection.IsCurrentServer(null,0),
            "no network session is tolerated without trusting broadcast sender");
        network.Peer=new Peer { m_uid=0 };
        check(ServerConnection.CurrentPeerId(network)==null && !ServerConnection.IsCurrentServer(network,0),
            "zero/broadcast ID is never treated as a server");
        network.Peer=new Peer { m_uid=-12 };
        check(ServerConnection.IsCurrentServer(network,-12),"nonzero signed peer IDs remain valid");
        network.Peer=new Peer { m_uid=100 };
        check(!ServerConnection.IsCurrentServer(network,42) && ServerConnection.IsCurrentServer(network,100),
            "reconnected server identity supersedes the old peer");
        check(ServerConnection.CurrentPeerId(new PrivateFieldNetwork())==77,"peer UID visibility changes do not create field-access failures");
        check(ServerConnection.CurrentPeerId(new PrivateGetterNetwork())==78,"peer accessor visibility changes are handled without a direct private call");
        try { ServerConnection.CurrentPeerId(new MissingApi()); check(false,"expected unavailable API error"); }
        catch (MissingMethodException) { check(true,"missing connected-peer API fails explicitly"); }
        try { ServerConnection.CurrentPeerId(new WrongFieldNetwork()); check(false,"expected invalid UID shape"); }
        catch (MissingFieldException) { check(true,"invalid peer UID type is rejected"); }
    }
    public sealed class Peer { public long m_uid; }
    public sealed class Network
    {
        public Peer? Peer;
        public int PrivateLookupCalls;
        public Peer? GetServerPeer() => Peer;
        private long GetServerPeerID() { PrivateLookupCalls++; throw new MethodAccessException(); }
    }
    public sealed class PrivatePeer { private readonly long m_uid; public PrivatePeer(long uid) { m_uid=uid; } }
    public sealed class PrivateFieldNetwork { public PrivatePeer GetServerPeer() => new(77); }
    public sealed class PrivateGetterNetwork { private Peer GetServerPeer() => new() { m_uid=78 }; }
    public sealed class MissingApi { }
    public sealed class WrongPeer { public string m_uid="not an Int64"; }
    public sealed class WrongFieldNetwork { public WrongPeer GetServerPeer() => new(); }
}
