using UnityEngine;

/// <summary>
/// Meşale ve mum gibi yerel ışık kaynaklarına Perlin gürültüsüyle
/// doğal yoğunluk ve menzil titremesi uygular.
/// </summary>
public class IsikTitremesi : MonoBehaviour
{
    [SerializeField, Tooltip("Titretilecek ışık bileşeni (boşsa Awake içinde bu nesneden alınır).")]
    private Light hedefIsik;

    [SerializeField, Tooltip("Temel ışık yoğunluğu (0 veya altı ise Awake'teki mevcut değer alınır).")]
    private float temelYogunluk = 0f;

    [SerializeField, Tooltip("Temel ışık menzili (0 veya altı ise Awake'teki mevcut değer alınır).")]
    private float temelMenzil = 0f;

    [SerializeField, Range(0f, 0.5f), Tooltip("Yoğunluk titreşim genliği (oran).")]
    private float yogunlukGenligi = 0.16f;

    [SerializeField, Range(0f, 0.3f), Tooltip("Menzil titreşim genliği (oran).")]
    private float menzilGenligi = 0.08f;

    [SerializeField, Range(0.5f, 15f), Tooltip("Gürültü hızı.")]
    private float titremeHizi = 4.2f;

    [SerializeField, Tooltip("Farklı meşalelerin senkronize olmaması için faz kayması.")]
    private float fazKaymasi = 0f;

    private float etkinFaz;
    private bool hazir;

    private void Awake()
    {
        if (hedefIsik == null)
        {
            hedefIsik = GetComponent<Light>();
        }

        if (hedefIsik == null) return;

        if (temelYogunluk <= 0f) temelYogunluk = hedefIsik.intensity;
        if (temelMenzil <= 0f) temelMenzil = hedefIsik.range;

        // Konuma dayalı kararlı faz kayması: her meşale bağımsız titresin
        if (Mathf.Approximately(fazKaymasi, 0f))
        {
            Vector3 p = transform.position;
            etkinFaz = Mathf.Abs(p.x * 13.7f + p.z * 7.3f + p.y * 3.1f) % 100f;
        }
        else
        {
            etkinFaz = fazKaymasi;
        }

        hazir = true;
    }

    private void Update()
    {
        if (!hazir || hedefIsik == null || !hedefIsik.enabled) return;

        float t = Time.time * titremeHizi + etkinFaz;
        // İki katmanlı Perlin gürültüsü: ana nefes + hafif alev kıpırtısı
        float ana = Mathf.PerlinNoise(t, etkinFaz * 0.37f) * 2f - 1f;
        float ince = Mathf.PerlinNoise(t * 2.7f + 19.4f, etkinFaz * 0.71f) * 2f - 1f;
        float karma = ana * 0.7f + ince * 0.3f;

        hedefIsik.intensity = Mathf.Max(0.05f, temelYogunluk * (1f + karma * yogunlukGenligi));
        hedefIsik.range = Mathf.Max(0.5f, temelMenzil * (1f + ana * menzilGenligi));
    }

    /// <summary>Editör veya çalışma zamanı kurulumunda temel değerleri günceller.</summary>
    public void TemelDegerleriAyarla(Light isik, float yogunluk, float menzil)
    {
        hedefIsik = isik;
        temelYogunluk = yogunluk;
        temelMenzil = menzil;
        if (hedefIsik != null)
        {
            hedefIsik.intensity = yogunluk;
            hedefIsik.range = menzil;
            hazir = true;
        }
    }
}
