using UnityEngine;

/// <summary>
/// Broken Dice denge verisi: stat maliyetleri, stat etkileri, zar yüzü kademeleri,
/// hasar çarpanları ve Kader Kırıntısı ödülleri tek bir ScriptableObject'te toplanır.
/// </summary>
[CreateAssetMenu(fileName = "GameBalance", menuName = "Broken Dice/Denge Verisi")]
public class GameBalance : ScriptableObject
{
    [Header("Stat Yükseltmeleri")]
    [SerializeField, Tooltip("Stat seviyesinin 0'dan 1'e çıkış taban Kader Kırıntısı maliyeti.")]
    private int statBaseCost = 30;
    [SerializeField, Tooltip("Her stat seviyesinde maliyet artış çarpanı (1.15 = ~%15 artış).")]
    private float statCostGrowth = 1.15f;
    [SerializeField, Tooltip("Bir statın ulaşabileceği azami seviye.")]
    private int statMaxLevel = 30;

    [Header("Stat Etkileri")]
    [SerializeField, Tooltip("Güç bonusu olmadan taban zar hasarı.")]
    private int baseDamage = 10;
    [SerializeField, Tooltip("Her Güç seviyesinin taban hasara eklediği puan.")]
    private int strengthDamagePerLevel = 2;
    [SerializeField, Tooltip("Her Çeviklik seviyesinin zar gidiş/dönüş hızı çarpanına katkısı.")]
    private float agilitySpeedPerLevel = 0.05f;
    [SerializeField, Tooltip("Her Zekâ seviyesinin zar dönme süresi çarpanından düşürdüğü oran.")]
    private float intellectRollReductionPerLevel = 0.04f;
    [SerializeField, Tooltip("Zar dönme süresi çarpanının düşebileceği alt sınır.")]
    private float minRollMultiplier = 0.4f;
    [SerializeField, Tooltip("Kaç Dayanıklılık seviyesinde +1 azami zar kazanılır.")]
    private int enduranceLevelsPerDice = 5;
    [SerializeField, Tooltip("Hiç bonus yokken başlangıç zar sayısı.")]
    private int baseDice = 3;
    [SerializeField, Tooltip("Zar sayısının mutlak üst sınırı.")]
    private int maxDice = 5;

    [Header("Zar Yüzleri ve Çarpanlar")]
    [SerializeField, Tooltip("Kademeye göre zar yüz sayıları (d4→d6→d8→d10→d12→d20).")]
    private int[] faceTiers = { 4, 6, 8, 10, 12, 20 };
    [SerializeField, Tooltip("Hedef zar yüzü kademesine yükseltme maliyeti (indeks = hedef kademe).")]
    private int[] faceUpgradeCosts = { 0, 120, 300, 600, 1000, 1600 };
    [SerializeField, Tooltip("Zar Çarpanı adımı: 1 + (sonuç - 1) * adım.")]
    private float resultFactorStep = 0.2f;
    [SerializeField, Tooltip("Kritik (en yüksek yüz) vuruş hasar çarpanı.")]
    private float critMultiplier = 2f;

    [Header("Kader Kırıntısı Ödülleri")]
    [SerializeField, Tooltip("Sıradan düşman öldürme Kırıntı ödülü.")]
    private int shardsPerEnemy = 4;
    [SerializeField, Tooltip("Elit düşman öldürme Kırıntı ödülü.")]
    private int shardsPerElite = 15;
    [SerializeField, Tooltip("Oda tam zarla (hasarsız) temizlenince verilen ek Kırıntı.")]
    private int shardsRoomClearFullDice = 8;
    [SerializeField, Tooltip("Sandıktan çıkan en az Kırıntı.")]
    private int shardsChestMin = 20;
    [SerializeField, Tooltip("Sandıktan çıkan en çok Kırıntı.")]
    private int shardsChestMax = 35;
    [SerializeField, Tooltip("Zindan tamamlama taban Kırıntı ödülü.")]
    private int shardsDungeonBase = 40;
    [SerializeField, Tooltip("Zindan indeksi başına eklenen tamamlama Kırıntı ödülü.")]
    private int shardsDungeonPerIndex = 10;
    [SerializeField, Tooltip("Diyar boss'u öldürme Kırıntı ödülü.")]
    private int shardsBoss = 150;
    [SerializeField, Tooltip("Ara boss (mini-boss) öldürme Kırıntı ödülü.")]
    private int shardsMiniBoss = 60;

