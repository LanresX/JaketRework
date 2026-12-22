namespace Jaket.World;

using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

using Jaket.Content;
using Jaket.Input;
using Jaket.IO;
using Jaket.Net;
using Jaket.Net.Endpoints;

/// <summary> Host-authoritative Cyber Grind wave, pattern, HUD, and state synchronization. </summary>
public static class CyberGrind
{
    public const byte OP_PATTERN = 0x01;
    public const byte OP_STATE = 0x02;
    public const byte OP_REQUEST = 0x03;

    private const float REQUEST_COOLDOWN = 1.0f;

    static EndlessGrid grid => EndlessGrid.Instance;
    static NewMovement nm => NewMovement.Instance;

    private static readonly FieldInfo anwField = AccessTools.Field(typeof(EndlessGrid), "anw");
    private static readonly FieldInfo gzField = AccessTools.Field(typeof(EndlessGrid), "gz");
    private static readonly FieldInfo lastEnemyModeField = AccessTools.Field(typeof(EndlessGrid), "lastEnemyMode");
    private static readonly FieldInfo spawnedPrefabsField = AccessTools.Field(typeof(EndlessGrid), "spawnedPrefabs");
    private static readonly FieldInfo spawnedEnemiesField = AccessTools.Field(typeof(EndlessGrid), "spawnedEnemies");
    private static readonly FieldInfo incompletePrefabsField = AccessTools.Field(typeof(EndlessGrid), "incompletePrefabs");
    private static readonly FieldInfo prevProgressField = AccessTools.Field(typeof(EndlessGrid), "previousWaveProgressCheck");
    private static readonly MethodInfo loadPatternMethod = AccessTools.Method(typeof(EndlessGrid), "LoadPattern", new[] { typeof(ArenaPattern) });
    private static readonly MethodInfo normalModeMethod = AccessTools.Method(typeof(EndlessGrid), "NormalMode");
    private static readonly MethodInfo lastEnemyModeMethod = AccessTools.Method(typeof(EndlessGrid), "LastEnemyMode");

    private static readonly Dictionary<uint, float> requestTimes = new();

    /// <summary> Current synchronized wave number displayed on the Huge Flying Panel. </summary>
    public static int CurrentWave;
    /// <summary> Current synchronized remaining enemy count. </summary>
    public static int CurrentEnemiesLeft;
    /// <summary> Current synchronized last-enemy glow mode. </summary>
    public static bool LastEnemyMode;
    /// <summary> Whether an active wave pattern exists for the current Cyber Grind run. </summary>
    public static bool PatternActive;
    /// <summary> Host EnemySync NetId boundary for the current wave. </summary>
    public static uint CurrentWaveStartNetId;
    /// <summary> Whether the synced pattern originated from custom pattern mode. </summary>
    public static bool CurrentCustomPatternMode;
    /// <summary> Name of the current pattern. </summary>
    public static string CurrentPatternName = string.Empty;
    /// <summary> Current ArenaPattern instance (owned runtime copy on clients). </summary>
    public static ArenaPattern CurrentPattern;

    private static bool ownsPattern;
    private static bool hasPendingPattern;
    private static bool applyingRemotePattern;
    private static int lastSentWave = -1;
    private static int lastSentEnemiesLeft = -1;
    private static bool lastSentLastEnemyMode;
    private static int lastAppliedWave = -1;
    private static float lastAutoRequestTime = -10f;

    /// <summary> Registers scene and lobby lifecycle hooks. </summary>
    public static void Load()
    {
        Events.OnLoad += OnSceneLoad;
        Events.OnLobbyEnter += Reset;
        Events.OnMainMenuLoad += Reset;
        Events.OnLobbyAction += () =>
        {
            if (LobbyController.Offline) Reset();
        };
    }

    private static void OnSceneLoad()
    {
        Reset();
        if (LobbyController.Online && !LobbyController.IsOwner && Scene == "Endless")
            RequestSync();
    }

