using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Koşuya özel durum: zindanda alınan Lütuflar.
/// Koşu bitince (kazanma ya da ölüm) sıfırlanır. Kalıcı olan hiçbir şey burada
/// tutulmaz — statlar ve eşyalar PlayerProgress / PlayerLoadout tarafında.
/// </summary>
public class RunState : MonoBehaviour
{
    /// <summary>Sahnedeki tek örnek. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static RunState Instance { get; private set; }

    [Header("Lütuf Verisi")]
    [SerializeField, Tooltip("Zindanda kullanılabilecek Lütufların veritabanı.")]
    private LutufDatabase database;

    [SerializeField, Tooltip("Koşu boyunca taşınabilecek en fazla Lütuf yuvası.")]
    private int lutufSlots = 8;

    private readonly List<LutufData> lutuflar = new List<LutufData>();
    private readonly List<BuffId> cachedEffects = new List<BuffId>();

    /// <summary>Bu koşuda alınmış Lütuflar (yuva sırasıyla).</summary>
    public IReadOnlyList<LutufData> Lutuflar => lutuflar;

    /// <summary>Uyumluluk: sahip olunan Lütufların etki türleri (yuva sırasıyla).</summary>
    public IReadOnlyList<BuffId> Buffs => cachedEffects;

    public int BuffSlots => lutufSlots;
    public int BuffCount => lutuflar.Count;
    public bool SlotsFull => lutuflar.Count >= lutufSlots;

    /// <summary>Uyumluluk için korunur; ek zar artık burada tutulmaz, her zaman 0 döner.</summary>
    public int BonusDice => 0;

    /// <summary>En son alınan Lütfun etki türü; HUD yuvayı kısa süre parlatmak için kullanır.</summary>
    public BuffId LastGained { get; private set; }

    /// <summary>En son Lütuf alındığı gerçek zaman (unscaled).</summary>
    public float LastGainedTime { get; private set; } = -99f;

    /// <summary>Lütuf listesi değişince tetiklenir (HUD ve diğer sistemler dinler).</summary>
    public event Action OnChanged;

