namespace Jaket.Net;

using Steamworks;
using Steamworks.Data;
using UnityEngine;

using Jaket.Assets;

/// <summary> Class responsible for managing the lobby. </summary>
public static class LobbyController
{
    /// <summary> Matchmaking lobby that the player is connected to. </summary>
    public static Lobby? Lobby;
    public static bool Online => Lobby != null;
    public static bool Offline => Lobby == null;

    /// <summary> Identifier of the last lobby owner. </summary>
    public static uint LastOwner;
    /// <summary> Whether the player owns the lobby. </summary>
    public static bool IsOwner;

    /// <summary> Whether a lobby is being created at the moment. </summary>
    public static bool Creating;
    /// <summary> Whether a lobby join request is in flight. </summary>
    public static bool Joining;
    /// <summary> Whether lobbies are being fetched at the moment. </summary>
    public static bool Fetching;

    /// <summary> Subscribes to several events for proper work. </summary>
    public static void Load()
    {
        // log general information about the lobby
        Events.OnLobbyAction += () => Log.Debug($"[LOBY] Lobby name is {LobbyConfig.Name ?? "null"}, mode is {LobbyConfig.Mode ?? "null"}, level is {LobbyConfig.Level ?? "null"}");
        // and leave it if local player is banned
        Events.OnLobbyAction += () =>
        {
            if (Online && !IsOwner && LobbyConfig.Banned.Any(b => b == AccId.ToString()))
            {
                Bundle.Hud2NS("lobby.banned");

                LeaveLobby();
                Log.Info("[LOBY] Left the lobby as you are banned there");
            }
        };

        // log the owner after entering a lobby (Lobby and IsOwner are already set by OnEntered)
        Events.OnLobbyEnter += () => Log.Info($"[LOBY] Entered lobby {Lobby?.Id} owned by {LastOwner} (isOwner={IsOwner}, members={Lobby?.MemberCount ?? 0})");
        // and leave it if the owner has left
        Events.OnMemberLeave += m =>
        {
            if (Online && LastOwner != 0u && LastOwner == m.GetAccId())
            {
                LeaveLobby();
                Log.Info("[LOBY] Left the lobby as the owner did the same");
            }
        };

        // put the name of the loaded level into the config to display in the lobby browser
        Events.OnLoad += () => LobbyConfig.Level = Scene;
        // loading the main menu is equivalent to leaving the lobby
        Events.OnMainMenuLoad += () => LeaveLobby(false);
    }

    /// <summary> Whether there is a player with the given id among the members of the lobby. </summary>
    public static bool Contains(uint id) => Lobby?.Members.Any(m => m.GetAccId() == id) ?? false;

    /// <summary> Returns identifier of the member with the given index. </summary>
    public static uint MemberId(int index)
    {
        if (Lobby == null) return 0u;
        foreach (var member in Lobby.Value.Members) if (index-- <= 0) return member.GetAccId();
        return 0u;
    }

    #region control

    /// <summary> Synchronizes lobby state immediately when Steam confirms lobby entry, before OnLobbyEnter fires. </summary>
    public static void OnEntered(Lobby lobby)
    {
        Joining = false;
        Lobby = lobby;
        LastOwner = lobby.Owner.GetAccId();
        IsOwner = lobby.Owner.Id == SteamClient.SteamId;
    }

    /// <summary> Creates a new lobby and connects to it. </summary>
    public static void CreateLobby()
    {
        if (Creating || Online) return;
        if (!SteamClient.IsValid)
        {
            Log.Warning("[LOBY] Cannot create a lobby: SteamClient is not initialized (Spacewar AppID 480)");
            return;
        }
        Log.Info("[LOBY] Creating a lobby...");

        Creating = true;
        SteamMatchmaking.CreateLobbyAsync(8).ContinueWith(t =>
        {
            bool canceled = t.IsCanceled;
            bool faulted = t.IsFaulted;
            string error = faulted ? t.Exception?.GetBaseException().Message : null;
            Lobby? result = (!canceled && !faulted) ? t.Result : null;

            Events.Post(() =>
            {
                Creating = false;
                if (canceled || faulted || !result.HasValue)
                {
                    Log.Warning($"[LOBY] Failed to create a lobby{(canceled ? " (canceled)" : faulted ? $": {error}" : "")}");
                    return;
                }

                var created = result.Value;
                Lobby = created;
                LastOwner = created.Owner.GetAccId();
                IsOwner = true;

                created.SetJoinable(true);
                created.SetPrivate();
                LobbyConfig.Reset();

                Log.Info($"[LOBY] Successfully created lobby {created.Id}");
            });
        });
    }

