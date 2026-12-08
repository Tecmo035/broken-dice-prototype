using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyundaki tüm kalıcı eşya varlıklarını tek listede toplayan veritabanı.
/// PlayerLoadout uyanırken kendi referansını Current üzerine yazar.
/// </summary>
[CreateAssetMenu(fileName = "ItemDatabase", menuName = "Broken Dice/Eşya Veritabanı")]
public class ItemDatabase : ScriptableObject
{
    [SerializeField, Tooltip("Tüccar'da satılabilecek tüm kalıcı eşya varlıkları.")]
    private List<ItemData> items = new List<ItemData>();

    /// <summary>Sahnedeki etkin eşya veritabanı.</summary>
    public static ItemDatabase Current { get; set; }

    /// <summary>Veritabanındaki tüm eşyaların salt okunur listesi.</summary>
    public IReadOnlyList<ItemData> All => items;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        Current = null;
    }

    /// <summary>Verilen kimliğe sahip eşyayı döner; bulunamazsa null.</summary>
    public ItemData FindById(string id)
    {
        if (string.IsNullOrEmpty(id) || items == null) return null;

        for (int i = 0; i < items.Count; i++)
        {
            ItemData item = items[i];
            if (item != null && string.Equals(item.Id, id, StringComparison.Ordinal))
            {
                return item;
            }
        }

        return null;
    }
}
