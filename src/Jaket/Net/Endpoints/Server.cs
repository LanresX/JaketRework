namespace Jaket.Net.Endpoints;

using Steamworks;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

using Jaket.Content;
using Jaket.IO;
using Jaket.Net.Admin;
using Jaket.Net.Types;
using Jaket.Sprays;
using Jaket.UI.Elements;
using Jaket.World;

/// <summary> Endpoint of a server connection that processes SteamNetworking P2P sessions and client data. </summary>
public class Server : Endpoint
{
    static Pools ents => Networking.Entities;

    /// <summary> Active client connections keyed by Steam AccountId. </summary>
    public Dictionary<uint, P2PConnection> Clients { get; } = new();
    /// <summary> Whether the server is currently accepting P2P clients. </summary>
    public bool IsOpen { get; private set; }

    private const int MAX_CTRL_SIZE = 1024;
    private const int MAX_MSG_SIZE = 512 * 1024;
    private const float LEVEL_RESEND_COOLDOWN = 2f;

    private byte[] recvBuf = new byte[65536];
    private byte[] ctrlBuf = new byte[16];
    private readonly Dictionary<uint, float> lastLevelSent = new();

    private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

    public override void Create()
    {
        Listen(PacketType.Snapshot, (con, sender, r, s) =>
        {
            var id = r.Id();
            var type = r.EntityType();

            if ((id == sender) != (type == EntityType.Player)) return;

            if (ents.TryGetValue(id, out var entity))
            {
                if (entity == null || entity is LocalPlayer) return;
                if (entity.Type != type) return;
                if (entity is RemotePlayer && id != sender) return;

                if (entity is OwnableEntity oe && oe.Owner != sender)
                {
                    if (oe.Locked || r.Remaining < 4) return;
                    if (new Reader(r.Memory + r.Position, r.Remaining).Id() != sender) return;
                }

                entity.Read(r);
            }
            else
            {
                entity = Entities.Supply(id, type);
                if (entity == null) return;

                entity.Read(r);
                entity.Create();
                entity.Push();

                Administration.Find(sender)?.Handle(entity);
            }
        });

        Listen(PacketType.Hitscan, (con, sender, r, s) =>
        {
            var type = r.EntityType();
            if (!type.IsHitscan()) return;

            var start = r.Vector();
            var end = r.Vector();
            var alt = r.Bool();
            var param = r.Byte();
            if (!IsFinite(start) || !IsFinite(end)) return;

            Administration.Find(sender)?.Handle(type);
            if (Administration.Banned.Contains(sender) || !con.Active) return;

            Entities.Hitscans.Make(type, start, end, alt, param);
            Redirect(r, s, con);
        });

        Listen(PacketType.Damage, (con, sender, r, s) =>
        {
            uint targetId = r.Id();
            if (r.Remaining < 4) return;
            float damage = new Reader(r.Memory + r.Position, r.Remaining).Float();
            if (!IsFinite(damage) || damage < 0f || damage > 10000f) return;

            if (ents.TryGetValue(targetId, out var e) && e != null)
            {
                e.Damage(r);
                Redirect(r, s, con);
            }
        });

        Listen(PacketType.Death, (con, sender, r, s) =>
        {
            if (s < 5) return;
            if (ents.TryGetValue(r.Id(), out var e) && e != null && e is not LocalPlayer && e is not RemotePlayer)
            {
                e.Killed(r, s - 5);
                Redirect(r, s, con);
            }
        });

        Listen(PacketType.Style, (con, sender, r, s) =>
        {
            if (ents[sender] is not RemotePlayer p || p.Doll == null) return;
            if (s < 14 || r.Remaining < 13) return;
            if (r.Id() != sender)
            {
                Administration.Ban(sender);
                Log.Warning($"[ADMIN] {sender} was blocked: falsification of identifier");
                return;
            }

            int hat = r.Int();
            int jacket = r.Int();
            bool custom = r.Bool();
            int count = Shop.Entries?.Length ?? 0;
            if (hat < 0 || hat >= count || jacket < 0 || jacket >= count) return;
            if (custom && r.Remaining < 12) return;

            p.Doll.ReadSuit(new Reader(r.Memory + 5, s - 5));
            Redirect(r, s, con);
        });

        Listen(PacketType.Punch, (con, sender, r, s) =>
        {
            if (ents[sender] is RemotePlayer p && Redirect(ref r, s, con, sender)) p.Punch(r);
        });

        Listen(PacketType.Point, (con, sender, r, s) =>
        {
            if (ents[sender] is RemotePlayer p && Redirect(ref r, s, con, sender))
            {
                if (p.Point) p.Point.Lifetime = 5.5f;
                p.Point = Point.Spawn(r.Vector(), r.Vector(), p.Team, p);
            }
        });

        Listen(PacketType.Spray, (con, sender, r, s) =>
        {
            if (ents[sender] is RemotePlayer p && Redirect(ref r, s, con, sender))
            {
                if (p.Spray) p.Spray.Lifetime = 58f;
                p.Spray = Spray.Spawn(r.Vector(), r.Vector(), p.Team, p);
            }
        });

        Listen(PacketType.ImageHeader, (con, sender, r, s) =>
        {
            if (s < 9 || r.Remaining < 8) return;
            if (r.Id() != sender)
            {
                Administration.Ban(sender);
                Log.Warning($"[ADMIN] {sender} was blocked: falsification of identifier");
                return;
            }

            int bytesCount = r.Int();
            if (bytesCount <= 0) return;
            if (bytesCount > SprayImage.MAX_IMAGE_SIZE)
            {
                Administration.Ban(sender);
                Log.Warning($"[ADMIN] {sender} was blocked: enormous spray");
                return;
            }

            SprayDistributor.Download(sender, bytesCount);
            Redirect(r, s, con);
        });

        Listen(PacketType.ImageChunk, (con, sender, r, s) =>
        {
            if (Redirect(ref r, s, con, sender)) SprayDistributor.ProcessDownload(sender, s - 5, r);
        });

        Listen(PacketType.WorldAction, (con, sender, r, s) =>
        {
            byte action = r.Byte();
            float x = r.Float();
            float y = r.Float();
            if (!IsFinite(x) || !IsFinite(y)) return;

            World.Perform(action, new(x, y));
            Redirect(r, s, con);
        });

        Listen(PacketType.CyberAction, (con, sender, r, s) =>
        {
            CyberGrind.ReadServer(con, sender, r);
        });

        Listen(PacketType.EnemySync, (con, sender, r, s) =>
        {
            EnemySync.ReadClientDamage(sender, r);
        });

        Listen(PacketType.SpawnerSync, (con, sender, r, s) =>
        {
            SpawnerSync.ReadServer(con, sender, r);
        });

        Listen(PacketType.DoorSync, (con, sender, r, s) =>
        {
            DoorSync.Read(r, con, true);
        });

        Listen(PacketType.AltarSync, (con, sender, r, s) =>
        {
            AltarSync.Read(r, con, true);
        });

        /*
        Listen(PacketType.Vote, (con, sender, r, s) =>
        {
            var owner = r.Id();

            // prevent an attempt to vote on behalf of another
            if (sender != owner)
            {
                Administration.Ban(sender);
                Log.Warning($"[Server] {sender} was blocked due to an attempt to vote on behalf of another");
            }
            else
            {
                Votes.UpdateVote(owner, r.Byte());
                Redirect(r, s, con);
            }
        });
        */
    }

