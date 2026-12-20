namespace Jaket.Net.Vendors;

using HarmonyLib;
using System;
using System.Collections.Generic;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.Net.Types;

using static Entities;

/// <summary> Vendor responsible for hitscans. </summary>
public class Hitscans : Vendor
{
    public void Load()
    {
        EntityType counter = EntityType.Beam;
        GameAssets.Hitscans.Each(w =>
        {
            byte index = (byte)counter++;
            GameAssets.Prefab(w, p => Vendor.Prefabs[index] = p);
        });
    }

    public EntityType Type(GameObject obj)
    {
        if (!obj) return EntityType.None;
        int paren = obj.name.IndexOf('(');
        return Vendor.Find
        (
            EntityType.Beam,
            EntityType.BeamHammer,
            p => p && p.name.Length == paren && obj.name.Contains(p.name)
        );
    }

    public GameObject Make(EntityType type, Vector3 position = default, Transform parent = null)
    {
        if (!type.IsHitscan()) return null;
        var prefab = Vendor.Prefabs[(byte)type];
        if (!prefab) return null;

        var obj = Inst(prefab, position);
        if (!obj) return null;

        obj.name = "beam"; // this way the vendor won't be able to determine the type of the hitscan and thus oversync it

        return obj;
    }

    public GameObject Make(EntityType type, Vector3 position, Vector3 target, bool wall, byte data)
    {
        var beam = Make(type, position)?.GetComponent<RevolverBeam>();
        if (beam == null) return null;

        if (wall && type != EntityType.BeamReflected && beam.hitParticle)
        {
            var dir = position - target;
            var rot = dir.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(dir) : Quaternion.identity;
            Inst(beam.hitParticle, target, rot);
        }

        beam.fake = true;
        beam.GetComponents<LineRenderer>().Each(r =>
        {
            if (r.positionCount < 2) return;
            r.SetPosition(0, position);
            r.SetPosition(1, target);

            if (type == EntityType.BeamReflected)
                r.startColor = r.endColor = ((Team)data).Color();

            else if (data == byte.MaxValue)
            {
                if (r.transform.childCount > 0) r.transform.GetChild(0).gameObject.SetActive(false);
            }
            else
            {
                r.GetComponentsInChildren<SpriteRenderer>().Each(c => c.gameObject.layer = 24); // outdoors
                if (r.transform.childCount > 0) r.transform.GetChild(0).LookAt(target);
            }
        });
        return beam.gameObject;
    }

    public void Sync(GameObject obj, params bool[] args)
    {
        if (!obj) return;
        var type = Type(obj);
        if (type == EntityType.None || !obj.TryGetComponent(out RevolverBeam beam)) return;

        bool noMuzzleflash = args != null && args.Length > 0 && args[0];
        // makes hitscans more visually appealing
        var correction = type <= EntityType.BeamExplosive && !noMuzzleflash ? beam.transform.forward * 1.2f : Vector3.zero;

        Networking.Send(PacketType.Hitscan, 27, w =>
        {
            w.Enum(type);
            w.Vector(beam.transform.position + correction);
            w.Vector(beam.alternateStartPoint);
            w.Bool(wall);

            if (type == EntityType.BeamReflected)
                w.Byte((byte) beam.bodiesPierced);
            else
                w.Bool(noMuzzleflash);
        });
    }

    #region harmony

    [ThreadStatic] static bool wall;
    [ThreadStatic] static Stack<bool> wallStack;
    static Stack<bool> WallStack => wallStack ??= new();

    static void MarkWall()
    {
        var stack = WallStack;
        if (stack.Count > 0)
        {
            stack.Pop();
            stack.Push(true);
        }
        else wall = true;
    }

    [HarmonyPatch(typeof(RevolverBeam), "Start")]
    [HarmonyPrefix]
    static void BeforeStart() => WallStack.Push(false);

