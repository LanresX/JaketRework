namespace Jaket.Patches;

using HarmonyLib;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.UI;

using Jaket.Input;
using Jaket.Net;
using Jaket.World;

[HarmonyPatch(typeof(EndlessGrid))]
public class CyberGrindPatch
{
    [HarmonyPostfix]
    [HarmonyPatch("Start")]
    static void AfterStart()
    {
        if (LobbyController.Offline || LobbyController.IsOwner) return;

        CyberGrind.TryApplyPendingPattern();
        if (!CyberGrind.PatternActive) CyberGrind.RequestSync();
    }

    [HarmonyPrefix]
    [HarmonyPatch("OnTriggerEnter")]
    static bool Enter() => LobbyController.Offline || LobbyController.IsOwner;

    [HarmonyPrefix]
    [HarmonyPatch("LoadPattern")]
    static bool Load(ref ArenaPattern pattern)
    {
        if (LobbyController.Offline) return true;

        if (LobbyController.IsOwner)
        {
            if (NewMovement.Instance && NewMovement.Instance.dead) Movement.CyberRespawn();
            CyberGrind.SyncPattern(pattern);
            return true;
        }

        // Clients only load patterns delivered by the host via CyberGrind.TryApplyPendingPattern.
        return CyberGrind.IsApplyingRemotePattern;
    }

    [HarmonyPrefix]
    [HarmonyPatch("SpawnOnGrid")]
    static bool BlockClientEnemySpawn(bool enemy, ref GameObject __result)
    {
        if (LobbyController.Online && !LobbyController.IsOwner && enemy)
        {
            __result = null;
            return false;
        }
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch("GetEnemies")]
    static bool BlockClientGetEnemies(EndlessGrid __instance, CyberGrindNavHelper ___nvmhlpr)
    {
        if (LobbyController.Online && !LobbyController.IsOwner)
        {
            // Keep NavMesh aligned with the synced arena geometry, while all enemies come from the host.
            if (__instance.nms) __instance.nms.BuildNavMesh();
            if (___nvmhlpr && __instance.cubes != null) ___nvmhlpr.GenerateLinks(__instance.cubes);
            return false;
        }
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch("WaveProgressCheck")]
    static bool BlockClientProgress() => LobbyController.Offline || LobbyController.IsOwner;

    [HarmonyPrefix]
    [HarmonyPatch("Update")]
    static void UpdatePrefix(EndlessGrid __instance, ref ActivateNextWave ___anw)
    {
        if (LobbyController.Offline || LobbyController.IsOwner) return;

        CyberGrind.TryApplyPendingPattern();

        __instance.currentWave = CyberGrind.CurrentWave;
        __instance.enemyAmount = int.MaxValue / 2;
        if (___anw) ___anw.deadEnemies = 0;
    }

    [HarmonyPostfix]
    [HarmonyPatch("Update")]
    static void UpdatePostfix(EndlessGrid __instance, Text ___waveNumberText, Text ___enemiesLeftText)
    {
        if (LobbyController.Offline) return;

        if (LobbyController.IsOwner)
        {
            CyberGrind.HostTick(__instance);
            return;
        }

        if (___waveNumberText) ___waveNumberText.text = CyberGrind.CurrentWave.ToString();
        if (___enemiesLeftText) ___enemiesLeftText.text = CyberGrind.CurrentEnemiesLeft.ToString();
    }
}

[HarmonyPatch(typeof(FinalCyberRank))]
public class CyberDeathPatch
{
    [HarmonyPrefix]
    [HarmonyPatch(nameof(FinalCyberRank.GameOver))]
    static bool GameOver() => LobbyController.Offline || CyberGrind.PlayersAlive() == 0;
}
