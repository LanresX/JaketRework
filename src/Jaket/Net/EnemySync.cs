namespace Jaket.Net;

using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

using Jaket.Content;
using Jaket.IO;
using Jaket.Net.Types;

/// <summary> Host-authoritative synchronization of enemy position, rotation, HP, and death. </summary>
public static class EnemySync
{
    /// <summary> Packet sub-opcodes carried inside PacketType.EnemySync. </summary>
    public const byte OP_STATE = 0x01;
    public const byte OP_DAMAGE = 0x02;
    public const byte OP_DEATH = 0x03;

    /// <summary> Broadcast interval in seconds (8 Hz, friendly for weak internet). </summary>
    private const float SYNC_INTERVAL = 0.125f;
    /// <summary> Force-send heartbeat per unchanged enemy every 1.0s. </summary>
    private const float HEARTBEAT_INTERVAL = 1.0f;
    /// <summary> Bytes per enemy entry: id(4) + type(1) + pos(12) + rotY(4) + hp(4) + targetId(4) + dead(1). </summary>
    private const int ENTRY_SIZE = 30;
    /// <summary> Max enemies packed into one UDP/P2P datagram to stay comfortably under MTU. </summary>
    private const int MAX_PER_PACKET = 35;
    /// <summary> Distance threshold above which the client snaps immediately instead of lerping. </summary>
    private const float SNAP_DISTANCE_SQ = 15f * 15f;
    /// <summary> Minimum position delta squared before re-sending an enemy state. </summary>
    private const float DIRTY_POS_SQ = 0.08f * 0.08f;
    /// <summary> Seconds to wait for a local scene/wave trigger to spawn an enemy before spawning a missing clone. </summary>
    private const float SPAWN_GRACE_TIME = 1.5f;
    /// <summary> Hard cap on late-spawned remote enemies per scene to prevent runaway clones. </summary>
    private const int MAX_REMOTE_SPAWNS = 40;
    /// <summary> Higher cap used inside Cyber Grind (reset on every wave). </summary>
    private const int MAX_CYBER_SPAWNS = 120;
    /// <summary> Bitmask flags packed into the final byte of each EnemySync OP_STATE entry. </summary>
    private const byte FLAG_DEAD = 1 << 0;
    private const byte FLAG_HEALTH_BUFF = 1 << 1;
    private const byte FLAG_SPEED_BUFF = 1 << 2;
    /// <summary> Max accepted client-reported hit damage per packet. </summary>
    private const float MAX_CLIENT_DAMAGE = 10000f;
    /// <summary> Above this HP threshold, an unverified killed=true flag will not insta-kill a live enemy. </summary>
    private const float MAX_UNVERIFIED_KILL_HP = 100f;
    /// <summary> Boss HP threshold above which killed=true alone will not insta-kill. </summary>
    private const float MAX_BOSS_KILL_HP = 50f;

    /// <summary> Host tracking state for a synced enemy. </summary>
    private class HostEntry
    {
        public uint NetId;
        public EnemyIdentifier Eid;
        public global::EnemyType Type;
        public Vector3 LastPos;
        public float LastRotY;
        public float LastHp;
        public uint LastTargetId;
        public Vector3 SentPos;
        public float SentRotY;
        public float SentHp;
        public uint SentTargetId;
        public byte LastFlags;
        public byte SentFlags;
        public float LastSentAt;
        public bool Dead;
    }

    /// <summary> Client interpolation state for a synced enemy. </summary>
    private class ClientEntry
    {
        public uint NetId;
        public EnemyIdentifier Eid;
        public global::EnemyType Type;
        public Vector3 TargetPos;
        public float TargetRotY;
        public float TargetHp;
        public uint TargetPlayerId;
        public bool Dead;
        public bool SentDeath;
        public bool HasBeenBound;
        public bool HasTransform;
        public float LastLocalHitAt;
        public float FirstSeen;
        public float LastSeen;
    }

    private struct DamageRate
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