    /// <summary> Leaves the lobby. If the player is the owner, then all other players will be thrown to the main menu. </summary>
    public static void LeaveLobby(bool loadMainMenu = true)
    {
        if (Offline) return;
        Log.Info("[LOBY] Leaving the lobby...");

        bool wasOwner = IsOwner;
        Lobby?.Leave();
        Lobby = null;
        IsOwner = false;
        Joining = false;
        LastOwner = 0u;

        Networking.Close();
        Events.OnLobbyAction.Fire();

        // load the main menu if the player is a client
        if (!wasOwner && loadMainMenu) LoadScn("Main Menu");
    }

    /// <summary> Opens the overlay with an invitation dialog. </summary>
    public static void InviteFriend()
    {
        if (SteamClient.IsValid && Lobby.HasValue)
            SteamFriends.OpenGameInviteOverlay(Lobby.Value.Id);
    }

    /// <summary> Connects the player to the given lobby. </summary>
    public static void JoinLobby(Lobby lobby)
    {
        if (!SteamClient.IsValid || Creating || Joining || Lobby?.Id == lobby.Id) return;
        Log.Info($"[LOBY] Joining lobby {lobby.Id} (owner {lobby.Owner.Id})...");

        // leave the previous lobby before joining the new one
        if (Online) LeaveLobby(false);

        Joining = true;

        lobby.Join().ContinueWith(t =>
        {
            bool canceled = t.IsCanceled;
            bool faulted = t.IsFaulted;
            string error = faulted ? t.Exception?.GetBaseException().Message : null;
            RoomEnter result = (!canceled && !faulted) ? t.Result : RoomEnter.Error;

            Events.Post(() =>
            {
                Joining = false;
                if (canceled || faulted)
                {
                    Log.Warning($"[LOBY] Failed to join lobby {lobby.Id}{(canceled ? " (canceled)" : $": {error}")}");
                    return;
                }

                if (result == RoomEnter.Success)
                {
                    OnEntered(lobby);
                    Log.Info($"[LOBY] JoinLobby succeeded for {lobby.Id} (owner={lobby.Owner.Id}, isOwner={IsOwner})");
                }
                else Log.Warning($"[LOBY] Couldn't join lobby {lobby.Id}, the result is {result}");
            });
        });
    }

    #endregion
    #region codes & browser

    /// <summary> Copies the lobby code to the clipboard. </summary>
    public static void CopyCode()
    {
        GUIUtility.systemCopyBuffer = Lobby?.Id.ToString() ?? "How?";
        Bundle.Hud("lobby.copied");
    }

    /// <summary> Joins by the lobby code from the clipboard. </summary>
    public static void JoinByCode()
    {
        if (ulong.TryParse(GUIUtility.systemCopyBuffer, out var code)) JoinLobby(new(code));
        else Bundle.Hud("lobby.failed");
    }

    /// <summary> Fetches the list of public lobbies. </summary>
    public static void FetchLobbies(Cons<Lobby[]> cons)
    {
        if (Fetching) return;
        if (!SteamClient.IsValid)
        {
            Log.Warning("[LOBY] Cannot fetch lobbies: SteamClient is not initialized (Spacewar AppID 480)");
            cons([]);
            return;
        }
        Log.Info("[LOBY] Fetching the list of public lobbies...");

        Fetching = true;
        SteamMatchmaking.LobbyList
            .FilterDistanceWorldwide()
            .WithKeyValue("client", "jaket")
            .WithMaxResults(50)
            .RequestAsync()
            .ContinueWith(t =>
            {
                bool canceled = t.IsCanceled;
                bool faulted = t.IsFaulted;
                _ = faulted ? t.Exception : null;
                var result = (canceled || faulted) ? [] : (t.Result ?? []);

                Events.Post(() =>
                {
                    Fetching = false;
                    cons?.Invoke(result);

                    Log.Info($"[LOBY] Fetched {result.Length} lobbies");
                });
            });
    }

    #endregion
}