    /// <summary>Sahnedeki etkin denge verisi. Doğrudan okumak yerine Get() tercih edilebilir.</summary>
    public static GameBalance Current { get; set; }

    public int StatBaseCost => statBaseCost;
    public float StatCostGrowth => statCostGrowth;
    public int StatMaxLevel => statMaxLevel;

    public int BaseDamage => baseDamage;
    public int StrengthDamagePerLevel => strengthDamagePerLevel;
    public float AgilitySpeedPerLevel => agilitySpeedPerLevel;
    public float IntellectRollReductionPerLevel => intellectRollReductionPerLevel;
    public float MinRollMultiplier => minRollMultiplier;
    public int EnduranceLevelsPerDice => enduranceLevelsPerDice;
    public int BaseDice => baseDice;
    public int MaxDice => maxDice;

    public int[] FaceTiers => faceTiers;
    public int[] FaceUpgradeCosts => faceUpgradeCosts;
    public int MaxFaceTier => faceTiers != null && faceTiers.Length > 0 ? faceTiers.Length - 1 : 0;
    public float ResultFactorStep => resultFactorStep;
    public float CritMultiplier => critMultiplier;

    public int ShardsPerEnemy => shardsPerEnemy;
    public int ShardsPerElite => shardsPerElite;
    public int ShardsRoomClearFullDice => shardsRoomClearFullDice;
    public int ShardsChestMin => shardsChestMin;
    public int ShardsChestMax => shardsChestMax;
    public int ShardsDungeonBase => shardsDungeonBase;
    public int ShardsDungeonPerIndex => shardsDungeonPerIndex;
    public int ShardsBoss => shardsBoss;
    public int ShardsMiniBoss => shardsMiniBoss;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        Current = null;
    }

    /// <summary>
    /// Etkin denge verisini döner. Henüz atanmamışsa varsayılan değerlerle
    /// bellekte yeni bir örnek oluşturup Current'e atar (asla null dönmez).
    /// </summary>
    public static GameBalance Get()
    {
        if (Current == null)
        {
            Current = CreateInstance<GameBalance>();
        }

        return Current;
    }

    /// <summary>
    /// Verilen mevcut stat seviyesini bir üst seviyeye çıkarma maliyeti.
    /// Aralık dışındaysa veya stat tavan seviyesine ulaşmışsa -1 döner.
    /// </summary>
    public int StatCost(int currentLevel)
    {
        if (currentLevel < 0 || currentLevel >= statMaxLevel) return -1;

        float raw = statBaseCost * Mathf.Pow(Mathf.Max(0.01f, statCostGrowth), currentLevel);
        return Mathf.Max(1, Mathf.RoundToInt(raw));
    }

    /// <summary>Verilen kademenin zar yüz sayısını döner; aralık dışında -1.</summary>
    public int FaceCountForTier(int tier)
    {
        if (faceTiers == null || tier < 0 || tier >= faceTiers.Length) return -1;
        return faceTiers[tier];
    }

    /// <summary>Hedef zar yüzü kademesine yükseltme maliyetini döner; aralık dışında -1.</summary>
    public int FaceUpgradeCost(int nextTier)
    {
        if (faceUpgradeCosts == null || nextTier < 0 || nextTier >= faceUpgradeCosts.Length) return -1;
        if (faceTiers != null && nextTier >= faceTiers.Length) return -1;
        return faceUpgradeCosts[nextTier];
    }
}
