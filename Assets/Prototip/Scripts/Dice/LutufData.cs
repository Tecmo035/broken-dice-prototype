using UnityEngine;

/// <summary>
/// Zindan içi tek bir Lütuf tanımı.
/// Her Lütuf yalnızca TEK bir kalıcı stat şartına bağlıdır.
/// </summary>
[CreateAssetMenu(fileName = "YeniLutuf", menuName = "Broken Dice/Lütuf Verisi")]
public class LutufData : ScriptableObject
{
    [Header("Kimlik ve Metin")]
    [SerializeField, Tooltip("Lütfun benzersiz kimliği (ör. kor_talih).")]
    private string id;

    [SerializeField, Tooltip("Oyuncuya görünen Türkçe ad.")]
    private string displayName;

    [SerializeField, TextArea(2, 4), Tooltip("Sayıları açıkça söyleyen mekanik açıklama.")]
    private string effectText;

    [SerializeField, TextArea(2, 4), Tooltip("Kısa, karanlık-ironik tat metni.")]
    private string flavor;

    [Header("Stat Şartı")]
    [SerializeField, Tooltip("Lütfun açılması için gereken tek stat.")]
    private StatType requiredStat;

    [SerializeField, Tooltip("Gereken en düşük stat seviyesi.")]
    private int requiredLevel = 1;

    [Header("Etki ve Görünüm")]
    [SerializeField, Tooltip("Lütfun uyguladığı etki türü.")]
    private BuffId effect;

    [SerializeField, Tooltip("Etkinin sayısal büyüklüğü (ör. 0.15 = %15, 1 = +1).")]
    private float value = 1f;

    [SerializeField, Tooltip("Kart ve arayüz vurgu rengi.")]
    private Color color = Color.white;

    public string Id => id;
    public string DisplayName => displayName;
    public string EffectText => effectText;
    public string Flavor => flavor;
    public StatType RequiredStat => requiredStat;
    public int RequiredLevel => requiredLevel;
    public BuffId Effect => effect;
    public float Value => value;
    public Color Color => color;

    /// <summary>Oyuncunun kalıcı statı bu Lütfun şartını karşılıyor mu?</summary>
    public bool IsUnlocked
    {
        get
        {
            PlayerProgress progress = PlayerProgress.Instance;
            return progress != null && progress.Meets(requiredStat, requiredLevel);
        }
    }

    /// <summary>"Güç 10 gerekli (sende 3)" biçiminde şart açıklaması.</summary>
    public string RequirementText => PlayerProgress.RequirementText(requiredStat, requiredLevel);

    /// <summary>"Güç 10" biçiminde kısa şart etiketi.</summary>
    public string ShortRequirement => PlayerProgress.StatName(requiredStat) + " " + requiredLevel;
}
