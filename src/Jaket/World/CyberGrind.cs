namespace Jaket.World;

using System.Text;
using UnityEngine;

using Jaket.Content;
using Jaket.Input;
using Jaket.IO;
using Jaket.Net;

/// <summary> Class responsible for Cyber Grind synchronization. </summary>
public class CyberGrind
{
    static EndlessGrid grid => EndlessGrid.Instance;
    static NewMovement nm => NewMovement.Instance;

    /// <summary> Current wave number used for display on the Huge Flying Panel™. </summary>
    public static int CurrentWave;
    /// <summary> Current pattern containing heights and prefabs. </summary>
    public static ArenaPattern CurrentPattern;

    /// <summary> Number of living players. </summary>
    public static int PlayersAlive()
    {
        int amount = (nm && !nm.dead) ? 1 : 0;
        Networking.Entities.Player(p => p.Health > 0, p => amount++);
        return amount;
    }

    /// <summary> Sends the current arena pattern to all clients. </summary>
    public static void SyncPattern(ArenaPattern pattern)
    {
        if (!grid || pattern == null) return;

        var heights = pattern.heights ?? "";
        var prefabs = pattern.prefabs ?? "";
        int size = 8 + Encoding.UTF8.GetByteCount(heights) + Encoding.UTF8.GetByteCount(prefabs);

        Networking.Send(PacketType.CyberAction, size, w =>
        {
            // TODO parse pattern to optimize the size of the packet
            w.Int(grid.currentWave);
            w.LongString(heights);
            w.LongString(prefabs);
        });
    }

    /// <summary> Reads and loads a pattern from memory. </summary>
    public static void LoadPattern(Reader r)
    {
        // read the wave and activate the Huge Flying Panel™
        CurrentWave = r.Int();
        var panel = grid && grid.waveNumberText ? grid.waveNumberText.transform.parent?.parent : null;
        if (panel) panel.gameObject.SetActive(true);

        // read the pattern and launch the wave
        CurrentPattern = new ArenaPattern { heights = r.LongString(), prefabs = r.LongString() };
        LoadPattern(CurrentPattern);
    }

    /// <summary> Loads the given pattern and invokes the next wave. </summary>
    public static void LoadPattern(ArenaPattern pattern)
    {
        if (!grid || pattern == null) return;

        // TODO replace with a patch
        // start a new wave with the synced pattern
        Call("NextWave", grid);

        // do not reset any value if it is the first load
        var col = grid.GetComponent<Collider>();
        if (col && col.enabled)
        {
            col.enabled = false; // start the timer and the music
            var timer = ObjFind("Everything")?.transform.Find("Timer");
            if (timer) timer.gameObject.SetActive(true);
            return;
        }

        // play cheering sound effect
        var cr = CrowdReactions.Instance;
        if (cr) cr.React(cr.cheerLong);

        if (!nm) return;

        if (nm.hp > 0)
        {
            WeaponCharges.Instance?.MaxCharges();

            nm.ResetHardDamage();
            nm.exploded = false;
            nm.GetHealth(999, silent: true);
            nm.FullStamina();
        }
        else Movement.CyberRespawn();
    }
}
