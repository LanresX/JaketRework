namespace Jaket.Net.Types;

using HarmonyLib;
using UnityEngine;

using Jaket.Assets;
using Jaket.Content;
using Jaket.IO;

/// <summary> Abstract entity of any item type, except books. </summary>
public abstract class Item : OwnableEntity
{
    Agent agent;
    Float posX, posY, posZ, rotX, rotY, rotZ;
    Cache<RemotePlayer> player;
    Rigidbody rb;
    ItemIdentifier itemId;

    /// <summary> Whether the player is holding the item. </summary>
    private bool holding;
    /// <summary> Whether the item is placed on an altar. </summary>
    private bool placed;

    public Item(uint id, EntityType type) : base(id, type) { }

    #region snapshot

    public override int BufferSize => 35;

    public override void Write(Writer w)
    {
        WriteOwner(ref w);

        if (IsOwner)
        {
            w.Vector(agent ? agent.Position : Vector3.zero);
            w.Vector(agent ? agent.Rotation : Vector3.zero);

            w.Bool(itemId && itemId.pickedUp);
            w.Bool(itemId && itemId.Placed());
        }
        else
        {
            w.Floats(posX, posY, posZ);
            w.Floats(rotX, rotY, rotZ);

            w.Bool(holding);
            w.Bool(placed);
        }
    }

    public override void Read(Reader r)
    {
        if (ReadOwner(ref r)) return;

        r.Floats(ref posX, ref posY, ref posZ);
        r.Floats(ref rotX, ref rotY, ref rotZ);

        holding = r.Bool();
        placed = r.Bool();
    }

    #endregion
    #region logic

    public abstract Vector3 HoldRotation { get; }

    public override void Create()
    {
        var obj = Entities.Items.Make(Type, new(posX.Init, posY.Init, posZ.Init));
        if (obj) Assign(obj.AddComponent<Agent>());
    }

    public override void Assign(Agent agent)
    {
        (this.agent = agent).Patron = this;

        agent.Get(out rb, true);
        agent.Get(out itemId);

        OnTransfer = () =>
        {
            player = Owner;
            if (IsOwner)
            {
                if (rb && (!itemId || (!itemId.pickedUp && !itemId.Placed()))) rb.isKinematic = false;
                return;
            }

            if (rb) rb.isKinematic = true;
            if (Networking.LocalPlayer.Holding == this)
            {
                Networking.LocalPlayer.Holding = null;
                var punch = FistControl.Instance?.currentPunch;
                if (punch)
                {
                    punch.ForceThrow();
                    punch.PlaceHeldObject([], null);
                }
            }
        };

        if (itemId)
        {
            itemId.onPickUp ??= new();
            itemId.onPickUp.onActivate ??= new();

            itemId.onPickUp.onActivate.AddListener(() =>
            {
                TakeOwnage();
                if (IsOwner) Networking.LocalPlayer.Holding = this;
            });
        }

        OnTransfer();
    }

    public override void Update(float delta)
    {
        if (IsOwner)
        {
            if (Networking.LocalPlayer.Holding == this && itemId && !itemId.pickedUp)
                Networking.LocalPlayer.Holding = null;
            return;
        }
        if (!agent || !itemId) return;

        var doll = player.Value != null && player.Value.Health > 0 ? player.Value.Doll : null;
        bool useHold = holding && doll != null;

        agent.Position = useHold ? doll.HoldPosition                                                       : new(posX.Get(delta),      posY.Get(delta),      posZ.Get(delta)     );
        agent.Rotation = useHold ? (doll.HookRoot ? doll.HookRoot.eulerAngles : Vector3.zero) + HoldRotation : new(rotX.GetAngle(delta), rotY.GetAngle(delta), rotZ.GetAngle(delta));

        agent.Scale     = useHold == itemId.reverseTransformSettings ? itemId.putDownScale : Vector3.one;
        itemId.pickedUp = useHold;

        if (!placed && itemId.Placed())
        {
            var zones = agent.GetComponentsInParent<ItemPlaceZone>();

            agent.Parent = null;
            zones.Each(z => z.CheckItem());

            itemId.ipz = null;
        }
        if (placed && !itemId.Placed()) Physics.OverlapSphere(agent.Position, .5f, 1 << 22).Each(
            c => c.gameObject.layer == 22, // item
            c =>
            {
                var zones = c.GetComponents<ItemPlaceZone>();
                if (zones.Length > 0)
                {
                    agent.Parent = c.transform;
                    zones.Each(z => z.CheckItem());
                }
            });
    }

    public override void Damage(Reader r) { }

    public override void Killed(Reader r, int left)
    {
        if (Hidden) return;
        Hidden = true;
        if (Networking.LocalPlayer.Holding == this) Networking.LocalPlayer.Holding = null;
        var pos = agent ? agent.Position : Vector3.zero;
        if (agent) Dest(agent.gameObject);

        if (left >= 1 && r.Bool())
            Physics.OverlapSphere(pos, 5f, 1 << 22).Each(c => c.transform.Find("../ThatExplosionGif")?.gameObject.SetActive(true));

        if (left >= 2 && r.Bool())
            GameAssets.Prefab("p/Environment/HotSand.prefab", p => Inst(p, new(8.25f, -8.25f, 74.25f), null));
    }

    #endregion
    #region harmony

    [HarmonyPatch(typeof(ItemIdentifier), MethodType.Constructor)]
    [HarmonyPrefix]
    static void Start(ItemIdentifier __instance) => Events.Post(() =>
    {
        if (__instance) Entities.Items.Sync(__instance.gameObject, true);
    });

    #endregion
}
