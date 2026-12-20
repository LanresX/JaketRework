namespace Jaket.Net.Endpoints;

using Steamworks;
using System;
using System.Collections.Generic;

/// <summary> Lightweight wrapper around a SteamNetworking legacy P2P peer (no SDR CA certificates required). </summary>
public sealed class P2PConnection
{
    public const int DATA_CHANNEL = 0;
    public const int CTRL_CHANNEL = 1;
    public const int FAST_CHANNEL = 2;

    public const byte CTRL_HELLO = 0x01;
    public const byte CTRL_WELCOME = 0x02;
    public const byte CTRL_BYE = 0x03;

    /// <summary> SteamID of the remote peer. </summary>
    public readonly SteamId RemoteId;
    /// <summary> Account ID of the remote peer (matches old Connection.UserData). </summary>
    public uint UserData => RemoteId.AccountId;
    /// <summary> Whether this peer connection is still open. </summary>
    public bool Active { get; private set; } = true;

    private static readonly Dictionary<ulong, int> sessionGenerations = new();

    private readonly Action<P2PConnection> onClose;
    private readonly int generation;

    public P2PConnection(SteamId remoteId, Action<P2PConnection> onClose = null)
    {
        RemoteId = remoteId;
        this.onClose = onClose;

        sessionGenerations.TryGetValue(remoteId.Value, out int gen);
        generation = gen + 1;
        sessionGenerations[remoteId.Value] = generation;
    }

    /// <summary> Sends raw packet bytes over SteamNetworking P2P (reliable channel 0 or unreliable low-latency channel 2). </summary>
    public unsafe bool SendMessage(Ptr data, int size, bool reliable = true)
    {
        if (!Active || data == Ptr.Zero || size <= 0 || !SteamClient.IsValid) return false;
        int channel = reliable ? DATA_CHANNEL : FAST_CHANNEL;
        var mode = reliable ? P2PSend.Reliable : P2PSend.UnreliableNoDelay;
        return SteamNetworking.SendP2PPacket(RemoteId, (byte*)data, (uint)size, channel, mode);
    }

    /// <summary> Sends a 1-byte control frame on the control channel. </summary>
    public static bool SendControl(SteamId target, byte code)
    {
        if (!SteamClient.IsValid) return false;
        return SteamNetworking.SendP2PPacket(target, [code], 1, CTRL_CHANNEL, P2PSend.Reliable);
    }

    /// <summary> Closes this P2P session and notifies the owner endpoint. </summary>
    public void Close(bool notifyPeer = true)
    {
        if (!Active) return;
        Active = false;

        if (notifyPeer) SendControl(RemoteId, CTRL_BYE);
        onClose?.Invoke(this);

        // Defer native session teardown so Close() never stalls the main frame,
        // while guarding by generation so an immediate reconnect keeps its session.
        var remote = RemoteId;
        int gen = generation;
        Events.Post(() =>
        {
            if (!SteamClient.IsValid) return;
            if (!sessionGenerations.TryGetValue(remote.Value, out int cur) || cur != gen) return;
            if (Networking.Server.Clients.TryGetValue(remote.AccountId, out var sc) && sc.RemoteId == remote && sc.Active) return;
            if (Networking.Client.Connection != null && Networking.Client.Connection.RemoteId == remote && Networking.Client.Connection.Active) return;
            SteamNetworking.CloseP2PSessionWithUser(remote);
        });
    }
}
