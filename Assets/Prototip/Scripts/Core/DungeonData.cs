using UnityEngine;

/// <summary>
/// Tek bir zindanın oda sayısı, düşman zorluğu, ödülleri ve boss bilgilerini tutan veri varlığı.
/// </summary>
[CreateAssetMenu(fileName = "YeniZindan", menuName = "Broken Dice/Zindan Verisi")]
public class DungeonData : ScriptableObject
{
    [Header("Konum ve Yapı")]
    [SerializeField, Tooltip("Bu zindanın bağlı olduğu diyar.")]
    private RealmData realm;

    [SerializeField, Tooltip("Diyar içindeki sıfır tabanlı zindan sırası (0..8).")]
    private int index;

    [SerializeField, Tooltip("Elit ya da boss odasından önceki dövüş odası sayısı.")]
    private int combatRooms = 3;

    [SerializeField, Tooltip("Son odanın boss arenası olup olmadığı.")]
    private bool isBossDungeon;

    [Header("Düşman ve Zorluk")]
    [SerializeField, Tooltip("Bir dövüş odasında doğacak en az düşman sayısı.")]
    private int enemiesMin = 2;

    [SerializeField, Tooltip("Bir dövüş odasında doğacak en çok düşman sayısı.")]
    private int enemiesMax = 4;

    [SerializeField, Tooltip("Bu zindandaki düşmanlara uygulanan can çarpanı.")]
    private float enemyHealthMultiplier = 1f;

    [SerializeField, Range(0f, 1f), Tooltip("Dövüşsüz oda (boş, tuzaklı, ödül) gelme olasılığı.")]
    private float nonCombatChance = 0.25f;

    [Header("Ödül ve İlerleme")]
    [SerializeField, Tooltip("Zindan tamamlandığında verilen Kader Kırıntısı ödülü.")]
    private int shardReward = 40;

    [SerializeField, Tooltip("Tamamlandığında diyar parçasını kazandırıp kazandırmadığı.")]
    private bool grantsFragment;

    [Header("Boss ve Elit")]
    [SerializeField, Tooltip("Boss arenası için kullanılacak boss prefabı.")]
    private GameObject bossPrefab;

    [SerializeField, Tooltip("Elit oda için özel düşman prefabı; boşsa diyarın elit düşmanı kullanılır.")]
    private GameObject eliteOverridePrefab;

    [SerializeField, Tooltip("Boss ya da özel karşılaşma giriş kartı başlığı.")]
    private string bossTitle;

    [SerializeField, Tooltip("Boss ya da özel karşılaşma giriş kartı alt başlığı.")]
    private string bossSubtitle;

    public RealmData Realm => realm;
    public int Index => index;
    public int CombatRooms => combatRooms;
    public bool IsBossDungeon => isBossDungeon;
    public int EnemiesMin => enemiesMin;
    public int EnemiesMax => enemiesMax;
    public float EnemyHealthMultiplier => enemyHealthMultiplier;
    public float NonCombatChance => nonCombatChance;
    public int ShardReward => shardReward;
    public bool GrantsFragment => grantsFragment;
    public GameObject BossPrefab => bossPrefab;
    public GameObject EliteOverridePrefab => eliteOverridePrefab;
    public string BossTitle => bossTitle;
    public string BossSubtitle => bossSubtitle;

    /// <summary>Oyuncuya görünen zindan etiketi (ör. "Mahzen 1-1").</summary>
    public string DisplayName => realm != null
        ? realm.RealmName + " " + (realm.RealmIndex + 1) + "-" + (index + 1)
        : "Zindan " + (index + 1);
}
