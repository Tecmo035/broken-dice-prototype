using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>Aynı düşmana gelen zar sonuçlarıyla oluşan kombo türü.</summary>
public enum DiceComboKind
{
    None,
    /// <summary>Aynı düşmanda iki eşleşen sonuç.</summary>
    Pair,
    /// <summary>Aynı düşmanda üç ardışık farklı sonuç.</summary>
    Straight,
    /// <summary>Aynı düşmanda üç eşleşen sonuç.</summary>
    Triple
}

/// <summary>
/// Bir atışın hasar dökümü. HUD'un "son atış" satırı bunu okur.
/// </summary>
public class ShotBreakdown
{
    public int Result;
    public int FaceCount;
    public int Total;
    public bool Crit;
    public DiceComboKind Combo;

    /// <summary>"(10+4) × 1,6 × Eşya 1,2 × KRİTİK ×2 = 54" biçiminde tam yazı.</summary>
    public string Text = string.Empty;
}

/// <summary>
/// Bütün hasar, hız ve süre hesabının tek adresi. Zar hiçbir çarpanı kendi
/// hesaplamaz; buradan okur.
///
/// HASAR ZİNCİRİ (GDD formülü):
///   Hasar = (10 + Güç bonusu) × Zar Çarpanı × Eşya × Lütuf × Kritik
///   1. taban + Güç bonusu    (baseDamage + Strength * strengthDamagePerLevel)
///   2. × Zar Çarpanı         (GetResultFactor: 1 + (sonuç - 1) * resultFactorStep)
///   3. × Eşya                (kuşanılmış eşyaların hasar etkileri tek çarpanda)
///   4. × Lütuf               (buff'ların hasar etkileri tek çarpanda)
///   5. × Kritik              (sonuç ≥ CritThreshold ise × critMultiplier)
///   6. düşmana uygula        (sonuç göstergesi düşmana değdiğinde)
///   7. yan etkiler           (Patlama, Zincir, Kor Taşı yanması)
///
/// Yüz sayısı PlayerProgress'ten (yoksa Inspector'dan) okunur (4-20).
/// Kritik eşiği, İkinci Şans ve eşya koşulları yüz sayısına bağlıdır.
/// </summary>
public class CombatModifiers : MonoBehaviour
{
    /// <summary>Sahnedeki tek örnek. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static CombatModifiers Instance { get; private set; }

    [Header("Zar")]
    [SerializeField, Range(4, 20), Tooltip("PlayerProgress yokken kullanılacak yedek zar yüz sayısı (4-20).")]
    private int faceCount = 6;
    [SerializeField, Tooltip("Güç bonusu eklenmeden önceki taban hasar.")]
    private int baseDamage = 10;

    [Header("Buff: Çabuk El")]
    [SerializeField, Tooltip("Dönme süresi çarpanı. 0.6 = %40 kısalır.")]
    private float quickHandRollFactor = 0.6f;

    [Header("Buff: Patlama")]
    [SerializeField, Tooltip("Patlamanın yarıçapı (birim).")]
    private float blastRadius = 3f;
    [SerializeField, Tooltip("Diğer düşmanların aldığı hasar oranı. 0.5 = %50.")]
    private float blastDamageFactor = 0.5f;

    [Header("Buff: Güdüm")]
    [SerializeField, Tooltip("Hedef aranan koninin yarı açısı (derece). Dar olmalı.")]
    private float homingAngle = 32f;
    [SerializeField, Tooltip("Dönüş hızı (derece/saniye). Düşük tutulursa köşeyi dönmez.")]
    private float homingTurnSpeed = 150f;
    [SerializeField, Tooltip("Hedef aranan azami mesafe (birim).")]
    private float homingRange = 14f;

    [Header("Buff: Sekme")]
    [SerializeField, Tooltip("Zarın bir atışta kaç kez sekebileceği.")]
    private int bounceCount = 1;

    [Header("Buff: Zincir")]
    [SerializeField, Tooltip("Zarın sıçrayabileceği azami mesafe (birim).")]
    private float chainRange = 6f;
    [SerializeField, Tooltip("Bir atışta kaç kez sıçrayabilir.")]
    private int chainJumps = 1;

