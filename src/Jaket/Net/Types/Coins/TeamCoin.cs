namespace Jaket.Net.Types;

using HarmonyLib;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.IO;

using static Jaket.UI.Lib.Pal;

/// <summary> Tangible entity of the coin type. </summary>
public class TeamCoin : OwnableEntity
{
    static Transform cc => CameraController.Instance ? CameraController.Instance.transform : null;
    static StyleHUD sh => StyleHUD.Instance;

    Agent agent;
    Float x, y, z;
    Cache<RemotePlayer> player;
    Team team => player.Value?.Team ?? Networking.LocalPlayer.Team;
    Rigidbody rb;
    Coin coin;
    Renderer[] rs;
    Collider[] cs;
    AudioSource source;

    /// <summary> Whether the coin will reflect a beam twice on hit. </summary>
    private bool doubled;
    /// <summary> Beam to be reflected after a short period of time. </summary>
    private GameObject beam;

    /// <summary> Target to be hit on reflect invoke. </summary>
    private Transform target;
    /// <summary> Targets that have already been hit. </summary>
    private List<GameObject> chain;

    /// <summary> Whether the target is a player. </summary>
    private bool isPlayer;
    /// <summary> Whether the target is an enemy. </summary>
    private bool isEnemy;

    /// <summary> Effect showing the current state of the coin. </summary>
    private GameObject effect;
    /// <summary> Power that increases after punch or ricochet. </summary>
    private int power = 2;

