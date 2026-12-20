namespace Jaket.World;

using Steamworks;
using System.Collections;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.Net;
using Jaket.Net.Types;
using Jaket.UI;

using static Jaket.UI.Lib.Pal;

/// <summary> Class responsible for managing the flow of the game. </summary>
public class Gameflow
{
    static NewMovement nm => NewMovement.Instance;

    /// <summary> Actual gamemode controling the flow of the game. </summary>
    public static Gamemode Mode { get; private set; }
    /// <summary> Whether the extant round is in the active state. </summary>
    public static bool Active { get; private set; }

    /// <summary> Whether the slowmo gamemode modifier is enabled. </summary>
    public static bool Slowmo { get; private set; }
    /// <summary> Whether the hammer gamemode modifier is enabled. </summary>
    public static bool Hammer { get; private set; }

    /// <summary> Whether respawn is locked due to gamemode logic. </summary>
    public static bool LockRespawn => (Mode.HPs() || Mode.NoRestarts()) && (byte)Networking.LocalPlayer.Team < health.Length && health[(byte)Networking.LocalPlayer.Team] <= 0;

    /// <summary> Number of health points given to each active team. </summary>
    private static int startHPs = 6;
    /// <summary> Number of health points each team currently has. </summary>
    private static int[] health = new int[Teams.All.Length];
    /// <summary> Identifiers of weapons each team has been given. </summary>
    private static int[] weapon = new int[Teams.All.Length];
    /// <summary> Currently active round countdown coroutine. </summary>
    private static Coroutine countdownRoutine;

    #region general

    /// <summary> Subscribes to several events for proper work. </summary>
    public static void Load()
    {
        static void Sync()
        {
            if (LobbyConfig.Mode != Mode.ToString().ToLower())
            {
                Mode = Gamemodes.All.Find(m => m.ToString().ToLower() == LobbyConfig.Mode);
                Active = false;
                if (LobbyController.Online && LobbyController.IsOwner && Scene != "Main Menu") LoadScn(Scene);
            }

            if (LobbyController.Offline)
            {
                StopCountdown();
                UI.Spectator.Toggle();
                UI.Chat.DisplayText(null, false);
                Time.timeScale = 1f;
            }

            if (Hammer != LobbyConfig.Hammer) Loadouts.Set
            (
                (Hammer = LobbyConfig.Hammer) ? Loadouts.Make(true, l => l.altShotgun.greenVariant = VariantOption.ForceOn) : null
            );
            Slowmo = LobbyConfig.Slowmo;
        }
        Events.OnLobbyEnter += Sync;
        Events.OnLobbyAction += Sync;
        Events.OnLoad += Countdown;
        Events.EveryHalf += () =>
        {
            if (LobbyController.Offline || !Active) return;
            if (Mode.HPs()) UpdateHPs();
            if (Mode.WTO()) UpdateWTO();
        };
    }

    private static void StopCountdown()
    {
        if (countdownRoutine != null && Plugin.Instance)
            Plugin.Instance.StopCoroutine(countdownRoutine);
        countdownRoutine = null;
    }

    /// <summary> Counts a few seconds down before restarting the round. </summary>
    public static void Countdown()
    {
        StopCountdown();

        if (Mode == Gamemode.Campaign || Mode == Gamemode.BossRush || Mode == Gamemode.Hardcore)
        {
            Restart();
            return;
        }
        else Active = false;

        if (LobbyController.Offline || Scene == "Main Menu" || !Plugin.Instance) return;

        static IEnumerator RunCountdown(int seconds)
        {
            while (seconds > 0)
            {
                if (LobbyController.Offline || Scene == "Main Menu")
                {
                    countdownRoutine = null;
                    yield break;
                }
                Bundle.Ext("game.countdown", $"{seconds--}");
                yield return new WaitForSeconds(1);
            }
            countdownRoutine = null;
            if (LobbyController.Online && Scene != "Main Menu") Restart();
        }
        countdownRoutine = Plugin.Instance.StartCoroutine(RunCountdown(8));
    }

    /// <summary> Restarts the round, doesn't do anything in campaign. </summary>
    public static void Restart()
    {
        if (Mode.PvP()) LobbyConfig.PvPAllowed = true;
        if (Mode.HPs() || Mode.NoRestarts())
        {
            startHPs = Mode.HPs() ? 6 : 1;

            health.Clear();
            Teams.All.Each
            (
                t => Networking.LocalPlayer.Team == t || Networking.Entities.Count(e => !e.Hidden && e is RemotePlayer p && p.Team == t) > 0,
                t => { if ((byte)t < health.Length) health[(byte)t] = startHPs; }
            );
            if (health.Count(h => h != 0) <= 1)
            {
                Bundle.Ext("game.lone-team");
                return;
            }
        }
        if (Mode.WTO() && LobbyController.IsOwner)
        {
            int data = 0;
            Teams.All.Each(t => data |= Random.Range(0, 24) << (byte)t * 5);
            LobbyController.Lobby?.SendChatString("#/s" + data);
        }

        UI.Spectator.Toggle();
        UI.Chat.DisplayText(null, false);
        Active = true;
    }

