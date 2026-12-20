namespace Jaket.Net.Types;

using HarmonyLib;
using UnityEngine;

using Jaket.Content;
using Jaket.IO;

/// <summary> Tangible entity of the screwdriver type. </summary>
public class Screwdriver : OwnableEntity
{
    Agent agent;
    Float posX, posY, posZ, rotX, rotY, rotZ;
    Cache<Entity> target;
    Cache<RemotePlayer> player;
    Team team => player.Value?.Team ?? Networking.LocalPlayer.Team;
    Rigidbody rb;
    Harpoon harp;
    Renderer[] rs;

    public Screwdriver(uint id, EntityType type) : base(id, type) { }

    #region snapshot

    public override int BufferSize => 37;

    public override void Write(Writer w)
    {
        WriteOwner(ref w);

        if (IsOwner)
        {
            w.Vector(agent ? agent.Position : Vector3.zero);
            w.Vector(agent ? agent.Rotation : Vector3.zero);

            w.Id(target);
        }
        else
        {
            w.Floats(posX, posY, posZ);
            w.Floats(rotX, rotY, rotZ);

            w.Id(target);
        }
    }

    public override void Read(Reader r)
    {
        if (ReadOwner(ref r)) return;

        r.Floats(ref posX, ref posY, ref posZ);
        r.Floats(ref rotX, ref rotY, ref rotZ);

        var id = r.Id();
        if (id != target)
        {
            if (harp && target.Value is Screwable o) o.Update(harp, id);
            target = id;
            if (harp && target.Value is Screwable n) n.Update(harp, id);
        }
    }

    #endregion
    #region logic

    public override void Create()
    {
        var obj = Entities.Projectiles.Make(Type, new(posX.Init, posY.Init, posZ.Init));
        if (obj) Assign(obj.AddComponent<Agent>());
    }

    public override void Assign(Agent agent)
    {
        (this.agent = agent).Patron = this;

        agent.Get(out rb);
        agent.Get(out harp);
        agent.Get(out rs);
        agent.Get(out AudioSource source);

        OnTransfer = () =>
        {
            player = Owner;

            if (rb) rb.isKinematic = !IsOwner;
            rs?.Each(r =>
            {
                if (!r) return;
                if (r is TrailRenderer t)
                    t.startColor = team.Color() with { a = .4f };
                else
                    r.Properties(b => b.SetColor("_Color", team.Color() * 8f), true);
            });

            if (!IsOwner && harp)
            {
                harp.CancelInvoke();
                Set("stopped",  harp, false);
                Set("drilling", harp, false);
            }

            if (harp) Set("aud", harp, source);
        };

        Locked = false;

        OnTransfer();
    }

    public override void Update(float delta)
    {
        if (IsOwner || !agent) return;

        agent.Position = new(posX.Get(delta),      posY.Get(delta),      posZ.Get(delta)     );
        agent.Rotation = new(rotX.GetAngle(delta), rotY.GetAngle(delta), rotZ.GetAngle(delta));

        rs?.Each(r => { if (r is TrailRenderer t) t.emitting = target == 0u; });
    }

    public override void Damage(Reader r) { }

    public override void Killed(Reader r, int left)
    {
        if (Hidden) return;
        Hidden = true;
        if (harp && target.Value is Screwable o) o.Update(harp, 0u);
        target = 0u;
        if (agent) Dest(agent.gameObject);
    }

    #endregion
    #region harmony

    [HarmonyPatch(typeof(Harpoon), "Start")]
    [HarmonyPrefix]
    static void Start(Harpoon __instance)
    {
        if (__instance && __instance.drill) Entities.Projectiles.Sync(__instance.gameObject);
    }

    [HarmonyPatch(typeof(Harpoon), "OnDestroy")]
    [HarmonyPrefix]
    static void Death(Harpoon __instance)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is Screwdriver s && s.IsOwner && !s.Hidden && !Networking.Loading) s.Kill();
    }

    [HarmonyPatch(typeof(Harpoon), nameof(Harpoon.Punched))]
    [HarmonyPrefix]
    static void Parry(Harpoon __instance)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is Screwdriver s)
        {
            s.TakeOwnage();
            if (s.IsOwner) s.target = 0u;
        }
    }

    [HarmonyPatch(typeof(Punch), "ActiveEnd")]
    [HarmonyPrefix]
    static void Punch() => Networking.Entities.Alive<Screwdriver>(s => s.target == AccId, s =>
    {
        var cam = CameraController.Instance;
        if (!s.harp || !cam) return;

        s.TakeOwnage();
        if (!s.IsOwner) return;

        s.target = 0u;
        s.harp.transform.forward  = cam.transform.forward;
        s.harp.transform.position = cam.GetDefaultPos();
        s.harp.Punched();
        TimeController.Instance?.ParryFlash();
    });

    [HarmonyPatch(typeof(Harpoon), "OnTriggerEnter")]
    [HarmonyPrefix]
    static bool Damage(Harpoon __instance, Collider other, float ___damageLeft) => Entities.Damage.Deal<Screwdriver>(__instance, (eid, tid, ally, screwdriver) =>
    {
        if (ally || (eid.drillers?.Contains(__instance) ?? false)) return false;

        screwdriver.target = tid;

        Entities.Damage.Deal(tid, ___damageLeft);
        return true;
    }, other);

    #endregion

    /// <summary> Any kind of entity that a screwdriver can be attached to. </summary>
    public interface Screwable
    {
        /// <summary> Updates the attachment state of the given screwdriver. </summary>
        public void Update(Harpoon harpoon, uint target);
    }
}
