namespace Jaket.World;

using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

using Jaket.Content;
using Jaket.IO;
using Jaket.Net;
using Jaket.Net.Endpoints;

/// <summary> Synchronizes ItemPlaceZone (altar/skull/torch placement) states and late-join snapshots. </summary>
public static class AltarSync
{
    public const byte OP_SET = 0x01;
    public const byte OP_REQUEST_ALL = 0xFE;

    private static readonly FieldInfo placedField = AccessTools.Field(typeof(ItemPlaceZone), "acceptedItemPlaced");
    private static readonly FieldInfo colField = AccessTools.Field(typeof(ItemPlaceZone), "col");

    private static readonly Dictionary<uint, ItemPlaceZone> altarsByKey = new();
    private static readonly Dictionary<ItemPlaceZone, uint> keysByAltar = new();
    private static readonly Dictionary<uint, bool> lastStates = new();
    private static bool indexed;
    private static bool applyingRemote;

    /// <summary> Subscribes to scene and lobby lifecycle events. </summary>
    public static void Load()
    {
        Events.OnLoad += () =>
        {
            Clear();
            if (LobbyController.Online && Scene != "Main Menu")
            {
                EnsureIndexed();
                if (!LobbyController.IsOwner)
                {
                    Events.Post(() =>
                    {
                        if (LobbyController.Online && !LobbyController.IsOwner && Scene != "Main Menu")
                        {
                            EnsureIndexed();
                            Networking.Send(PacketType.AltarSync, 1, w => w.Byte(OP_REQUEST_ALL));
                        }
                    });
                }
            }
        };
        Events.OnLobbyEnter += Clear;
        Events.OnMainMenuLoad += Clear;
    }

    /// <summary> Clears cached altar mappings and recorded states for the current scene. </summary>
    public static void Clear()
    {
        altarsByKey.Clear();
        keysByAltar.Clear();
        lastStates.Clear();
        indexed = false;
        applyingRemote = false;
    }

    private static void EnsureIndexed()
    {
        if (indexed) return;
        indexed = true;

        var all = ResFind<ItemPlaceZone>();
        for (int i = 0; i < all.Length; i++)
            RegisterAltar(all[i], out _);
    }

    private static bool RegisterAltar(ItemPlaceZone zone, out uint key)
    {
        if (!zone || !IsReal(zone))
        {
            key = 0;
            return false;
        }
        if (keysByAltar.TryGetValue(zone, out key)) return true;

        key = ComputeKey(zone);
        while (altarsByKey.TryGetValue(key, out var existing) && existing) key++;

        altarsByKey[key] = zone;
        keysByAltar[zone] = key;
        return true;
    }

    private static uint ComputeKey(ItemPlaceZone zone)
    {
        var tr = zone.transform;
        string path = $"{tr.name}[{tr.GetSiblingIndex()}]|{(int)zone.acceptedItemType}";
        var parent = tr.parent;
        while (parent != null)
        {
            path = $"{parent.name}[{parent.GetSiblingIndex()}]/{path}";
            parent = parent.parent;
        }

        uint hash = 2166136261u;
        for (int i = 0; i < path.Length; i++)
        {
            hash ^= path[i];
            hash *= 16777619u;
        }
        return hash;
    }

    private static bool GetPlaced(ItemPlaceZone zone) =>
        zone && placedField != null && (bool)placedField.GetValue(zone);

    private static void EmitLocal(ItemPlaceZone zone, bool placed)
    {
        if (LobbyController.Offline || applyingRemote || Networking.Loading || !zone || !IsReal(zone)) return;

        EnsureIndexed();
        if (!keysByAltar.TryGetValue(zone, out uint key) && !RegisterAltar(zone, out key)) return;

        lastStates[key] = placed;

        Networking.Send(PacketType.AltarSync, 6, w =>
        {
            w.Byte(OP_SET);
            w.Id(key);
            w.Bool(placed);
        });
    }

    /// <summary> Processes an incoming AltarSync packet on host or client. </summary>
    public static void Read(Reader r, P2PConnection sender = null, bool relay = false)
    {
        if (r.Remaining < 1) return;
        byte op = r.Byte();
        if (op == OP_REQUEST_ALL)
        {
            if (LobbyController.IsOwner && sender != null) SendAllTo(sender);
            return;
        }
        if (op != OP_SET || r.Remaining < 5) return;

        uint key = r.Id();
        bool placed = r.Bool();

        EnsureIndexed();
        lastStates[key] = placed;

        if (!altarsByKey.TryGetValue(key, out var zone) || !zone)
        {
            indexed = false;
            EnsureIndexed();
            altarsByKey.TryGetValue(key, out zone);
        }
        if (zone) Apply(zone, placed);

        if (relay && LobbyController.IsOwner)
        {
            Networking.Send(PacketType.AltarSync, 6, w =>
            {
                w.Byte(OP_SET);
                w.Id(key);
                w.Bool(placed);
            }, (data, size) => Networking.Connections.Each(c => c != sender, c => Networking.Send(c, data, size)));
        }
    }

