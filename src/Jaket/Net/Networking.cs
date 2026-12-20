namespace Jaket.Net;

using Steamworks;
using Steamworks.Data;
using System.Collections.Generic;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.IO;
using Jaket.Net.Admin;
using Jaket.Net.Endpoints;
using Jaket.Net.Types;
using Jaket.Sam;
using Jaket.UI;
using Jaket.UI.Dialogs;
using Jaket.World;

/// <summary> Class responsible for updating endpoints, transmitting packets and managing entities. </summary>
public static class Networking
{
    /// <summary> Number of snapshots to be sent per second. </summary>
    public const int TICKS_PER_SECOND = 15;
    /// <summary> Number of subticks in a tick, i.e. each tick is divided into equal gaps in which snapshots of equal number of entities are sent. </summary>
    public const int SUBTICKS_PER_TICK = 4;

    /// <summary> Server endpoint, updated by the owner of the lobby. </summary>
    public static Server Server = new();
    /// <summary> Client endpoint, updated by the members of the lobby. </summary>
    public static Client Client = new();

    /// <summary> Backbone of the entire network of entities. </summary>
    public static Pools Entities = new();
    /// <summary> Singleton of the local player. </summary>
    public static LocalPlayer LocalPlayer = new();

    /// <summary> Whether any scene is loading at the moment. </summary>
    public static bool Loading;
    /// <summary> Whether multiplayer was used in the current level. </summary>
    public static bool WasMultiplayerUsed;

    private const float DEATH_MSG_COOLDOWN = 2f;
    private static readonly Dictionary<uint, float> lastDeathMsg = new();

    /// <summary> Returns the list of all entities. </summary>
    public static Entity[] Dump
    {
        get
        {
            var list = new Entity[Entities.Count()];
            int i = 0;
            Entities.Each(e => list[i++] = e);
            return list;
        }
    }

    /// <summary> Returns the list of all connections. </summary>
    public static IEnumerable<P2PConnection> Connections
    {
        get
        {
            if (Server.IsOpen)
            {
                var snapshot = new List<P2PConnection>(Server.Clients.Values);
                foreach (var con in snapshot) yield return con;
            }
            if (Client.Connection != null) yield return Client.Connection;
        }
    }

    #region general

    /// <summary> Subscribes to several events for proper work. </summary>
    public static void Load()
    {
        Server.Create();
        Client.Create();

        SteamNetworking.AllowP2PPacketRelay(true);
        SteamNetworking.OnP2PSessionRequest = senderId =>
        {
            if (LobbyController.IsOwner) Server.HandleSessionRequest(senderId);
            else Client.HandleSessionRequest(senderId);
        };
        SteamNetworking.OnP2PConnectionFailed = (senderId, error) =>
        {
            if (LobbyController.IsOwner) Server.HandleSessionFailed(senderId, error);
            else Client.HandleSessionFailed(senderId, error);
        };

        Events.EveryTick += Update;
        Events.EveryDozen += Optimize;

        Events.OnLoad        += () => WasMultiplayerUsed  = LobbyController.Online;
        Events.OnLobbyAction += () => WasMultiplayerUsed |= LobbyController.Online;

        Events.OnLoadingStart += () =>
        {
            if (LobbyController.Online) SceneHelper.SetLoadingSubtext(Random.value < .042f ? "I love you" : "/// MULTIPLAYER VIA JAKET ///");
            Loading = true;
        };
        Events.OnLoad += () =>
        {
            Clear();
            Loading = false;
        };

        Events.OnLobbyInvite += LobbyController.JoinLobby;

        Events.OnLobbyEnter += () =>
        {
            if (!LobbyController.Lobby.HasValue)
            {
                Log.Warning("[NET] OnLobbyEnter fired with null Lobby");
                return;
            }

            var lobby = LobbyController.Lobby.Value;
            if (LobbyController.IsOwner)
            {
                Log.Info($"[NET] Opening host server for lobby {lobby.Id}");
                // open the server so people can join
                Server.Open();
                // clear the pools so people join clean server
                Clear();
            }
            else
            {
                var ownerId = lobby.Owner.Id;
                if (ownerId.Value == 0)
                {
                    Log.Warning($"[NET] Cannot connect to lobby {lobby.Id}: owner SteamId is 0");
                    return;
                }
                Log.Info($"[NET] Connecting client to host {ownerId} (lobby {lobby.Id})");
                // establish a connection with the owner of the lobby
                Client.Connect(ownerId);
                // prevent objects from loading before the scene is loaded
                Loading = true;
            }
        };

        Events.OnMemberJoin += member =>
        {
            if (!Administration.Banned.Contains(member.GetAccId())) Bundle.Msg("player.joined", member.Name);
        };

        Events.OnMemberLeave += member =>
        {
            if (!Administration.Banned.Contains(member.GetAccId())) Bundle.Msg("player.left", member.Name);
        };

        Events.OnMemberLeave += member =>
        {
            if (LobbyController.IsOwner)
            {
                Connections.Each(c => c.UserData == member.GetAccId(), c => c.Close());
                Entities.Alive<OwnableEntity>(e => e.Owner == member.GetAccId(), e => e.TakeOwnage());
            }
        };

        SteamMatchmaking.OnChatMessage += (lobby, member, msg) =>
        {
            if (string.IsNullOrEmpty(msg)) return;
            uint memberAccId = member.GetAccId();
            if (Administration.Banned.Contains(memberAccId)) return;

            string name = (member.Name ?? "Unknown").Replace("[", "\\[");

            if (msg == "#/d")
            {
                if (Scene == "Main Menu") return;

                float now = Time.realtimeSinceStartup;
                if (lastDeathMsg.TryGetValue(memberAccId, out float last) && now - last < DEATH_MSG_COOLDOWN) return;
                lastDeathMsg[memberAccId] = now;

                Bundle.Msg("player.died", name);

                if (StyleHUD.Instance && StyleCalculator.Instance)
                    StyleHUD.Instance.AddPoints(Mathf.RoundToInt(420f * StyleCalculator.Instance.airTime), Bundle.Parse("[green]FRATRICIDE"));

                Gameflow.OnDeath(member);

                if (LobbyConfig.HealBosses) Entities.Alive<Enemy>(e => e.IsBoss, e => e.Heal());
            }

            else if (msg.StartsWith("#/s") && uint.TryParse(msg[3..], out uint sid) && lobby.Owner.Id == member.Id)
                Gameflow.OnStart(sid);

            else if (msg.StartsWith("#/w") && byte.TryParse(msg[3..], out byte wid) && lobby.Owner.Id == member.Id)
                Gameflow.OnVictory(wid);

            else if (msg.StartsWith("#/b") && uint.TryParse(msg[3..], out uint bid) && lobby.Owner.Id == member.Id)
                Bundle.Msg("player.banned", Name(bid));

            else if (msg.StartsWith("#/r") && byte.TryParse(msg[3..], out byte rps) && rps <= 2)
                Bundle.Msg("emote.roll", name, $"#emote.{rps}");

            else if (msg.StartsWith("#/t"))
            {
                msg = msg[3..];
                if (msg.Length > Chat.MAX_LENGTH) msg = msg[..Chat.MAX_LENGTH];

                if (member.IsMe)
                    SamAPI.TryPlay(msg, LocalPlayer.Voice);

                else if (Entities.TryGetValue(memberAccId, out var e) && e is RemotePlayer p)
                    SamAPI.TryPlay(msg, p.Voice);

                UI.Chat.Receive(msg, GetColor(member), name, Chat.TTS_TAG);
            }
            else
            {
                if (msg.Length > Chat.MAX_LENGTH) msg = msg[..Chat.MAX_LENGTH];
                UI.Chat.Receive(msg, GetColor(member), name);
            }
        };
    }

