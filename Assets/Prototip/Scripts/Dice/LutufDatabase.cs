using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyundaki tüm Lütuf varlıklarını tek listede toplayan veritabanı.
/// RunState uyanırken kendi referansını Current üzerine yazar.
/// </summary>
[CreateAssetMenu(fileName = "LutufDatabase", menuName = "Broken Dice/Lütuf Veritabanı")]
public class LutufDatabase : ScriptableObject
{
    [SerializeField, Tooltip("Zindanda çıkabilecek tüm Lütuf varlıkları.")]
    private List<LutufData> all = new List<LutufData>();

    /// <summary>Sahnedeki etkin Lütuf veritabanı.</summary>
    public static LutufDatabase Current { get; set; }

    /// <summary>Veritabanındaki tüm Lütufların salt okunur listesi.</summary>
    public IReadOnlyList<LutufData> All => all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        Current = null;
    }

    /// <summary>Verilen kimliğe sahip Lütfu döner; bulunamazsa null.</summary>
    public LutufData FindById(string id)
    {
        if (string.IsNullOrEmpty(id) || all == null) return null;

        for (int i = 0; i < all.Count; i++)
        {
            LutufData lutuf = all[i];
            if (lutuf != null && string.Equals(lutuf.Id, id, StringComparison.Ordinal))
            {
                return lutuf;
            }
        }

        return null;
    }
}
