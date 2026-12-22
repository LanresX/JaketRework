namespace Jaket.Net;

using HarmonyLib;
using Sandbox;
using Sandbox.Arm;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using ULTRAKILL.Cheats;
using UnityEngine;

using Jaket.Content;
using Jaket.IO;
using Jaket.Net.Endpoints;

/// <summary> Synchronizes Spawner Arm placements (props, enemies, tools), brushes, deletions, and late-join snapshots. </summary>
public static class SpawnerSync
{
    public const byte OP_PLACE = 0x01;
    public const byte OP_BRUSH = 0x02;
    public const byte OP_DESTROY = 0x03;
    public const byte OP_ACK = 0x04;
    public const byte OP_REQUEST = 0x05;

    private const uint TEMP_ID_BIT = 0x80000000u;
    private const int MAX_IDENTIFIER_LEN = 128;
    private const float REQUEST_COOLDOWN = 1.0f;

    private sealed class SpawnRecord
    {
        public uint SyncId;
        public bool IsBrush;
        public bool IsEnemy;
        public bool IsDynamic;
        public bool IsWater;
        public Vector3 Pos;
        public Vector3 Size;
        public Quaternion Rot;
        public string Identifier;
    }

    private struct RateBucket
    {
        public float Tokens;
        public float LastTime;

        public bool Allow(float now)
        {
            const float maxBurst = 40f;
            const float refillPerSec = 25f;

            if (LastTime <= 0f)
            {
                LastTime = now;
                Tokens = maxBurst;
            }
            else
            {
                Tokens = Mathf.Min(maxBurst, Tokens + (now - LastTime) * refillPerSec);
                LastTime = now;
            }

            if (Tokens < 1f) return false;
            Tokens -= 1f;
            return true;
        }
    }

    private static readonly FieldInfo currentObjectField = AccessTools.Field(typeof(ArmModeWithHeldPreview), "currentObject");
    private static readonly FieldInfo heldHostArmField = AccessTools.Field(typeof(ArmModeWithHeldPreview), "hostArm");
    private static readonly FieldInfo punchHashField = AccessTools.Field(typeof(ArmModeWithHeldPreview), "Punch");
    private static readonly MethodInfo handClosedMethod = AccessTools.Method(typeof(ArmModeWithHeldPreview), "HandClosedAnimationThing");
    private static readonly MethodInfo calcPosMethod = AccessTools.Method(typeof(PlaceMode), "CalculatePropPosition", new[] { typeof(PhysicsCastResult) });
    private static readonly MethodInfo calcRotMethod = AccessTools.Method(typeof(PlaceMode), "CalculatePropRotation", new[] { typeof(Vector3), typeof(Quaternion) });
    private static readonly FieldInfo destroyHostArmField = AccessTools.Field(typeof(DestroyMode), "hostArm");
    private static readonly FieldInfo spawnMenuDbField = AccessTools.Field(typeof(SpawnMenu), "objects");
    private static readonly FieldInfo saverDbField = AccessTools.Field(typeof(SandboxSaver), "objects");

    private static readonly Dictionary<string, SpawnableObject> catalog = new();
    private static readonly Dictionary<uint, GameObject> bySyncId = new();
    private static readonly Dictionary<GameObject, uint> toSyncId = new();
    private static readonly Dictionary<uint, SpawnRecord> hostRecords = new();
    private static readonly Dictionary<uint, RateBucket> rateLimits = new();
    private static readonly Dictionary<uint, float> requestTimes = new();

    private static uint nextSyncId = 1u;
    private static uint nextTempId = TEMP_ID_BIT + 1u;
    private static bool applyingRemote;

    /// <summary> Subscribes to scene and lobby lifecycle events. </summary>
    public static void Load()
    {
        Events.OnLoad += OnSceneLoad;
        Events.OnLobbyEnter += Clear;
        Events.OnMainMenuLoad += Clear;
        Events.OnLobbyAction += () =>
        {
            if (LobbyController.Offline) Clear();
        };
    }

    private static void OnSceneLoad()
    {
        Clear();
        if (LobbyController.Online && !LobbyController.IsOwner && Scene != "Main Menu")
            RequestSnapshot();
    }

    /// <summary> Clears all tracked Spawner Arm IDs and cached host records for the current scene. </summary>
    public static void Clear()
    {
        nextSyncId = 1u;
        nextTempId = TEMP_ID_BIT + 1u;
        applyingRemote = false;

        bySyncId.Clear();
        toSyncId.Clear();
        hostRecords.Clear();
        rateLimits.Clear();
        requestTimes.Clear();
    }

