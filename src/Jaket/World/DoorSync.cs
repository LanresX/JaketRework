namespace Jaket.World;

using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

using Jaket.Content;
using Jaket.IO;
using Jaket.Net;
using Jaket.Net.Endpoints;

/// <summary> Synchronizes door open/close/lock/unlock events across all players in the lobby. </summary>
public static class DoorSync
{
    public const byte OP_OPEN = 0;
    public const byte OP_CLOSE = 1;
    public const byte OP_LOCK = 2;
    public const byte OP_UNLOCK = 3;
    public const byte OP_LOCK_OPEN = 4;
    public const byte OP_LOCK_CLOSE = 5;
    public const byte OP_SIMPLE_OPEN = 6;
    public const byte OP_REQUEST_ALL = 0xFE;

    private const float DEDUP_WINDOW = 0.25f;

    private struct DoorState
    {
        public byte Op;
        public byte Flags;
        public float Time;
    }

    private static readonly Dictionary<uint, Door> doorsByKey = new();
    private static readonly Dictionary<Door, uint> keysByDoor = new();
    private static readonly Dictionary<uint, DoorState> lastStates = new();
    private static readonly List<uint> stateOrder = new();
    private static bool indexed;
    private static bool applyingRemote;
    private static int suppressDepth;
    private static int openDepth;

    /// <summary> Suppresses outgoing DoorSync packets while remote systems (e.g. AltarSync) manipulate doors. </summary>
    public static bool SuppressEmit => suppressDepth > 0;

    /// <summary> Increments door emit suppression depth. </summary>
    public static void PushSuppress() => suppressDepth++;

    /// <summary> Decrements door emit suppression depth. </summary>
    public static void PopSuppress()
    {
        if (suppressDepth > 0) suppressDepth--;
    }

    /// <summary> Subscribes to scene and lobby lifecycle events. </summary>
    public static void Load()
    {
        Events.OnLoad += () =>
        {
            Clear();
            if (LobbyController.Online && Scene != "Main Menu")
            {
                EnsureIndexed();
                if (!LobbyController.IsOwner) RequestAll();
            }
        };
        Events.OnLobbyEnter += Clear;
        Events.OnMainMenuLoad += Clear;
    }

    /// <summary> Clears cached door mappings and recorded states for the current scene. </summary>
    public static void Clear()
    {
        doorsByKey.Clear();
        keysByDoor.Clear();
        lastStates.Clear();
        stateOrder.Clear();
        indexed = false;
        applyingRemote = false;
        suppressDepth = 0;
        openDepth = 0;
    }

    private static void EnsureIndexed()
    {
        if (indexed) return;
        indexed = true;

        var all = ResFind<Door>();
        for (int i = 0; i < all.Length; i++)
            RegisterDoor(all[i], out _);
    }

    private static bool RegisterDoor(Door door, out uint key)
    {
        if (!door || !IsReal(door))
        {
            key = 0;
            return false;
        }
        if (keysByDoor.TryGetValue(door, out key)) return true;

        key = ComputeKey(door);
        // Resolve rare identical path collisions deterministically.
        while (doorsByKey.TryGetValue(key, out var existing) && existing) key++;

        doorsByKey[key] = door;
        keysByDoor[door] = key;
        return true;
    }

    private static void RecordState(uint key, DoorState st)
    {
        if (lastStates.ContainsKey(key)) stateOrder.Remove(key);
        lastStates[key] = st;
        stateOrder.Add(key);
    }

    private static uint ComputeKey(Door door)
    {
        var tr = door.transform;
        string path = $"{tr.name}[{tr.GetSiblingIndex()}]";
        var parent = tr.parent;
        while (parent != null)
        {
            path = $"{parent.name}[{parent.GetSiblingIndex()}]/{path}";
            parent = parent.parent;
        }

        // FNV-1a 32-bit hash over full hierarchy path + sibling indices.
        uint hash = 2166136261u;
        for (int i = 0; i < path.Length; i++)
        {
            hash ^= path[i];
            hash *= 16777619u;
        }
        return hash;
    }

    private static void EmitLocal(Door door, byte op, byte flags = 0)
    {
        if (LobbyController.Offline || applyingRemote || SuppressEmit || Networking.Loading || !door || !IsReal(door)) return;

        EnsureIndexed();
        if (!keysByDoor.TryGetValue(door, out uint key) && !RegisterDoor(door, out key)) return;

        float now = Time.time;
        if (lastStates.TryGetValue(key, out var prev) && prev.Op == op && prev.Flags == flags && now - prev.Time < DEDUP_WINDOW)
            return;

        RecordState(key, new DoorState { Op = op, Flags = flags, Time = now });

        Networking.Send(PacketType.DoorSync, 6, w =>
        {
            w.Byte(op);
            w.Id(key);
            w.Byte(flags);
        });
    }

