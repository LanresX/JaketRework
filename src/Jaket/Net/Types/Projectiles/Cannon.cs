namespace Jaket.Net.Types;

using HarmonyLib;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.IO;

/// <summary> Tangible entity of the cannonball type. </summary>
public class Cannon : OwnableEntity
{
    Agent agent;
    Float x, y, z;
    Cache<RemotePlayer> player;
    Team team => player.Value?.Team ?? Networking.LocalPlayer.Team;
    Rigidbody rb;
    Cannonball ball;
    Renderer[] rs;

    public Cannon(uint id, EntityType type) : base(id, type) { }

    #region snapshot

    public override int BufferSize => 21;

    public override void Write(Writer w)
    {
        WriteOwner(ref w);

        if (IsOwner)
            w.Vector(agent ? agent.Position : Vector3.zero);
        else
            w.Floats(x, y, z);
    }

    public override void Read(Reader r)
    {
        if (ReadOwner(ref r)) return;

        r.Floats(ref x, ref y, ref z);
    }

    #endregion
    #region logic

    public override void Create()
    {
        var obj = Entities.Projectiles.Make(Type, new(x.Init, y.Init, z.Init));
        if (obj) Assign(obj.AddComponent<Agent>());
    }

    public override void Assign(Agent agent)
    {
        (this.agent = agent).Patron = this;

        agent.Get(out rb);
        agent.Get(out ball);
        agent.Get(out rs);
        agent.Rem<FloatingPointErrorPreventer>();

        OnTransfer = () =>
        {
            player = Owner;

            if (rb) rb.isKinematic = !IsOwner;
            rs?.Each(r =>
            {
                if (!r) return;
                if (r is TrailRenderer t)
                    t.startColor = team.Color() with { a = .4f };
                else if (r is MeshRenderer m)
                    m.Properties(b => b.SetColor("_Color", team.Color() * 100f), true);
                else
                    r.Properties(b => b.SetColor("_Color", team.Color()), true);
            });
        };

        Locked = false;

        OnTransfer();
    }

    public override void Update(float delta)
    {
        if (IsOwner || !agent) return;

        agent.Position = new(x.Get(delta), y.Get(delta), z.Get(delta));
    }

    public override void Damage(Reader r) { }

    public override void Killed(Reader r, int left)
    {
        if (Hidden) return;
        Hidden = true;
        if (ball) ball.Break();
        else if (agent) Dest(agent.gameObject);

        if (left >= 1 && r.Bool() && agent)
        {
            var pos = agent.Position;
            GameAssets.Prefab("Attacks and Projectiles/Explosions/Explosion Big.prefab", p => Inst(p, pos));
        }
    }

    #endregion
    #region harmony

    [HarmonyPatch(typeof(Cannonball), "Start")]
    [HarmonyPrefix]
    static void Start(Cannonball __instance)
    {
        if (__instance) Entities.Projectiles.Sync(__instance.gameObject);
    }

    [HarmonyPatch(typeof(Cannonball), nameof(Cannonball.Break))]
    [HarmonyPrefix]
    static bool Break(Cannonball __instance)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is Cannon c)
        {
            // it's called after death to spawn some nice particles
            if (c.Hidden) return true;

            if (c.IsOwner) c.Kill();
            return false;
        }
        else return true;
    }

    [HarmonyPatch(typeof(Cannonball), nameof(Cannonball.Explode))]
    [HarmonyPrefix]
    static bool Death(Cannonball __instance)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is Cannon c)
        {
            if (c.Hidden) return true;
            if (c.IsOwner) c.Kill(1, w => w.Bool(true));
            return false;
        }
        else return true;
    }

    [HarmonyPatch(typeof(Cannonball), nameof(Cannonball.Launch))]
    [HarmonyPrefix]
    static void Parry(Cannonball __instance)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is Cannon c) c.TakeOwnage();
    }

    [HarmonyPatch(typeof(Cannonball), nameof(Cannonball.Unlaunch))]
    [HarmonyPrefix]
    static void Throw(Cannonball __instance)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is Cannon c) c.TakeOwnage();
    }

    [HarmonyPatch(typeof(Cannonball), nameof(Cannonball.Collide))]
    [HarmonyPrefix]
    static bool Damage(Cannonball __instance, Collider other, Rigidbody ___rb) => Entities.Damage.Deal<Cannon>(__instance, (eid, tid, ally, _) =>
    {
        if (ally || (__instance.hitEnemies?.Contains(eid) ?? false)) return false;

        float damage = __instance.forceMaxSpeed ? __instance.damage : Mathf.Min(__instance.damage, (___rb ? ___rb.velocity.magnitude : 0f) * .15f);

        Entities.Damage.Deal(tid, damage);
        return true;
    }, other);

    #endregion
}
