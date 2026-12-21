namespace Jaket.Net.Types;

using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.IO;
using Jaket.UI.Elements;

using static Entities;

/// <summary>
/// There are multiple instances of this entity, representing players whose machines are connected to the local one.
/// The snapshot structure of this entity is identical to the local player structure.
/// </summary>
public class RemotePlayer : Entity, Screwdriver.Screwable
{
    Agent agent;
    Float bodyX, bodyY, bodyZ, hookX, hookY, hookZ, bodyRotation, headRotation;
    EnemyIdentifier enemyId;
    Collider[] cs;

    /// <summary> Health of the player, usually varies between zero and two hundred. </summary>
    public byte Health = 100;
    /// <summary> Charge of the railgun, always varies between zero and ten. </summary>
    public byte Charge;

    /// <summary> Team required for versus mechanics. </summary>
    public Team Team, LastTeam;
    /// <summary> Identifier of the displayed weapon. </summary>
    public byte Weapon, LastWeapon;

    /// <summary> Source playing the voice of the player. </summary>
    public AudioSource Voice;
    /// <summary> Whether the player is typing a message. </summary>
    public bool Typing;

    /// <summary> Doll that displays the state of the player via animations. </summary>
    public Doll Doll;
    /// <summary> Label that displays the nickname and health of the player. </summary>
    public Header Header;
    /// <summary> Last point created by the player. </summary>
    public Point Point;
    /// <summary> Last spray created by the player. </summary>
    public Spray Spray;

    private byte emote = 0xFF, rps;
    private bool walking, sliding, falling, slaming, dashing, riding, hooking, shopping;
    private bool disassembled;

    public RemotePlayer(uint id, EntityType type) : base(id, type) { }

    #region snapshot

    public override int BufferSize => 42;

    public override void Write(Writer w)
    {
        w.Floats(bodyX, bodyY, bodyZ);
        w.Floats(hookX, hookY, hookZ);

        w.Float(bodyRotation.Next);
        w.Float(headRotation.Next);

        w.Byte(Health);
        w.Byte(Charge);

        if (Doll != null)
        {
            w.Player(Team, Weapon, Doll.Emote, Doll.Rps, Typing);
            Doll.WriteAnim(w);
        }
        else
        {
            w.Player(Team, Weapon, emote, rps, Typing);
            w.Bools(walking, sliding, falling, slaming, dashing, riding, hooking, shopping);
        }
    }

    public override void Read(Reader r)
    {
        LastUpdate = Time.time;

        r.Floats(ref bodyX, ref bodyY, ref bodyZ);
        r.Floats(ref hookX, ref hookY, ref hookZ);

        bodyRotation.Set(r.Float());
        headRotation.Set(r.Float());

        Health = r.Byte();
        Charge = r.Byte();

        r.Player(out Team, out Weapon, out emote, out rps, out Typing);
        r.Bools(out walking, out sliding, out falling, out slaming, out dashing, out riding, out hooking, out shopping);

        if (Doll != null) ApplyState();
    }

    private void ApplyState()
    {
        Doll.Emote    = emote;
        Doll.Rps      = rps;
        Doll.Walking  = walking;
        Doll.Sliding  = sliding;
        Doll.Falling  = falling;
        Doll.Slaming  = slaming;
        Doll.Dashing  = dashing;
        Doll.Riding   = riding;
        Doll.Hooking  = hooking;
        Doll.Shopping = shopping;
    }

    #endregion
    #region logic

    public override void Create()
    {
        var dollObj = ModAssets.CreateDoll(new(bodyX.Init, bodyY.Init, bodyZ.Init));
        if (!dollObj) return;
        Assign(dollObj.AddComponent<Agent>());
    }

