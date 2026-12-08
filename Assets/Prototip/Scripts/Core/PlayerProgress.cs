using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Dört kalıcı stat.</summary>
public enum StatType
{
    Strength,
    Agility,
    Intellect,
    Endurance
}

/// <summary>
/// Kalıcı ilerleme: Kader Kırıntısı, dört stat, zar yüzü kademesi, zindan/diyar
/// ilerlemesi, parçalar, sahip olunan eşyalar ve görülmüş bayraklar JSON kaydında tutulur.
/// </summary>
public class PlayerProgress : MonoBehaviour
{
    /// <summary>Sahnedeki tek örnek. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static PlayerProgress Instance { get; private set; }

    [Header("Denge Verisi")]
    [SerializeField, Tooltip("Oyun denge verisi (stat maliyeti, zar yüzleri, Kırıntı ödülleri).")]
    private GameBalance balance;

    [Header("Başlangıç Değerleri")]
    [SerializeField, Tooltip("Kayıt yokken başlangıç Güç değeri.")]
    private int startStrength = 1;
    [SerializeField, Tooltip("Kayıt yokken başlangıç Çeviklik değeri.")]
    private int startAgility = 1;
    [SerializeField, Tooltip("Kayıt yokken başlangıç Zekâ değeri.")]
    private int startIntellect = 1;
    [SerializeField, Tooltip("Kayıt yokken başlangıç Dayanıklılık değeri.")]
    private int startEndurance = 1;

    private SaveData data = new SaveData();

    private GameBalance Balance => balance != null ? balance : GameBalance.Get();

    public int Strength => data.strength;
    public int Agility => data.agility;
    public int Intellect => data.intellect;
    public int Endurance => data.endurance;

    /// <summary>Oyuncunun kalıcı Kader Kırıntısı miktarı (harcanmadıkça azalmaz, ölünce kaybolmaz).</summary>
    public int Shards => data.shards;

    /// <summary>Mevcut zar yüzü kademesi (0 = d4, 1 = d6, ..., 5 = d20).</summary>
    public int FaceTier => data.faceTier;

    /// <summary>Mevcut zar yüz sayısı (GameBalance'tan okunur).</summary>
    public int FaceCount
    {
        get
        {
            int count = Balance.FaceCountForTier(data.faceTier);
            if (count > 0) return count;

            // Kayıttaki kademe tavanın üstündeyse en yüksek kademeye sabitle.
            int fallback = Balance.FaceCountForTier(Balance.MaxFaceTier);
            return fallback > 0 ? fallback : 4;
        }
    }

    /// <summary>Bir sonraki zar yüzü kademesine geçiş maliyeti (-1 = tavan).</summary>
    public int NextFaceCost => Balance.FaceUpgradeCost(data.faceTier + 1);