    public TeamCoin(uint id, EntityType type) : base(id, type) { }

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
        var obj = Entities.Coins.Make(Type, new(x.Init, y.Init, z.Init));
        if (obj) Assign(obj.AddComponent<Agent>());
    }

    public override void Assign(Agent agent)
    {
        (this.agent = agent).Patron = this;

        agent.Get(out rb);
        agent.Get(out coin);
        agent.Get(out rs);
        agent.Get(out cs);
        agent.Get(out source);

        OnTransfer = () =>
        {
            player = Owner;

            rs?.Each(r =>
            {
                if (!r) return;
                if (r is TrailRenderer t)
                    t.startColor = team.Color() with { a = .4f };
                else
                    r.Properties(b =>
                    {
                        if (ModAssets.CoinTexture) b.SetTexture("_MainTex", ModAssets.CoinTexture);
                        b.SetColor("_Color", team.Color());
                    }, true);
            });

            Reset();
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
        Hidden = true;

        if (left >= 5)
        {
            Locked = false;
            ReadOwner(ref r);
            Reset();
            if (r.Bool()) Quadruple();
        }
        else
        {
            if (coin && coin.coinBreak && agent) Inst(coin.coinBreak, agent.Position);
            if (agent) Dest(agent.gameObject);
        }
    }

    public void Beam(params Vector3[] positions)
    {
        if (!coin || !coin.refBeam || positions == null || positions.Length == 0) return;
        Inst(coin.refBeam, positions[0]).GetComponents<LineRenderer>().Each(l =>
        {
            l.startColor = l.endColor = team.Color();
            l.SetPositions(positions);
            if (l.TryGetComponent(out RevolverBeam rb)) rb.bodiesPierced = (byte)team;
        });
    }

    /// <summary> Cached reference to private Streetcleaner.HandleCanisterHit(GameObject). </summary>
    private static readonly System.Reflection.MethodInfo handleCanisterHit = AccessTools.Method(typeof(Streetcleaner), "HandleCanisterHit", new[] { typeof(GameObject) });

    public void Shot(bool punchable)
    {
        if (!target) return;

        var breakable = target.GetComponentInChildren<Breakable>();
        var eid = target.GetComponentInChildren<EnemyIdentifierIdentifier>()?.eid
            ?? target.GetComponentInParent<EnemyIdentifier>()
            ?? breakable?.interruptEnemy;
        if (!eid) return;

        if (punchable && !eid.puppet && !eid.blessed) sh?.AddPoints(50, "ultrakill.fistfullofdollar", eid: eid);

        // Streetcleaner gas canister: trigger exact vanilla instant-kill explosion.
        if (eid.enemyType == global::EnemyType.Streetcleaner
            && eid.TryGetComponent(out Streetcleaner sc)
            && sc.canister
            && !sc.canisterHit
            && (target.gameObject == sc.canister || target.IsChildOf(sc.canister.transform)))
        {
            handleCanisterHit?.Invoke(sc, new object[] { null });
            return;
        }

        if (breakable && !breakable.broken)
        {
            if (breakable.precisionOnly)
            {
                TimeController.Instance?.ParryFlash();
                if (!eid.blessed) eid.Explode(true);
                sh?.AddPoints(100, "ultrakill.interruption", eid: eid);
            }
            breakable.Break(power);
        }
        else
        {
            eid.hitter = "coin";
            var force = (target.position - (agent ? agent.Position : target.position)).normalized * 10000f;
            var hitObj = target.GetComponent<EnemyIdentifierIdentifier>()
                ? target.gameObject
                : (eid.weakPoint && eid.weakPoint.activeInHierarchy ? eid.weakPoint : target.gameObject);
            eid.DeliverDamage(hitObj, force, target.position, power, false, 1f);
        }
    }

    public void Reflect(GameObject beam)
    {
        if (Hidden)
        {
            if (!team.Ally())
            {
                var head = player.Value?.Doll?.Head;
                if (!head) return;

                this.beam = beam;
                target = head;
                isPlayer = true;
                isEnemy = false;

                if (agent) agent.StopAllCoroutines();
                Reflect();
            }
            return;
        }
        if (!agent || !coin || !coin.enabled) return;

        this.beam = beam;

        target = Entities.Coins.FindTarget(this, false, out isPlayer, out isEnemy, chain ??= []);

        if (target) chain.Add(target.gameObject);

        Kill(5, w => { w.Id(AccId); w.Bool(isPlayer); });

        agent.StartCoroutine(CallDelayed(Reflect, isPlayer ? 1.2f : .1f));
    }

    public void Reflect()
    {
        if (!agent) { Kill(); return; }
        if (target && target.TryGetComponent(out Agent a) && a.Patron is TeamCoin c)
        {
            c.chain = chain;
            c.power = power + 1;
            if (beam == null) c.Reflect(null);
        }

        if (beam == null)
        {
            if (target)
            {
                if (isEnemy || isPlayer)
                {
                    Shot(false);
                    sh?.AddPoints(power > 2 ? 50 + (power - 1) * 15 : 50, "ultrakill.ricoshot", count: power - 1);
                }
                else if (target.TryGetComponent(out Grenade    g)) g.Explode(g.rocket, false, !g.rocket);
                else if (target.TryGetComponent(out Cannonball b)) b.Explode();
                else if (target.TryGetComponent(out Glass      s)) s.Shatter();

                Beam(agent.Position, target.position);
            }
            else
                Beam(agent.Position, agent.Position + Random.onUnitSphere * 4242f);
        }
        else
        {
            agent.tag = "Untagged"; // prevent reflection from hitting the coin
            beam.SetActive(true);
            beam.transform.position = agent.Position;

            if (target)
                beam.transform.LookAt(target);
            else
                beam.transform.forward = Random.onUnitSphere;

            if (beam.TryGetComponent<RevolverBeam>(out var rb))
            {
                rb.damage += power / 4f - rb.addedDamage;
                rb.addedDamage = power / 4f;

                if (doubled && rb.strongAlt && rb.hitAmount < 99) rb.maxHitsPerTarget = ++rb.hitAmount;
                if (isEnemy || isPlayer)
                {
                    var prefix = rb.ultraRicocheter ? "<color=orange>ULTRA</color>" : "";
                    int points = rb.ultraRicocheter ? 100 : 50;
                    if (power > 2) points += (power - 1) * 15;

                    sh?.AddPoints(points, "ultrakill.ricoshot", rb.sourceWeapon, null, power - 1, prefix);
                }
            }
        }

        if (IsOwner && doubled && beam == null)
        {
            Hidden = doubled = false;
            Reflect(null);
        }
        else Kill();
    }

    public void Punch()
    {
        if (Hidden)
        {
            if (IsOwner)
            {
                if (agent) agent.StopAllCoroutines();
                Reflect();
            }
            return;
        }
        if (!agent || !coin || !coin.enabled) return;

        var cam = cc;
        target = Entities.Coins.FindTarget(this, true, out _, out _);
        Vector3? pos = target
            ? target.position
            : cam && Entities.Coins.Punchcast(out var hit)
                ? hit.point - cam.forward
                : null;

        if (pos == null) { Kill(); return; }

        Bounce();
        Beam(agent.Position, agent.Position = pos.Value);

        rs?.Each(r => { if (r is TrailRenderer t) t.Clear(); });

        if (target) Shot(true);
        if (power < 5) power++;
    }

    public void Bounce()
    {
        if (Hidden || !coin || !coin.enabled) return;

        Locked = false;
        TakeOwnage();

        doubled = false;
        Reset();

        if (rb)
        {
            rb.velocity = Vector3.zero;
            rb.AddForce(Vector3.up * 25f, ForceMode.VelocityChange);
        }

        if (source) source.Play();
    }

    #endregion
    #region state

    /// <summary> Transform of the coin used by the corresponding vendor. </summary>
    public Transform Transform => agent ? agent.transform : null;

    /// <summary> Resets the state of the coin and restarts a few timers. </summary>
    public void Reset()
    {
        if (rb) rb.isKinematic = !IsOwner || Hidden;
        if (effect) Dest(effect);
        if (!agent) return;
        agent.StopAllCoroutines();

        if (Hidden) return;

        cs?.Each(c => { if (c) c.enabled = false; });
        if (coin) coin.enabled = false;

        agent.StartCoroutine(CallDelayed(Activate, .1f));
        agent.StartCoroutine(CallDelayed(Double, .35f));
        agent.StartCoroutine(CallDelayed(DoubleEnd, .417f));
        agent.StartCoroutine(CallDelayed(Triple, 1f));
        if (IsOwner)
            agent.StartCoroutine(CallDelayed(() => Kill(), 5f));
    }

    /// <summary> Calls the method after the specified number of seconds. </summary>
    public IEnumerator CallDelayed(Runnable call, float time)
    {
        yield return new WaitForSeconds(time);
        call();
    }

    /// <summary> Activates the coin and colliders. </summary>
    public void Activate()
    {
        cs?.Each(c => { if (c) c.enabled = true; });
        if (coin) coin.enabled = true;
    }

    /// <summary> Switches to the doubled state. </summary>
    public void Double()
    {
        if (!agent || !coin || !coin.flash) return;
        coin.doubled = doubled = true; // punchability is bounded to this field (for some reason)
        if (effect) Dest(effect);
        effect = Inst(coin.flash, agent.transform);
        effect.GetComponentsInChildren<SpriteRenderer>().Each(r => r.color = team.Color());
    }

    /// <summary> Switches back from the doubled state. </summary>
    public void DoubleEnd() => doubled = false;

    /// <summary> Switches to the tripled state. </summary>
    public void Triple()
    {
        if (!agent || !coin || !coin.chargeEffect) return;
        coin.doubled = doubled = true;
        if (effect) Dest(effect);
        effect = Inst(coin.chargeEffect, agent.transform);
        effect.GetComponentsInChildren<SpriteRenderer  >(true).Each(Dest);
        effect.GetComponentsInChildren<SpriteController>(true).Each(Dest);

        var psTr = effect.transform.Find("MuzzleFlash/muzzleflash/Particle System");
        if (psTr) psTr.localScale = Vector3.one * .42f;
        var mfTr = effect.transform.Find("MuzzleFlash/muzzleflash");
        if (mfTr) mfTr.gameObject.SetActive(true);
        var ps = effect.GetComponentInChildren<ParticleSystem>();
        if (ps)
        {
            var col = ps.colorOverLifetime;
            col.color = new(clear, black);
        }
        var pr = effect.GetComponentInChildren<ParticleSystemRenderer>();
        if (pr && pr.sharedMaterial)
        {
            var mat = pr.material;
            mat.color = team.Color();
            mat.mainTexture = null;
        }
    }

    /// <summary> Switches to the quadrupled state. </summary>
    public void Quadruple()
    {
        if (!agent || !coin || !coin.enemyFlash) return;
        if (effect) Dest(effect);
        effect = Inst(coin.enemyFlash, agent.transform);
        effect.GetComponentsInChildren<SpriteRenderer>().Each(r => r.color = team.Color());
        effect.GetComponentsInChildren<Light         >().Each(r => r.color = team.Color());
    }

    #endregion
    #region harmony

    [HarmonyPatch(typeof(Coin), "Start")]
    [HarmonyPrefix]
    static bool Start(Coin __instance)
    {
        if (__instance) Entities.Coins.Sync(__instance.gameObject);
        return false;
    }

    [HarmonyPatch(typeof(Coin), "OnCollisionEnter")]
    [HarmonyPrefix]
    static bool Death(Coin __instance, Collision collision)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is TeamCoin c && LayerMaskDefaults.IsMatchingLayer(collision.gameObject.layer, LMD.Environment))
        {
            if (c.Hidden) return false;
            if (c.IsOwner) c.Kill();
            return false;
        }
        else return true;
    }

    [HarmonyPatch(typeof(Coin), nameof(Coin.DelayedReflectRevolver))]
    [HarmonyPrefix]
    static bool Reflect(Coin __instance, GameObject beam)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is TeamCoin c) c.Reflect(beam);
        return false;
    }

    [HarmonyPatch(typeof(Coin), nameof(Coin.DelayedPunchflection))]
    [HarmonyPrefix]
    static bool Punch(Coin __instance)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is TeamCoin c) c.Punch();
        return false;
    }

    [HarmonyPatch(typeof(Coin), nameof(Coin.Bounce))]
    [HarmonyPrefix]
    static bool Bounce(Coin __instance)
    {
        if (__instance.TryGetComponent(out Agent a) && a.Patron is TeamCoin c) c.Bounce();
        return false;
    }

    #endregion
}
