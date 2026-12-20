namespace Jaket.Sprays;

using System.Collections.Generic;
using UnityEngine;

using Jaket.Assets;
using Jaket.IO;
using Jaket.Net;
using Jaket.Net.Admin;
using Jaket.UI.Dialogs;

/// <summary> Class responsible for managing spray images. </summary>
public static class SprayManager
{
    /// <summary> Images of the local player. </summary>
    public static List<SprayImage> Local = new();
    /// <summary> Images of the remote players. </summary>
    public static Dictionary<uint, SprayImage> Remote = new();

    /// <summary> Image chosen by the local player. </summary>
    public static SprayImage Selected, Uploaded;
    /// <summary> Sound played by new spray elements. </summary>
    public static AudioClip Puh;
    /// <summary> Whether event handlers and assets have been initialized. </summary>
    private static bool initialized;

    /// <summary> Loads spray images of the local player. </summary>
    public static void Load()
    {
        var oldLocal = new List<SprayImage>(Local);
        Local.Clear();

        Files.MakeDir(Files.Sprays);
        Files.IterAll(f => Local.Add(new(f)), Files.Sprays, SprayImage.SUPPORTED.Split('#'));

        Log.Info($"[SPRY] Loaded {Local.Count} sprays: {string.Join(", ", Local.ConvertAll(s => s.Name))}");

        Selected = Local.Find(s => s.Name == SpraySettings.Current && s.Valid);
        Uploaded = null;

        foreach (var old in oldLocal) old?.Dispose();

        // this method may be called multiple times to refresh the local images
        if (initialized) return;
        initialized = true;

        GameAssets.Sound("Impacts/Explosion Harmless.wav", c => Puh = c);

        Events.OnLobbyEnter += () =>
        {
            Uploaded = null;
            foreach (var img in Remote.Values) img?.Dispose();
            Remote.Clear();
            SprayDistributor.Remove();
        };
        Events.OnLoad += () =>
        {
            if (!LobbyController.IsOwner && Uploaded == null && Selected != null && Selected.Valid) UploadLocal();
        };
        Events.OnMemberJoin += m =>
        {
            if (LobbyController.IsOwner) Upload(m.GetAccId());
        };
        Events.OnMemberLeave += m =>
        {
            var id = m.GetAccId();
            if (Remote.TryGetValue(id, out var img))
            {
                Remote.Remove(id);
                img?.Dispose();
            }
            SprayDistributor.Remove(id);
        };
        Events.EveryTick += SprayDistributor.ProcessUploads;
    }

    /// <summary> Finds spray image of the given member. </summary>
    public static SprayImage Find(uint owner)
    {
        if (owner == AccId && (Selected == null || !Selected.Valid))
        {
            Bundle.Hud("spray.choose");
            return null;
        }
        if (Administration.Hidden.Contains(owner) || (owner != AccId && !SpraySettings.Enabled)) return null;

        return owner == AccId ? Selected : Remote.TryGetValue(owner, out var s) ? s : null;
    }

    /// <summary> Uploads all sprays to the given member. </summary>
    public static void Upload(uint target) => Events.Post(
        () => !LobbyController.Contains(target) || (!SprayDistributor.Busy && Networking.Connections.Any(c => c.UserData == target)),
        () =>
        {
            if (!LobbyController.Contains(target)) return;
            var con = Networking.Connections.Find(c => c.UserData == target);
            if (con == null) return;

            if (Selected != null && Selected.Valid) SprayDistributor.Upload(AccId, Selected, con);

            Remote.Each(p =>
            {
                if (p.Value != null) SprayDistributor.Upload(p.Key, p.Value, con);
            });
        });

    /// <summary> Uploads the selected spray to all members. </summary>
    public static void UploadLocal() => Events.Post(() => LobbyController.Offline || !SprayDistributor.Busy, () =>
    {
        if (LobbyController.Offline) return;
        var selected = Selected;
        if (selected == null || !selected.Valid)
        {
            Uploaded = null;
            return;
        }

        Uploaded = selected;
        if (LobbyController.IsOwner)
            Networking.Connections.Each(c => SprayDistributor.Upload(AccId, selected, c));
        else if (Networking.Client?.Connection != null)
            SprayDistributor.Upload(AccId, selected, Networking.Client.Connection);
    });
}
