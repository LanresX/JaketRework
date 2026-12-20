namespace Jaket.Harmony;

using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

using Jaket.Content;
using Jaket.Net;

public static class GunsPatch
{
    [HarmonyPatch(typeof(GunControl), nameof(GunControl.SwitchWeapon))]
    [HarmonyPostfix]
    static void Switch() => Events.OnHandChange.Fire();

    [HarmonyPatch(typeof(GunControl), nameof(GunControl.ForceWeapon))]
    [HarmonyPostfix]
    static void Forced() => Events.OnHandChange.Fire();

    [HarmonyPatch(typeof(GunColorGetter), nameof(GunColorGetter.UpdateColor))]
    [HarmonyPrefix]
    static bool Colors(GunColorGetter __instance) => __instance.GetComponentInParent<Entity.Agent>() == null;

    [HarmonyPatch(typeof(WeaponIcon), nameof(WeaponIcon.UpdateIcon))]
    [HarmonyPrefix]
    static bool HudFix(WeaponIcon __instance) => __instance.GetComponentInParent<Entity.Agent>() == null;

    [HarmonyPatch(typeof(WeaponIcon), nameof(WeaponIcon.UpdateIcon))]
    [HarmonyPostfix]
    static void MatFix(WeaponIcon __instance, Renderer[] ___variationColoredRenderers)
    {
        if (__instance.GetComponentInParent<Entity.Agent>() == null) return;

        var cbs = ColorBlindSettings.Instance;
        if (!cbs || !__instance.weaponDescriptor || cbs.variationColors == null) return;

        int colorIdx = (int)__instance.weaponDescriptor.variationColor;
        if ((uint)colorIdx >= (uint)cbs.variationColors.Length) return;

        var color = cbs.variationColors[colorIdx];

        if (__instance.TryGetComponent(out Revolver r) && r.screenMR)
            r.screenMR.Properties(b => b.SetColor("_Color", color), true);

        if (___variationColoredRenderers != null)
        {
            for (int i = 0; i < ___variationColoredRenderers.Length; i++)
            {
                var renderer = ___variationColoredRenderers[i];
                if (!renderer) continue;
                var mat = renderer.sharedMaterial;
                if (mat && mat.HasProperty("_EmissiveColor"))
                    renderer.Properties(b => b.SetColor("_EmissiveColor", color), true);
            }
        }
    }

    [HarmonyPatch(typeof(GroundCheck), nameof(GroundCheck.UpdateState))]
    [HarmonyPrefix]
    static void Shock(GroundCheck __instance)
    {
        var nm = NewMovement.Instance;
        if (LobbyController.Offline || !nm || !__instance.shockwave || __instance.superJumpChance <= 0f || __instance.superJumpChance > Time.deltaTime || !nm.stillHolding) return;

        Networking.Send(PacketType.Punch, 21, w =>
        {
            w.Id(AccId);
            w.Byte(0x01);

            w.Vector(__instance.transform.position);
            w.Float(nm.slamForce);
        });
        if (Version.DEBUG) Log.Debug("[GUNS] Caught shockwave explosion");
    }

    [HarmonyPatch(typeof(Punch), "BlastCheck")]
    [HarmonyPrefix]
    static void Blast(InputAction ___heldAction)
    {
        var cc = CameraController.Instance;
        if (LobbyController.Offline || !cc || ___heldAction == null || !___heldAction.IsPressed()) return;

        Networking.Send(PacketType.Punch, 29, w =>
        {
            w.Id(AccId);
            w.Byte(0x02);

            w.Vector(cc.GetDefaultPos() + cc.transform.forward * 2f);
            w.Vector(cc.transform.eulerAngles);
        });
        if (Version.DEBUG) Log.Debug("[GUNS] Caught blastwave explosion");
    }

    [HarmonyPatch(typeof(Shotgun), "Shoot")]
    [HarmonyPrefix]
    static void PumpShotgun(Shotgun __instance)
    {
        var cc = CameraController.Instance;
        if (LobbyController.Offline || !cc || __instance.variation != 1 || __instance.primaryCharge != 3) return;

        Networking.Send(PacketType.Punch, 29, w =>
        {
            w.Id(AccId);
            w.Byte(0x03);

            w.Vector(cc.transform.position + cc.transform.forward);
            w.Vector(cc.transform.eulerAngles);
        });
        if (Version.DEBUG) Log.Debug("[GUNS] Caught shotgun explosion");
    }

    [HarmonyPatch(typeof(ShotgunHammer), "ImpactEffects")]
    [HarmonyPrefix]
    static void PumpHammer(ShotgunHammer __instance, bool ___forceWeakHit, int ___tier)
    {
        var cc = CameraController.Instance;
        if (LobbyController.Offline || !cc) return;

        Networking.Send(PacketType.Punch, 29, w =>
        {
            w.Id(AccId);
            w.Byte((byte)(0xF0 + (__instance.primaryCharge << 2) + (___forceWeakHit ? 0 : ___tier)));

            w.Vector(cc.transform.position + cc.transform.forward * 2.5f);
            w.Vector(cc.transform.eulerAngles);
        });
        if (Version.DEBUG) Log.Debug("[GUNS] Caught hammer explosion");
    }
}