    private static void RequestSnapshot()
    {
        if (LobbyController.Offline || LobbyController.IsOwner) return;
        Networking.Send(PacketType.SpawnerSync, 1, w => w.Byte(OP_REQUEST));
    }

    private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
    private static bool IsFinite(Quaternion q) => IsFinite(q.x) && IsFinite(q.y) && IsFinite(q.z) && IsFinite(q.w);

    private static Quaternion SafeQuaternion(Quaternion q)
    {
        if (!IsFinite(q)) return Quaternion.identity;
        float sq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
        if (sq < 1e-6f) return Quaternion.identity;
        float inv = 1f / Mathf.Sqrt(sq);
        return new Quaternion(q.x * inv, q.y * inv, q.z * inv, q.w * inv);
    }

    private static bool CheckRate(uint sender)
    {
        rateLimits.TryGetValue(sender, out var bucket);
        bool ok = bucket.Allow(Time.realtimeSinceStartup);
        rateLimits[sender] = bucket;
        return ok;
    }

    #region catalog

    private static void RegisterArray(SpawnableObject[] arr)
    {
        if (arr == null) return;
        for (int i = 0; i < arr.Length; i++)
        {
            var so = arr[i];
            if (so && !string.IsNullOrEmpty(so.identifier))
                catalog[so.identifier] = so;
        }
    }

    private static void RegisterDatabase(SpawnableObjectsDatabase db)
    {
        if (!db) return;
        RegisterArray(db.enemies);
        RegisterArray(db.objects);
        RegisterArray(db.sandboxTools);
        RegisterArray(db.sandboxObjects);
        RegisterArray(db.specialSandbox);
        RegisterArray(db.unlockables);
        RegisterArray(db.debug);
    }

    private static void RebuildCatalog()
    {
        if (SpawnMenu.Instance && spawnMenuDbField?.GetValue(SpawnMenu.Instance) is SpawnableObjectsDatabase smDb)
            RegisterDatabase(smDb);

        if (SandboxSaver.Instance && saverDbField?.GetValue(SandboxSaver.Instance) is SpawnableObjectsDatabase ssDb)
            RegisterDatabase(ssDb);

        var dbs = Resources.FindObjectsOfTypeAll<SpawnableObjectsDatabase>();
        for (int i = 0; i < dbs.Length; i++) RegisterDatabase(dbs[i]);

        var all = Resources.FindObjectsOfTypeAll<SpawnableObject>();
        for (int i = 0; i < all.Length; i++)
        {
            var so = all[i];
            if (so && !string.IsNullOrEmpty(so.identifier) && !catalog.ContainsKey(so.identifier))
                catalog[so.identifier] = so;
        }
    }

    private static SpawnableObject FindSpawnable(string identifier)
    {
        if (string.IsNullOrEmpty(identifier)) return null;
        if (catalog.TryGetValue(identifier, out var cached) && cached && cached.gameObject)
            return cached;

        RebuildCatalog();
        if (catalog.TryGetValue(identifier, out cached) && cached && cached.gameObject)
            return cached;

        Log.Warning($"[SPWN] Spawnable '{identifier}' not found in local database");
        return null;
    }

    #endregion
    #region local spawn & tracking

    private static void Track(uint syncId, GameObject obj)
    {
        if (!obj || syncId == 0u) return;
        bySyncId[syncId] = obj;
        toSyncId[obj] = syncId;
    }

    private static void Untrack(uint syncId)
    {
        if (bySyncId.TryGetValue(syncId, out var obj))
        {
            bySyncId.Remove(syncId);
            if (!ReferenceEquals(obj, null)) toSyncId.Remove(obj);
        }
        hostRecords.Remove(syncId);
    }