    public override void Update()
    {
        if (!IsOpen || !SteamClient.IsValid) return;

        Stats.MeasureTime(ref Stats.ReadMs, Receive);
        Stats.MeasureTime(ref Stats.WriteMs, () =>
        {
            if (Networking.Loading) return;
            ents.ServerPool(pool = ++pool % 4, e => Networking.SendUnreliable(PacketType.Snapshot, e.BufferSize, w =>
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
        if (!IsOpen) return;
        IsOpen = false;

        var list = new List<P2PConnection>(Clients.Values);
        Clients.Clear();
        lastLevelSent.Clear();
        foreach (var con in list) con.Close(true);

        Log.Info("[SERVER] P2P host closed");
    }

    public void Open()
    {
        if (IsOpen) Close();
        SteamNetworking.AllowP2PPacketRelay(true);
        IsOpen = true;
        Log.Info("[SERVER] P2P host opened (SteamNetworking relay enabled, no SDR certs)");
    }

    #region p2p

    public void HandleSessionRequest(SteamId senderId)
    {
        if (!IsOpen) return;

        var accId = senderId.AccountId;
        if (Administration.Banned.Contains(accId))
        {
            Log.Warning($"[SERVER] P2P session rejected: {accId} is banned");
            return;
        }
        if (!LobbyController.Contains(accId))
        {
            Log.Warning($"[SERVER] P2P session rejected: {accId} is not in lobby");
            return;
        }

        SteamNetworking.AcceptP2PSessionWithUser(senderId);
        Log.Info($"[SERVER] Accepted P2P session request from {senderId} ({accId})");
    }

    public void HandleSessionFailed(SteamId senderId, P2PSessionError error)
    {
        var accId = senderId.AccountId;
        Log.Warning($"[SERVER] P2P session failed with {senderId} ({accId}): {error}");
        if (Clients.TryGetValue(accId, out var con))
        {
            con.Close(false);
        }
    }

    private unsafe void Receive()
    {
        // Control channel (HELLO / BYE)
        while (SteamNetworking.IsP2PPacketAvailable(out uint ctrlSize, P2PConnection.CTRL_CHANNEL))
        {
            if (ctrlSize > MAX_CTRL_SIZE)
            {
                Log.Warning($"[SERVER] Dropped oversized control packet ({ctrlSize} bytes)");
                uint discard = (uint)ctrlBuf.Length;
                if (!SteamNetworking.ReadP2PPacket(ctrlBuf, ref discard, ref remoteTmp, P2PConnection.CTRL_CHANNEL)) break;
                continue;
            }
            if (ctrlSize > ctrlBuf.Length) ctrlBuf = new byte[ctrlSize];
            if (!SteamNetworking.ReadP2PPacket(ctrlBuf, ref ctrlSize, ref remoteTmp, P2PConnection.CTRL_CHANNEL)) break;

            var senderId = remoteTmp;
            var accId = senderId.AccountId;
            if (ctrlSize < 1) continue;

            byte code = ctrlBuf[0];
            if (code == P2PConnection.CTRL_HELLO)
            {
                AcceptHello(senderId, accId);
            }
            else if (code == P2PConnection.CTRL_BYE)
            {
                if (Clients.TryGetValue(accId, out var con) && con.RemoteId == senderId)
                {
                    Log.Info($"[SERVER] {accId} sent BYE");
                    con.Close(false);
                }
            }
        }

        // Data channels: reliable (0) and unreliable fast state (2)
        ReadDataChannel(P2PConnection.DATA_CHANNEL);
        ReadDataChannel(P2PConnection.FAST_CHANNEL);
    }

    private unsafe void ReadDataChannel(int channel)
    {
        while (SteamNetworking.IsP2PPacketAvailable(out uint msgSize, channel))
        {
            if (msgSize > MAX_MSG_SIZE)
            {
                Log.Warning($"[SERVER] Dropped oversized P2P packet ({msgSize} bytes) on channel {channel}");
                uint discard = (uint)recvBuf.Length;
                if (!SteamNetworking.ReadP2PPacket(recvBuf, ref discard, ref remoteTmp, channel)) break;
                continue;
            }
            if (msgSize > recvBuf.Length) recvBuf = new byte[msgSize];
            if (!SteamNetworking.ReadP2PPacket(recvBuf, ref msgSize, ref remoteTmp, channel)) break;

            var accId = remoteTmp.AccountId;
            if (Administration.Banned.Contains(accId)) continue;
            if (!Clients.TryGetValue(accId, out var con) || !con.Active || con.RemoteId != remoteTmp) continue;

            var subject = Administration.Find(accId);
            if (subject != null)
            {
                subject.Handle();
                if (Administration.Banned.Contains(accId) || !con.Active) continue;
            }

            fixed (byte* ptr = recvBuf)
            {
                Handle(con, accId, (Ptr)ptr, (int)msgSize);
            }
        }
    }

    private SteamId remoteTmp;

    private void AcceptHello(SteamId senderId, uint accId)
    {
        if (Administration.Banned.Contains(accId))
        {
            Log.Warning($"[SERVER] HELLO rejected: {accId} is banned");
            P2PConnection.SendControl(senderId, P2PConnection.CTRL_BYE);
            return;
        }
        if (!LobbyController.Contains(accId))
        {
            Log.Warning($"[SERVER] HELLO rejected: {accId} is not in lobby");
            P2PConnection.SendControl(senderId, P2PConnection.CTRL_BYE);
            return;
        }

        if (Clients.TryGetValue(accId, out var con))
        {
            if (con.RemoteId != senderId)
            {
                Log.Warning($"[SERVER] HELLO rejected: {accId} SteamId mismatch ({senderId} != {con.RemoteId})");
                P2PConnection.SendControl(senderId, P2PConnection.CTRL_BYE);
                return;
            }
        }
        else
        {
            SteamNetworking.AcceptP2PSessionWithUser(senderId);
            con = new P2PConnection(senderId, OnClientClosed);
            Clients[accId] = con;
            Log.Info($"[SERVER] {accId} ({senderId}) connected via P2P");
        }

        P2PConnection.SendControl(senderId, P2PConnection.CTRL_WELCOME);

        float now = Time.realtimeSinceStartup;
        if (!lastLevelSent.TryGetValue(accId, out float sentAt) || now - sentAt >= LEVEL_RESEND_COOLDOWN)
        {
            lastLevelSent[accId] = now;
            Networking.Send(PacketType.Level, World.BufferSize, World.WriteData, (data, size) => Networking.Send(con, data, size));
        }
    }

    private void OnClientClosed(P2PConnection con)
    {
        Clients.Remove(con.UserData);
        lastLevelSent.Remove(con.UserData);
        Log.Info($"[SERVER] {con.UserData} disconnected");
        if (ents.TryGetValue(con.UserData, out var e) && e is RemotePlayer p) p.Kill();
    }

    #endregion
}