    /// <summary> Clears cached Cyber Grind state when changing scenes or leaving a lobby. </summary>
    public static void Reset()
    {
        if (ownsPattern && CurrentPattern) Dest(CurrentPattern);

        CurrentWave = 0;
        CurrentEnemiesLeft = 0;
        LastEnemyMode = false;
        PatternActive = false;
        CurrentWaveStartNetId = 0u;
        CurrentCustomPatternMode = false;
        CurrentPatternName = string.Empty;
        CurrentPattern = null;

        ownsPattern = false;
        hasPendingPattern = false;
        applyingRemotePattern = false;
        lastSentWave = -1;
        lastSentEnemiesLeft = -1;
        lastSentLastEnemyMode = false;
        lastAppliedWave = -1;
        lastAutoRequestTime = -10f;
        requestTimes.Clear();
    }

    /// <summary> Number of living players in the lobby. </summary>
    public static int PlayersAlive()
    {
        int amount = (nm && !nm.dead) ? 1 : 0;
        Networking.Entities.Player(p => !p.Hidden && p.Health > 0, _ => amount++);
        return amount;
    }

    /// <summary> Asks the host for the active Cyber Grind pattern and wave state. </summary>
    public static void RequestSync()
    {
        if (LobbyController.Offline || LobbyController.IsOwner || Scene != "Endless") return;
        Networking.Send(PacketType.CyberAction, 1, w => w.Byte(OP_REQUEST));
    }

    #region host

    /// <summary> Captures and broadcasts the host's newly loaded wave pattern to all clients. </summary>
    public static void SyncPattern(ArenaPattern pattern)
    {
        if (LobbyController.Offline || !LobbyController.IsOwner || !grid || pattern == null) return;

        if (ownsPattern && CurrentPattern && CurrentPattern != pattern) Dest(CurrentPattern);

        CurrentWave = grid.currentWave;
        CurrentWaveStartNetId = EnemySync.CurrentNextNetId;
        CurrentCustomPatternMode = grid.customPatternMode;
        CurrentPatternName = pattern.name ?? string.Empty;
        CurrentPattern = pattern;
        ownsPattern = false;
        PatternActive = true;

        lastSentWave = -1;
        lastSentEnemiesLeft = -1;
        lastSentLastEnemyMode = false;

        SendPattern(null);
        BroadcastWaveState(true);
        Log.Info($"[CYBR] Synced wave {CurrentWave} (minNetId={CurrentWaveStartNetId})");
    }

    /// <summary> Broadcasts current wave counter and last-enemy mode changes from the host. </summary>
    public static void HostTick(EndlessGrid instance)
    {
        if (LobbyController.Offline || !LobbyController.IsOwner || !PatternActive || !instance) return;

        var anw = anwField?.GetValue(instance) as ActivateNextWave;
        int dead = anw ? anw.deadEnemies : 0;
        int enemiesLeft = Mathf.Max(0, instance.tempEnemyAmount - dead);
        bool lastEnemy = lastEnemyModeField != null && (bool)lastEnemyModeField.GetValue(instance);

        CurrentWave = instance.currentWave;
        CurrentEnemiesLeft = enemiesLeft;
        LastEnemyMode = lastEnemy;

        if (CurrentWave != lastSentWave || enemiesLeft != lastSentEnemiesLeft || lastEnemy != lastSentLastEnemyMode)
            BroadcastWaveState(false);
    }

    private static void SendPattern(P2PConnection target)
    {
        if (!PatternActive || !CurrentPattern) return;

        string patternName = CurrentPatternName ?? string.Empty;
        string heights = CurrentPattern.heights ?? string.Empty;
        string prefabs = CurrentPattern.prefabs ?? string.Empty;
        int size = 1 + 4 + 4 + 1
            + 2 + Encoding.UTF8.GetByteCount(patternName)
            + 2 + Encoding.UTF8.GetByteCount(heights)
            + 2 + Encoding.UTF8.GetByteCount(prefabs);

        if (target == null)
        {
            Networking.Send(PacketType.CyberAction, size, w => WritePattern(w, patternName, heights, prefabs));
        }
        else
        {
            Networking.Send(PacketType.CyberAction, size, w => WritePattern(w, patternName, heights, prefabs),
                (data, len) => Networking.Send(target, data, len));
        }
    }

    private static void WritePattern(Writer w, string patternName, string heights, string prefabs)
    {
        w.Byte(OP_PATTERN);
        w.Int(CurrentWave);
        w.Id(CurrentWaveStartNetId);
        w.Bool(CurrentCustomPatternMode);
        w.LongString(patternName);
        w.LongString(heights);
        w.LongString(prefabs);
    }