    private static uint nextNetId = 1u;
    private static uint minAcceptNetId = 1u;
    private static bool applyingRemote;
    private static float nextSendTime;
    private static int remoteSpawnCount;
    private static readonly System.Reflection.FieldInfo endlessPrefabsField = AccessTools.Field(typeof(EndlessGrid), "prefabs");

    /// <summary> Next NetId the host will assign to a newly spawned enemy. </summary>
    public static uint CurrentNextNetId => nextNetId;

    // Host maps
    private static readonly Dictionary<EnemyIdentifier, HostEntry> hostByEid = new();
    private static readonly Dictionary<uint, HostEntry> hostById = new();
    private static readonly List<HostEntry> hostBuffer = new();

    // Client maps
    private static readonly Dictionary<uint, ClientEntry> clientById = new();
    private static readonly Dictionary<EnemyIdentifier, ClientEntry> clientByEid = new();
    private static readonly Dictionary<uint, DamageRate> damageRates = new();
    private static readonly List<uint> pruneIds = new();

    private static EnemySyncRunner runner;

    /// <summary> Initializes EnemySync events and frame ticker. </summary>
    public static void Load()
    {
        if (runner == null) runner = Create<EnemySyncRunner>("EnemySync");

        Events.OnLoad += Clear;
        Events.OnLobbyEnter += Clear;
        Events.OnMainMenuLoad += Clear;
        Events.OnLobbyAction += () =>
        {
            if (LobbyController.Offline) Clear();
        };
    }

    /// <summary> Clears all tracked enemy bindings for the current scene. </summary>
    public static void Clear()
    {
        nextNetId = 1u;
        minAcceptNetId = 1u;
        nextSendTime = 0f;
        remoteSpawnCount = 0;
        applyingRemote = false;

        hostByEid.Clear();
        hostById.Clear();
        hostBuffer.Clear();

        clientById.Clear();
        clientByEid.Clear();
        damageRates.Clear();
        pruneIds.Clear();
    }

    private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
    private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

    /// <summary> Returns the underlying Enemy component holding authoritative HP across all enemy kinds. </summary>
    private static global::Enemy GetEnemyCore(EnemyIdentifier eid)
    {
        if (!eid) return null;
        if (eid.drone && eid.drone.Enemy) return eid.drone.Enemy;
        if (eid.spider && eid.spider.spider) return eid.spider.spider;
        if (eid.zombie) return eid.zombie;
        if (eid.machine) return eid.machine;
        if (eid.statue) return eid.statue;
        return eid.GetComponent<global::Enemy>();
    }

    private static float ReadHp(EnemyIdentifier eid)
    {
        if (!eid) return 0f;
        var core = GetEnemyCore(eid);
        if (core) return core.health;
        eid.ForceGetHealth();
        return eid.health;
    }

    private static void WriteHp(EnemyIdentifier eid, float hp)
    {
        if (!eid || !IsFinite(hp)) return;
        if (hp < 0f) hp = 0f;

        var core = GetEnemyCore(eid);
        if (core) core.health = hp;
        eid.health = hp;
    }

    private static bool IsStationaryOrGiant(global::EnemyType type) => type switch
    {
        global::EnemyType.FleshPrison => true,
        global::EnemyType.FleshPanopticon => true,
        global::EnemyType.Leviathan => true,
        global::EnemyType.Minos => true,
        global::EnemyType.Centaur => true,
        global::EnemyType.Idol => true,
        _ => false
    };

    private static bool CanLateSpawn(global::EnemyType type) => type switch
    {
        global::EnemyType.FleshPrison => false,
        global::EnemyType.FleshPanopticon => false,
        global::EnemyType.Leviathan => false,
        global::EnemyType.Minos => false,
        global::EnemyType.Centaur => false,
        _ => true
    };