    private static GameObject SpawnPlaceLocal(SpawnableObject spawnable, Vector3 pos, Quaternion rot, bool isDynamic)
    {
        if (!spawnable || !spawnable.gameObject) return null;

        bool isEnemy = spawnable.spawnableObjectType == SpawnableObject.SpawnableObjectDataType.Enemy;
        var obj = Inst(spawnable.gameObject, pos, rot);
        if (!obj) return null;

        if (obj.TryGetComponent<SandboxProp>(out var prop))
            prop.sourceObject = spawnable;

        if (isEnemy)
        {
            var esi = obj.GetComponent<EnemySpawnableInstance>() ?? obj.AddComponent<EnemySpawnableInstance>();
            esi.sourceObject = spawnable;
            PresenceController.Instance?.AddToStatInt("sandbox_spawned_enemies", 1);
            SandboxNavmesh.Instance?.EnsurePositionWithinBounds(obj.transform.position);
        }
        else
        {
            PresenceController.Instance?.AddToStatInt("sandbox_spawned_props", 1);
        }

        if (obj.TryGetComponent<SpawnableInstance>(out var si))
        {
            si.frozen = !isEnemy && !isDynamic;
            if (spawnable.defaultSettings != null && spawnable.defaultSettings.Length > 0)
                si.ApplyAlterOptions(spawnable.defaultSettings);
        }

        obj.SetActive(true);

        if (!isEnemy && obj.TryGetComponent<Rigidbody>(out var rb))
        {
            rb.isKinematic = !isDynamic;
            if (spawnable.spawnableType == SpawnableType.SimpleSpawn && !isDynamic && prop)
                SandboxNavmesh.Instance?.MarkAsDirty(prop);
        }

        return obj;
    }

    private static GameObject SpawnBrushLocal(SpawnableObject spawnable, Vector3 origin, Vector3 size, bool isDynamic, bool isWater)
    {
        if (!spawnable || !spawnable.gameObject) return null;

        GameObject obj;
        bool prev = applyingRemote;
        applyingRemote = true;
        try
        {
            obj = SandboxUtils.CreateFinalBlock(spawnable, origin, size, isWater);
        }
        finally
        {
            applyingRemote = prev;
        }
        if (!obj) return null;

        if (obj.TryGetComponent<BrushBlock>(out var brush))
        {
            var si = obj.GetComponent<SpawnableInstance>();
            if (si)
            {
                si.frozen = !isDynamic;
                if (!isDynamic) SandboxNavmesh.Instance?.MarkAsDirty(si);
            }
            if (brush.TryGetComponent<Rigidbody>(out var rb))
                rb.isKinematic = !isDynamic;
        }

        return obj;
    }

    private static void DestroyLocalObject(GameObject obj)
    {
        if (!obj) return;
        if (obj.TryGetComponent<SpawnableInstance>(out var si))
            SandboxNavmesh.Instance?.MarkAsDirty(si);
        Dest(obj);
    }

    #endregion
    #region networking

    private static void SendPlacePacket(P2PConnection target, P2PConnection exclude, uint syncId, bool isEnemy, bool isDynamic, Vector3 pos, Quaternion rot, string identifier)
    {
        int idBytes = Encoding.UTF8.GetByteCount(identifier ?? "");
        int size = 1 + 4 + 1 + 1 + 12 + 16 + 2 + idBytes;

        void Write(Writer w)
        {
            w.Byte(OP_PLACE);
            w.Id(syncId);
            w.Bool(isEnemy);
            w.Bool(isDynamic);
            w.Vector(pos);
            w.Float(rot.x);
            w.Float(rot.y);
            w.Float(rot.z);
            w.Float(rot.w);
            w.LongString(identifier);
        }

        if (target != null)
            Networking.Send(PacketType.SpawnerSync, size, Write, (data, len) => Networking.Send(target, data, len));
        else if (exclude != null)
            Networking.Send(PacketType.SpawnerSync, size, Write, (data, len) => Networking.Connections.Each(c => { if (c != exclude) Networking.Send(c, data, len); }));
        else
            Networking.Send(PacketType.SpawnerSync, size, Write);
    }

    private static void SendBrushPacket(P2PConnection target, P2PConnection exclude, uint syncId, bool isDynamic, bool isWater, Vector3 origin, Vector3 blockSize, string identifier)
    {
        int idBytes = Encoding.UTF8.GetByteCount(identifier ?? "");
        int size = 1 + 4 + 1 + 1 + 12 + 12 + 2 + idBytes;

        void Write(Writer w)
        {
            w.Byte(OP_BRUSH);
            w.Id(syncId);
            w.Bool(isDynamic);
            w.Bool(isWater);
            w.Vector(origin);
            w.Vector(blockSize);
            w.LongString(identifier);
        }

        if (target != null)
            Networking.Send(PacketType.SpawnerSync, size, Write, (data, len) => Networking.Send(target, data, len));
        else if (exclude != null)
            Networking.Send(PacketType.SpawnerSync, size, Write, (data, len) => Networking.Connections.Each(c => { if (c != exclude) Networking.Send(c, data, len); }));
        else
            Networking.Send(PacketType.SpawnerSync, size, Write);
    }

