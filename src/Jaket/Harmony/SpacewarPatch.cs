namespace Jaket.Harmony;

using HarmonyLib;
using Steamworks;
using System;
using UnityEngine;

/// <summary> Redirects Steamworks initialization from ULTRAKILL to Spacewar (AppID 480) for multiplayer connectivity. </summary>
public static class SpacewarPatch
{
    /// <summary> Steam AppID for Spacewar. </summary>
    public const uint SPACEWAR_APP_ID = 480u;

    private static Harmony instance;
    private static bool applied;
    private static bool relayInitialized;
    private static bool launchArgHandled;

    /// <summary> Applies early Harmony patches before SteamController initializes Steamworks. </summary>
    public static void Apply()
    {
        if (applied) return;
        applied = true;

        try
        {
            SetEnvironmentAppId();

            instance = new("xzxADIxzx.Jaket.Spacewar");
            instance.CreateClassProcessor(typeof(SpacewarPatch), true).Patch();

            SafeInfo($"[STEAM] Spacewar patch applied (target AppID {SPACEWAR_APP_ID})");

            // If Steam was somehow initialized before BepInEx awoke, switch it to Spacewar immediately.
            if (SteamClient.IsValid && SteamClient.AppId.Value != SPACEWAR_APP_ID)
                EnsureInitialized();
        }
        catch (Exception ex)
        {
            SafeError("[STEAM] Failed to apply Spacewar patch", ex);
        }
    }

    /// <summary> Ensures SteamClient is initialized under Spacewar (AppID 480) and SDR relay access is requested. </summary>
    public static void EnsureInitialized()
    {
        try
        {
            SetEnvironmentAppId();

            if (SteamClient.IsValid)
            {
                if (SteamClient.AppId.Value != SPACEWAR_APP_ID)
                {
                    SafeInfo($"[STEAM] Reinitializing SteamClient from AppID {SteamClient.AppId.Value} to {SPACEWAR_APP_ID} (Spacewar)");
                    SteamClient.Shutdown();
                    relayInitialized = false;
                    SteamClient.Init(SPACEWAR_APP_ID, true);
                }
            }
            else
            {
                SafeInfo($"[STEAM] Initializing SteamClient with Spacewar AppID {SPACEWAR_APP_ID}");
                relayInitialized = false;
                SteamClient.Init(SPACEWAR_APP_ID, true);
            }

            if (SteamClient.IsValid)
            {
                InitRelay();
                SafeInfo($"[STEAM] SteamClient active on AppID {SteamClient.AppId.Value} (SteamId: {SteamClient.SteamId})");
            }
        }
        catch (Exception ex)
        {
            SafeError($"[STEAM] Failed to initialize Spacewar (AppID {SPACEWAR_APP_ID}). Make sure Steam is running.", ex);
        }
    }

    /// <summary> Requests Steam Datagram Relay access once per SteamClient session. </summary>
    public static void InitRelay()
    {
        if (relayInitialized || !SteamClient.IsValid) return;

        try
        {
            // Enable legacy SteamNetworking P2P relay (bypasses SDR CA certs / network_config fetch failures on Spacewar).
            SteamNetworking.AllowP2PPacketRelay(true);
            relayInitialized = true;
            SafeInfo("[STEAM] Enabled SteamNetworking P2P relay for Spacewar");
        }
        catch (Exception ex)
        {
            SafeError("[STEAM] Failed to initialize Steam Datagram Relay access", ex);
        }
    }

    /// <summary> Joins a lobby passed via Steam launch argument (+connect_lobby &lt;id&gt;). </summary>
    public static void HandleLaunchArgs()
    {
        if (launchArgHandled || !SteamClient.IsValid) return;
        launchArgHandled = true;

        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var lobbyId))
            {
                SafeInfo($"[STEAM] Joining lobby from launch arg +connect_lobby {lobbyId}");
                Jaket.Net.LobbyController.JoinLobby(new(lobbyId));
                break;
            }
        }
    }

    private static void SetEnvironmentAppId()
    {
        string appIdStr = SPACEWAR_APP_ID.ToString();
        Environment.SetEnvironmentVariable("SteamAppId", appIdStr);
        Environment.SetEnvironmentVariable("SteamGameId", appIdStr);
    }

    [HarmonyPatch(typeof(SteamController), "Awake")]
    [HarmonyPrefix]
    private static void OverrideControllerAppId(ref uint ___appId)
    {
        if (___appId != SPACEWAR_APP_ID)
        {
            SafeInfo($"[STEAM] Overriding SteamController.appId {___appId} -> {SPACEWAR_APP_ID} (Spacewar)");
            ___appId = SPACEWAR_APP_ID;
        }
        SetEnvironmentAppId();
    }

    [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.Init))]
    [HarmonyPrefix]
    private static void OverrideClientInitAppId(ref uint appid)
    {
        if (appid != SPACEWAR_APP_ID)
        {
            SafeInfo($"[STEAM] Redirecting SteamClient.Init AppID {appid} -> {SPACEWAR_APP_ID} (Spacewar)");
            appid = SPACEWAR_APP_ID;
        }
        SetEnvironmentAppId();
    }

    [HarmonyPatch(typeof(SteamClient), nameof(SteamClient.Init))]
    [HarmonyPostfix]
    private static void AfterClientInit()
    {
        if (SteamClient.IsValid) InitRelay();
    }

    private static void SafeInfo(string msg)
    {
        if (Log.Logger != null) Log.Info(msg);
        else Debug.Log(msg);
    }

    private static void SafeError(string msg, Exception ex)
    {
        if (Log.Logger != null) Log.Error(msg, ex);
        else Debug.LogError($"{msg}\n{ex}");
    }
}
