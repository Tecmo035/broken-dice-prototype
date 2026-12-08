using UnityEngine;

/// <summary>
/// Düşman saldırı biçimi. Yakın dövüşçüler Sweep/Slam, menzilliler Single/Spread kullanır.
/// </summary>
public enum EnemyAttackKind
{
    Sweep,
    Slam,
    Single,
    Spread
}

/// <summary>
/// Bir düşman türünün istatistiklerini, saldırı desenini ve görsel renklerini
/// tutan veri varlığı.
/// </summary>
[CreateAssetMenu(fileName = "YeniDusman", menuName = "Broken Dice/Düşman Verisi")]
public class EnemyData : ScriptableObject
{
    [Header("Kimlik")]
    [SerializeField, Tooltip("Düşmanın oyuncuya görünen Türkçe adı.")]
    private string displayName;

    [Header("Temel Değerler")]
    [SerializeField, Tooltip("Düşmanın taban azami canı.")]
    private int maxHealth = 40;
    [SerializeField, Tooltip("NavMeshAgent hareket hızı (birim/saniye).")]
    private float moveSpeed = 3.5f;
    [SerializeField, Tooltip("Ölümde verilecek Kader Kırıntısı (-1 ise GameBalance varsayılanı).")]
    private int shardReward = -1;

    [Header("Saldırı Zamanlaması")]
    [SerializeField, Tooltip("Saldırının tetiklendiği menzil (birim).")]
    private float attackRange = 1.8f;
    [SerializeField, Tooltip("Saldırı öncesi yer uyarısının süresi (saniye).")]
    private float telegraphTime = 0.6f;
    [SerializeField, Tooltip("İki saldırı arasındaki bekleme süresi (saniye).")]
    private float attackCooldown = 1.4f;
    [SerializeField, Tooltip("Bu düşmanın kullandığı saldırı biçimi.")]
    private EnemyAttackKind attackKind = EnemyAttackKind.Sweep;

    [Header("Yakın Dövüş")]
    [SerializeField, Tooltip("Sweep (süpürme) konisinin toplam açısı (derece).")]
    private float sweepAngle = 100f;
    [SerializeField, Tooltip("Slam (ezme) alan saldırısının yarıçapı (birim).")]
    private float aoeRadius = 2.5f;

    [Header("Menzilli Saldırı")]
    [SerializeField, Tooltip("Menzilli düşmanın korumaya çalıştığı mesafe (birim).")]
    private float preferredRange = 7f;
    [SerializeField, Tooltip("Atılan merminin hızı (birim/saniye).")]
    private float projectileSpeed = 7f;
    [SerializeField, Tooltip("Tek seferde atılan mermi sayısı.")]
    private int projectileCount = 1;
    [SerializeField, Tooltip("Spread (yelpaze) saldırısının toplam yayılım açısı (derece).")]
    private float spreadAngle = 30f;

    [Header("Görsel")]
    [SerializeField, Tooltip("Düşman gövdesinin taban rengi.")]
    private Color bodyColor = new Color(0.62f, 0.12f, 0.12f, 1f);
    [SerializeField, Tooltip("Zemin uyarı şeklinin rengi ve saydamlığı.")]
    private Color telegraphColor = new Color(1f, 0.25f, 0.2f, 0.55f);

    public string DisplayName => displayName;
    public int MaxHealth => maxHealth;
    public float MoveSpeed => moveSpeed;
    public float AttackRange => attackRange;
    public float TelegraphTime => telegraphTime;
    public float AttackCooldown => attackCooldown;
    public EnemyAttackKind AttackKind => attackKind;
    public float SweepAngle => sweepAngle;
    public float AoeRadius => aoeRadius;
    public float PreferredRange => preferredRange;
    public float ProjectileSpeed => projectileSpeed;
    public int ProjectileCount => projectileCount;
    public float SpreadAngle => spreadAngle;
    public int ShardReward => shardReward;
    public Color BodyColor => bodyColor;
    public Color TelegraphColor => telegraphColor;
}
