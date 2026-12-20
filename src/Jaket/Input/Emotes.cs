namespace Jaket.Input;

using System.Collections;
using UnityEngine;

using Jaket.Assets;
using Jaket.IO;
using Jaket.Net;
using Jaket.Net.Types;
using Jaket.UI;

/// <summary> Class responsible for playing emotes. </summary>
public class Emotes : MonoSingleton<Emotes>
{
    static NewMovement nm => NewMovement.Instance;

    /// <summary> Array containing the length of all emotes in seconds. </summary>
    public static readonly float[] Length = { 2.458f, 4.708f, 1.833f, 2.875f, 0f, 9.083f, -1f, 10.104f, -1f, 3.292f, 0f, -1f };
    /// <summary> Identifier of the currently playing emote. </summary>
    public static byte Current = 0xFF, Rps;

    /// <summary> Time of the current emote start. </summary>
    public float StartTime;
    /// <summary> Whether the current emote is about to end. </summary>
    public static bool Ends => Instance != null && Current < Length.Length && Time.time - Instance.StartTime > Length[Current] && Length[Current] != -1f;

    private void Start()
    {
        // interrupt emote to prevent some bugs
        Events.OnLoad += () => Instance?.Play(0xFF);
    }

    private void Update()
    {
        // interrupt emote if space is pressed
        if (Current != 0xFF && Input.GetKey(KeyCode.Space) && !UI.Focused) Play(0xFF);
    }

    /// <summary> Plays the given emote animation. </summary>
    public void Play(byte emote)
    {
        if (emote != 0xFF && emote >= Length.Length) emote = 0xFF;

        Current = emote;
        StartTime = Time.time;

        if (nm) Dest(nm.transform.Find("Doll Preview(Clone)")?.gameObject);
        Movement.UpdateState();

        UI.Spectator.Reset();
        UI.Skateboard.Toggle();

        StopCoroutine("Clear");
        if (emote == 0xFF || !nm) return;

        Doll.Preview(emote, Rps, Shop.SelectedHat, Shop.SelectedJacket, Networking.LocalPlayer.Team);
        Bundle.Hud("emote.info", true);

        // stop sliding to prevent preview from falling underground
        if (nm.playerCollider) nm.playerCollider.height = 3.5f;
        if (nm.gc) nm.gc.transform.localPosition = new(0f, -1.256f, 0f);

        // start the coroutine if the emote is not infinite
        if (Length[emote] != -1f) StartCoroutine("Clear");
    }

    /// <summary> Clears the current emote after the end of its animation. </summary>
    public IEnumerator Clear()
    {
        if (Current >= Length.Length) yield break;
        yield return new WaitForSeconds(Length[Current] + .5f);

        if (Current == 0x03) LobbyController.Lobby?.SendChatString("#/r" + Rps);
        Play(0xFF);
    }
}