    /// <summary> Advances Cyber Grind client enemy tracking to a new host wave, clearing stale enemies from prior waves. </summary>
    public static void OnCyberWave(uint waveStartNetId)
    {
        if (waveStartNetId > minAcceptNetId) minAcceptNetId = waveStartNetId;
        remoteSpawnCount = 0;

        pruneIds.Clear();
        foreach (var entry in clientById.Values)
        {
            if (entry.NetId < minAcceptNetId)
            {
                if (entry.Eid) Dest(entry.Eid.gameObject);
                pruneIds.Add(entry.NetId);
            }
        }

        for (int i = 0; i < pruneIds.Count; i++)
        {
            uint id = pruneIds[i];
            if (clientById.TryGetValue(id, out var entry))
            {
                if (!ReferenceEquals(entry.Eid, null)) clientByEid.Remove(entry.Eid);
                clientById.Remove(id);
            }
        }
    }

    private static GameObject FindInEndlessList(EndlessEnemy[] list, global::EnemyType type)
    {
        if (list == null) return null;
        for (int i = 0; i < list.Length; i++)
        {
            var e = list[i];
            if (e != null && e.enemyType == type && e.prefab) return e.prefab;
        }
        return null;
    }

    private static GameObject GetEnemyPrefab(global::EnemyType type)
    {
        if (Scene == "Endless" && EndlessGrid.Instance)
        {
            var db = endlessPrefabsField?.GetValue(EndlessGrid.Instance) as PrefabDatabase;
            if (db)
            {
                if (type == global::EnemyType.HideousMass && db.hideousMass) return db.hideousMass;
                var found = FindInEndlessList(db.meleeEnemies, type)
                    ?? FindInEndlessList(db.projectileEnemies, type)
                    ?? FindInEndlessList(db.uncommonEnemies, type)
                    ?? FindInEndlessList(db.specialEnemies, type);
                if (found) return found;
            }
        }

        var drm = DefaultReferenceManager.Instance;
        if (!drm) return null;

        return type switch
        {
            global::EnemyType.BigJohnator => drm.bigJohnator,
            global::EnemyType.CancerousRodent => drm.cancerousRodent,
            global::EnemyType.Cerberus => drm.cerberus,
            global::EnemyType.Deathcatcher => drm.deathCatcher,
            global::EnemyType.Drone => drm.drone,
            global::EnemyType.Ferryman => drm.ferryman,
            global::EnemyType.Filth => drm.filth,
            global::EnemyType.Gabriel => drm.gabriel,
            global::EnemyType.GabrielSecond => drm.gabrielSecond,
            global::EnemyType.Gutterman => drm.gutterman,
            global::EnemyType.Guttertank => drm.guttertank,
            global::EnemyType.HideousMass => drm.hideousMass,
            global::EnemyType.Idol => drm.idol,
            global::EnemyType.MaliciousFace => drm.maliciousFace,
            global::EnemyType.Mandalore => drm.mandalore,
            global::EnemyType.Mannequin => drm.mannequin,
            global::EnemyType.Mindflayer => drm.mindflayer,
            global::EnemyType.MinosPrime => drm.minosPrime,
            global::EnemyType.Minotaur => drm.minotaur,
            global::EnemyType.Providence => drm.providence,
            global::EnemyType.Puppet => drm.puppet,
            global::EnemyType.Schism => drm.schism,
            global::EnemyType.Sisyphus => drm.sisyphus,
            global::EnemyType.SisyphusPrime => drm.sisyphusPrime,
            global::EnemyType.Soldier => drm.soldier,
            global::EnemyType.Stalker => drm.stalker,
            global::EnemyType.Stray => drm.stray,
            global::EnemyType.Streetcleaner => drm.streetcleaner,
            global::EnemyType.Swordsmachine => drm.swordsmachine,
            global::EnemyType.Turret => drm.turret,
            global::EnemyType.V2 => drm.v2,
            global::EnemyType.V2Second => drm.v2second,
            global::EnemyType.VeryCancerousRodent => drm.veryCancerousRodent,
            global::EnemyType.Virtue => drm.virtue,
            global::EnemyType.Wicked => drm.wicked,
            _ => null
        };
    }