    private static void RequestAll()
    {
        Networking.Send(PacketType.DoorSync, 1, w => w.Byte(OP_REQUEST_ALL));
    }

    /// <summary> Processes an incoming DoorSync packet on host or client. </summary>
    public static void Read(Reader r, P2PConnection sender = null, bool relay = false)
    {
        if (r.Remaining < 1) return;
        byte op = r.Byte();
        if (op == OP_REQUEST_ALL)
        {
            if (LobbyController.IsOwner && sender != null) SendAllTo(sender);
            return;
        }

        if (r.Remaining < 5) return;
        uint key = r.Id();
        byte flags = r.Byte();

        if (op > OP_SIMPLE_OPEN) return;

        EnsureIndexed();
        RecordState(key, new DoorState { Op = op, Flags = flags, Time = Time.time });

        if (!doorsByKey.TryGetValue(key, out var door) || !door)
        {
            indexed = false;
            EnsureIndexed();
            doorsByKey.TryGetValue(key, out door);
        }
        if (door) Apply(door, op, flags);

        if (relay && LobbyController.IsOwner)
        {
            Networking.Send(PacketType.DoorSync, 6, w =>
            {
                w.Byte(op);
                w.Id(key);
                w.Byte(flags);
            }, (data, size) => Networking.Connections.Each(c => c != sender, c => Networking.Send(c, data, size)));
        }
    }

    private static void SendAllTo(P2PConnection target)
    {
        for (int i = 0; i < stateOrder.Count; i++)
        {
            uint key = stateOrder[i];
            if (!lastStates.TryGetValue(key, out var st)) continue;
            Networking.Send(PacketType.DoorSync, 6, w =>
            {
                w.Byte(st.Op);
                w.Id(key);
                w.Byte(st.Flags);
            }, (data, size) => Networking.Send(target, data, size));
        }
    }

    private static void Apply(Door door, byte op, byte flags)
    {
        bool enemy = (flags & 1) != 0;
        bool skull = (flags & 2) != 0;
        bool force = (flags & 4) != 0;

        applyingRemote = true;
        try
        {
            switch (op)
            {
                case OP_OPEN: door.Open(enemy, skull); break;
                case OP_CLOSE: door.Close(force); break;
                case OP_LOCK: door.Lock(); break;
                case OP_UNLOCK: door.Unlock(); break;
                case OP_LOCK_OPEN: door.LockOpen(); break;
                case OP_LOCK_CLOSE: door.LockClose(); break;
                case OP_SIMPLE_OPEN: door.SimpleOpenOverride(); break;
            }
        }
        finally
        {
            applyingRemote = false;
        }
    }

    #region harmony

    [HarmonyPatch(typeof(Door), nameof(Door.Open))]
    [HarmonyPrefix]
    static void BeforeOpen() => openDepth++;

    [HarmonyPatch(typeof(Door), nameof(Door.Open))]
    [HarmonyPostfix]
    static void OnOpen(Door __instance, bool enemy, bool skull)
    {
        byte flags = (byte)((enemy ? 1 : 0) | (skull ? 2 : 0));
        EmitLocal(__instance, OP_OPEN, flags);
    }

    [HarmonyPatch(typeof(Door), nameof(Door.Open))]
    [HarmonyFinalizer]
    static void AfterOpenFinal()
    {
        if (openDepth > 0) openDepth--;
    }

    [HarmonyPatch(typeof(Door), nameof(Door.Close))]
    [HarmonyPostfix]
    static void OnClose(Door __instance, bool force)
    {
        if (openDepth > 0) return;
        EmitLocal(__instance, OP_CLOSE, (byte)(force ? 4 : 0));
    }

    [HarmonyPatch(typeof(Door), nameof(Door.Lock))]
    [HarmonyPostfix]
    static void OnLock(Door __instance) => EmitLocal(__instance, OP_LOCK);

    [HarmonyPatch(typeof(Door), nameof(Door.Unlock))]
    [HarmonyPostfix]
    static void OnUnlock(Door __instance) => EmitLocal(__instance, OP_UNLOCK);

    [HarmonyPatch(typeof(Door), nameof(Door.LockOpen))]
    [HarmonyPostfix]
    static void OnLockOpen(Door __instance) => EmitLocal(__instance, OP_LOCK_OPEN);

    [HarmonyPatch(typeof(Door), nameof(Door.LockClose))]
    [HarmonyPostfix]
    static void OnLockClose(Door __instance) => EmitLocal(__instance, OP_LOCK_CLOSE);

    [HarmonyPatch(typeof(Door), nameof(Door.SimpleOpenOverride))]
    [HarmonyPostfix]
    static void OnSimpleOpen(Door __instance) => EmitLocal(__instance, OP_SIMPLE_OPEN);

    #endregion
}
