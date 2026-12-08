using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Zindanlardaki boş ve ödül odalarında düşük olasılıkla (%12) oda kenarında
/// hareketsiz beliren Maskeli Yabancı görünümü. Etkileşimi yoktur; oyuncu
/// belirli bir mesafeye (6 birim) yaklaşınca solup kaybolur.
/// </summary>
public class MaskeliYabanciGorunumu : MonoBehaviour
{
    private enum Durum
    {
        Gizli,
        Bekliyor,
        Soluyor
    }

    [Header("Olasılık ve Mesafe")]
    [SerializeField, Range(0f, 1f), Tooltip("Boş veya ödül odasına girildiğinde belirme olasılığı.")]
    private float gorunmeOlasiligi = 0.12f;

    [SerializeField, Min(0.5f), Tooltip("Oyuncu bu mesafeye yaklaşınca figür solup kaybolur (birim).")]
    private float kaybolmaMesafesi = 6f;

    [SerializeField, Min(0.1f), Tooltip("Solup kaybolma süresi (saniye).")]
    private float solmaSuresi = 0.85f;

    [Header("Görsel")]
    [SerializeField, Tooltip("Solma sırasında küçültülüp hafifçe kaydırılacak görsel kök (boşsa 'Model' veya bu nesne).")]
    private Transform gorselKok;

    [SerializeField, Tooltip("Solma sırasında saydamlaştırılacak görsel renderer dizisi (boşsa otomatik toplanır).")]
    private Renderer[] gorselRendererlar;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
    private static readonly int FresnelStrengthId = Shader.PropertyToID("_FresnelStrength");
    private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");
    private static readonly int RuhRenkId = Shader.PropertyToID("_RuhRenk");
    private static readonly int RuhTonKarisimId = Shader.PropertyToID("_RuhTonKarisim");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int BlendId = Shader.PropertyToID("_Blend");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

    private Transform oyuncuTransform;
    private Material[][] orijinalMalzemeler;
    private Material[][] solmaMalzemeleri;
    private Vector3 temelYerelKonum;
    private Vector3 temelYerelOlcek = Vector3.one;
    private Durum durum = Durum.Gizli;
    private float solmaGecen;
    private bool hazirlandi;

    private void Awake()
    {
        Hazirla();
    }

    private void OnDestroy()
    {
        SolmaMalzemeleriniTemizle();
    }

    /// <summary>
    /// Oda açıldığında çağrılır. Yalnızca Boş veya Ödül odasında %12 olasılıkla belirir.
    /// </summary>
    public void OdaAcildi(RoomKind odaTuru, Transform oyuncu)
    {
        Hazirla();

        bool uygunOda = odaTuru == RoomKind.Empty || odaTuru == RoomKind.Reward;
        if (!uygunOda || UnityEngine.Random.value >= gorunmeOlasiligi)
        {
            Gizle();
            return;
        }

        oyuncuTransform = oyuncu;
        OrijinalGorunumuGeriYukle();
        solmaGecen = 0f;
        durum = Durum.Bekliyor;
        gameObject.SetActive(true);
    }

    /// <summary>Figürü gizler ve geçici solma durumunu sıfırlar.</summary>
    public void Gizle()
    {
        durum = Durum.Gizli;
        solmaGecen = 0f;
        oyuncuTransform = null;

        if (hazirlandi)
        {
            OrijinalGorunumuGeriYukle();
        }

        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (durum == Durum.Gizli || GamePause.Paused) return;

        if (durum == Durum.Bekliyor)
        {
            if (oyuncuTransform == null) return;

            Vector3 fark = oyuncuTransform.position - transform.position;
            fark.y = 0f;
            if (fark.sqrMagnitude <= kaybolmaMesafesi * kaybolmaMesafesi)
            {
                SolmayiBaslat();
            }
            return;
        }

        if (durum == Durum.Soluyor)
        {
            solmaGecen += Time.deltaTime;
            float sure = Mathf.Max(0.1f, solmaSuresi);
            float t = Mathf.Clamp01(solmaGecen / sure);
            float yumusak = t * t * (3f - 2f * t);
            float kalan = 1f - yumusak;

            SolmaIlerlemesiniUygula(kalan, yumusak);

            if (t >= 1f)
            {
                Gizle();
            }
        }
    }