    private static void BroadcastWaveState(bool force)
    {
        if (!force && CurrentWave == lastSentWave && CurrentEnemiesLeft == lastSentEnemiesLeft && LastEnemyMode == lastSentLastEnemyMode)
            return;

        lastSentWave = CurrentWave;
        lastSentEnemiesLeft = CurrentEnemiesLeft;
        lastSentLastEnemyMode = LastEnemyMode;

        Networking.Send(PacketType.CyberAction, 10, w => WriteWaveState(w));
    }

    private static void SendWaveState(P2PConnection target)
    {
        Networking.Send(PacketType.CyberAction, 10, w => WriteWaveState(w),
            (data, len) => Networking.Send(target, data, len));
    }

    private static void WriteWaveState(Writer w)
    {
        w.Byte(OP_STATE);
        w.Int(CurrentWave);
        w.Int(CurrentEnemiesLeft);
        w.Bool(LastEnemyMode);
    }

    /// <summary> Handles client sync requests on the host (never accepts client-supplied patterns). </summary>
    public static void ReadServer(P2PConnection con, uint sender, Reader r)
    {
        if (!LobbyController.IsOwner || con == null || r.Remaining < 1) return;

        byte op = r.Byte();
        if (op != OP_REQUEST) return;

        float now = Time.realtimeSinceStartup;
        if (requestTimes.TryGetValue(sender, out float last) && now - last < REQUEST_COOLDOWN) return;
        requestTimes[sender] = now;

        if (!PatternActive || Scene != "Endless") return;

        SendPattern(con);
        SendWaveState(con);
    }

    #endregion
    #region client

    /// <summary> Processes host-authoritative Cyber Grind packets on clients. </summary>
    public static void Read(Reader r)
    {
        if (LobbyController.IsOwner || r.Remaining < 1) return;

        byte op = r.Byte();
        if (op == OP_PATTERN)
        {
            if (r.Remaining < 9) return;
            int wave = r.Int();
            uint waveStartNetId = r.Id();
            bool customMode = r.Bool();
            string patternName = r.LongString();
            string heights = r.LongString();
            string prefabs = r.LongString();

            if (wave < 0 || string.IsNullOrEmpty(heights) || string.IsNullOrEmpty(prefabs)) return;

            if (ownsPattern && CurrentPattern) Dest(CurrentPattern);

            var pattern = ScriptableObject.CreateInstance<ArenaPattern>();
            pattern.name = string.IsNullOrEmpty(patternName) ? "SyncedPattern" : patternName;
            pattern.heights = heights;
            pattern.prefabs = prefabs;

            CurrentWave = wave;
            CurrentWaveStartNetId = waveStartNetId;
            CurrentCustomPatternMode = customMode;
            CurrentPatternName = patternName;
            CurrentPattern = pattern;
            ownsPattern = true;
            PatternActive = true;
            hasPendingPattern = true;

            TryApplyPendingPattern();
        }
        else if (op == OP_STATE)
        {
            if (r.Remaining < 9) return;
            int wave = r.Int();
            int enemiesLeft = Mathf.Max(0, r.Int());
            bool lastEnemy = r.Bool();

            if (wave < 0) return;

            CurrentWave = wave;
            CurrentEnemiesLeft = enemiesLeft;
            LastEnemyMode = lastEnemy;

            ApplyLastEnemyVisuals();

            if (wave > lastAppliedWave && !hasPendingPattern && Time.realtimeSinceStartup - lastAutoRequestTime >= REQUEST_COOLDOWN)
            {
                lastAutoRequestTime = Time.realtimeSinceStartup;
                RequestSync();
            }
        }
    }

