using System.Collections.Generic;
using UnityEngine;

/// <summary>Son Sığınak'taki NPC rolleri.</summary>
public enum NpcRole
{
    Egitmen,
    Tuccar,
    ZarUstasi,
    FisiltiRuhu,
    Tilki,
    // Sığınak'ın kilitli nişindeki etkileşimsiz gizemli figür (yeni değerler hep SONA eklenir)
    MaskeliYabanci
}

/// <summary>
/// Son Sığınak'taki bir NPC'nin kimlik, görünüm ve konuşma repliklerini tutan veri varlığı.
/// </summary>
[CreateAssetMenu(fileName = "YeniNpc", menuName = "Broken Dice/NPC Verisi")]
public class NpcData : ScriptableObject
{
    [Header("Kimlik ve Görünüm")]
    [SerializeField, Tooltip("NPC'nin oyuncuya görünen Türkçe adı.")]
    private string npcName;

    [SerializeField, Tooltip("Adın altında görünen kısa unvan.")]
    private string title;

    [SerializeField, Tooltip("NPC'nin Sığınak'taki görevi.")]
    private NpcRole role;

    [SerializeField, Tooltip("NPC'ye ait vurgu ve model rengi.")]
    private Color color = Color.white;

    [Header("Replikler")]
    [SerializeField, TextArea(2, 4), Tooltip("Etkileşimde söylenen selamlama/sohbet replikleri.")]
    private string[] greetLines;

    [SerializeField, TextArea(2, 4), Tooltip("Başarılı satın alma veya yükseltme sonrası replikler.")]
    private string[] purchaseLines;

    [SerializeField, TextArea(2, 4), Tooltip("Kader Kırıntısı yetmediğinde söylenen replikler.")]
    private string[] poorLines;

    public string NpcName => npcName;
    public string Title => title;
    public NpcRole Role => role;
    public Color Color => color;
    public IReadOnlyList<string> GreetLines => greetLines;
    public IReadOnlyList<string> PurchaseLines => purchaseLines;
    public IReadOnlyList<string> PoorLines => poorLines;

    /// <summary>Rastgele bir selamlama repliği döner; liste boşsa boş metin döner.</summary>
    public string RandomGreet() => PickRandom(greetLines);

    /// <summary>Rastgele bir satın alma repliği döner; liste boşsa boş metin döner.</summary>
    public string RandomPurchase() => PickRandom(purchaseLines);

    /// <summary>Rastgele bir yetersiz Kırıntı repliği döner; liste boşsa boş metin döner.</summary>
    public string RandomPoor() => PickRandom(poorLines);

    private static string PickRandom(string[] lines)
    {
        if (lines == null || lines.Length == 0) return string.Empty;

        int start = Random.Range(0, lines.Length);
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[(start + i) % lines.Length];
            if (!string.IsNullOrEmpty(line)) return line;
        }

        return string.Empty;
    }
}