    private static EnemyIdentifier TrySpawnMissing(global::EnemyType type, Vector3 pos, float rotY, uint netId)
    {
        int cap = Scene == "Endless" ? MAX_CYBER_SPAWNS : MAX_REMOTE_SPAWNS;
        if (remoteSpawnCount >= cap || !CanLateSpawn(type)) return null;

        var prefab = GetEnemyPrefab(type);
        if (!prefab) return null;

        var obj = Inst(prefab, pos, Quaternion.Euler(0f, rotY, 0f));
        if (!obj) return null;

        if (Scene == "Endless" && EndlessGrid.Instance)
            obj.transform.SetParent(EndlessGrid.Instance.transform, true);

        var eid = obj.GetComponent<EnemyIdentifier>() ?? obj.GetComponentInChildren<EnemyIdentifier>();
        if (!eid)
        {
            Dest(obj);
            return null;
        }

        eid.spawnIn = false;
        remoteSpawnCount++;
        Log.Info($"[ENMY] Late-spawned {type} for netId {netId} at {pos}");
        return eid;
    }

    private static bool IsPlayerDoll(EnemyIdentifier eid) =>
        eid && eid.TryGetComponent(out Entity.Agent a) && a.Patron is RemotePlayer;

    /// <summary> Picks the single closest alive player (with hysteresis) so enemies never aggro on both players at once. </summary>
    private static uint ChooseClosestPlayer(EnemyIdentifier eid, uint currentTargetId)
    {
        if (!eid) return 0u;

        Vector3 enemyPos = eid.transform.position;
        uint bestId = 0u;
        float bestDist = float.PositiveInfinity;

        var nm = NewMovement.Instance;
        if (nm && !nm.dead)
        {
            float d = (nm.transform.position - enemyPos).sqrMagnitude;
            if (currentTargetId == AccId) d *= 0.8f; // hysteresis avoids flickering when distances match
            bestDist = d;
            bestId = AccId;
        }

        Networking.Entities.Player(p =>
        {
            if (!p.HasAliveAgent) return;
            float d = (p.RespawnPosition - enemyPos).sqrMagnitude;
            if (currentTargetId == p.Id) d *= 0.8f;
            if (d < bestDist)
            {
                bestDist = d;
                bestId = p.Id;
            }
        });

        return bestId;
    }

    /// <summary> Applies the single chosen player target to an enemy on either host or client. </summary>
    private static void ApplyTargetPlayer(EnemyIdentifier eid, uint targetPlayerId)
    {
        if (!eid || eid.dead || targetPlayerId == 0u || IsPlayerDoll(eid)) return;

        if (targetPlayerId == AccId)
        {
            var nm = NewMovement.Instance;
            if (nm && !nm.dead)
            {
                if (eid.target == null || !eid.target.isPlayer)
                    eid.target = EnemyTarget.TrackPlayer();
            }
        }
        else if (Networking.Entities.TryGetValue(targetPlayerId, out var e) && e is RemotePlayer rp && rp.HasAliveAgent)
        {
            var tr = rp.TargetTransform;
            if (tr && (eid.target == null || eid.target.targetTransform != tr))
                eid.target = rp.MakeEnemyTarget();
        }
    }

    /// <summary> Called every Unity frame by EnemySyncRunner. </summary>
    internal static void Tick()
    {
        if (LobbyController.Offline || Networking.Loading || Scene == "Main Menu") return;

        if (LobbyController.IsOwner)
        {
            if (Time.realtimeSinceStartup >= nextSendTime)
            {
                nextSendTime = Time.realtimeSinceStartup + SYNC_INTERVAL;
                HostBroadcast();
            }
        }
        else
        {
            ClientInterpolate();
        }
    }

    #region host