    private static void SendAllTo(P2PConnection target)
    {
        foreach (var kv in lastStates)
        {
            uint key = kv.Key;
            bool placed = kv.Value;
            Networking.Send(PacketType.AltarSync, 6, w =>
            {
                w.Byte(OP_SET);
                w.Id(key);
                w.Bool(placed);
            }, (data, size) => Networking.Send(target, data, size));
        }
    }

    private static void Apply(ItemPlaceZone zone, bool placed)
    {
        if (GetPlaced(zone) == placed) return;

        applyingRemote = true;
        DoorSync.PushSuppress();
        try
        {
            placedField?.SetValue(zone, placed);

            var col = colField?.GetValue(zone) as Collider;
            if (col) col.enabled = !placed;

            if (zone.activateOnSuccess != null)
            {
                for (int i = 0; i < zone.activateOnSuccess.Length; i++)
                    if (zone.activateOnSuccess[i]) zone.activateOnSuccess[i].SetActive(placed);
            }
            if (zone.deactivateOnSuccess != null)
            {
                for (int i = 0; i < zone.deactivateOnSuccess.Length; i++)
                    if (zone.deactivateOnSuccess[i]) zone.deactivateOnSuccess[i].SetActive(!placed);
            }
            if (zone.activateOnFailure != null)
            {
                for (int i = 0; i < zone.activateOnFailure.Length; i++)
                    if (zone.activateOnFailure[i]) zone.activateOnFailure[i].SetActive(false);
            }

            if (zone.doors != null)
            {
                for (int i = 0; i < zone.doors.Length; i++)
                {
                    var d = zone.doors[i];
                    if (!d) continue;
                    if (placed) d.Open(false, true);
                    else d.Close(false);
                }
            }
            if (zone.reverseDoors != null)
            {
                for (int i = 0; i < zone.reverseDoors.Length; i++)
                {
                    var d = zone.reverseDoors[i];
                    if (!d) continue;
                    if (placed) d.Close(false);
                    else d.Open(false, true);
                }
            }

            if (zone.arenaStatuses != null)
            {
                int delta = placed ? 1 : -1;
                for (int i = 0; i < zone.arenaStatuses.Length; i++)
                    if (zone.arenaStatuses[i]) zone.arenaStatuses[i].currentStatus += delta;
            }
            if (zone.reverseArenaStatuses != null)
            {
                int delta = placed ? -1 : 1;
                for (int i = 0; i < zone.reverseArenaStatuses.Length; i++)
                    if (zone.reverseArenaStatuses[i]) zone.reverseArenaStatuses[i].currentStatus += delta;
            }

            if (zone.altarElements != null && (!placed || !zone.hideEffects))
            {
                for (int i = 0; i < zone.altarElements.Length; i++)
                    if (zone.altarElements[i]) zone.altarElements[i].gameObject.SetActive(placed);
            }

            if (!zone.hideEffects)
            {
                if (placed && zone.soundOnActivated)
                    Object.Instantiate(zone.soundOnActivated, zone.transform.position, Quaternion.identity);
                else if (!placed && zone.soundOnDeactivated)
                    Object.Instantiate(zone.soundOnDeactivated, zone.transform.position, Quaternion.identity);

                if (zone.elementChangeEffect) zone.elementChangeEffect.Play();
            }
        }
        finally
        {
            DoorSync.PopSuppress();
            applyingRemote = false;
        }
    }

    #region harmony

    [HarmonyPatch(typeof(ItemPlaceZone), nameof(ItemPlaceZone.CheckItem))]
    [HarmonyPrefix]
    static void BeforeCheckItem(ItemPlaceZone __instance, out bool __state)
    {
        __state = !applyingRemote && GetPlaced(__instance);
    }

    [HarmonyPatch(typeof(ItemPlaceZone), nameof(ItemPlaceZone.CheckItem))]
    [HarmonyPostfix]
    static void AfterCheckItem(ItemPlaceZone __instance, bool __state)
    {
        if (applyingRemote || LobbyController.Offline || Networking.Loading) return;

        bool nowPlaced = GetPlaced(__instance);
        if (nowPlaced != __state) EmitLocal(__instance, nowPlaced);
    }

    #endregion
}