    [HarmonyPatch(typeof(RevolverBeam), "Start")]
    [HarmonyPostfix]
    static void Start(RevolverBeam __instance, LineRenderer ___lr)
    {
        if (!__instance || !___lr || ___lr.positionCount < 2) return;
        var stack = WallStack;
        wall = stack.Count > 0 ? stack.Peek() : wall;

        __instance.alternateStartPoint = ___lr.GetPosition(1);
        Entities.Hitscans.Sync(__instance.gameObject, __instance.noMuzzleflash);
        wall = false;
    }

    [HarmonyPatch(typeof(RevolverBeam), "Start")]
    [HarmonyFinalizer]
    static void AfterStart()
    {
        var stack = WallStack;
        if (stack.Count > 0) stack.Pop();
        if (stack.Count == 0) wall = false;
    }

    [HarmonyPatch(typeof(RevolverBeam), "Shoot")]
    [HarmonyPrefix]
    static void Hide() => Networking.Entities.Player(p => p.Team.Ally(), p => p.Toggle(false));

    [HarmonyPatch(typeof(RevolverBeam), "Shoot")]
    [HarmonyFinalizer]
    static void Show() => Networking.Entities.Player(p => p.Team.Ally(), p => p.Toggle(true));

    [HarmonyPatch(typeof(RevolverBeam), "HitSomething")]
    [HarmonyPatch(typeof(RevolverBeam), "PiercingShotCheck")]
    [HarmonyTranspiler]
    static Ins Wall(Ins instructions)
    {
        var hitParticle = Field<RevolverBeam>("hitParticle");
        var markWall = AccessTools.Method(typeof(Hitscans), nameof(MarkWall));
        foreach (var ins in instructions)
        {
            if (ins.OperandIs(hitParticle))
            {
                if (Jaket.Version.DEBUG) Log.Debug($"[HARM] Patched hitscans wall check via transpiler");

                var original = new CodeInstruction(ins.opcode, ins.operand);
                ins.opcode = System.Reflection.Emit.OpCodes.Call;
                ins.operand = markWall;

                yield return ins;
                yield return original;
                continue;
            }
            yield return ins;
        }
    }

    [HarmonyPatch(typeof(RevolverBeam), "ExecuteHits")]
    [HarmonyTranspiler]
    static Ins Call(Ins instructions)
    {
        var deliverDamage = Method<EnemyIdentifier>(nameof(EnemyIdentifier.DeliverDamage));
        var deliverAndSync = AccessTools.Method(typeof(Hitscans), nameof(DeliverAndSyncDamage));
        var replaced = false;

        foreach (var ins in instructions)
        {
            if (ins.OperandIs(deliverDamage))
            {
                replaced = true;
                if (Jaket.Version.DEBUG) Log.Debug($"[HARM] Patched hitscans damage sync via transpiler");

                ins.opcode = System.Reflection.Emit.OpCodes.Call;
                ins.operand = deliverAndSync;
            }
            yield return ins;
        }

        if (!replaced) Log.Error("[HARM] Failed to locate EnemyIdentifier.DeliverDamage in RevolverBeam.ExecuteHits");
    }

    static void DeliverAndSyncDamage(
        EnemyIdentifier eid,
        GameObject target,
        Vector3 force,
        Vector3 hitPoint,
        float multiplier,
        bool tryForExplode,
        float critMultiplier,
        GameObject sourceWeapon,
        bool ignoreTotalDamageTakenMultiplier,
        bool fromExplosion)
    {
        if (!eid) return;
        Dmg(eid, multiplier);
        eid.DeliverDamage(target, force, hitPoint, multiplier, tryForExplode, critMultiplier, sourceWeapon, ignoreTotalDamageTakenMultiplier, fromExplosion);
    }

    static void Dmg(EnemyIdentifier id, float damage)
    {
        if (!id || id.dead || !float.IsFinite(damage) || damage <= 0f) return;
        if (id.TryGetComponent(out Entity.Agent a) && a.Patron != null)
        {
            if (a.Patron is RemotePlayer p && p.Team.Ally()) return;
            Entities.Damage.Deal(a.Patron.Id, damage);
        }
    }

    #endregion
}