    private static void HostBroadcast()
    {
        var tracker = EnemyTracker.Instance;
        if (tracker?.enemies == null) return;

        float now = Time.time;

        // Register any new live enemies from EnemyTracker.
        foreach (var eid in tracker.enemies)
        {
            if (!eid || IsPlayerDoll(eid)) continue;

            if (!hostByEid.TryGetValue(eid, out var entry))
            {
                if (eid.dead || !eid.gameObject.activeInHierarchy) continue;

                entry = new HostEntry
                {
                    NetId = nextNetId++,
                    Eid = eid,
                    Type = eid.enemyType,
                    LastPos = eid.transform.position,
                    LastRotY = eid.transform.eulerAngles.y,
                    LastHp = ReadHp(eid),
                    LastSentAt = -10f,
                    Dead = false
                };
                hostByEid[eid] = entry;
                hostById[entry.NetId] = entry;
            }
        }

        hostBuffer.Clear();
        pruneIds.Clear();
        bool hasClients = Networking.Connections.Any(_ => true);

        foreach (var entry in hostById.Values)
        {
            if (!entry.Eid || entry.Eid.dead)
            {
                if (!entry.Dead)
                {
                    entry.Dead = true;
                    entry.LastHp = 0f;

                    // Send deaths reliably so dropped unreliable state packets never miss a kill.
                    if (hasClients)
                    {
                        uint id = entry.NetId;
                        Networking.Send(PacketType.EnemySync, 5, w =>
                        {
                            w.Byte(OP_DEATH);
                            w.Id(id);
                        });
                    }
                }
                pruneIds.Add(entry.NetId);
                continue;
            }

            entry.LastPos = entry.Eid.transform.position;
            entry.LastRotY = entry.Eid.transform.eulerAngles.y;
            entry.LastHp = ReadHp(entry.Eid);
            entry.LastFlags = (byte)(
                (entry.Dead ? FLAG_DEAD : 0) |
                (entry.Eid.healthBuff ? FLAG_HEALTH_BUFF : 0) |
                (entry.Eid.speedBuff ? FLAG_SPEED_BUFF : 0));
            entry.LastTargetId = ChooseClosestPlayer(entry.Eid, entry.LastTargetId);
            ApplyTargetPlayer(entry.Eid, entry.LastTargetId);

            bool dirty = (entry.LastPos - entry.SentPos).sqrMagnitude > DIRTY_POS_SQ
                || Mathf.Abs(Mathf.DeltaAngle(entry.LastRotY, entry.SentRotY)) > 3f
                || Mathf.Abs(entry.LastHp - entry.SentHp) > 0.01f
                || entry.LastTargetId != entry.SentTargetId
                || entry.LastFlags != entry.SentFlags
                || now - entry.LastSentAt >= HEARTBEAT_INTERVAL;

            if (dirty)
            {
                entry.SentPos = entry.LastPos;
                entry.SentRotY = entry.LastRotY;
                entry.SentHp = entry.LastHp;
                entry.SentTargetId = entry.LastTargetId;
                entry.SentFlags = entry.LastFlags;
                entry.LastSentAt = now;
                hostBuffer.Add(entry);
            }
        }

        foreach (var id in pruneIds)
        {
            if (hostById.TryGetValue(id, out var entry))
            {
                if (!ReferenceEquals(entry.Eid, null)) hostByEid.Remove(entry.Eid);
                hostById.Remove(id);
            }
        }

        if (hostBuffer.Count == 0 || !hasClients) return;

        for (int offset = 0; offset < hostBuffer.Count; offset += MAX_PER_PACKET)
        {
            int count = Mathf.Min(MAX_PER_PACKET, hostBuffer.Count - offset);
            int start = offset;

            Networking.SendUnreliable(PacketType.EnemySync, 2 + count * ENTRY_SIZE, w =>
            {
                w.Byte(OP_STATE);
                w.Byte((byte)count);

                for (int i = 0; i < count; i++)
                {
                    var e = hostBuffer[start + i];
                    w.Id(e.NetId);
                    w.Byte((byte)e.Type);
                    w.Vector(e.LastPos);
                    w.Float(e.LastRotY);
                    w.Float(e.LastHp);
                    w.Id(e.LastTargetId);
                    w.Byte(e.LastFlags);
                }
            });
        }
    }