    private static void SendDestroyPacket(P2PConnection exclude, uint syncId)
    {
        void Write(Writer w)
        {
            w.Byte(OP_DESTROY);
            w.Id(syncId);
        }

        if (exclude != null)
            Networking.Send(PacketType.SpawnerSync, 5, Write, (data, len) => Networking.Connections.Each(c => { if (c != exclude) Networking.Send(c, data, len); }));
        else
            Networking.Send(PacketType.SpawnerSync, 5, Write);
    }

    private static void SendAck(P2PConnection target, uint tempId, uint syncId)
    {
        Networking.Send(PacketType.SpawnerSync, 9, w =>
        {
            w.Byte(OP_ACK);
            w.Id(tempId);
            w.Id(syncId);
        }, (data, len) => Networking.Send(target, data, len));
    }

    /// <summary> Processes incoming SpawnerSync packets on the host and relays them to all other clients. </summary>
    public static void ReadServer(P2PConnection con, uint sender, Reader r)
    {
        if (!LobbyController.IsOwner || con == null || r.Remaining < 1) return;

        byte op = r.Byte();
        if (op == OP_REQUEST)
        {
            float now = Time.realtimeSinceStartup;
            if (requestTimes.TryGetValue(sender, out float last) && now - last < REQUEST_COOLDOWN) return;
            requestTimes[sender] = now;

            foreach (var rec in hostRecords.Values)
            {
                if (rec.IsEnemy) continue;
                if (!bySyncId.TryGetValue(rec.SyncId, out var obj) || !obj) continue;
                if (rec.IsBrush)
                    SendBrushPacket(con, null, rec.SyncId, rec.IsDynamic, rec.IsWater, rec.Pos, rec.Size, rec.Identifier);
                else
                    SendPlacePacket(con, null, rec.SyncId, false, rec.IsDynamic, rec.Pos, rec.Rot, rec.Identifier);
            }
            return;
        }

        if (!CheckRate(sender)) return;

        if (op == OP_PLACE)
        {
            if (r.Remaining < 36) return;
            uint tempId = r.Id();
            bool isEnemy = r.Bool();
            bool isDynamic = r.Bool();
            var pos = r.Vector();
            var rot = SafeQuaternion(new Quaternion(r.Float(), r.Float(), r.Float(), r.Float()));
            string id = r.LongString();

            if (!IsFinite(pos) || string.IsNullOrEmpty(id) || id.Length > MAX_IDENTIFIER_LEN) return;

            var spawnable = FindSpawnable(id);
            if (!spawnable) return;

            GameObject obj;
            applyingRemote = true;
            try
            {
                obj = SpawnPlaceLocal(spawnable, pos, rot, isDynamic);
            }
            finally
            {
                applyingRemote = false;
            }
            if (!obj) return;

            uint syncId = nextSyncId++;
            Track(syncId, obj);
            if (!isEnemy)
            {
                hostRecords[syncId] = new SpawnRecord
                {
                    SyncId = syncId,
                    IsBrush = false,
                    IsEnemy = false,
                    IsDynamic = isDynamic,
                    Pos = pos,
                    Rot = rot,
                    Identifier = id
                };
            }

            if (tempId != 0u) SendAck(con, tempId, syncId);
            SendPlacePacket(null, con, syncId, isEnemy, isDynamic, pos, rot, id);
            Log.Info($"[SPWN] Client {sender} placed '{id}' (syncId={syncId})");
        }
        else if (op == OP_BRUSH)
        {
            if (r.Remaining < 32) return;
            uint tempId = r.Id();
            bool isDynamic = r.Bool();
            bool isWater = r.Bool();
            var origin = r.Vector();
            var size = r.Vector();
            string id = r.LongString();

            if (!IsFinite(origin) || !IsFinite(size) || string.IsNullOrEmpty(id) || id.Length > MAX_IDENTIFIER_LEN) return;

            var spawnable = FindSpawnable(id);
            if (!spawnable) return;

            var obj = SpawnBrushLocal(spawnable, origin, size, isDynamic, isWater);
            if (!obj) return;

            uint syncId = nextSyncId++;
            Track(syncId, obj);
            hostRecords[syncId] = new SpawnRecord
            {
                SyncId = syncId,
                IsBrush = true,
                IsDynamic = isDynamic,
                IsWater = isWater,
                Pos = origin,
                Size = size,
                Identifier = id
            };

            if (tempId != 0u) SendAck(con, tempId, syncId);
            SendBrushPacket(null, con, syncId, isDynamic, isWater, origin, size, id);
            Log.Info($"[SPWN] Client {sender} built brush '{id}' (syncId={syncId})");
        }
        else if (op == OP_DESTROY)
        {
            if (r.Remaining < 4) return;
            uint syncId = r.Id();
            if (bySyncId.TryGetValue(syncId, out var obj))
            {
                Untrack(syncId);
                DestroyLocalObject(obj);
            }
            else
            {
                hostRecords.Remove(syncId);
            }
            SendDestroyPacket(con, syncId);
        }
    }

