namespace Jaket.Net.Types;

using System.Collections;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.Input;
using Jaket.IO;
using Jaket.UI;

/// <summary>
/// There is a single instance of this entity, representing the player on whose machine the game is running.
/// The snapshot structure of this entity is identical to the remote player structure.
/// </summary>
public class LocalPlayer : Entity
{
    static NewMovement nm => NewMovement.Instance;
    static FistControl fc => FistControl.Instance;
    static GameObject cw => GunControl.Instance ? GunControl.Instance.currentWeapon : null;

    /// <summary> Team required for versus mechanics. </summary>
    public Team Team;
    /// <summary> Source playing the voice of the player. </summary>
    public AudioSource Voice = Create<AudioSource>("Player");

    /// <summary> Grappling hook position, zero if the hook is not currently in use. </summary>
    public Vector3 Hook;
    /// <summary> Entity of the item the player is currently holding in their hands. </summary>
    public Item Holding;

    /// <summary> Identifier of the displayed weapon. </summary>
    private byte weapon;
    /// <summary> Whether the current level is 4-4. </summary>
    private bool pyramid;

    public LocalPlayer() : base(Tools.Id.AccountId, EntityType.Player)
    {
        Events.OnLoad += () =>
        {
            Plugin.Instance.StartCoroutine(SyncDelayed());
            Recolor();
        };
        Events.OnHandChange += () =>
        {
            SyncSuit();
            Recolor();
        };
        Events.OnTeamChange += () =>
        {
            if (!nm) return;
            var shine = nm.transform.Find("Point Light");
            if (shine && shine.TryGetComponent(out Light light)) light.color = LobbyController.Offline ? Color.white : Team.Color();
        };
    }

    #region snapshot

    public override int BufferSize => 42;

    public override void Write(Writer w)
    {
        if (!nm)
        {
            w.Vector(Vector3.zero);
            w.Vector(Hook);
            w.Float(0f);
            w.Float(0f);
            w.Byte(0);
            w.Byte(0);
            w.Player(Team, weapon, Emotes.Current, Emotes.Rps, UI.Chat.Shown);
            w.Bools(false, false, false, false, false, false, Hook != Vector3.zero, fc && fc.shopping);
            return;
        }

        bool sliding = nm.sliding || (pyramid && nm.transform.position.y > 610f && nm.transform.position.y < 611f);
        var cam = CameraController.Instance;
        var gc = nm.gc;
        var charges = WeaponCharges.Instance;

        w.Vector(nm.transform.position - Vector3.up * (sliding ? .3f : 1.5f));
        w.Vector(Hook);

        w.Float(nm.transform.eulerAngles.y);
        w.Float(135f - Mathf.Max(cam ? cam.rotationX : 0f, -45f));

        w.Byte((byte)Mathf.Clamp(nm.hp, 0, 255));
        w.Byte((byte)Mathf.Clamp(charges ? Mathf.Floor(charges.raicharge * 2f) : 0f, 0f, 255f));

        w.Player(Team, weapon, Emotes.Current, Emotes.Rps, UI.Chat.Shown);
        w.Bools(
            nm.walking,
            sliding,
            gc && !gc.onGround,
            gc && gc.heavyFall,
            nm.boost && !sliding,
            nm.ridingRocket,
            Hook != Vector3.zero,
            fc && fc.shopping);
    }

    public override void Read(Reader r) { }

    #endregion
    #region logic

    public override void Create() { }

    public override void Assign(Agent agent) { }

    public override void Update(float delta) { }

    public override void Damage(Reader r)
    {
        if (!LobbyConfig.PvPAllowed || !nm) return;
        float raw = r.Float();
        if (!float.IsFinite(raw) || raw <= 0f) return;

        int damage = Mathf.CeilToInt(Mathf.Clamp(raw, 0f, 1000f) * 3f);

        nm.GetHurt(damage, damage <= 3, ignoreInvincibility: damage >= 3);

        if (damage >= 4) nm.ForceAddAntiHP(damage * 2, true, true, true);

        if (Version.DEBUG) Log.Debug($"[ENTS] Received {damage} damage");
    }

    public override void Killed(Reader r, int left) { }

    #endregion
    #region other

    /// <summary> Synchronizes the suit in half a second after being called. </summary>
    public IEnumerator SyncDelayed()
    {
        yield return new WaitForSeconds(.5f);
        SyncSuit();
    }

    /// <summary> Synchronizes the suit and custom weapon colors. </summary>
    public void SyncSuit()
    {
        if (LobbyController.Offline) return;

        Renderer renderer = null;
        bool custom = (cw?.GetComponentInChildren<GunColorGetter>()?.TryGetComponent(out renderer) ?? false)
            && renderer.sharedMaterial != null
            && renderer.sharedMaterial.name.Contains("Custom");

        Networking.Send(PacketType.Style, custom ? 25 : 13, w =>
        {
            w.Id(Id);
            w.Int(Shop.SelectedHat);
            w.Int(Shop.SelectedJacket);

            w.Bool(custom);
            if (custom) renderer.Properties(b =>
            {
                w.Color(b.GetColor("_CustomColor1"));
                w.Color(b.GetColor("_CustomColor2"));
                w.Color(b.GetColor("_CustomColor3"));
            });
        });
    }

    /// <summary> Recolors the hands seen in first person and caches some values. </summary>
    public void Recolor()
    {
        var weaponObj = cw;
        var main = weaponObj && weaponObj.transform.childCount > 0 ? weaponObj.transform.GetChild(0).Find("RightArm") : null;
        var mainSmr = main ? main.GetComponentInChildren<SkinnedMeshRenderer>() : null;
        if (mainSmr && mainSmr.material) mainSmr.material.mainTexture = ModAssets.HandTexture(0);

        var feed = fc ? fc.transform.Find("Arm Blue(Clone)") : null;
        var feedSmr = feed ? feed.GetComponentInChildren<SkinnedMeshRenderer>() : null;
        if (feedSmr && feedSmr.material) feedSmr.material.mainTexture = ModAssets.HandTexture(1);

        var knkl = fc ? fc.transform.Find("Arm Red(Clone)") : null;
        var knklSmr = knkl ? knkl.GetComponentInChildren<SkinnedMeshRenderer>() : null;
        if (knklSmr && knklSmr.material) knklSmr.material.mainTexture = ModAssets.HandTexture(2);

        var type = Entities.Weapons.Type(weaponObj);

        weapon = type == EntityType.None ? (byte)0xFF : type - EntityType.RevolverBlue;
        pyramid = Scene == "Level 4-4";
    }

    #endregion
}