    /// <summary> Processes a client-reported enemy damage/kill packet on the host. </summary>
    public static void ReadClientDamage(uint sender, Reader r)
    {
        if (!LobbyController.IsOwner) return;
        if (r.Remaining < 1) return;

        byte op = r.Byte();
        if (op != OP_DAMAGE || r.Remaining < 9) return;

        damageRates.TryGetValue(sender, out var rate);
        bool allowed = rate.Allow(Time.realtimeSinceStartup);
        damageRates[sender] = rate;
        if (!allowed) return;

        uint netId = r.Id();
        float damage = r.Float();
        bool killed = r.Bool();

        if (!hostById.TryGetValue(netId, out var entry) || !entry.Eid || entry.Eid.dead) return;
        if (!IsFinite(damage) || damage < 0f || damage > MAX_CLIENT_DAMAGE) return;

        applyingRemote = true;
        try
        {
            float currentHp = ReadHp(entry.Eid);
            bool isBoss = entry.Eid.TryGetComponent<BossHealthBar>(out _);
            bool alwaysKillable = entry.Type == global::EnemyType.Idol || entry.Type == global::EnemyType.Stalker;
            float killThreshold = alwaysKillable
                ? float.PositiveInfinity
                : entry.Type == global::EnemyType.FleshPanopticon
                    ? 250f
                    : isBoss ? MAX_BOSS_KILL_HP : MAX_UNVERIFIED_KILL_HP;

            if (damage > 0f)
            {
                float hp = currentHp - damage;
                if (hp <= 0f)
                {
                    WriteHp(entry.Eid, 0f);
                    entry.Eid.InstaKill();
                }
                else if (killed && hp <= killThreshold)
                {
                    WriteHp(entry.Eid, 0f);
                    entry.Eid.InstaKill();
                }
                else
                {
                    WriteHp(entry.Eid, hp);
                    if (killed)
                        Log.Warning($"[ENMY] Ignored premature client kill from {sender} on {entry.Type} (hp={hp:0.0})");
                }
            }
            else if (killed)
            {
                if (currentHp <= killThreshold)
                {
                    WriteHp(entry.Eid, 0f);
                    entry.Eid.InstaKill();
                }
                else
                {
                    Log.Warning($"[ENMY] Ignored unverified client kill from {sender} on {entry.Type} (hp={currentHp:0.0})");
                }
            }
        }
        finally
        {
            applyingRemote = false;
        }
    }

    #endregion
    #region client