    /// <summary> Processes incoming SpawnerSync packets on clients. </summary>
    public static void ReadClient(Reader r)
    {
        if (LobbyController.IsOwner || r.Remaining < 1) return;

        byte op = r.Byte();
        if (op == OP_ACK)
        {
            if (r.Remaining < 8) return;
            uint tempId = r.Id();
            uint syncId = r.Id();
            if (bySyncId.TryGetValue(tempId, out var obj))
            {
                bySyncId.Remove(tempId);
                if (obj) Track(syncId, obj);
            }
            return;
        }
        if (op == OP_PLACE)
        {
            if (r.Remaining < 36) return;
            uint syncId = r.Id();
            r.Bool(); // isEnemy (derived from local spawnable too)
            bool isDynamic = r.Bool();
            var pos = r.Vector();
            var rot = SafeQuaternion(new Quaternion(r.Float(), r.Float(), r.Float(), r.Float()));
            string id = r.LongString();

            if (syncId == 0u || bySyncId.ContainsKey(syncId)) return;
            if (!IsFinite(pos) || string.IsNullOrEmpty(id) || id.Length > MAX_IDENTIFIER_LEN) return;

            var spawnable = FindSpawnable(id);
            if (!spawnable) return;

            applyingRemote = true;
            try
            {
                var obj = SpawnPlaceLocal(spawnable, pos, rot, isDynamic);
                if (obj) Track(syncId, obj);
            }
            finally
            {
                applyingRemote = false;
            }
        }
        else if (op == OP_BRUSH)
        {
            if (r.Remaining < 32) return;
            uint syncId = r.Id();
            bool isDynamic = r.Bool();
            bool isWater = r.Bool();
            var origin = r.Vector();
            var size = r.Vector();
            string id = r.LongString();

            if (syncId == 0u || bySyncId.ContainsKey(syncId)) return;
            if (!IsFinite(origin) || !IsFinite(size) || string.IsNullOrEmpty(id) || id.Length > MAX_IDENTIFIER_LEN) return;

            var spawnable = FindSpawnable(id);
            if (!spawnable) return;

            var obj = SpawnBrushLocal(spawnable, origin, size, isDynamic, isWater);
            if (obj) Track(syncId, obj);
        }
        else if (op == OP_DESTROY)
        {
            if (r.Remaining < 4) return;
            uint syncId = r.Id();
            if (bySyncId.TryGetValue(syncId, out var obj))
            {
                Untrack(syncId);
                DestroyLocalObject(obj);
            }
        }
    }

    #endregion
    #region harmony

    private static GameObject ResolveDestroyTarget(Collider col)
    {
        if (!col) return null;
        if (col.TryGetComponent<EnemyIdentifierIdentifier>(out var eii) && eii.eid)
        {
            var esi = eii.eid.GetComponentInParent<EnemySpawnableInstance>();
            return esi ? esi.gameObject : eii.eid.gameObject;
        }
        var prop = SandboxUtils.GetProp(col.gameObject, false);
        if (prop) return prop.gameObject;

        var diet = col.GetComponent<DietProp>();
        if (diet)
        {
            while (diet.parent) diet = diet.parent;
            return diet.gameObject;
        }
        return null;
    }