    private void Awake()
    {
        Instance = this;
        if (database != null) LutufDatabase.Current = database;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Sahip olunan herhangi bir Lütuf verilen etki türünde mi?</summary>
    public bool Has(BuffId effect)
    {
        for (int i = 0; i < lutuflar.Count; i++)
        {
            LutufData lutuf = lutuflar[i];
            if (lutuf != null && lutuf.Effect == effect) return true;
        }
        return false;
    }

    /// <summary>Verilen etki türündeki tüm sahip olunan Lütufların değer toplamı.</summary>
    public float Sum(BuffId effect)
    {
        float total = 0f;
        for (int i = 0; i < lutuflar.Count; i++)
        {
            LutufData lutuf = lutuflar[i];
            if (lutuf != null && lutuf.Effect == effect) total += lutuf.Value;
        }
        return total;
    }

    /// <summary>Verilen Lütuf zaten alınmış mı?</summary>
    public bool HasLutuf(LutufData lutuf)
    {
        if (lutuf == null) return false;

        for (int i = 0; i < lutuflar.Count; i++)
        {
            LutufData owned = lutuflar[i];
            if (owned == lutuf) return true;
            if (owned != null && !string.IsNullOrEmpty(lutuf.Id) &&
                string.Equals(owned.Id, lutuf.Id, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Lütuf alınabilir mi? Yuva boşluğu, tekrar, çakışma ve stat şartı denetlenir.
    /// </summary>
    public bool CanTake(LutufData lutuf, bool ignoreRequirement = false)
    {
        if (lutuf == null) return false;
        if (SlotsFull) return false;
        if (HasLutuf(lutuf)) return false;
        if (BuffCatalog.ConflictsWith(lutuf.Effect, cachedEffects)) return false;
        if (!ignoreRequirement && !lutuf.IsUnlocked) return false;
        return true;
    }

    /// <summary>Lütfu ekler. Alınamıyorsa false döner.</summary>
    public bool AddLutuf(LutufData lutuf, bool ignoreRequirement = false)
    {
        if (!CanTake(lutuf, ignoreRequirement)) return false;

        lutuflar.Add(lutuf);
        cachedEffects.Add(lutuf.Effect);
        LastGained = lutuf.Effect;
        LastGainedTime = Time.unscaledTime;

        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Verilen yuvadaki Lütfu yenisiyle değiştirir.</summary>
    public bool ReplaceLutuf(int slotIndex, LutufData lutuf)
    {
        if (lutuf == null) return false;
        if (slotIndex < 0 || slotIndex >= lutuflar.Count) return false;
        if (HasLutuf(lutuf)) return false;
        if (ConflictsWithOtherSlots(lutuf.Effect, slotIndex)) return false;

        lutuflar[slotIndex] = lutuf;
        cachedEffects[slotIndex] = lutuf.Effect;
        LastGained = lutuf.Effect;
        LastGainedTime = Time.unscaledTime;

        OnChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Uyumluluk: veritabanında bu etkiye sahip alınmamış ilk Lütuf alınabilir mi?
    /// </summary>
    public bool CanTake(BuffId id, bool ignoreRequirement = false)
    {
        LutufData candidate = FindFirstUnowned(id);
        return candidate != null && CanTake(candidate, ignoreRequirement);
    }

    /// <summary>
    /// Uyumluluk: veritabanında bu etkiye sahip alınmamış ilk Lütfu ekler.
    /// </summary>
    public bool AddBuff(BuffId id, bool ignoreRequirement = false)
    {
        LutufData candidate = FindFirstUnowned(id);
        return candidate != null && AddLutuf(candidate, ignoreRequirement);
    }

    /// <summary>Uyumluluk için korunur; hiçbir şey eklemez.</summary>
    public void AddBonusDice(int amount)
    {
        // Bilinçli olarak boş: ek zar artık RunState üzerinden yönetilmiyor.
    }

    /// <summary>Koşu bitti: alınan tüm Lütuflar sıfırlanır.</summary>
    public void ClearRun()
    {
        bool changed = lutuflar.Count > 0;

        lutuflar.Clear();
        cachedEffects.Clear();
        LastGainedTime = -99f;

        if (changed) OnChanged?.Invoke();
    }

    /// <summary>
    /// Hata ayıklama: verilen Lütfu stat şartını yok sayarak ekler; zaten varsa kaldırır.
    /// Eklendiyse true, kaldırıldıysa false döner.
    /// </summary>
    public bool DebugToggleLutuf(LutufData lutuf)
    {
        if (lutuf == null) return false;

        int existingIndex = FindLutufIndex(lutuf);
        if (existingIndex >= 0)
        {
            lutuflar.RemoveAt(existingIndex);
            cachedEffects.RemoveAt(existingIndex);
            OnChanged?.Invoke();
            return false;
        }

        // Çakışan etki (Sekme <-> Hayalet Zar) varsa temizle ki çelişki oluşmasın.
        BuffId? rakip = null;
        if (lutuf.Effect == BuffId.Bounce) rakip = BuffId.Ghost;
        else if (lutuf.Effect == BuffId.Ghost) rakip = BuffId.Bounce;

        if (rakip.HasValue)
        {
            for (int i = lutuflar.Count - 1; i >= 0; i--)
            {
                if (lutuflar[i] != null && lutuflar[i].Effect == rakip.Value)
                {
                    lutuflar.RemoveAt(i);
                    cachedEffects.RemoveAt(i);
                }
            }
        }

        lutuflar.Add(lutuf);
        cachedEffects.Add(lutuf.Effect);
        LastGained = lutuf.Effect;
        LastGainedTime = Time.unscaledTime;

        OnChanged?.Invoke();
        return true;
    }

    private int FindLutufIndex(LutufData lutuf)
    {
        for (int i = 0; i < lutuflar.Count; i++)
        {
            LutufData owned = lutuflar[i];
            if (owned == lutuf) return i;
            if (owned != null && !string.IsNullOrEmpty(lutuf.Id) &&
                string.Equals(owned.Id, lutuf.Id, StringComparison.Ordinal))
            {
                return i;
            }
        }
        return -1;
    }

    private LutufData FindFirstUnowned(BuffId id)
    {
        LutufDatabase db = database != null ? database : LutufDatabase.Current;
        if (db == null || db.All == null) return null;

        IReadOnlyList<LutufData> all = db.All;
        for (int i = 0; i < all.Count; i++)
        {
            LutufData candidate = all[i];
            if (candidate == null || candidate.Effect != id) continue;
            if (HasLutuf(candidate)) continue;
            return candidate;
        }

        return null;
    }

    private bool ConflictsWithOtherSlots(BuffId candidate, int ignoredSlot)
    {
        BuffId rakip;
        if (candidate == BuffId.Bounce) rakip = BuffId.Ghost;
        else if (candidate == BuffId.Ghost) rakip = BuffId.Bounce;
        else return false;

        for (int i = 0; i < lutuflar.Count; i++)
        {
            if (i == ignoredSlot) continue;
            LutufData owned = lutuflar[i];
            if (owned != null && owned.Effect == rakip) return true;
        }

        return false;
    }
}
