namespace Jaket.IO;

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

using Jaket.Assets;

/// <summary> Class responsible for saving purchases in the mod shop. </summary>
public static class Shop
{
    /// <summary> Path to the file in which the purchases are saved. </summary>
    public static string SavePath => Files.Join(GameProgressSaver.SavePath, "customization.bepis");
    /// <summary> The first jacket is approximately in the middle of the list, but not exactly, because there are two more hats. </summary>
    public static int FirstJacket => Entries == null ? 0 : Entries.Length / 2 + 1;

    /// <summary> Cosmetic trinkets that can be bought in the terminal shop. </summary>
    public static ShopEntry[] Entries;

    /// <summary> Hat and jacket chosen by the player. </summary>
    public static int SelectedHat, SelectedJacket;
    /// <summary> Bit mask containing purchased trinkets. </summary>
    public static ulong Unlocked;

    /// <summary> Loads the list of shop entries. </summary>
    public static void Load(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            Entries = [];
            return;
        }

        json = Regex.Replace(json, "//[^\r\n]*", string.Empty);
        var list = new List<ShopEntry>();
        int pos = 0;

        while (pos < json.Length)
        {
            int s = json.IndexOf('{', pos);
            if (s == -1) break;
            int e = json.IndexOf('}', s);
            if (e == -1) break;

            var entry = JsonUtility.FromJson<ShopEntry>(json.Substring(s, e - s + 1));
            if (entry != null) list.Add(entry);
            pos = e + 1;
        }

        Entries = list.ToArray();
    }

    #region save & load

    /// <summary> Saves the purchases to this save file. </summary>
    public static void SavePurchases()
    {
        Files.Delete(SavePath);
        Files.Write(SavePath, w =>
        {
            w.Write(SelectedHat);
            w.Write(SelectedJacket);
            w.Write(Unlocked);
        });
    }

    /// <summary> Loads the purchases made in this save file. </summary>
    public static void LoadPurchases()
    {
        SelectedHat = 0;
        SelectedJacket = FirstJacket;
        Unlocked = 0UL;

        if (Files.Exists(SavePath))
        {
            try
            {
                Files.Read(SavePath, r =>
                {
                    SelectedHat = r.ReadInt32();
                    SelectedJacket = r.ReadInt32();
                    Unlocked = r.ReadUInt64();
                });
            }
            catch (Exception ex)
            {
                Log.Warning($"[SHOP] Failed to load purchases from {SavePath}: {ex.Message}");
                SelectedHat = 0;
                SelectedJacket = FirstJacket;
                Unlocked = 0UL;
            }
        }

        if (Entries != null && Entries.Length > 0)
        {
            SelectedHat = Mathf.Clamp(SelectedHat, 0, Entries.Length - 1);
            SelectedJacket = Mathf.Clamp(SelectedJacket, 0, Entries.Length - 1);
        }
        else
        {
            SelectedHat = 0;
            SelectedJacket = 0;
        }
    }

    #endregion
    #region progress

    /// <summary> Whether the given entry was purchased in this save. </summary>
    public static bool IsUnlocked(int entryId)
    {
        if (Entries == null || entryId < 0 || entryId >= Entries.Length) return false;
        if (Entries[entryId].cost == 0) return true;
        return entryId < 64 && (Unlocked & (1UL << entryId)) != 0UL;
    }

    /// <summary> Purchases the given entry. </summary>
    public static void Unlock(int entryId)
    {
        if (Entries == null || entryId < 0 || entryId >= Entries.Length || entryId >= 64) return;
        Unlocked |= 1UL << entryId;
    }

    /// <summary> Returns the icon of the given entry. </summary>
    public static Sprite Icon(int entryId) => ModAssets.ShopIcons[Entries[entryId].historicalId];

    #endregion
}

[System.Serializable]
public class ShopEntry
{
    /// <summary> This id is assigned to a new entry once and never changes, so that purchases are not discarded after adding new entries. </summary>
    public int historicalId;
    /// <summary> This id may change and displays the position of purchase in the suits hierarchy. </summary>
    public int hierarchyId;
    /// <summary> Cost of the entry in Ps. </summary>
    public int cost;
}