    private void Hazirla()
    {
        if (hazirlandi) return;
        hazirlandi = true;

        if (gorselKok == null)
        {
            Transform model = transform.Find("Model");
            gorselKok = model != null ? model : transform;
        }

        temelYerelKonum = gorselKok.localPosition;
        temelYerelOlcek = gorselKok.localScale;

        if (gorselRendererlar == null || gorselRendererlar.Length == 0)
        {
            gorselRendererlar = gorselKok.GetComponentsInChildren<Renderer>(true);
        }

        // Orijinal paylaşılan malzemeleri sakla (solma bitince geri yüklenir).
        orijinalMalzemeler = new Material[gorselRendererlar.Length][];
        for (int i = 0; i < gorselRendererlar.Length; i++)
        {
            Renderer r = gorselRendererlar[i];
            orijinalMalzemeler[i] = r != null ? r.sharedMaterials : Array.Empty<Material>();
        }
    }

    private void SolmayiBaslat()
    {
        durum = Durum.Soluyor;
        solmaGecen = 0f;

        if (solmaMalzemeleri == null)
        {
            SolmaMalzemeleriniOlustur();
        }

        for (int i = 0; i < gorselRendererlar.Length; i++)
        {
            Renderer r = gorselRendererlar[i];
            if (r == null || solmaMalzemeleri[i] == null || solmaMalzemeleri[i].Length == 0) continue;
            r.sharedMaterials = solmaMalzemeleri[i];
        }

        SolmaIlerlemesiniUygula(1f, 0f);
    }

    private void SolmaMalzemeleriniOlustur()
    {
        Shader ruhShader = Shader.Find("BrokenDice/ToonRuh");
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");

        solmaMalzemeleri = new Material[gorselRendererlar.Length][];

        for (int i = 0; i < gorselRendererlar.Length; i++)
        {
            Material[] kaynaklar = orijinalMalzemeler[i];
            if (kaynaklar == null || kaynaklar.Length == 0)
            {
                solmaMalzemeleri[i] = Array.Empty<Material>();
                continue;
            }

            Material[] kopyalar = new Material[kaynaklar.Length];
            for (int k = 0; k < kaynaklar.Length; k++)
            {
                kopyalar[k] = SaydamSolmaMalzemesiUret(kaynaklar[k], ruhShader, unlitShader);
            }
            solmaMalzemeleri[i] = kopyalar;
        }
    }

    private static Material SaydamSolmaMalzemesiUret(Material kaynak, Shader ruhShader, Shader unlitShader)
    {
        Texture doku = kaynak != null && kaynak.HasProperty(BaseMapId) ? kaynak.GetTexture(BaseMapId) : null;
        Color renk = new Color(0.14f, 0.13f, 0.16f, 1f);
        if (kaynak != null)
        {
            if (kaynak.HasProperty(BaseColorId)) renk = kaynak.GetColor(BaseColorId);
            else if (kaynak.HasProperty(LegacyColorId)) renk = kaynak.GetColor(LegacyColorId);
        }

        // Palet dokulu modellerde BrokenDice/ToonRuh ile saydam, soğuk gölge solması uygula.
        if (ruhShader != null && doku != null)
        {
            Material mat = new Material(ruhShader) { name = "MaskeliYabanci_Solma" };
            mat.SetTexture(BaseMapId, doku);
            mat.SetColor(BaseColorId, renk);
            mat.SetColor(RuhRenkId, new Color(0.12f, 0.12f, 0.16f, 1f));
            mat.SetFloat(RuhTonKarisimId, 0.65f);
            mat.SetFloat(AlphaId, 0.92f);
            mat.SetFloat(FresnelStrengthId, 0.45f);
            mat.SetFloat(EmissionStrengthId, 0f);
            return mat;
        }

        // Yer tutucu (dokusuz) modellerde URP Unlit saydam malzeme.
        Shader secilen = unlitShader != null ? unlitShader : (kaynak != null ? kaynak.shader : null);
        Material yedek = secilen != null ? new Material(secilen) : new Material(Shader.Find("Standard"));
        yedek.name = "MaskeliYabanci_SolmaYedek";

        if (yedek.HasProperty(BaseColorId)) yedek.SetColor(BaseColorId, renk);
        if (yedek.HasProperty(LegacyColorId)) yedek.SetColor(LegacyColorId, renk);
        if (yedek.HasProperty(SurfaceId)) yedek.SetFloat(SurfaceId, 1f);
        if (yedek.HasProperty(BlendId)) yedek.SetFloat(BlendId, 0f);
        if (yedek.HasProperty(ZWriteId)) yedek.SetFloat(ZWriteId, 0f);
        if (yedek.HasProperty(SrcBlendId)) yedek.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
        if (yedek.HasProperty(DstBlendId)) yedek.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);

