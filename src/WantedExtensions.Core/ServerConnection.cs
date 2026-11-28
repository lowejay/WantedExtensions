using System;
using System.Reflection;

namespace WantedExtensions.Core
{
    public static class ServerConnection
    {
        // GetServerPeerID on ZRoutedRpc is private in real game builds even when a
        // publicised reference assembly exposes it. Use the connected ZNet peer,
        // never a peer supplied by an RPC packet and never the broadcast ID zero.
        public static long? CurrentPeerId(object? network)
        {
            if (network == null) return null;
            var getter = network.GetType().GetMethod("GetServerPeer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null, Type.EmptyTypes, null);
            if (getter == null || getter.ReturnType == typeof(void))
                throw new MissingMethodException(network.GetType().FullName, "GetServerPeer()");
            object? peer = getter.Invoke(network, null);
            if (peer == null) return null;
            // Reflect the field so a visibility-only change cannot create another
            // compiled MethodAccess/FieldAccess failure. ZNet owns this instance.
            var uid = peer.GetType().GetField("m_uid", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (uid == null || uid.FieldType != typeof(long)) throw new MissingFieldException(peer.GetType().FullName, "Int64 m_uid");
            long id = (long)uid.GetValue(peer)!;
            return id == 0 ? (long?)null : id;
        }

        public static bool IsCurrentServer(object? network, long sender)
        {
            long? expected = CurrentPeerId(network);
            return expected.HasValue && expected.Value == sender;
        }
    }
}
