using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncunun Tüccar'dan Kader Kırıntısı ile satın aldığı kalıcı pasif eşyalar.
/// Sahiplik bilgisi PlayerProgress JSON kaydında (id metni olarak) tutulur;
/// satın alınan her eşya otomatik olarak kuşanılmış sayılır (en fazla 6 yuva).
/// </summary>
public class PlayerLoadout : MonoBehaviour
{
    /// <summary>Sahnedeki tek örnek. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static PlayerLoadout Instance { get; private set; }

    [Header("Veri ve Yuvalar")]
    [SerializeField, Tooltip("Oyundaki tüm kalıcı eşyaları içeren veritabanı.")]
    private ItemDatabase database;

    [SerializeField, Tooltip("Sahip olunabilecek en fazla eşya sayısı.")]
    private int slots = 6;

    private readonly List<ItemData> owned = new List<ItemData>();
    private readonly List<ItemId> equipped = new List<ItemId>();

    private PlayerProgress subscribedProgress;

    /// <summary>Etkin eşya veritabanı (önce Inspector referansı, yoksa Current).</summary>
    private ItemDatabase ActiveDatabase => database != null ? database : ItemDatabase.Current;

    /// <summary>Satın alınmış ve etkin olan tüm eşya verileri.</summary>
    public IReadOnlyList<ItemData> Owned
    {
        get
        {
            EnsureSynced();
            return owned;
        }
    }

    /// <summary>Uyumluluk: sahip olunan eşyaların etki kimlikleri.</summary>
    public IReadOnlyList<ItemId> Equipped
    {
        get
        {
            EnsureSynced();
            return equipped;
        }
    }

    public int Slots => Mathf.Max(1, slots);

    public int Count
    {
        get
        {
            EnsureSynced();
            return owned.Count;
        }
    }

    public bool IsFull => Count >= Slots;

    /// <summary>Sahip olunan eşyalar veya kalıcı ilerleme değişince tetiklenir.</summary>
    public event Action OnChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        if (database != null) ItemDatabase.Current = database;
        TrySubscribeAndSync();
    }

    private void OnEnable()
    {
        TrySubscribeAndSync();
    }

    private void Start()
    {
        TrySubscribeAndSync();
    }

    private void OnDisable()
    {
        UnsubscribeProgress();
    }

    private void OnDestroy()
    {
        UnsubscribeProgress();
        if (Instance == this) Instance = null;
    }

    /// <summary>Sahip olunan herhangi bir eşya verilen etkiye sahip mi?</summary>
    public bool Has(ItemId effect)
    {
        EnsureSynced();

        for (int i = 0; i < owned.Count; i++)
        {
            ItemData item = owned[i];
            if (item != null && item.Effect == effect) return true;
        }

        return false;
    }

    /// <summary>Oyuncu bu eşyaya zaten sahip mi?</summary>
    public bool Owns(ItemData item)
    {
        if (item == null || string.IsNullOrEmpty(item.Id)) return false;

        EnsureSynced();
        PlayerProgress progress = PlayerProgress.Instance;
        return progress != null && progress.OwnsItem(item.Id);
    }

    /// <summary>
    /// Eşya satın alınabilir mi? Sahip olmama, boş yuva, stat şartı ve yeterli Kırıntı denetlenir.
    /// </summary>
    public bool CanBuy(ItemData item, out string reason)
    {
        if (item == null || string.IsNullOrEmpty(item.Id))
        {
            reason = "Geçersiz eşya.";
            return false;
        }

        EnsureSynced();
        PlayerProgress progress = PlayerProgress.Instance;
        if (progress == null)
        {
            reason = "Kayıt sistemi hazır değil.";
            return false;
        }

        if (progress.OwnsItem(item.Id))
        {
            reason = "Bu eşyaya zaten sahipsin.";
            return false;
        }

        if (IsFull)
        {
            reason = "Eşya yuvaları dolu.";
            return false;
        }

        if (!item.MeetsRequirement)
        {
            reason = item.RequirementText;
            return false;
        }

        if (progress.Shards < item.Price)
        {
            reason = "Yeterli Kader Kırıntısı yok.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    /// <summary>
    /// Şartlar tutuyorsa Kırıntıyı harcar, eşyayı kalıcı kayda ekler ve önbelleği yeniler.
    /// </summary>
    public bool TryBuy(ItemData item, out string reason)
    {
        if (!CanBuy(item, out reason)) return false;

        PlayerProgress progress = PlayerProgress.Instance;
        int price = Mathf.Max(0, item.Price);

        if (price > 0 && !progress.TrySpend(price))
        {
            reason = "Yeterli Kader Kırıntısı yok.";
            return false;
        }

        progress.AddItem(item.Id);
        RebuildCache();
        reason = string.Empty;
        return true;
    }

    /// <summary>Uyumluluk: eski Silahlık aç/kapa çağrısı artık desteklenmez.</summary>
    public bool Toggle(ItemId id, out string reason)
    {
        reason = "Tüccar'dan satın al";
        return false;
    }

    /// <summary>Uyumluluk: F9 sıfırlamasında eşya önbelleğini temizleyip bildirir.</summary>
    public void ClearAll()
    {
        EnsureSynced();
        RebuildCache();
        OnChanged?.Invoke();
    }

    private void EnsureSynced()
    {
        if (subscribedProgress == null && PlayerProgress.Instance != null)
        {
            TrySubscribeAndSync();
        }
    }

    private void TrySubscribeAndSync()
    {
        if (database != null && ItemDatabase.Current == null)
        {
            ItemDatabase.Current = database;
        }

        PlayerProgress progress = PlayerProgress.Instance;
        if (progress != null && subscribedProgress != progress)
        {
            UnsubscribeProgress();
            subscribedProgress = progress;
            subscribedProgress.OnProgressChanged += HandleProgressChanged;
        }

        RebuildCache();
    }

    private void UnsubscribeProgress()
    {
        if (subscribedProgress == null) return;
        subscribedProgress.OnProgressChanged -= HandleProgressChanged;
        subscribedProgress = null;
    }

    private void HandleProgressChanged()
    {
        RebuildCache();
        OnChanged?.Invoke();
    }

    private void RebuildCache()
    {
        owned.Clear();
        equipped.Clear();

        PlayerProgress progress = PlayerProgress.Instance;
        ItemDatabase db = ActiveDatabase;
        if (progress == null || db == null || db.All == null) return;

        IReadOnlyList<ItemData> all = db.All;
        for (int i = 0; i < all.Count; i++)
        {
            ItemData item = all[i];
            if (item == null || string.IsNullOrEmpty(item.Id)) continue;
            if (!progress.OwnsItem(item.Id)) continue;

            owned.Add(item);
            if (!equipped.Contains(item.Effect))
            {
                equipped.Add(item.Effect);
            }
        }
    }
}