        yedek.SetOverrideTag("RenderType", "Transparent");
        yedek.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        yedek.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        yedek.renderQueue = (int)RenderQueue.Transparent;
        return yedek;
    }

    private void SolmaIlerlemesiniUygula(float kalan, float ilerleme)
    {
        if (solmaMalzemeleri != null)
        {
            for (int i = 0; i < solmaMalzemeleri.Length; i++)
            {
                Material[] dizi = solmaMalzemeleri[i];
                if (dizi == null) continue;

                for (int k = 0; k < dizi.Length; k++)
                {
                    Material mat = dizi[k];
                    if (mat == null) continue;

                    if (mat.HasProperty(AlphaId))
                    {
                        mat.SetFloat(AlphaId, kalan * 0.92f);
                        if (mat.HasProperty(FresnelStrengthId))
                        {
                            mat.SetFloat(FresnelStrengthId, kalan * 0.45f);
                        }
                    }
                    else
                    {
                        if (mat.HasProperty(BaseColorId))
                        {
                            Color c = mat.GetColor(BaseColorId);
                            c.a = kalan;
                            mat.SetColor(BaseColorId, c);
                        }
                        if (mat.HasProperty(LegacyColorId))
                        {
                            Color c = mat.GetColor(LegacyColorId);
                            c.a = kalan;
                            mat.SetColor(LegacyColorId, c);
                        }
                    }
                }
            }
        }

        if (gorselKok != null)
        {
            // Karanlığa dağılırken hafifçe yükselip incelir.
            float yatay = Mathf.Lerp(1f, 0.82f, ilerleme);
            float dikey = Mathf.Lerp(1f, 1.08f, ilerleme);
            gorselKok.localScale = new Vector3(
                temelYerelOlcek.x * yatay,
                temelYerelOlcek.y * dikey,
                temelYerelOlcek.z * yatay);
            gorselKok.localPosition = temelYerelKonum + Vector3.up * (ilerleme * 0.22f);
        }
    }

    private void OrijinalGorunumuGeriYukle()
    {
        if (gorselRendererlar != null && orijinalMalzemeler != null)
        {
            int adet = Mathf.Min(gorselRendererlar.Length, orijinalMalzemeler.Length);
            for (int i = 0; i < adet; i++)
            {
                Renderer r = gorselRendererlar[i];
                if (r != null && orijinalMalzemeler[i] != null && orijinalMalzemeler[i].Length > 0)
                {
                    r.sharedMaterials = orijinalMalzemeler[i];
                }
            }
        }

        if (gorselKok != null)
        {
            gorselKok.localPosition = temelYerelKonum;
            gorselKok.localScale = temelYerelOlcek;
        }
    }

    private void SolmaMalzemeleriniTemizle()
    {
        if (solmaMalzemeleri == null) return;

        for (int i = 0; i < solmaMalzemeleri.Length; i++)
        {
            Material[] dizi = solmaMalzemeleri[i];
            if (dizi == null) continue;

            for (int k = 0; k < dizi.Length; k++)
            {
                if (dizi[k] != null) Destroy(dizi[k]);
            }
        }
        solmaMalzemeleri = null;
    }
}
