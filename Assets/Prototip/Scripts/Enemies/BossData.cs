using UnityEngine;

/// <summary>
/// Boss'un can eşiğine ulaşıldığında geçeceği faz davranışı.
/// </summary>
public enum BossPhaseMode
{
    Enrage,
    Flee,
    ScriptedEscape
}

/// <summary>
/// Bir boss'un kimliğini, istatistiklerini, etkin saldırı desenlerini ve
/// faz geçiş davranışını tutan veri varlığı.
/// </summary>
[CreateAssetMenu(fileName = "YeniBoss", menuName = "Broken Dice/Boss Verisi")]
public class BossData : ScriptableObject
{
    [Header("Kimlik")]
    [SerializeField, Tooltip("HUD can çubuğunda görünecek boss adı.")]
    private string bossName;
    [SerializeField, Tooltip("Boss giriş kartındaki büyük başlık.")]
    private string title;
    [SerializeField, Tooltip("Boss giriş kartındaki alt başlık.")]
    private string subtitle;

    [Header("Temel Değerler")]
    [SerializeField, Tooltip("Boss'un taban azami canı.")]
    private int maxHealth = 200;
    [SerializeField, Tooltip("NavMeshAgent hareket hızı (birim/saniye).")]
    private float moveSpeed = 3f;
    [SerializeField, Tooltip("Boss gövdesinin taban rengi.")]
    private Color bodyColor = new Color(0.55f, 0.14f, 0.16f, 1f);
    [SerializeField, Tooltip("Ölümde verilecek Kader Kırıntısı (-1 ise GameBalance varsayılanı).")]
    private int shardReward = -1;

    [Header("Saldırı Zamanlaması")]
    [SerializeField, Tooltip("Saldırı öncesi uyarı süresi (saniye).")]
    private float telegraphTime = 0.7f;
    [SerializeField, Tooltip("İki saldırı arasındaki bekleme süresi (saniye).")]
    private float attackInterval = 1.6f;

    [Header("Etkin Saldırılar")]
    [SerializeField, Tooltip("Hücum saldırısı etkin mi?")]
    private bool useCharge;
    [SerializeField, Tooltip("Mermi çemberi saldırısı etkin mi?")]
    private bool useRing;
    [SerializeField, Tooltip("Mermi çemberinde her yöne atılan mermi sayısı.")]
    private int ringCount = 12;
    [SerializeField, Tooltip("Yelpaze (Spread) saldırısı etkin mi?")]
    private bool useSpread;
    [SerializeField, Tooltip("Yelpaze saldırısında atılan mermi sayısı.")]
    private int spreadCount = 5;
    [SerializeField, Tooltip("Yelpaze saldırısının toplam yayılım açısı (derece).")]
    private float spreadAngle = 50f;
    [SerializeField, Tooltip("Düşman çağırma saldırısı etkin mi?")]
    private bool useSummon;
    [SerializeField, Tooltip("Çağırma saldırısında doğurulacak düşman prefabı.")]
    private GameObject summonPrefab;
    [SerializeField, Tooltip("Tek çağırmada doğurulacak düşman sayısı.")]
    private int summonCount = 2;

    [Header("Faz Geçişi")]
    [SerializeField, Range(0f, 1f), Tooltip("Bu can oranına veya altına inince faz geçişi tetiklenir.")]
    private float phaseThreshold = 0.5f;
    [SerializeField, Tooltip("Faz eşiğinde uygulanacak davranış biçimi.")]
    private BossPhaseMode phaseMode = BossPhaseMode.Enrage;
    [SerializeField, Tooltip("İkinci fazda hareket hızı çarpanı.")]
    private float phase2SpeedMultiplier = 1.3f;
    [SerializeField, Tooltip("ScriptedEscape modunda sersemlemeden çıkıp faz 2'ye geçme süresi (saniye).")]
    private float escapeRecoverDelay = 4f;
    [SerializeField, TextArea, Tooltip("Faz geçişinde HUD mesajı olarak gösterilecek söz.")]
    private string phaseLine;

    public string BossName => bossName;
    public string Title => title;
    public string Subtitle => subtitle;
    public int MaxHealth => maxHealth;
    public float MoveSpeed => moveSpeed;
    public Color BodyColor => bodyColor;
    public float TelegraphTime => telegraphTime;
    public float AttackInterval => attackInterval;
    public bool UseCharge => useCharge;
    public bool UseRing => useRing;
    public int RingCount => ringCount;
    public bool UseSpread => useSpread;
    public int SpreadCount => spreadCount;
    public float SpreadAngle => spreadAngle;
    public bool UseSummon => useSummon;
    public GameObject SummonPrefab => summonPrefab;
    public int SummonCount => summonCount;
    public float PhaseThreshold => phaseThreshold;
    public BossPhaseMode PhaseMode => phaseMode;
    public float Phase2SpeedMultiplier => phase2SpeedMultiplier;
    public float EscapeRecoverDelay => escapeRecoverDelay;
    public int ShardReward => shardReward;
    public string PhaseLine => phaseLine;
}