    /// <summary> Updates network logic, i.e. receives incoming data and flushes outcoming one. </summary>
    public static void Update()
    {
        if (LobbyController.Offline) return;
        if (LobbyController.IsOwner)
            Server.Update();
        else
            Client.Update();
    }

    /// <summary> Optimizes the pools by removing hidden entities, making the hashmap lighter. </summary>
    public static void Optimize()
    {
        if (LobbyController.Online) Entities.Each(e => Time.time - e.LastHidden >= 4f, e => Entities.Remove(e.Id));
    }

    /// <summary> Clears the pools, but pushes the local player back, as it must always be in. </summary>
    public static void Clear()
    {
        Entities.Player(p => p.Killed(default, -1));
        Entities.Clear();
        LocalPlayer.Push();
    }

    /// <summary> Closes all of the connections and clears the pools. </summary>
    public static void Close()
    {
        lastDeathMsg.Clear();
        Clear();
        Server.Close();
        Client.Close();
    }

    #endregion
    #region tools

    /// <summary> Sends the packet to the given connection and updates statistics. </summary>
    public static void Send(P2PConnection con, Ptr data, int size, bool reliable = true)
    {
        con?.SendMessage(data, size, reliable);
        Stats.SentBs += size;
    }

    /// <summary> Reserves memory for a reliable packet, writes the data there, redirects it, and frees the slot immediately. </summary>
    public static void Send(PacketType type, int bytesCount = 0, Cons<Writer> data = null, Cons<Ptr, int> packet = null)
    {
        int saved = Pointers.Offset;
        try
        {
            Writer w = new(Pointers.Reserve(bytesCount = data == null ? 1 : bytesCount + 1));

            w.Enum(type);
            data?.Invoke(w);

            packet ??= Redirect;
            packet(w.Memory, bytesCount);
        }
        finally
        {
            Pointers.Offset = saved;
        }
    }

    /// <summary> Sends a high-frequency state packet using UnreliableNoDelay to avoid head-of-line blocking on weak internet. </summary>
    public static void SendUnreliable(PacketType type, int bytesCount, Cons<Writer> data)
    {
        int saved = Pointers.Offset;
        try
        {
            Writer w = new(Pointers.Reserve(bytesCount + 1));

            w.Enum(type);
            data?.Invoke(w);

            Connections.Each(c => Send(c, w.Memory, bytesCount + 1, false));
        }
        finally
        {
            Pointers.Offset = saved;
        }
    }

    /// <summary> Forwards the packet to either all of the clients or host. </summary>
    public static void Redirect(Ptr data, int size) => Connections.Each(c => Send(c, data, size, true));

    /// <summary> Returns the team of the given member. </summary>
    public static Team GetTeam(Friend member) => member.IsMe
        ? LocalPlayer.Team
        : Entities.TryGetValue(member.GetAccId(), out var entity) && entity != null && entity is RemotePlayer player ? player.Team : Team.Yellow;

    /// <summary> Returns the color of the given member's team. </summary>
    public static string GetColor(Friend member) => ColorUtility.ToHtmlStringRGBA(GetTeam(member).Color());

    #endregion
}
