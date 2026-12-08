using UnityEngine;

/// <summary>
/// Tüccar'dan Kader Kırıntısı ile satın alınan tek bir kalıcı pasif eşya tanımı.
/// Her eşya yalnızca TEK bir kalıcı stat şartına bağlıdır.
/// </summary>
[CreateAssetMenu(fileName = "YeniEsya", menuName = "Broken Dice/Eşya Verisi")]
public class ItemData : ScriptableObject
{
    [Header("Kimlik ve Metin")]
    [SerializeField, Tooltip("Eşyanın benzersiz kimliği (kayıt dosyasında bu kimlik saklanır).")]
    private string id;

    [SerializeField, Tooltip("Oyuncuya görünen Türkçe eşya adı.")]
    private string displayName;

    [SerializeField, TextArea(2, 4), Tooltip("Eşyanın mekanik etkisini açıklayan metin.")]
    private string effectText;

    [SerializeField, TextArea(2, 4), Tooltip("Tüccar'ın tezgâhında görünen kısa tat metni.")]
    private string flavor;

    [Header("Etki ve Şart")]
    [SerializeField, Tooltip("Eşyanın savaş ve zar sisteminde tetiklediği etki kimliği.")]
    private ItemId effect;

    [SerializeField, Tooltip("Eşyayı satın almak için gereken tek stat.")]
    private StatType requiredStat;

    [SerializeField, Tooltip("Gereken en düşük stat seviyesi.")]
    private int requiredLevel = 1;

    [Header("Fiyat ve Görünüm")]
    [SerializeField, Tooltip("Eşyanın Kader Kırıntısı fiyatı.")]
    private int price = 100;

    [SerializeField, Tooltip("Kart ve arayüz vurgu rengi.")]
    private Color color = Color.white;

    public string Id => id;
    public string DisplayName => displayName;
    public string EffectText => effectText;
    public string Flavor => flavor;
    public ItemId Effect => effect;
    public StatType RequiredStat => requiredStat;
    public int RequiredLevel => requiredLevel;
    public int Price => price;
    public Color Color => color;

    /// <summary>Oyuncunun kalıcı statı bu eşyanın şartını karşılıyor mu?</summary>
    public bool MeetsRequirement
    {
        get
        {
            PlayerProgress progress = PlayerProgress.Instance;
            return progress != null && progress.Meets(requiredStat, requiredLevel);
        }
    }

    /// <summary>"Güç 3 gerekli (sende 1)" biçiminde şart açıklaması.</summary>
    public string RequirementText => PlayerProgress.RequirementText(requiredStat, requiredLevel);
}