    [Header("Buff: Yıkım")]
    [SerializeField, Tooltip("Yıkım buff'ının hasar çarpanı.")]
    private float ruinMultiplier = 2f;

    [Header("Lütuf Sınırları")]
    [SerializeField, Tooltip("Dönme süresi kısaltma Lütuf çarpanının alt sınırı.")]
    private float minRollTimeBuffFactor = 0.3f;

    [Header("Eşya: Paslı Hançer")]
    [SerializeField, Tooltip("Tüm hasara uygulanan çarpan. 1.2 = +%20.")]
    private float daggerMultiplier = 1.2f;

    [Header("Eşya: Sıradan Kılıç")]
    [SerializeField, Tooltip("Sonuç en yüksek yüzün bir altı olduğunda çarpan. 1.5 = +%50.")]
    private float swordMultiplier = 1.5f;

    [Header("Eşya: Çevik Eldiven")]
    [SerializeField, Tooltip("Gidiş ve dönüş hızına eklenen oran. 0.4 = +%40.")]
    private float gauntletSpeedBonus = 0.4f;

    [Header("Eşya: Kor Taşı")]
    [SerializeField, Tooltip("Yanma başına hasar.")]
    private int burnDamagePerTick = 10;
    [SerializeField, Tooltip("Yanma hasarı aralığı (saniye).")]
    private float burnInterval = 1f;
    [SerializeField, Tooltip("Yanmanın toplam süresi (saniye).")]
    private float burnDuration = 3f;

    [Header("Eşya: Kemik Yüzük")]
    [SerializeField, Tooltip("Zar dönme süresi çarpanı. 0.85 = %15 daha hızlı döner.")]
    private float boneRingRollFactor = 0.85f;
    [SerializeField, Tooltip("Zar gidiş ve dönüş hızı çarpanı. 1.10 = +%10 hız.")]
    private float boneRingSpeedMultiplier = 1.10f;

    [Header("Kombo Tespiti")]
    [SerializeField, Tooltip("Aynı düşmandaki zar sonuçlarının ÇİFT / SERİ / ÜÇLÜ kombosu sayılacağı süre penceresi (saniye).")]
    private float comboWindow = 2.5f;

    private struct EnemyRollRecord
    {
        public EnemyHealth Enemy;
        public int Result;
        public float Time;
    }

    // Patlama sırasında EnemyHealth.All değişeceği için geçici kopya.
    private readonly List<EnemyHealth> blastBuffer = new List<EnemyHealth>();
    private readonly List<EnemyRollRecord> recentRolls = new List<EnemyRollRecord>(16);
    private readonly StringBuilder breakdownBuilder = new StringBuilder();

    /// <summary>En son çözülen atışın dökümü; HUD gösterir.</summary>
    public ShotBreakdown LastShot { get; private set; }

    /// <summary>Aynı düşmanda ÇİFT / SERİ / ÜÇLÜ kombosu oluştuğunda tetiklenir.</summary>
    public event System.Action<EnemyHealth, DiceComboKind> OnKomboOlustu;

