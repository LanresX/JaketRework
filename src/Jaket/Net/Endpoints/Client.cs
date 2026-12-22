namespace Jaket.Net.Endpoints;

using Steamworks;
using UnityEngine;

using Jaket.Content;
using Jaket.IO;
using Jaket.Net.Admin;
using Jaket.Net.Types;
using Jaket.Sprays;
using Jaket.UI.Elements;
using Jaket.World;

/// <summary> Endpoint of a client connection that processes SteamNetworking P2P session events and server data. </summary>
public class Client : Endpoint
{
    static Pools ents => Networking.Entities;

    /// <summary> Active P2P connection to the lobby owner. </summary>
    public P2PConnection Connection { get; private set; }
    /// <summary> Whether the host has answered our HELLO with WELCOME. </summary>
    public bool Connected { get; private set; }

    private const int MAX_CTRL_SIZE = 1024;
    private const int MAX_MSG_SIZE = 512 * 1024;

    private byte[] recvBuf = new byte[65536];
    private byte[] ctrlBuf = new byte[16];
    private float nextHelloTime;
    private float connectDeadline;
    private SteamId remoteTmp;

    public override void Create()
    {
        Listen(PacketType.Level, World.ReadData);

        Listen(PacketType.Snapshot, r =>
        {
            var id = r.Id();
            var type = r.EntityType();

            if (ents.TryGetValue(id, out var entity))
            {
                if (entity == null || entity.Type != type) return;
                entity.Read(r);
            }
            else
            {
                entity = Entities.Supply(id, type);
                if (entity == null) return;

                entity.Read(r);
                entity.Create();
                entity.Push();
            }
        });

        Listen(PacketType.Hitscan, r => Entities.Hitscans.Make(r.EntityType(), r.Vector(), r.Vector(), r.Bool(), r.Byte()));

        Listen(PacketType.Damage, r =>
        {
            if (ents.TryGetValue(r.Id(), out var e)) e.Damage(r);
        });

        Listen(PacketType.Death, (con, sender, r, s) =>
        {
            if (s < 5) return;
            if (ents.TryGetValue(r.Id(), out var e)) e.Killed(r, s - 5);
        });

        Listen(PacketType.Style, r =>
        {
            if (ents.TryGetValue(r.Id(), out var e) && e is RemotePlayer p && p.Doll != null) p.Doll.ReadSuit(r);
        });

        Listen(PacketType.Punch, r =>
        {
            if (ents.TryGetValue(r.Id(), out var e) && e is RemotePlayer p) p.Punch(r);
        });

        Listen(PacketType.Point, r =>
        {
            if (ents.TryGetValue(r.Id(), out var e) && e is RemotePlayer p)
            {
                if (p.Point) p.Point.Lifetime = 5.5f;
                p.Point = Point.Spawn(r.Vector(), r.Vector(), p.Team, p);
            }
        });

        Listen(PacketType.Spray, r =>
        {
            if (ents.TryGetValue(r.Id(), out var e) && e is RemotePlayer p)
            {
                if (p.Spray) p.Spray.Lifetime = 58f;
                p.Spray = Spray.Spawn(r.Vector(), r.Vector(), p.Team, p);
            }
        });

        Listen(PacketType.ImageHeader, r =>
        {
            SprayDistributor.Download(r.Id(), r.Int());
        });

        Listen(PacketType.ImageChunk, (con, sender, r, s) =>
        {
            if (s < 5) return;
            SprayDistributor.ProcessDownload(r.Id(), s - 5, r);
        });

        Listen(PacketType.WorldAction, r => World.Perform(r.Byte(), new(r.Float(), r.Float())));

        Listen(PacketType.CyberAction, CyberGrind.Read);

        Listen(PacketType.EnemySync, EnemySync.ReadHostState);

        Listen(PacketType.SpawnerSync, SpawnerSync.ReadClient);

        Listen(PacketType.DoorSync, r => DoorSync.Read(r));

        Listen(PacketType.AltarSync, r => AltarSync.Read(r));

        /*
        Listen(PacketType.Vote, r => Votes.UpdateVote(r.Id(), r.Byte()));
        */
    }

    public override void Update()
    {
        if (Connection == null || !SteamClient.IsValid) return;

        if (!Connected)
        {
            if (Time.realtimeSinceStartup >= connectDeadline)
            {
                Disconnect("HandshakeTimeout");
                return;
            }
            if (Time.realtimeSinceStartup >= nextHelloTime)
            {
                P2PConnection.SendControl(Connection.RemoteId, P2PConnection.CTRL_HELLO);
                nextHelloTime = Time.realtimeSinceStartup + 0.5f;
            }
        }

        Stats.MeasureTime(ref Stats.ReadMs, Receive);
        Stats.MeasureTime(ref Stats.WriteMs, () =>
        {
            if (!Connected || Networking.Loading) return;
            ents.ClientPool(pool = ++pool % 4, e => Networking.SendUnreliable(PacketType.Snapshot, e.BufferSize, w =>
            {
                w.Id(e.Id);
                w.Enum(e.Type);
                e.Write(w);
            }));
        });
        Stats.MeasureTime(ref Stats.FlushMs, Pointers.Free);
    }