    /// <summary> Applies a queued remote wave pattern once EndlessGrid is initialized. </summary>
    public static void TryApplyPendingPattern()
    {
        if (!hasPendingPattern || LobbyController.Offline || LobbyController.IsOwner) return;
        if (!grid || grid.cubes == null || !CurrentPattern) return;

        hasPendingPattern = false;

        var col = grid.GetComponent<Collider>();
        bool isFirstWave = col && col.enabled;
        if (isFirstWave)
        {
            col.enabled = false;
            var timer = ObjFind("Everything")?.transform.Find("Timer");
            if (timer) timer.gameObject.SetActive(true);
        }

        var panel = grid.waveNumberText ? grid.waveNumberText.transform.parent?.parent : null;
        if (panel) panel.gameObject.SetActive(true);

        grid.currentWave = CurrentWave;
        grid.SetGlowColor(isFirstWave);
        normalModeMethod?.Invoke(grid, null);

        // Clear leftovers from the previous wave on client, mirroring EndlessGrid.NextWave.
        var gz = gzField?.GetValue(grid) as GoreZone;
        if (gz) gz.ResetGibs();

        var tracker = ObjectTracker.Instance;
        if (tracker != null)
        {
            if (tracker.landmineList != null)
            {
                for (int i = tracker.landmineList.Count - 1; i >= 0; i--)
                    if (tracker.landmineList[i]) Dest(tracker.landmineList[i].gameObject);
            }
            if (tracker.providenceHookPointsList != null)
            {
                for (int i = tracker.providenceHookPointsList.Count - 1; i >= 0; i--)
                    if (tracker.providenceHookPointsList[i]) Dest(tracker.providenceHookPointsList[i].gameObject);
            }
        }

        var projectiles = Object.FindObjectsOfType<Projectile>();
        for (int i = 0; i < projectiles.Length; i++)
        {
            var proj = projectiles[i];
            if (proj && !proj.friendly && !proj.playerBullet) Dest(proj.gameObject);
        }

        if (spawnedPrefabsField?.GetValue(grid) is List<GameObject> prefabs)
        {
            for (int i = 0; i < prefabs.Count; i++)
            {
                var anim = prefabs[i] ? prefabs[i].GetComponent<EndlessPrefabAnimator>() : null;
                if (anim) anim.reverse = true;
            }
            prefabs.Clear();
        }
        incompletePrefabsField?.SetValue(grid, 0);

        // Drop stale client enemies from earlier waves and reset the per-wave spawn counter.
        lastAppliedWave = CurrentWave;
        EnemySync.OnCyberWave(CurrentWaveStartNetId);

        if (spawnedEnemiesField?.GetValue(grid) is List<GameObject> enemies)
            enemies.Clear();

        var anw = anwField?.GetValue(grid) as ActivateNextWave;
        if (anw) anw.deadEnemies = 0;
        grid.enemyAmount = int.MaxValue / 2;
        grid.tempEnemyAmount = 0;
        prevProgressField?.SetValue(grid, 0);

        // Keep customPatternMode false during LoadPattern to avoid fragile filename substring parsing.
        bool prevCustom = grid.customPatternMode;
        grid.customPatternMode = false;
        applyingRemotePattern = true;
        try
        {
            loadPatternMethod?.Invoke(grid, new object[] { CurrentPattern });
        }
        finally
        {
            applyingRemotePattern = false;
            grid.customPatternMode = prevCustom;
        }

        if (CurrentCustomPatternMode && !string.IsNullOrEmpty(CurrentPatternName))
        {
            var label = System.IO.Path.GetFileNameWithoutExtension(CurrentPatternName)
                .Replace("CG_", "").Replace("Cg_", "").Replace("cg_", "")
                .Replace('_', ' ').ToUpperInvariant();
            HudMessageReceiver.Instance?.SendHudMessage(label, silent: true);
        }

        PresenceController.UpdateCyberGrindWave(CurrentWave);
        Log.Info($"[CYBR] Applied wave {CurrentWave} (minNetId={CurrentWaveStartNetId})");

        if (isFirstWave) return;

        var cr = CrowdReactions.Instance;
        if (cr && cr.enabled && cr.cheerLong) cr.React(cr.cheerLong);

        if (!nm) return;

        if (nm.hp > 0)
        {
            WeaponCharges.Instance?.MaxCharges();
            nm.ResetHardDamage();
            nm.exploded = false;
            nm.GetHealth(999, silent: true);
            nm.FullStamina();
        }
        else
        {
            Movement.CyberRespawn();
        }
    }

    private static void ApplyLastEnemyVisuals()
    {
        if (!grid) return;
        if (LastEnemyMode) lastEnemyModeMethod?.Invoke(grid, null);
        else normalModeMethod?.Invoke(grid, null);
    }

    /// <summary> Whether a LoadPattern call is currently driven by CyberGrind.TryApplyPendingPattern. </summary>
    public static bool IsApplyingRemotePattern => applyingRemotePattern;

    #endregion
}
