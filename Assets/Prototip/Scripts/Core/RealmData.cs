using UnityEngine;

/// <summary>
/// Bir diyarın görsel paletini, düşman kadrosunu, zindan listesini ve
/// kazandırdığı parça indeksini tutan veri varlığı.
/// </summary>
[CreateAssetMenu(fileName = "YeniDiyar", menuName = "Broken Dice/Diyar Verisi")]
public class RealmData : ScriptableObject
{
    [Header("Kimlik")]
    [SerializeField, Tooltip("Diyarın oyuncuya görünen Türkçe adı.")]
    private string realmName;

    [SerializeField, Tooltip("Diyarın sıfır tabanlı sırası (0 = Mahzen, 1 = Çürük Orman).")]
    private int realmIndex;

    [Header("Renk Paleti")]
    [SerializeField, Tooltip("Oda zemin karolarının temel rengi.")]
    private Color floorColor = new Color(0.165f, 0.180f, 0.200f, 1f);

    [SerializeField, Tooltip("Oda duvar ve sütunlarının temel rengi.")]
    private Color wallColor = new Color(0.110f, 0.125f, 0.141f, 1f);

    [SerializeField, Tooltip("Diyardaki oda ışıklarının rengi.")]
    private Color lightColor = new Color(0.357f, 0.831f, 0.416f, 1f);

    [Header("Düşman Kadrosu")]
    [SerializeField, Tooltip("Yakın dövüş düşman prefabı.")]
    private GameObject meleeEnemy;

    [SerializeField, Tooltip("Menzilli düşman prefabı.")]
    private GameObject rangedEnemy;

    [SerializeField, Tooltip("Elit düşman prefabı; boş bırakılırsa yakın dövüş düşmanı büyütülerek kullanılır.")]
    private GameObject eliteEnemy;

    [SerializeField, Range(0f, 1f), Tooltip("Doğacak düşmanlar içinde menzilli düşman oranı.")]
    private float rangedRatio = 0.35f;

    [Header("Zindanlar ve İlerleme")]
    [SerializeField, Tooltip("Bu diyara ait zindan verileri (sırayla 0..8).")]
    private DungeonData[] dungeons;

    [SerializeField, Tooltip("Diyar tamamlandığında açılan parça indeksi.")]
    private int fragmentIndex;

    public string RealmName => realmName;
    public int RealmIndex => realmIndex;
    public Color FloorColor => floorColor;
    public Color WallColor => wallColor;
    public Color LightColor => lightColor;
    public GameObject MeleeEnemy => meleeEnemy;
    public GameObject RangedEnemy => rangedEnemy;
    public GameObject EliteEnemy => eliteEnemy;
    public float RangedRatio => rangedRatio;
    public DungeonData[] Dungeons => dungeons;
    public int FragmentIndex => fragmentIndex;
}