    public override void Close()
    {
        var con = Connection;
        Connection = null;
        Connected = false;
        con?.Close(true);
    }

    public void Connect(SteamId id)
    {
        Close();
        SteamNetworking.AllowP2PPacketRelay(true);
        SteamNetworking.AcceptP2PSessionWithUser(id);

        Connection = new P2PConnection(id);
        Connected = false;
        nextHelloTime = Time.realtimeSinceStartup;
        connectDeadline = Time.realtimeSinceStartup + 15f;

        P2PConnection.SendControl(id, P2PConnection.CTRL_HELLO);
        Log.Info($"[CLIENT] P2P HELLO sent to host {id} (SteamNetworking relay enabled, no SDR certs)");
    }

    #region p2p

    public void HandleSessionRequest(SteamId senderId)
    {
        if (Connection != null && senderId == Connection.RemoteId)
        {
            SteamNetworking.AcceptP2PSessionWithUser(senderId);
            Log.Info($"[CLIENT] Accepted P2P session request from host {senderId}");
        }
    }

    public void HandleSessionFailed(SteamId senderId, P2PSessionError error)
    {
        if (Connection != null && senderId == Connection.RemoteId)
        {
            Disconnect($"P2P_{error}");
        }
    }

    private unsafe void Receive()
    {
        if (Connection == null) return;

        // Control channel (WELCOME / BYE)
        while (SteamNetworking.IsP2PPacketAvailable(out uint ctrlSize, P2PConnection.CTRL_CHANNEL))
        {
            if (ctrlSize > MAX_CTRL_SIZE)
            {
                Log.Warning($"[CLIENT] Dropped oversized control packet ({ctrlSize} bytes)");
                uint discard = (uint)ctrlBuf.Length;
                if (!SteamNetworking.ReadP2PPacket(ctrlBuf, ref discard, ref remoteTmp, P2PConnection.CTRL_CHANNEL)) break;
                continue;
            }
            if (ctrlSize > ctrlBuf.Length) ctrlBuf = new byte[ctrlSize];
            if (!SteamNetworking.ReadP2PPacket(ctrlBuf, ref ctrlSize, ref remoteTmp, P2PConnection.CTRL_CHANNEL)) break;
            if (Connection == null || remoteTmp != Connection.RemoteId || ctrlSize < 1) continue;

            byte code = ctrlBuf[0];
            if (code == P2PConnection.CTRL_WELCOME)
            {
                if (!Connected)
                {
                    Connected = true;
                    Log.Info($"[CLIENT] Connected to host {remoteTmp} via P2P");
                }
            }
            else if (code == P2PConnection.CTRL_BYE)
            {
                Disconnect("HostClosed");
                return;
            }
        }

        if (Connection == null) return;

        // Data channels: reliable (0) and unreliable fast state (2)
        ReadDataChannel(P2PConnection.DATA_CHANNEL);
        ReadDataChannel(P2PConnection.FAST_CHANNEL);
    }

    private unsafe void ReadDataChannel(int channel)
    {
        if (Connection == null) return;
        while (SteamNetworking.IsP2PPacketAvailable(out uint msgSize, channel))
        {
            if (msgSize > MAX_MSG_SIZE)
            {
                Log.Warning($"[CLIENT] Dropped oversized P2P packet ({msgSize} bytes) on channel {channel}");
                uint discard = (uint)recvBuf.Length;
                if (!SteamNetworking.ReadP2PPacket(recvBuf, ref discard, ref remoteTmp, channel)) break;
                continue;
            }
            if (msgSize > recvBuf.Length) recvBuf = new byte[msgSize];
            if (!SteamNetworking.ReadP2PPacket(recvBuf, ref msgSize, ref remoteTmp, channel)) break;
            if (Connection == null || remoteTmp != Connection.RemoteId) continue;

            if (!Connected)
            {
                Connected = true;
                Log.Info($"[CLIENT] Connected to host {remoteTmp} via P2P (implicit data)");
            }

            fixed (byte* ptr = recvBuf)
            {
                Handle(Connection, Connection.RemoteId.AccountId, (Ptr)ptr, (int)msgSize);
            }
        }
    }

    private void Disconnect(string reason)
    {
        Log.Warning($"[CLIENT] Disconnected ({reason})");
        Close();
        Networking.Loading = false;

        if (LobbyController.Online && !LobbyController.IsOwner)
        {
            Log.Info($"[CLIENT] Leaving lobby after P2P disconnect ({reason})");
            LobbyController.LeaveLobby(false);
        }
    }

    #endregion
}
