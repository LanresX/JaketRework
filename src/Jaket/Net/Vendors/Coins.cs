namespace Jaket.Net.Vendors;

using System.Collections.Generic;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.Net.Types;

using static Entities;

/// <summary> Vendor responsible for coins. </summary>
public class Coins : Vendor
{
    public void Load()
    {
        byte type = (byte)EntityType.Coin;

        GameAssets.Prefab("Attacks and Projectiles/Coin.prefab", p => Vendor.Prefabs[type] = p);

        Vendor.Suppliers[type] = (id, type) => new TeamCoin(id, type);
    }

    public EntityType Type(GameObject obj) => obj && obj.name == "Coin(Clone)" ? EntityType.Coin : EntityType.None;

    public GameObject Make(EntityType type, Vector3 position = default, Transform parent = null)
    {
        if (type != EntityType.Coin) return null;
        var prefab = Vendor.Prefabs[(byte)type];
        return prefab ? Inst(prefab, position) : null;
    }

    public void Sync(GameObject obj, params bool[] args)
    {
        if (!obj) return;
        var type = Type(obj);
        if (type == EntityType.None || obj.GetComponent<Entity.Agent>()) return;

        var entity = Supply(type);

        entity.Owner = AccId;
        entity.Assign(obj.AddComponent<Entity.Agent>());
        entity.Push();
    }

    #region targeting

    static Transform cc => CameraController.Instance.transform;

    /// <summary> Finds the most suitable target of a ricochet. </summary>
    public Transform FindTarget(TeamCoin coin, bool enemiesOnly, out bool isPlayer, out bool isEnemy, List<GameObject> chain = null)
    {
        isPlayer = isEnemy = false;
        var origin = coin?.Transform;
        if (!origin) return null;

        Transform target = null;
        var max = float.PositiveInfinity;

        void Check(Transform t)
        {
            if (!t) return;
            var dir = t.position - origin.position;
            var dst = dir.sqrMagnitude;
            var dist = Mathf.Sqrt(dst);
            if (dst < max
            && (dist <= .5f || !Physics.Raycast(origin.position, dir, out var hit, dist - .5f, EnvMask) || hit.transform == t)
            && (!chain?.Contains(t.gameObject) ?? true))
            {
                target = t;
                max = dst;
            }
        }
        bool Within(Component c) => c && (c.transform.position - origin.position).sqrMagnitude < 100f * 100f;

        if (!enemiesOnly)
        {
            Networking.Entities.Alive<TeamCoin>(c => c != coin && c.Owner == coin.Owner, c => Check(c.Transform));
            if (target) return target;

            var objTracker = ObjectTracker.Instance;
            if (objTracker != null)
            {
                objTracker.cannonballList?.Each(b => b && Within(b), b => Check(b.transform));
                objTracker.grenadeList   ?.Each(g => g && Within(g) && !g.playerRiding && !g.enemy, g => Check(g.transform));
            }
            if (target) return target;
        }
        if (LobbyConfig.PvPAllowed)
        {
            Networking.Entities.Player(p => p.Health > 0 && !p.Team.Ally() && p.Doll?.Head, p => Check(p.Doll.Head));
            if (target)
            {
                isPlayer = true;
                return target;
            }
        }
        {
            Networking.Entities.Alive<Enemy>(e => e.Type != EntityType.Idol, e => Check(e.WeakPoint));

            var tracker = EnemyTracker.Instance;
            if (tracker?.enemies != null)
            {
                foreach (var e in tracker.enemies)
                {
                    if (!e || e.dead || !e.gameObject.activeInHierarchy || e.blessed || e.enemyType == global::EnemyType.Idol) continue;
                    if (e.GetComponent<Entity.Agent>()?.Patron is RemotePlayer) continue;

                    Transform aim = null;

                    // Streetcleaner: aim at the gas canister first so coins detonate/one-shot it.
                    if (e.enemyType == global::EnemyType.Streetcleaner
                        && e.TryGetComponent(out Streetcleaner sc)
                        && sc.canister
                        && sc.canister.activeInHierarchy
                        && !sc.canisterHit)
                    {
                        aim = sc.canister.transform;
                    }
                    // Prefer active weakPoint (covers breakables, cores, eyes, and boss weak spots).
                    else if (e.weakPoint && e.weakPoint.activeInHierarchy)
                    {
                        aim = e.weakPoint.transform;
                    }
                    // Otherwise aim at the enemy's Head hitbox so weak-point/headshot damage applies.
                    else
                    {
                        var parts = e.GetComponentsInChildren<EnemyIdentifierIdentifier>();
                        for (int i = 0; i < parts.Length; i++)
                        {
                            var part = parts[i];
                            if (part && part.gameObject.activeInHierarchy && part.CompareTag("Head"))
                            {
                                aim = part.transform;
                                break;
                            }
                        }

                        if (!aim)
                            aim = e.overrideCenter ? e.overrideCenter : e.transform;
                    }

                    Check(aim);
                }
            }

            if (target)
            {
                isEnemy = true;
                return target;
            }
        }
        if (!enemiesOnly)
        {
            GameObject.FindGameObjectsWithTag("Glass")     .Each(o => o && o.TryGetComponent(out Glass g) && !g.broken, o => Check(o.transform));
            GameObject.FindGameObjectsWithTag("GlassFloor").Each(o => o && o.TryGetComponent(out Glass g) && !g.broken, o => Check(o.transform));
        }
        return target;
    }

    /// <summary> Finds the target position of a punchflection. </summary>
    public bool Punchcast(out RaycastHit hit)
    {
        var cam = CameraController.Instance;
        if (!cam) { hit = default; return false; }
        return Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, float.PositiveInfinity, EnvMask);
    }

    #endregion
}