    /// <summary>Hata ayıklama: HUD üzerindeki hasar formülü dökümü görünür mü? (Varsayılan gizli.)</summary>
    public static bool DebugShowBreakdown { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDebugStatic()
    {
        DebugShowBreakdown = false;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // --- Zar tanımı ------------------------------------------------------

    /// <summary>Zarın yüz sayısı (PlayerProgress varsa ondan okunur, 4-20 arası).</summary>
    public int FaceCount
    {
        get
        {
            PlayerProgress progress = PlayerProgress.Instance;
            int raw = progress != null ? progress.FaceCount : faceCount;
            return Mathf.Clamp(raw, 4, 20);
        }
    }

    /// <summary>En düşük yüz. MinRollBonus Lütufları tabanı yükseltir; İkinci Şans bu sayıda tetiklenir.</summary>
    public int LowestFace
    {
        get
        {
            int bonus = Mathf.RoundToInt(SumBuff(BuffId.MinRollBonus));
            return Mathf.Clamp(1 + bonus, 1, FaceCount);
        }
    }

    /// <summary>En yüksek yüz. Kritik eşiğinin tabanı.</summary>
    public int HighestFace => FaceCount;

    /// <summary>En yüksek yüzün bir altı. Kılıç ve Şans Tılsımı bunu kullanır.</summary>
    public int SecondHighestFace => Mathf.Max(LowestFace + 1, FaceCount - 1);

    /// <summary>En düşük yüz ile yüz sayısı arasında rastgele bir sonuç.</summary>
    public int RollFace()
    {
#if UNITY_EDITOR
        // Fragman botu açıkken kritik (~%65+) ve aynı yüz eşleşmesiyle kombo şansı yükseltilir.
        if (FragmanModu.KritikKomboArtisiAktif)
        {
            float sans = Random.value;
            if (sans < FragmanModu.KritikOlasiligi) return HighestFace;
            if (sans < Mathf.Min(0.92f, FragmanModu.KritikOlasiligi + 0.20f)) return SecondHighestFace;
        }
#endif
        return Random.Range(LowestFace, FaceCount + 1);
    }

    /// <summary>
    /// Zar Çarpanı: 1 + (sonuç - 1) × resultFactorStep (yüz sayısından bağımsız;
    /// d6'da 1,0-2,0 arası, d20'de 4,8'e kadar).
    /// </summary>
    public float GetResultFactor(int result, int faces)
    {
        return ZarCarpaniHesapla(result, GameBalance.Get());
    }

    // --- Ortak Statik Formül Yardımcıları (savaş ve arayüz tek kaynak kullanır) ---

    /// <summary>Verilen Güç seviyesi için taban hasarı (taban + Güç × seviye başı artış) hesaplar.</summary>
    public static int TabanHasarHesapla(int gucSeviyesi, GameBalance balance = null, int tabanHasarGecersizKil = -1)
    {
        GameBalance b = balance != null ? balance : GameBalance.Get();
        int taban = tabanHasarGecersizKil >= 0 ? tabanHasarGecersizKil : b.BaseDamage;
        return taban + Mathf.Max(0, gucSeviyesi) * b.StrengthDamagePerLevel;
    }

    /// <summary>Sahnedeki etkin taban hasar ayarını kullanarak Güç seviyesine göre taban hasarı döner.</summary>
    public static int EtkinTabanHasar(int gucSeviyesi, GameBalance balance = null)
    {
        int gecersizKil = Instance != null ? Instance.baseDamage : -1;
        return TabanHasarHesapla(gucSeviyesi, balance, gecersizKil);
    }

    /// <summary>Verilen zar sonucu için Zar Çarpanını (1 + (sonuç - 1) × adım) hesaplar.</summary>
    public static float ZarCarpaniHesapla(int sonuc, GameBalance balance = null)
    {
        GameBalance b = balance != null ? balance : GameBalance.Get();
        return 1f + Mathf.Max(0, sonuc - 1) * b.ResultFactorStep;
    }

    /// <summary>Verilen Çeviklik seviyesinin zar hızına uyguladığı stat çarpanını hesaplar.</summary>
    public static float CeviklikHizCarpani(int ceviklikSeviyesi, GameBalance balance = null)
    {
        GameBalance b = balance != null ? balance : GameBalance.Get();
        return 1f + Mathf.Max(0, ceviklikSeviyesi) * b.AgilitySpeedPerLevel;
    }

    /// <summary>Verilen Zekâ seviyesinin zar dönme süresine uyguladığı stat çarpanını hesaplar.</summary>
    public static float ZekaDonmeSuresiCarpani(int zekaSeviyesi, GameBalance balance = null)
    {
        GameBalance b = balance != null ? balance : GameBalance.Get();
        return Mathf.Max(b.MinRollMultiplier, 1f - Mathf.Max(0, zekaSeviyesi) * b.IntellectRollReductionPerLevel);
    }

    /// <summary>
    /// Ana hasar zincirinin tek hesap noktası:
    /// (taban + Güç bonusu) × Zar Çarpanı × Eşya × Lütuf × Kritik.
    /// </summary>
    public static int HasarHesapla(
        int gucSeviyesi,
        int sonuc,
        float esyaCarpani,
        float lutufCarpani,
        bool kritik,
        float ekKritikCarpan = 0f,
        GameBalance balance = null,
        int tabanHasarGecersizKil = -1)
    {
        GameBalance b = balance != null ? balance : GameBalance.Get();
        int etkinTaban = TabanHasarHesapla(gucSeviyesi, b, tabanHasarGecersizKil);
        float zarCarpani = ZarCarpaniHesapla(sonuc, b);
        float kritikCarpani = kritik ? Mathf.Max(1f, b.CritMultiplier + ekKritikCarpan) : 1f;
        float hamHasar = etkinTaban * zarCarpani * Mathf.Max(0f, esyaCarpani) * Mathf.Max(0f, lutufCarpani) * kritikCarpani;
        return Mathf.Max(1, Mathf.RoundToInt(hamHasar));
    }

    /// <summary>Verilen yüz sayısı ve Şans Tılsımı durumu için kritik eşiğini hesaplar.</summary>
    public static int KritikEsigiOnizle(int yuzSayisi, bool sansTilsimi)
    {
        int temizYuz = Mathf.Clamp(yuzSayisi, 4, 20);
        int indirim = sansTilsimi ? 1 : 0;
        return Mathf.Min(temizYuz, Mathf.Max(2, temizYuz - indirim));
    }

    /// <summary>Verilen eşya ve stat değerleriyle örnek bir zar atışının hasarını önizler (lütufsuz).</summary>
    public static int AtisHasariOnizle(
        int gucSeviyesi,
        int sonuc,
        int yuzSayisi,
        bool pasliHancer,
        bool siradanKilic,
        bool sansTilsimi,
        GameBalance balance = null)
    {
        int temizYuz = Mathf.Clamp(yuzSayisi, 4, 20);
        float hancerCarpan = Instance != null ? Instance.daggerMultiplier : 1.2f;
        float kilicCarpan = Instance != null ? Instance.swordMultiplier : 1.5f;
        int ikinciEnYuksek = Mathf.Max(2, temizYuz - 1);

        float esyaBonus = 0f;
        if (pasliHancer) esyaBonus += hancerCarpan - 1f;
        if (siradanKilic && sonuc == ikinciEnYuksek) esyaBonus += kilicCarpan - 1f;

        bool kritik = sonuc >= KritikEsigiOnizle(temizYuz, sansTilsimi);
        int tabanGecersizKil = Instance != null ? Instance.baseDamage : -1;
        return HasarHesapla(gucSeviyesi, sonuc, 1f + esyaBonus, 1f, kritik, 0f, balance, tabanGecersizKil);
    }

    /// <summary>Verilen Çeviklik seviyesi ve hız eşyalarıyla toplam zar hız çarpanını önizler.</summary>
    public static float HizCarpaniOnizle(int ceviklikSeviyesi, bool cevikEldiven, bool kemikYuzuk, GameBalance balance = null)
    {
        float eldivenBonus = Instance != null ? Instance.gauntletSpeedBonus : 0.4f;
        float yuzukCarpan = Instance != null ? Instance.boneRingSpeedMultiplier : 1.10f;

        float esyaCarpan = cevikEldiven ? 1f + eldivenBonus : 1f;
        if (kemikYuzuk) esyaCarpan *= Mathf.Max(0.1f, yuzukCarpan);

        return esyaCarpan * CeviklikHizCarpani(ceviklikSeviyesi, balance);
    }

    /// <summary>Verilen Zekâ seviyesi ve Kemik Yüzük durumuyla zar dönme süresi çarpanını önizler.</summary>
    public static float DonmeCarpaniOnizle(int zekaSeviyesi, bool kemikYuzuk, GameBalance balance = null)
    {
        float yuzukCarpan = Instance != null ? Instance.boneRingRollFactor : 0.85f;
        float esyaCarpan = kemikYuzuk ? Mathf.Clamp(yuzukCarpan, 0.1f, 1f) : 1f;
        return esyaCarpan * ZekaDonmeSuresiCarpani(zekaSeviyesi, balance);
    }

    // --- Buff okumaları --------------------------------------------------

    private bool HasBuff(BuffId id)
    {
        RunState run = RunState.Instance;
        return run != null && run.Has(id);
    }

    private float SumBuff(BuffId id)
    {
        RunState run = RunState.Instance;
        return run != null ? run.Sum(id) : 0f;
    }

    public bool HasBounce => HasBuff(BuffId.Bounce);
    public bool HasGhost => HasBuff(BuffId.Ghost);
    public bool HasBlast => HasBuff(BuffId.Blast);
    public bool HasHoming => HasBuff(BuffId.Homing);
    public bool HasSecondChance => HasBuff(BuffId.SecondChance);
    public bool HasChain => HasBuff(BuffId.Chain);
    public bool HasRuin => HasBuff(BuffId.Ruin);

    public float HomingAngle => homingAngle;
    public float HomingTurnSpeed => homingTurnSpeed;
    public float HomingRange => homingRange;
    public float ChainRange => chainRange;

    /// <summary>Zarın bu atışta kaç kez sekebileceği.</summary>
    public int BounceAllowance => HasBounce ? Mathf.Max(1, bounceCount) : 0;

    /// <summary>Zarın bu atışta kaç kez sıçrayabileceği.</summary>
    public int ChainAllowance => HasChain ? Mathf.Max(1, chainJumps) : 0;

    // --- Eşya okumaları --------------------------------------------------

    private bool HasItem(ItemId id)
    {
        PlayerLoadout loadout = PlayerLoadout.Instance;
        return loadout != null && loadout.Has(id);
    }

    /// <summary>Zar gidiş/dönüş hızı çarpanı: Çevik Eldiven × Kemik Yüzük × (1 + Çeviklik katkısı) × (1 + Lütuf hız bonusu).</summary>
    public float SpeedMultiplier
    {
        get
        {
            float itemFactor = HasItem(ItemId.SwiftGauntlet) ? 1f + gauntletSpeedBonus : 1f;
            if (HasItem(ItemId.BoneRing)) itemFactor *= Mathf.Max(0.1f, boneRingSpeedMultiplier);
            PlayerProgress progress = PlayerProgress.Instance;
            int agility = progress != null ? Mathf.Max(0, progress.Agility) : 0;
            float statFactor = CeviklikHizCarpani(agility, GameBalance.Get());
            float buffFactor = Mathf.Max(0.1f, 1f + SumBuff(BuffId.DiceSpeedPercent));
            return itemFactor * statFactor * buffFactor;
        }
    }

    /// <summary>Güç bonusu eklenmeden önceki taban hasar.</summary>
    public int BaseDamage => baseDamage;

    /// <summary>Paslı Hançer hasar çarpanı.</summary>
    public float DaggerMultiplier => daggerMultiplier;

    /// <summary>Sıradan Kılıç ikincil en yüksek yüz hasar çarpanı.</summary>
    public float SwordMultiplier => swordMultiplier;

    /// <summary>Çevik Eldiven gidiş/dönüş hız katkısı.</summary>
    public float GauntletSpeedBonus => gauntletSpeedBonus;

    /// <summary>Kor Taşı yanma başına hasarı.</summary>
    public int BurnDamagePerTick => burnDamagePerTick;

    /// <summary>Kor Taşı yanma hasarı aralığı (saniye).</summary>
    public float BurnInterval => burnInterval;

    /// <summary>Kor Taşı yanma toplam süresi (saniye).</summary>
    public float BurnDuration => burnDuration;

    /// <summary>Kemik Yüzük zar dönme süresi çarpanı.</summary>
    public float BoneRingRollFactor => boneRingRollFactor;

    /// <summary>Kemik Yüzük zar hız çarpanı.</summary>
    public float BoneRingSpeedMultiplier => boneRingSpeedMultiplier;

    /// <summary>Kritik eşiğini aşağı indiren toplam yüz miktarı (Şans Tılsımı + Lütuf).</summary>
    public int CritThresholdReduction
    {
        get
        {
            int itemReduction = HasItem(ItemId.LuckCharm) ? 1 : 0;
            int buffReduction = Mathf.RoundToInt(SumBuff(BuffId.CritThresholdMinus));
            return Mathf.Max(0, itemReduction + buffReduction);
        }
    }

    /// <summary>Kor Taşı kuşanılmış mı?</summary>
    public bool BurnEnabled => HasItem(ItemId.EmberStone);

    // --- Hesaplar --------------------------------------------------------

    /// <summary>Dönme süresi çarpanı: Çabuk El × Kemik Yüzük × Max(alt sınır, 1 - Zekâ indirimi) × Max(alt sınır, 1 - Lütuf indirimi).</summary>
    public float RollDurationMultiplier
    {
        get
        {
            float factor = 1f;
            if (HasBuff(BuffId.QuickHand)) factor *= Mathf.Clamp(quickHandRollFactor, 0.1f, 1f);
            if (HasItem(ItemId.BoneRing)) factor *= Mathf.Clamp(boneRingRollFactor, 0.1f, 1f);

            GameBalance balance = GameBalance.Get();
            PlayerProgress progress = PlayerProgress.Instance;
            int intellect = progress != null ? Mathf.Max(0, progress.Intellect) : 0;
            float statFactor = ZekaDonmeSuresiCarpani(intellect, balance);

            float baseMultiplier = factor * statFactor;
            float minBuffFactor = Mathf.Clamp(minRollTimeBuffFactor, 0.1f, 1f);
            float buffFactor = Mathf.Max(minBuffFactor, 1f - SumBuff(BuffId.RollTimePercent));
            float combined = baseMultiplier * buffFactor;
            float floor = Mathf.Min(baseMultiplier, balance.MinRollMultiplier * minBuffFactor);
            return Mathf.Max(floor, combined);
        }
    }

    /// <summary>Kritik eşiği: en yüksek yüz eksi indirimler (en düşük yüzün üstünde kalır, en yüksek yüzü aşmaz).</summary>
    public int CritThreshold => Mathf.Min(HighestFace, Mathf.Max(LowestFace + 1, HighestFace - CritThresholdReduction));

    public bool IsCrit(int result)
    {
        return result >= CritThreshold;
    }

    /// <summary>
    /// Hasar zinciri: (10 + Güç bonusu) × Zar Çarpanı × Eşya × Lütuf × Kritik.
    /// Her adım HUD'da gösterilecek Türkçe döküme yazılır.
    /// </summary>
    public ShotBreakdown Resolve(int result)
    {
        GameBalance balance = GameBalance.Get();
        PlayerProgress progress = PlayerProgress.Instance;

        int faces = FaceCount;
        bool crit = IsCrit(result);

        ShotBreakdown shot = new ShotBreakdown
        {
            Result = result,
            FaceCount = faces,
            Crit = crit
        };

        breakdownBuilder.Length = 0;

        // 1. taban + Güç bonusu
        int strength = progress != null ? Mathf.Max(0, progress.Strength) : 0;
        int strengthBonus = strength * balance.StrengthDamagePerLevel;

        // 2. Zar Çarpanı
        float resultFactor = GetResultFactor(result, faces);

        // 3. Eşya çarpanı (tüm hasar eşyaları tek çarpanda toplanır: 1 + toplam)
        float itemMultiplier = GetItemDamageMultiplier(result);

        // 4. Lütuf çarpanı (tüm hasar buff'ları tek çarpanda toplanır: 1 + toplam)
        float buffMultiplier = GetBuffDamageMultiplier(result, faces);

        // 5. Kritik çarpanı
        float extraCrit = SumBuff(BuffId.CritDamagePlus);
        float critFactor = crit ? Mathf.Max(1f, balance.CritMultiplier + extraCrit) : 1f;

        shot.Total = HasarHesapla(strength, result, itemMultiplier, buffMultiplier, crit, extraCrit, balance, baseDamage);

        // Türkçe okunur döküm: "(10+4) × 1,6 × Eşya 1,2 × KRİTİK ×2 = 54"
        if (strengthBonus > 0)
        {
            breakdownBuilder.Append('(').Append(baseDamage).Append('+').Append(strengthBonus).Append(')');
        }
        else
        {
            breakdownBuilder.Append(baseDamage);
        }

        breakdownBuilder.Append(" × ").Append(FormatFactor(resultFactor));

        if (!Mathf.Approximately(itemMultiplier, 1f))
        {
            breakdownBuilder.Append(" × Eşya ").Append(FormatFactor(itemMultiplier));
        }

        if (!Mathf.Approximately(buffMultiplier, 1f))
        {
            breakdownBuilder.Append(" × Lütuf ").Append(FormatFactor(buffMultiplier));
        }

        if (crit)
        {
            breakdownBuilder.Append(" × KRİTİK ×").Append(FormatCompact(critFactor));
        }

        breakdownBuilder.Append(" = ").Append(shot.Total);
        shot.Text = breakdownBuilder.ToString();

        LastShot = shot;
        return shot;
    }

    /// <summary>Kuşanılmış eşyaların hasar bonuslarını 1 + toplam biçiminde tek çarpanda toplar.</summary>
    private float GetItemDamageMultiplier(int result)
    {
        float totalBonus = 0f;
        if (HasItem(ItemId.RustyDagger)) totalBonus += daggerMultiplier - 1f;
        if (HasItem(ItemId.PlainSword) && result == SecondHighestFace) totalBonus += swordMultiplier - 1f;
        return Mathf.Max(0f, 1f + totalBonus);
    }

    /// <summary>Aktif lütufların (buff) hasar bonuslarını 1 + toplam biçiminde tek çarpanda toplar.</summary>
    private float GetBuffDamageMultiplier(int result, int faces)
    {
        float totalBonus = 0f;
        if (HasRuin) totalBonus += ruinMultiplier - 1f;
        totalBonus += SumBuff(BuffId.DamagePercent);
        if (result <= faces / 2) totalBonus += SumBuff(BuffId.LowRollDamagePercent);
        return Mathf.Max(0f, 1f + totalBonus);
    }

    private static string FormatFactor(float value)
    {
        return value.ToString("0.0#", CultureInfo.InvariantCulture).Replace('.', ',');
    }

    private static string FormatCompact(float value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');
    }

    /// <summary>
    /// 7. adım: hasar uygulandıktan SONRAKİ yan etkiler.
    /// Patlama buff'ı ve Kor Taşı yanması burada işlenir.
    /// Zincir sıçraması zarın kendi işi olduğu için orada ele alınır.
    /// </summary>
    public void ApplySideEffects(EnemyHealth target, int damage, Vector3 at)
    {
        if (BurnEnabled && target != null && target.IsAlive)
        {
            target.ApplyBurn(burnDamagePerTick, burnInterval, burnDuration);
        }

        if (HasBlast) Blast(at, target, damage);
    }

    /// <summary>Yarıçap içindeki DİĞER düşmanlara vuruş hasarının bir oranı.</summary>
    private void Blast(Vector3 position, EnemyHealth exclude, int sourceDamage)
    {
        int damage = Mathf.Max(1, Mathf.RoundToInt(sourceDamage * Mathf.Clamp01(blastDamageFactor)));

        if (Fx.Instance != null) Fx.Instance.BlastBurst(position, blastRadius);

        // Hasar verirken liste değişeceği için önce kopyalanıyor.
        blastBuffer.Clear();
        for (int i = 0; i < EnemyHealth.All.Count; i++)
        {
            EnemyHealth candidate = EnemyHealth.All[i];
            if (candidate == null || candidate == exclude || !candidate.IsAlive) continue;

            Vector3 d = candidate.transform.position - position;
            d.y = 0f;
            if (d.sqrMagnitude > blastRadius * blastRadius) continue;

            blastBuffer.Add(candidate);
        }

        for (int i = 0; i < blastBuffer.Count; i++)
        {
            EnemyHealth victim = blastBuffer[i];
            if (victim == null || !victim.IsAlive) continue;

            if (Fx.Instance != null) Fx.Instance.ShowSideDamage(victim.HeadPoint, damage, SideDamageKind.Blast);
            victim.TakeDamage(damage);
        }

        blastBuffer.Clear();
    }

    /// <summary>Zincir buff'ı: menzil içindeki en yakın BAŞKA düşmanı bulur.</summary>
    public EnemyHealth FindChainTarget(Vector3 from, EnemyHealth exclude)
    {
        EnemyHealth best = null;
        float bestSqr = chainRange * chainRange;

        for (int i = 0; i < EnemyHealth.All.Count; i++)
        {
            EnemyHealth candidate = EnemyHealth.All[i];
            if (candidate == null || candidate == exclude || !candidate.IsAlive) continue;

            Vector3 d = candidate.transform.position - from;
            d.y = 0f;

            float sqr = d.sqrMagnitude;
            if (sqr > bestSqr) continue;

            bestSqr = sqr;
            best = candidate;
        }

        return best;
    }

    // --- Kombo tespiti (ÇİFT / SERİ / ÜÇLÜ) -----------------------------

    /// <summary>
    /// Aynı düşmana kısa süre içinde gelen zar sonuçlarını izleyip ÇİFT, SERİ veya ÜÇLÜ
    /// kombosu oluşup oluşmadığını döndürür.
    /// </summary>
    public DiceComboKind EvaluateCombo(EnemyHealth enemy, int result)
    {
        if (enemy == null || !enemy.IsAlive) return DiceComboKind.None;

        float now = Time.time;
        float window = Mathf.Max(0.2f, comboWindow);
#if UNITY_EDITOR
        // Fragman botu açıkken kombo penceresi genişletilerek görsel kombolar sıklaştırılır.
        if (FragmanModu.KritikKomboArtisiAktif) window = Mathf.Max(window, 4.5f);
#endif

        // Süresi dolmuş ya da ölmüş düşman kayıtlarını temizle.
        for (int i = recentRolls.Count - 1; i >= 0; i--)
        {
            EnemyRollRecord rec = recentRolls[i];
            if (rec.Enemy == null || !rec.Enemy.IsAlive || (now - rec.Time) > window)
            {
                recentRolls.RemoveAt(i);
            }
        }

        recentRolls.Add(new EnemyRollRecord
        {
            Enemy = enemy,
            Result = result,
            Time = now
        });

        int sameCount = 0;
        bool hasMinus2 = false;
        bool hasMinus1 = false;
        bool hasPlus1 = false;
        bool hasPlus2 = false;

        for (int i = 0; i < recentRolls.Count; i++)
        {
            EnemyRollRecord rec = recentRolls[i];
            if (rec.Enemy != enemy) continue;

            int diff = rec.Result - result;
            if (diff == 0) sameCount++;
            else if (diff == -2) hasMinus2 = true;
            else if (diff == -1) hasMinus1 = true;
            else if (diff == 1) hasPlus1 = true;
            else if (diff == 2) hasPlus2 = true;
        }

        if (sameCount >= 3)
        {
            ClearEnemyRolls(enemy);
            OnKomboOlustu?.Invoke(enemy, DiceComboKind.Triple);
            return DiceComboKind.Triple;
        }

        bool isStraight = (hasMinus2 && hasMinus1) || (hasMinus1 && hasPlus1) || (hasPlus1 && hasPlus2);
        if (isStraight)
        {
            ClearEnemyRolls(enemy);
            OnKomboOlustu?.Invoke(enemy, DiceComboKind.Straight);
            return DiceComboKind.Straight;
        }

        if (sameCount == 2)
        {
            // ÇİFT sonrasında üçüncü eşleşme ÜÇLÜ olabilsin diye kayıtlar korunur.
            OnKomboOlustu?.Invoke(enemy, DiceComboKind.Pair);
            return DiceComboKind.Pair;
        }

        return DiceComboKind.None;
    }

    /// <summary>Kombo türünün ekranda gösterilecek büyük harfli Türkçe etiketini döner.</summary>
    public static string ComboLabel(DiceComboKind kind)
    {
        switch (kind)
        {
            case DiceComboKind.Pair: return "ÇİFT";
            case DiceComboKind.Straight: return "SERİ";
            case DiceComboKind.Triple: return "ÜÇLÜ";
            default: return null;
        }
    }

    private void ClearEnemyRolls(EnemyHealth enemy)
    {
        for (int i = recentRolls.Count - 1; i >= 0; i--)
        {
            if (recentRolls[i].Enemy == enemy) recentRolls.RemoveAt(i);
        }
    }
}