    /// <summary> Processes a host-broadcast enemy state batch on the client. </summary>
    public static void ReadHostState(Reader r)
    {
        if (LobbyController.IsOwner) return;
        if (r.Remaining < 1) return;

        byte op = r.Byte();
        if (op == OP_DEATH)
        {
            if (r.Remaining < 4) return;
            uint netId = r.Id();
            if (clientById.TryGetValue(netId, out var deadEntry))
            {
                deadEntry.Dead = true;
                deadEntry.HasBeenBound = true;
                deadEntry.LastSeen = Time.time;
                if (deadEntry.Eid && !deadEntry.Eid.dead)
                {
                    applyingRemote = true;
                    try
                    {
                        WriteHp(deadEntry.Eid, 0f);
                        deadEntry.Eid.InstaKill();
                    }
                    finally
                    {
                        applyingRemote = false;
                    }
                }
            }
            else
            {
                // Tombstone prevents a delayed unreliable OP_STATE from spawning a ghost after OP_DEATH.
                clientById[netId] = new ClientEntry
                {
                    NetId = netId,
                    Dead = true,
                    HasBeenBound = true,
                    FirstSeen = Time.time,
                    LastSeen = Time.time
                };
            }
            return;
        }
        if (op != OP_STATE || r.Remaining < 1) return;

        byte count = r.Byte();
        if (count > MAX_PER_PACKET || r.Remaining < count * ENTRY_SIZE) return;

        float now = Time.time;

        for (int i = 0; i < count; i++)
        {
            uint netId = r.Id();
            var type = (global::EnemyType)r.Byte();
            var pos = r.Vector();
            float rotY = r.Float();
            float hp = r.Float();
            uint targetPlayerId = r.Id();
            byte flags = r.Byte();
            bool dead = (flags & FLAG_DEAD) != 0;
            bool healthBuff = (flags & FLAG_HEALTH_BUFF) != 0;
            bool speedBuff = (flags & FLAG_SPEED_BUFF) != 0;

            if (!IsFinite(pos) || !IsFinite(rotY) || !IsFinite(hp)) continue;
            if (Scene == "Endless" && netId < minAcceptNetId) continue;

            if (!clientById.TryGetValue(netId, out var entry))
            {
                entry = new ClientEntry
                {
                    NetId = netId,
                    Type = type,
                    TargetPos = pos,
                    TargetRotY = rotY,
                    TargetHp = hp,
                    TargetPlayerId = targetPlayerId,
                    Dead = dead,
                    FirstSeen = now,
                    LastSeen = now
                };
                clientById[netId] = entry;
            }
            else
            {
                entry.Type = type;
                entry.TargetPos = pos;
                entry.TargetRotY = rotY;
                entry.TargetHp = hp;
                entry.TargetPlayerId = targetPlayerId;
                entry.Dead |= dead;
                entry.LastSeen = now;
            }

            if (!entry.Eid && !entry.Dead && !entry.SentDeath && !entry.HasBeenBound)
            {
                var match = FindClosestUnbound(type, pos);
                float grace = Scene == "Endless" ? 0f : SPAWN_GRACE_TIME;
                if (!match && now - entry.FirstSeen >= grace)
                {
                    match = TrySpawnMissing(type, pos, rotY, netId);
                }

                if (match)
                {
                    entry.Eid = match;
                    entry.HasBeenBound = true;
                    entry.HasTransform = true;
                    clientByEid[match] = entry;
                }
            }

            if (entry.Eid)
            {
                applyingRemote = true;
                try
                {
                    if (entry.Dead && !entry.Eid.dead)
                    {
                        WriteHp(entry.Eid, 0f);
                        entry.Eid.InstaKill();
                    }
                    else if (!entry.Eid.dead)
                    {
                        if (healthBuff && !entry.Eid.healthBuff) entry.Eid.HealthBuff();
                        if (speedBuff && !entry.Eid.speedBuff) entry.Eid.SpeedBuff();

                        // Apply host HP decreases immediately; briefly ignore stale higher HP right after a local hit.
                        float localHp = ReadHp(entry.Eid);
                        if (entry.TargetHp <= localHp || now - entry.LastLocalHitAt > 0.5f)
                            WriteHp(entry.Eid, entry.TargetHp);

                        ApplyTargetPlayer(entry.Eid, entry.TargetPlayerId);
                    }
                }
                finally
                {
                    applyingRemote = false;
                }
            }
        }
    }

    private static EnemyIdentifier FindClosestUnbound(global::EnemyType type, Vector3 pos)
    {
        var tracker = EnemyTracker.Instance;
        if (tracker?.enemies == null) return null;

        EnemyIdentifier best = null;
        float bestDist = 40f * 40f;

        foreach (var eid in tracker.enemies)
        {
            if (!eid || eid.dead || eid.enemyType != type || IsPlayerDoll(eid)) continue;
            if (clientByEid.ContainsKey(eid)) continue;

            float d = (eid.transform.position - pos).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                best = eid;
            }
        }