    /// <summary>Toplanan toplam parça sayısı.</summary>
    public int FragmentCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < data.fragments.Length; i++)
            {
                if (data.fragments[i]) count++;
            }
            return count;
        }
    }

    /// <summary>Sahip olunan toplam eşya sayısı.</summary>
    public int OwnedItemCount => data.ownedItems.Count;

    /// <summary>Oyuncunun şu an giyili (seçili) kostüm kimliği.</summary>
    public string SelectedCostume => data.selectedCostume;

    /// <summary>Açılmış kostüm kimlikleri listesi.</summary>
    public IReadOnlyList<string> UnlockedCostumes => data.unlockedCostumes;

    /// <summary>Açılmış toplam kostüm sayısı.</summary>
    public int UnlockedCostumeCount => data.unlockedCostumes != null ? data.unlockedCostumes.Count : 1;

    /// <summary>Sığınak'ta bildirimi bekleyen yeni açılmış kostüm kimlikleri.</summary>
    public IReadOnlyList<string> PendingCostumeNotifications => data.pendingCostumeNotifications;

    /// <summary>Uyumluluk: eski kodların okuduğu ödül puanı doğrudan Kader Kırıntısı'nı döner.</summary>
    public int RewardPoints => Shards;

    /// <summary>Statlar değişince tetiklenir.</summary>
    public event System.Action OnStatsChanged;

    /// <summary>Kader Kırıntısı değişince değişim miktarıyla (+ekleme / -harcama) tetiklenir.</summary>
    public event System.Action<int> OnShardsChanged;

    /// <summary>Herhangi bir kalıcı kayıt değişikliğinde tetiklenir.</summary>
    public event System.Action OnProgressChanged;

    /// <summary>Seçili kostüm değiştiğinde yeni kostüm kimliğiyle tetiklenir.</summary>
    public event System.Action<string> OnCostumeChanged;

    /// <summary>Yeni bir kostüm açıldığında açılan kostüm kimliğiyle tetiklenir.</summary>
    public event System.Action<string> OnCostumeUnlocked;

    private void Awake()
    {
        Instance = this;
        if (balance != null) GameBalance.Current = balance;
        Load();
    }

    private void OnEnable()
    {
        BossEnemy.OnBossDefeated += HandleBossDefeated;
    }

    private void OnDisable()
    {
        BossEnemy.OnBossDefeated -= HandleBossDefeated;
    }

    private void OnDestroy()
    {
        BossEnemy.OnBossDefeated -= HandleBossDefeated;
        if (Instance == this) Instance = null;
    }

    // =====================================================================
    // Statlar
    // =====================================================================

    public int GetStat(StatType stat)
    {
        switch (stat)
        {
            case StatType.Strength: return data.strength;
            case StatType.Agility: return data.agility;
            case StatType.Intellect: return data.intellect;
            default: return data.endurance;
        }
    }

    /// <summary>Verilen stat şartı karşılanıyor mu? (eşya ve buff kilitleri bunu kullanır)</summary>
    public bool Meets(StatType stat, int required)
    {
        return GetStat(stat) >= required;
    }

    /// <summary>Verilen statı bir seviye yükseltmenin Kırıntı maliyeti (-1 = tavan).</summary>
    public int StatCost(StatType stat)
    {
        return Balance.StatCost(GetStat(stat));
    }

    /// <summary>Kırıntı yeterliyse ilgili statı 1 arttırır, kaydeder ve olayları tetikler.</summary>
    public bool TryBuyStat(StatType stat)
    {
        int cost = StatCost(stat);
        if (cost < 0 || data.shards < cost) return false;

        data.shards -= cost;

        switch (stat)
        {
            case StatType.Strength: data.strength++; break;
            case StatType.Agility: data.agility++; break;
            case StatType.Intellect: data.intellect++; break;
            default: data.endurance++; break;
        }

        Save();
        if (cost > 0) OnShardsChanged?.Invoke(-cost);
        OnStatsChanged?.Invoke();
        OnProgressChanged?.Invoke();
        return true;
    }

    // =====================================================================
    // Kader Kırıntısı
    // =====================================================================

    /// <summary>Kalıcı Kader Kırıntısı ekler ve kaydı günceller.</summary>
    public void AddShards(int amount)
    {
        if (amount <= 0) return;

        RunState run = RunState.Instance;
        if (run != null)
        {
            float bonus = run.Sum(BuffId.ShardBonusPercent);
            if (!Mathf.Approximately(bonus, 0f))
            {
                amount = Mathf.RoundToInt(amount * (1f + bonus));
                if (amount <= 0) return;
            }
        }

        data.shards += amount;
        Save();
        OnShardsChanged?.Invoke(amount);
        OnProgressChanged?.Invoke();
    }

    /// <summary>Yeterli Kader Kırıntısı varsa harcar ve kaydeder.</summary>
    public bool TrySpend(int amount)
    {
        if (amount < 0) return false;
        if (amount == 0) return true;
        if (data.shards < amount) return false;

        data.shards -= amount;
        Save();
        OnShardsChanged?.Invoke(-amount);
        OnProgressChanged?.Invoke();
        return true;
    }

    // =====================================================================
    // Zar Yüzü Yükseltme
    // =====================================================================

    /// <summary>Yeterli Kırıntı varsa ve tavanda değilse zar yüzü kademesini 1 yükseltir.</summary>
    public bool TryUpgradeFace()
    {
        int cost = NextFaceCost;
        if (cost < 0 || data.shards < cost) return false;

        data.shards -= cost;
        data.faceTier++;
        Save();
        if (cost > 0) OnShardsChanged?.Invoke(-cost);
        OnProgressChanged?.Invoke();
        return true;
    }

    // =====================================================================
    // Zindan ve Diyar İlerlemesi
    // =====================================================================

    /// <summary>Verilen diyar açık mı? Diyar 0 her zaman açık; r diyarı için r-1 parçası gerekir.</summary>
    public bool IsRealmUnlocked(int realm)
    {
        if (!IsValidRealm(realm)) return false;
        if (realm == 0) return true;
        // Önceki diyarın 9. (boss) zindanı tamamlanınca açılır. 1-9'da Sahte Peygamber parça vermez,
        // bu yüzden parça değil zindanın tamamlanması şart koşulur.
        return IsDungeonCompleted(realm - 1, 8);
    }

    /// <summary>Verilen diyardaki zindan açık mı? (index 0 her zaman açık; index ≤ enYüksekTamamlanan + 1)</summary>
    public bool IsDungeonUnlocked(int realm, int index)
    {
        if (!IsValidRealm(realm) || index < 0) return false;
        if (index == 0) return true;
        return index <= data.highestCompletedDungeon[realm] + 1;
    }

    /// <summary>Verilen diyardaki zindan daha önce tamamlandı mı?</summary>
    public bool IsDungeonCompleted(int realm, int index)
    {
        if (!IsValidRealm(realm) || index < 0) return false;
        return index <= data.highestCompletedDungeon[realm];
    }

    /// <summary>Verilen diyardaki zindanı tamamlandı olarak işaretler.</summary>
    public void MarkDungeonCompleted(int realm, int index)
    {
        if (!IsValidRealm(realm) || index < 0) return;

        bool changed = index > data.highestCompletedDungeon[realm];
        if (changed)
        {
            data.highestCompletedDungeon[realm] = index;
            Save();
            OnProgressChanged?.Invoke();
        }

        // Zindan tamamlama koşullarına bağlı kostümleri (Mahzen 1-9, Çürük Orman 2-9) kontrol et.
        CheckCostumeUnlockConditions();
    }

    // =====================================================================
    // Parçalar, Eşyalar ve Bayraklar
    // =====================================================================

    public bool HasFragment(int index)
    {
        if (!IsValidRealm(index)) return false;
        return data.fragments[index];
    }

    public void AddFragment(int index)
    {
        if (!IsValidRealm(index)) return;
        if (data.fragments[index]) return;

        data.fragments[index] = true;
        Save();
        OnProgressChanged?.Invoke();

        // Çürük Orman parçası (1) Çürük Cadı'nın yenildiğini de gösterir.
        CheckCostumeUnlockConditions();
    }

    public bool OwnsItem(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        return data.ownedItems.Contains(id);
    }

    public void AddItem(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (data.ownedItems.Contains(id)) return;

        data.ownedItems.Add(id);
        Save();
        OnProgressChanged?.Invoke();
    }

    public bool HasFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag)) return false;
        return data.seenFlags.Contains(flag);
    }

    public void SetFlag(string flag)
    {
        if (string.IsNullOrEmpty(flag)) return;
        if (data.seenFlags.Contains(flag)) return;

        data.seenFlags.Add(flag);
        Save();
        OnProgressChanged?.Invoke();
    }

    // =====================================================================
    // Kostümler
    // =====================================================================

    /// <summary>Verilen kostüm kimliği oyuncu için açık mı?</summary>
    public bool IsCostumeUnlocked(string id)
    {
        if (!KostumKatalogu.GecerliIdMi(id)) return false;
        if (string.Equals(id, KostumKatalogu.VarsayilanKostumId, StringComparison.Ordinal)) return true;
        return data.unlockedCostumes != null && data.unlockedCostumes.Contains(id);
    }

    /// <summary>Açılmış bir kostümü seçip giyer ve kaydeder.</summary>
    public bool SelectCostume(string id)
    {
        if (!IsCostumeUnlocked(id)) return false;
        if (string.Equals(data.selectedCostume, id, StringComparison.Ordinal)) return true;

        data.selectedCostume = id;
        Save();
        OnCostumeChanged?.Invoke(id);
        OnProgressChanged?.Invoke();
        return true;
    }

    /// <summary>Kırıntı ile satın alınabilir bir kostümü Kırıntı harcayarak açar ve kaydeder.</summary>
    public bool TryBuyCostume(string id)
    {
        if (!KostumKatalogu.TryGet(id, out KostumTanimi tanim)) return false;
        if (tanim.KosulTuru != KostumKosulTuru.Kirinti || tanim.Fiyat <= 0) return false;
        if (IsCostumeUnlocked(tanim.Id)) return false;
        if (data.shards < tanim.Fiyat) return false;

        data.shards -= tanim.Fiyat;
        data.unlockedCostumes.Add(tanim.Id);
        Save();

        OnShardsChanged?.Invoke(-tanim.Fiyat);
        OnCostumeUnlocked?.Invoke(tanim.Id);
        OnProgressChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Verilen kostümü açar ve kaydeder. <paramref name="queueNotification"/> true ise
    /// Sığınak'ta gösterilecek yeni kostüm bildirim kuyruğuna eklenir.
    /// </summary>
    public bool UnlockCostume(string id, bool queueNotification = true)
    {
        if (!KostumKatalogu.GecerliIdMi(id)) return false;
        if (IsCostumeUnlocked(id)) return false;

        data.unlockedCostumes.Add(id);
        if (queueNotification && !data.pendingCostumeNotifications.Contains(id))
        {
            data.pendingCostumeNotifications.Add(id);
        }

        Save();
        OnCostumeUnlocked?.Invoke(id);
        OnProgressChanged?.Invoke();
        return true;
    }

    /// <summary>Bildirim kuyruğundan sıradaki yeni kostüm kimliğini tüketir ve kaydı günceller.</summary>
    public bool TryConsumePendingCostumeNotification(out string costumeId)
    {
        if (data.pendingCostumeNotifications == null || data.pendingCostumeNotifications.Count == 0)
        {
            costumeId = null;
            return false;
        }

        costumeId = data.pendingCostumeNotifications[0];
        data.pendingCostumeNotifications.RemoveAt(0);
        Save();
        return !string.IsNullOrEmpty(costumeId);
    }

    /// <summary>
    /// Kayıttaki ilerlemeye göre zindan/boss koşulları karşılanmış ancak henüz açılmamış
    /// kostümleri açar (kayıt yükleme, zindan tamamlama ve boss ölümü sonrası çağrılır).
    /// </summary>
    public void CheckCostumeUnlockConditions()
    {
        // Mahzen Kaçağı: Mahzen 1-9 (diyar 0, indeks 8) tamamlanınca açılır.
        if (IsDungeonCompleted(0, 8))
        {
            UnlockCostume("MahzenKacagi", true);
        }

        // Çürük Orman Peleriği: Çürük Cadı yenilince (veya 2-9 tamamlanınca / Orman parçası alınınca) açılır.
        bool curukCadiYenildi = HasFlag(KostumKatalogu.CurukCadiYenildiBayragi)
            || IsDungeonCompleted(1, 8)
            || HasFragment(1);

        if (curukCadiYenildi)
        {
            UnlockCostume("CurukOrmanPelerigi", true);
        }
    }

    /// <summary>Hata ayıklama: katalogdaki bütün kostümleri açar ve kaydeder.</summary>
    public void DebugUnlockAllCostumes()
    {
        bool changed = false;
        for (int i = 0; i < KostumKatalogu.Hepsi.Length; i++)
        {
            string id = KostumKatalogu.Hepsi[i].Id;
            if (!data.unlockedCostumes.Contains(id))
            {
                data.unlockedCostumes.Add(id);
                changed = true;
            }
        }

        if (!changed) return;
        Save();
        OnProgressChanged?.Invoke();
    }

    private void HandleBossDefeated(BossEnemy boss)
    {
        if (boss == null) return;

        bool curukCadiMi = false;
        if (boss.Data != null && boss.Data.name.IndexOf("CurukCadi", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            curukCadiMi = true;
        }
        else if (!string.IsNullOrEmpty(boss.BossName)
            && (boss.BossName.IndexOf("Çürük Cadı", StringComparison.OrdinalIgnoreCase) >= 0
                || boss.BossName.IndexOf("Curuk Cadi", StringComparison.OrdinalIgnoreCase) >= 0))
        {
            curukCadiMi = true;
        }

        if (!curukCadiMi) return;

        SetFlag(KostumKatalogu.CurukCadiYenildiBayragi);
        UnlockCostume("CurukOrmanPelerigi", true);
    }

    // =====================================================================
    // Uyumluluk ve Sıfırlama
    // =====================================================================

    /// <summary>Uyumluluk: eski ödül ekleme çağrısı Kader Kırıntısı ekler.</summary>
    public void AddReward(int amount) => AddShards(amount);

    /// <summary>Uyumluluk: eski stat puanı harcama çağrısı Kırıntı ile stat almayı dener.</summary>
    public bool SpendPoint(StatType stat) => TryBuyStat(stat);

    /// <summary>Tüm kaydı siler ve başlangıç değerlerine döndürür (F9).</summary>
    public void ResetAll()
    {
        int previousShards = data.shards;

        SaveSystem.Delete();
        data = CreateInitialData();
        Save();

        if (previousShards != 0) OnShardsChanged?.Invoke(-previousShards);
        OnStatsChanged?.Invoke();
        OnCostumeChanged?.Invoke(data.selectedCostume);
        OnProgressChanged?.Invoke();
    }

    /// <summary>Hata ayıklama: verilen statı bedelsiz olarak belirtilen fark kadar ayarlar.</summary>
    public void DebugAdjustStat(StatType stat, int delta)
    {
        int maxLevel = Mathf.Max(1, Balance.StatMaxLevel);
        int current = GetStat(stat);
        int next = Mathf.Clamp(current + delta, 0, maxLevel);
        if (next == current) return;

        switch (stat)
        {
            case StatType.Strength: data.strength = next; break;
            case StatType.Agility: data.agility = next; break;
            case StatType.Intellect: data.intellect = next; break;
            default: data.endurance = next; break;
        }

        Save();
        OnStatsChanged?.Invoke();
        OnProgressChanged?.Invoke();
    }

    /// <summary>Hata ayıklama: zar yüzü kademesini doğrudan ayarlar (0 = d4 .. 5 = d20).</summary>
    public void DebugSetFaceTier(int tier)
    {
        int clamped = Mathf.Clamp(tier, 0, Balance.MaxFaceTier);
        if (data.faceTier == clamped) return;

        data.faceTier = clamped;
        Save();
        OnProgressChanged?.Invoke();
    }

    /// <summary>Hata ayıklama: bütün diyarları ve zindanları (0..8) açık duruma getirir ve kaydeder.</summary>
    public void DebugUnlockAllDungeons()
    {
        bool changed = false;
        for (int r = 0; r < data.highestCompletedDungeon.Length; r++)
        {
            if (data.highestCompletedDungeon[r] < 8)
            {
                data.highestCompletedDungeon[r] = 8;
                changed = true;
            }
        }

        if (!changed) return;
        Save();
        OnProgressChanged?.Invoke();
    }

    /// <summary>Hata ayıklama: bütün Tanrısal Zar parçalarını verir ve kaydeder.</summary>
    public void DebugGrantAllFragments()
    {
        bool changed = false;
        for (int i = 0; i < data.fragments.Length; i++)
        {
            if (!data.fragments[i])
            {
                data.fragments[i] = true;
                changed = true;
            }
        }

        if (!changed) return;
        Save();
        OnProgressChanged?.Invoke();
    }

    private void Load()
    {
        if (SaveSystem.TryLoad(out SaveData loaded))
        {
            data = loaded;
            // Eski kayıtlarda koşulu zaten sağlanmış kostümleri aç.
            CheckCostumeUnlockConditions();
        }
        else
        {
            data = CreateInitialData();
            // Yeni oyun hemen kaydedilir ki ana menüde "Devam Et" seçeneği görünsün
            Save();
        }
    }

    private void Save()
    {
        SaveSystem.Save(data);
    }

    private SaveData CreateInitialData()
    {
        SaveData initial = SaveData.CreateDefault();
        initial.strength = Mathf.Max(0, startStrength);
        initial.agility = Mathf.Max(0, startAgility);
        initial.intellect = Mathf.Max(0, startIntellect);
        initial.endurance = Mathf.Max(0, startEndurance);
        return initial;
    }

    private bool IsValidRealm(int realm)
    {
        return realm >= 0 && realm < data.highestCompletedDungeon.Length && realm < data.fragments.Length;
    }

    /// <summary>Statın Türkçe adı (HUD, sunak ve kilit mesajları için).</summary>
    public static string StatName(StatType stat)
    {
        switch (stat)
        {
            case StatType.Strength: return "Güç";
            case StatType.Agility: return "Çeviklik";
            case StatType.Intellect: return "Zekâ";
            default: return "Dayanıklılık";
        }
    }

    /// <summary>"Güç 10 gerekli (sende 3)" biçiminde kilit açıklaması.</summary>
    public static string RequirementText(StatType stat, int required)
    {
        int have = Instance != null ? Instance.GetStat(stat) : 0;
        return StatName(stat) + " " + required + " gerekli (sende " + have + ")";
    }
}