    public override void Assign(Agent agent)
    {
        (this.agent = agent).Patron = this;

        agent.Get(out enemyId);
        agent.Get(out cs);
        agent.Get(out Voice);

        Doll ??= new(() =>
        {
            // recreate the weapon if the animation is over
            if (Doll.Emote == 0xFF) LastWeapon = 0xFF;
            // or destroy it if the animation has started
            else if (Doll.Hand) Doll.Hand.Each(Dest);
        });
        Doll.Assign(agent.transform);
        ApplyState();
        disassembled = false;

        Header ??= new(this);
        Header.Assign(agent.transform);

        if (enemyId)
        {
            enemyId.tag = "Enemy";
            if (Doll.Head) enemyId.weakPoint = Doll.Head.gameObject;
        }

        LastTeam = (Team)0xFF;
        LastWeapon = 0xFF;
    }

    public override void Update(float delta)
    {
        if (Doll == null || !agent) return;
        if (Doll.Animator == null)
        {
            if (Health != 0) // the player has respawned, the agent needs to be recreated
            {
                Doll.LastEmote = 0xFF;
                Doll.WasFalling = false;
                Doll.WasHooking = false;
                disassembled = false;
                Dest(agent.gameObject);
                Create();
            }
            return;
        }
        else if (Health == 0) Disassemble();

        agent.Position = new(bodyX.Get(delta), bodyY.Get(delta), bodyZ.Get(delta));
        agent.Rotation = new(0f, bodyRotation.GetAngle(delta));
        Doll.HeadAngle =         headRotation.GetAngle(delta);

        if (Doll.Hook)
        {
            Doll.Hook.position = new(hookX.Get(delta), hookY.Get(delta), hookZ.Get(delta));
            Doll.Hook.LookAt(agent.Position);
            Doll.Hook.Rotate(Vector3.up * 180f, Space.Self);
            if (Doll.HookWinch && Doll.HookRoot)
            {
                Doll.HookWinch.SetPosition(0, Doll.HookRoot.position);
                Doll.HookWinch.SetPosition(1, Doll.Hook.position);
            }
        }

        Doll.Update();
        if (enemyId && enemyId.machine) enemyId.machine.health = 4242f;

        if (LastTeam != Team)
        {
            Doll.ApplyTeam(LastTeam = Team);
            Events.OnTeamChange.Fire();
        }
        if (LastWeapon != Weapon)
        {
            Doll.ApplyItem(LastWeapon = Weapon);
            Doll.ApplySuit();
        }
    }

    public override void Damage(Reader r)
    {
        float dmg = r.Float();
        if (enemyId) Entities.Damage.Deal(enemyId, dmg);
    }

    public override void Killed(Reader r, int left)
    {
        // the player is already destroyed
        if (agent == null) return;

        Hidden = true;
        Header?.Hide();
        Disassemble();
        if (Doll?.Hand) Dest(Doll.Hand.gameObject);
        Dest(agent.gameObject);
        Events.OnTeamChange.Fire();
    }

    public void Update(Harpoon harpoon, uint target)
    {
        if (!enemyId || enemyId.drillers == null || !harpoon) return;
        if (target == Id)
        {
            if (!enemyId.drillers.Contains(harpoon)) enemyId.drillers.Add(harpoon);
        }
        else enemyId.drillers.Remove(harpoon);
    }

    public void Toggle(bool on) => cs?.Each(c => c, c => c.enabled = on);

    #endregion
    #region other

    /// <summary> Approximate position of the player used by spectators and indicators. </summary>
    public Vector3 Position => agent == null ? Vector3.zero : agent.Position + Vector3.up * 2.5f;
    /// <summary> Whether this remote player currently has an active living doll in the scene. </summary>
    public bool HasAliveAgent => agent && Health > 0 && Doll != null && Doll.Animator;
    /// <summary> Body position suitable for teammate respawning. </summary>
    public Vector3 RespawnPosition => agent == null ? Vector3.zero : agent.Position + Vector3.up * 1.5f;
    /// <summary> Yaw angle of the remote player. </summary>
    public float RespawnYaw => agent == null ? 0f : agent.Rotation.y;
    /// <summary> Transform used as an enemy targeting anchor for this remote player. </summary>
    public Transform TargetTransform => Doll?.Head ? Doll.Head : (agent ? agent.transform : null);
    /// <summary> Creates an EnemyTarget pointing strictly at this remote player without enemy-infighting side effects. </summary>
    public EnemyTarget MakeEnemyTarget()
    {
        var tr = TargetTransform;
        return tr ? new EnemyTarget(tr) : null;
    }