        return best;
    }

    private static void ClientInterpolate()
    {
        float lerp = Mathf.Clamp01(Time.deltaTime * 10f);
        float now = Time.time;
        pruneIds.Clear();

        foreach (var entry in clientById.Values)
        {
            if (entry.Dead && now - entry.LastSeen > 8f)
            {
                pruneIds.Add(entry.NetId);
                continue;
            }

            var eid = entry.Eid;
            if (!eid || eid.dead || !entry.HasTransform) continue;

            if (!IsStationaryOrGiant(entry.Type))
            {
                var tr = eid.transform;
                var delta = entry.TargetPos - tr.position;
                float sq = delta.sqrMagnitude;

                if (sq > SNAP_DISTANCE_SQ)
                    tr.position = entry.TargetPos;
                else if (sq > 0.04f)
                    tr.position = Vector3.Lerp(tr.position, entry.TargetPos, lerp);

                var euler = tr.eulerAngles;
                euler.y = Mathf.LerpAngle(euler.y, entry.TargetRotY, lerp);
                tr.eulerAngles = euler;
            }
        }

        foreach (var id in pruneIds)
        {
            if (clientById.TryGetValue(id, out var entry))
            {
                if (!ReferenceEquals(entry.Eid, null)) clientByEid.Remove(entry.Eid);
                clientById.Remove(id);
            }
        }
    }

    private static void SendClientDamage(EnemyIdentifier eid, float damage, bool killed)
    {
        if (LobbyController.Offline || LobbyController.IsOwner || applyingRemote || !eid) return;
        if (!clientByEid.TryGetValue(eid, out var entry) || entry.SentDeath) return;
        if (!IsFinite(damage)) damage = 0f;
        if (damage <= 0f && !killed) return;
        if (killed) entry.SentDeath = true;
        entry.LastLocalHitAt = Time.time;

        Networking.Send(PacketType.EnemySync, 10, w =>
        {
            w.Byte(OP_DAMAGE);
            w.Id(entry.NetId);
            w.Float(Mathf.Clamp(damage, 0f, MAX_CLIENT_DAMAGE));
            w.Bool(killed);
        });
    }

    #endregion
    #region harmony

    [HarmonyPatch(typeof(EnemyIdentifier), nameof(EnemyIdentifier.DeliverDamage))]
    [HarmonyPrefix]
    static void BeforeDeliverDamage(EnemyIdentifier __instance, out float __state)
    {
        if (LobbyController.Online && !LobbyController.IsOwner && !applyingRemote && __instance && !__instance.dead)
            __state = ReadHp(__instance);
        else
            __state = -1f;
    }

    [HarmonyPatch(typeof(EnemyIdentifier), nameof(EnemyIdentifier.DeliverDamage))]
    [HarmonyPostfix]
    static void AfterDeliverDamage(EnemyIdentifier __instance, float multiplier, float __state)
    {
        if (__state < 0f || applyingRemote || LobbyController.IsOwner || !__instance) return;

        float after = __instance.dead ? 0f : ReadHp(__instance);
        float delta = __state - after;
        if (delta <= 0f && !__instance.dead) return;

        SendClientDamage(__instance, delta, __instance.dead);
    }

    [HarmonyPatch(typeof(EnemyIdentifier), nameof(EnemyIdentifier.ProcessDeath), typeof(bool))]
    [HarmonyPostfix]
    static void AfterProcessDeath(EnemyIdentifier __instance)
    {
        if (LobbyController.Online && !LobbyController.IsOwner && !applyingRemote && __instance)
            SendClientDamage(__instance, 0f, true);
    }

    [HarmonyPatch(typeof(EnemyIdentifier), nameof(EnemyIdentifier.UpdateTarget))]
    [HarmonyPostfix]
    static void AfterUpdateTarget(EnemyIdentifier __instance)
    {
        if (LobbyController.Offline || !__instance || __instance.dead || IsPlayerDoll(__instance)) return;

        if (LobbyController.IsOwner)
        {
            if (hostByEid.TryGetValue(__instance, out var h))
            {
                h.LastTargetId = ChooseClosestPlayer(__instance, h.LastTargetId);
                ApplyTargetPlayer(__instance, h.LastTargetId);
            }
            else
            {
                ApplyTargetPlayer(__instance, ChooseClosestPlayer(__instance, 0u));
            }
        }
        else if (clientByEid.TryGetValue(__instance, out var c) && c.TargetPlayerId != 0u)
        {
            ApplyTargetPlayer(__instance, c.TargetPlayerId);
        }
    }

    #endregion

    private class EnemySyncRunner : MonoBehaviour
    {
        private void Update() => Tick();
    }
}