    /// <summary> Handles gamemode specific actions on round start. </summary>
    public static void OnStart(uint data)
    {
        if (Mode.WTO())
        {
            Teams.All.Each(t => { if ((byte)t < weapon.Length) weapon[(byte)t] = (int)data >> (byte)t * 5 & 0x1F; });

            byte teamIdx = (byte)Networking.LocalPlayer.Team;
            if (teamIdx < weapon.Length) Loadouts.Set(Loadouts.Make(false, (byte)weapon[teamIdx]));

            if (nm) nm.GetHealth(100, true);
        }
    }

    /// <summary> Handles gamemode specific actions on player death. </summary>
    public static void OnDeath(Friend member)
    {
        if (Mode.HPs() || Mode.NoRestarts())
        {
            if (member.IsMe)
            {
                byte teamIdx = (byte)Networking.LocalPlayer.Team;
                if (teamIdx < health.Length && health[teamIdx] > 0) health[teamIdx]--;
            }
            else if (Networking.Entities[member.GetAccId()] is RemotePlayer rp)
            {
                byte teamIdx = (byte)rp.Team;
                if (teamIdx < health.Length && health[teamIdx] > 0) health[teamIdx]--;
            }
        }
        if (Mode.HealOnKill() && nm)
        {
            int fraction = Mathf.Max(1, (LobbyController.Lobby?.MemberCount ?? 2) - 1);
            nm.ForceAddAntiHP(-100 / fraction);
            nm.GetHealth(100 / fraction, true);
        }
        if (Mode.WTO())
        {
            var team = Networking.GetTeam(member);
            bool localAlive = nm && nm.hp > 0 && team == Networking.LocalPlayer.Team;
            bool dead = !localAlive && Networking.Entities.Count(e => !e.Hidden && e is RemotePlayer p && p.Team == team && p.Health > 0) == 0;
            byte teamIdx = (byte)team;
            if (dead && teamIdx < weapon.Length) Loadouts.Set(Loadouts.Merge
            (
                GunSetter.Instance?.forcedLoadout,
                Loadouts.Make(false, (byte)weapon[teamIdx])
            ));
        }
        // update the info label
        UI.Spectator.Toggle();
    }

    /// <summary> Handles gamemode specific actions on team victory. </summary>
    public static void OnVictory(byte winner)
    {
        Bundle.Hud("game.win", false, $"#team.No{winner}", ColorUtility.ToHtmlStringRGBA(((Team)winner).Color()));
        Countdown();
    }

    #endregion
    #region specific

    private static void UpdateHPs()
    {
        int[] alive = new int[8];
        Networking.Entities.Player(p => p.Health > 0, p => { if ((byte)p.Team < alive.Length) alive[(byte)p.Team]++; });
        if (nm && nm.hp > 0 && (byte)Networking.LocalPlayer.Team < alive.Length)
            alive[(byte)Networking.LocalPlayer.Team]++;

        UI.Chat.DisplayText(string.Join("  ", Teams.All.Cast(t => (byte)t < health.Length && (byte)t < alive.Length && (health[(byte)t] > 0 || alive[(byte)t] > 0), t =>
        {
            var common = ColorUtility.ToHtmlStringRGBA(       t.Color() );
            var dimmed = ColorUtility.ToHtmlStringRGBA(Darker(t.Color()));
            var display = new string[startHPs];

            for (int i = 0; i < startHPs; i++) display[i]
                = i < health[(byte)t]
                ? $"[#{common}]:heart:[]"
                : i < alive [(byte)t]
                ? $"[#{dimmed}]:heart:[]"
                : " ";

            return string.Join("[8] []", display);
        })));

        if (LobbyController.IsOwner && health.Count(h => h > 0) <= 1 && alive.Count(a => a > 0) <= 1 && alive.Any(a => a > 0))
        {
            var winner = Teams.All.Find(t => (byte)t < alive.Length && alive[(byte)t] > 0, () => Team.None);
            if (winner != Team.None) LobbyController.Lobby?.SendChatString("#/w" + (byte)winner);
        }
    }

    private static void UpdateWTO()
    {
        if (!LobbyController.IsOwner) return;

        var winner = Team.None;
        var single = true;

        if (nm && nm.hp > 0)
            winner = Networking.LocalPlayer.Team;

        Networking.Entities.Player(p => p.Health > 0, p =>
        {
            if (winner == Team.None) winner = p.Team;
            if (winner != p.Team   ) single = false ;
        });
        if (single && winner != Team.None) LobbyController.Lobby?.SendChatString("#/w" + (byte)winner);
    }

    #endregion
}
