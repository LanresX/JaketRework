namespace Jaket.UI.Dialogs;

using System;
using System.Collections.Generic;
using UnityEngine;

using Jaket.Net;
using Jaket.UI.Lib;

using static Jaket.UI.Lib.Pal;

/// <summary> Dialog that displays the list of privileged lobby members. </summary>
public class Privileges : Fragment
{
    /// <summary> Bars displaying their member groups. </summary>
    private Bar lower, upper;

    private static List<string> GetPrivileged() =>
        new((LobbyConfig.Get("privileged") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries));

    public Privileges(Transform root) : base(root, "Privileges", true)
    {
        Events.OnLobbyAction += () => { if (Shown) Rebuild(); };

        Bar(888f, 512f, b =>
        {
            b.Setup(true);
            b.Text("#privileges.name", 32f, 32);

            b.Subbar(416f, s =>
            {
                s.Setup(false, 0f);
                s.Subbar(432f, b => (lower = b).Setup(true, 0f));
                s.Subbar(432f, b => (upper = b).Setup(true, 0f));
            });
            b.Text("#privileges.warn", 32f, 16, light, TextAnchor.MiddleLeft);
        });
    }

    public override void Toggle()
    {
        base.Toggle();
        UI.Hide(UI.MidlGroup, this, Rebuild);
    }

    public override void Rebuild()
    {
        lower.Clear();
        upper.Clear();

        var privileged = GetPrivileged();
        foreach (var level in new Bar[] { lower, upper })
        {
            var upper = level == this.upper;

            if (LobbyController.Lobby?.Members.All(m => privileged.Contains(m.GetAccId().ToString()) != upper) ?? true) continue;

            var color = upper ? green : red;

            level.Text(upper ? "#privileges.upper" : "#privileges.lower", 24f, 24, color, TextAnchor.MiddleLeft);

            LobbyController.Lobby?.Members.Each(m => privileged.Contains(m.GetAccId().ToString()) == upper, m => level.TextButton(m.Name, color, () =>
            {
                if (!LobbyController.IsOwner) return;
                var id = m.GetAccId().ToString();
                var current = GetPrivileged();
                if (upper)
                    current.RemoveAll(p => p == id);
                else if (!current.Contains(id))
                    current.Add(id);
                LobbyConfig.Set("privileged", string.Join(" ", current));
            }));
        }
    }
}