    /// <summary> Breaks the player doll into multiple peaces. </summary>
    public void Disassemble()
    {
        if (disassembled) return;
        disassembled = true;

        // destroy the animation controller and rigdol the model
        if (enemyId && enemyId.machine) enemyId.machine.GoLimp();

        if (Doll != null)
        {
            if (Doll.WingLight)    Dest(Doll.WingLight);
            if (Doll.SlidParticle) Dest(Doll.SlidParticle.gameObject);
            if (Doll.SlamParticle) Dest(Doll.SlamParticle.gameObject);
        }
    }

    /// <summary> Acquires the given rocket and its transform. </summary>
    public void Acquire(Agent rocket)
    {
        // the agent is inaccessible outside of this class, so the check has to be done here
        if (!agent || !rocket || rocket.Parent == agent.transform) return;

        rocket.Parent = agent.transform;
        rocket.transform.localPosition = Vector3.back;
        rocket.transform.localRotation = Quaternion.identity;
    }

    /// <summary> Plays an animation or produces an explosion. </summary>
    public void Punch(Reader r)
    {
        if (r.Remaining < 1) return;
        var type = r.Byte();
        var tier = type >> 0 & 0x03;
        var chrg = type >> 2 & 0x03;
        var temp = chrg == 3 ? 0x01 : 0x00;

        switch (type)
        {
            case 0x00:
                if (r.Remaining < 1) return;
                bool isParry = r.Bool();
                if (Doll != null && Doll.Animator) Doll.Animator.SetTrigger(isParry ? "parry" : "punch");
                break;
            case 0x01:
                if (r.Remaining < 16) return;
                var shockPos = r.Vector();
                var force = r.Float();
                if (!float.IsFinite(force)) return;
                var shockPrefab = Vendor.Prefabs[(byte)EntityType.Shockwave];
                if (!shockPrefab) return;
                Component<PhysicalShockwave>(Inst(shockPrefab, shockPos), s => { if (s) { s.force = 11250f * force; s.hasHurtPlayer = false; } }, true);
                break;
            case 0x02:
                if (r.Remaining < 24) return;
                var blastPos = r.Vector();
                var blastRot = r.Vector();
                var blastPrefab = Vendor.Prefabs[(byte)EntityType.Blastwave];
                if (!blastPrefab) return;
                Inst(blastPrefab, blastPos, Quaternion.Euler(blastRot));
                break;
            case 0x03:
                if (r.Remaining < 24) return;
                var shotPos = r.Vector();
                var shotRot = r.Vector();
                var shotPrefab = Vendor.Prefabs[(byte)EntityType.ShotgunExplosion];
                if (!shotPrefab) return;
                Inst(shotPrefab, shotPos, Quaternion.Euler(shotRot)).GetComponentsInChildren<Explosion>().Each(e =>
                {
                    e.enemyDamageMultiplier = 1f;
                    e.damage = 50;
                    e.maxSize *= 1.5f;
                });
                break;
            default:
                if (type < 0xF0 || tier >= 3 || r.Remaining < 24) return;
                Vector3 pos = r.Vector(), rot = r.Vector();

                var particlePrefab = Vendor.Prefabs[(byte)EntityType.HammerParticleLight + tier];
                if (particlePrefab) Inst(particlePrefab, pos, Quaternion.Euler(rot));
                if (chrg == 0) return;

                var hammerPrefab = Vendor.Prefabs[(byte)EntityType.HammerExplosionWeak + temp];
                if (!hammerPrefab) return;
                Inst(hammerPrefab, pos, Quaternion.Euler(rot)).GetComponentsInChildren<Explosion>().Each(e =>
                {
                    if (chrg <= 2)
                    {
                        e.canHit = AffectedSubjects.All;
                        e.playerDamageOverride = 0;
                    }
                    if (chrg == 2) e.maxSize *= 2f;
                });
                break;
        }
    }

    #endregion
}