    [HarmonyPatch(typeof(PlaceMode), nameof(PlaceMode.OnPrimaryDown))]
    [HarmonyPrefix]
    static bool OnPlacePrimaryDown(PlaceMode __instance)
    {
        if (LobbyController.Offline || applyingRemote) return true;

        var spawnable = currentObjectField?.GetValue(__instance) as SpawnableObject;
        var hostArm = heldHostArmField?.GetValue(__instance) as SandboxArm;
        if (!spawnable || !spawnable.gameObject || !hostArm || !hostArm.hitSomething) return true;
        if (string.IsNullOrEmpty(spawnable.identifier)) return true;

        // Play the exact ArmModeWithHeldPreview punch feedback (avoiding recursive virtual Invoke).
        if (handClosedMethod?.Invoke(__instance, null) is IEnumerator anim)
            hostArm.StartCoroutine(anim);
        if (hostArm.jabSound) hostArm.jabSound.Play();
        if (hostArm.animator && punchHashField != null)
            hostArm.animator.SetTrigger((int)punchHashField.GetValue(null));

        bool isEnemy = spawnable.spawnableObjectType == SpawnableObject.SpawnableObjectDataType.Enemy;
        Vector3 normal = isEnemy ? Vector3.up : hostArm.hit.normal;
        Vector3 pos = (Vector3)calcPosMethod.Invoke(__instance, new object[] { hostArm.hit });
        Quaternion rot = (Quaternion)calcRotMethod.Invoke(__instance, new object[] { normal, spawnable.gameObject.transform.localRotation });
        bool isDynamic = SpawnPhysics.PhysicsDynamic;

        var obj = SpawnPlaceLocal(spawnable, pos, rot, isDynamic);
        if (!obj) return false;

        if (LobbyController.IsOwner)
        {
            uint syncId = nextSyncId++;
            Track(syncId, obj);
            if (!isEnemy)
            {
                hostRecords[syncId] = new SpawnRecord
                {
                    SyncId = syncId,
                    IsBrush = false,
                    IsEnemy = false,
                    IsDynamic = isDynamic,
                    Pos = pos,
                    Rot = rot,
                    Identifier = spawnable.identifier
                };
            }
            SendPlacePacket(null, null, syncId, isEnemy, isDynamic, pos, rot, spawnable.identifier);
        }
        else
        {
            uint tempId = nextTempId++;
            Track(tempId, obj);
            SendPlacePacket(null, null, tempId, isEnemy, isDynamic, pos, rot, spawnable.identifier);
        }

        return false;
    }

    [HarmonyPatch(typeof(SandboxUtils), nameof(SandboxUtils.CreateFinalBlock))]
    [HarmonyPostfix]
    static void AfterCreateFinalBlock(SpawnableObject proceduralTemplate, Vector3 position, Vector3 size, bool liquid, GameObject __result)
    {
        if (LobbyController.Offline || applyingRemote || !__result || !proceduralTemplate || string.IsNullOrEmpty(proceduralTemplate.identifier))
            return;

        bool isDynamic = SpawnPhysics.PhysicsDynamic;
        if (LobbyController.IsOwner)
        {
            uint syncId = nextSyncId++;
            Track(syncId, __result);
            hostRecords[syncId] = new SpawnRecord
            {
                SyncId = syncId,
                IsBrush = true,
                IsDynamic = isDynamic,
                IsWater = liquid,
                Pos = position,
                Size = size,
                Identifier = proceduralTemplate.identifier
            };
            SendBrushPacket(null, null, syncId, isDynamic, liquid, position, size, proceduralTemplate.identifier);
        }
        else
        {
            uint tempId = nextTempId++;
            Track(tempId, __result);
            SendBrushPacket(null, null, tempId, isDynamic, liquid, position, size, proceduralTemplate.identifier);
        }
    }

    [HarmonyPatch(typeof(DestroyMode), nameof(DestroyMode.OnPrimaryDown))]
    [HarmonyPrefix]
    static void OnDestroyPrimaryDown(DestroyMode __instance)
    {
        if (LobbyController.Offline || applyingRemote) return;
        var hostArm = destroyHostArmField?.GetValue(__instance) as SandboxArm;
        if (!hostArm || !hostArm.hit.collider) return;

        var target = ResolveDestroyTarget(hostArm.hit.collider);
        if (!target || !toSyncId.TryGetValue(target, out uint syncId)) return;

        Untrack(syncId);
        if (syncId != 0u && (LobbyController.IsOwner || (syncId & TEMP_ID_BIT) == 0u))
            SendDestroyPacket(null, syncId);
    }

    #endregion
}
