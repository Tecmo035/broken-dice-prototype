using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Oyuncu, düşman, boss ve NPC'lerin ayaklarının altında yumuşak koyu bir gölge diski
/// ve canlı türüne göre renklendirilmiş ince bir halka gösterir.
/// Zeminle z-fighting olmaması için yerden hafifçe yukarıda ve özel render sırasıyla çizilir.
/// Canlı öldüğünde veya devre dışı bırakıldığında gösterge de otomatik olarak gizlenir.
/// </summary>
public class AyakAltiGostergesi : MonoBehaviour
{
    /// <summary>Halka rengi ve boyut çarpanını belirleyen canlı türü.</summary>
    public enum CanliTipi
    {
        Oyuncu,
        Dusman,
        Boss,
        Npc
    }

    // Canlı türüne göre varsayılan halka renkleri (çalışma zamanı yedeği için)
    private static readonly Color OyuncuHalkaRengi = new Color(242f / 255f, 184f / 255f, 75f / 255f, 0.90f);  // #F2B84B
    private static readonly Color DusmanHalkaRengi = new Color(200f / 255f, 72f / 255f, 74f / 255f, 0.86f);   // #C8484A
    private static readonly Color BossHalkaRengi = new Color(200f / 255f, 72f / 255f, 74f / 255f, 0.94f);     // #C8484A
    private static readonly Color NpcHalkaRengi = new Color(154f / 255f, 150f / 255f, 140f / 255f, 0.34f);    // #9A968C
    private static readonly Color GolgeRengi = new Color(0.02f, 0.02f, 0.03f, 0.62f);

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int BlendId = Shader.PropertyToID("_Blend");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
    private static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
    private static readonly int CullId = Shader.PropertyToID("_Cull");

    [Header("Tür ve Malzemeler")]
    [SerializeField, Tooltip("Bu göstergenin ait olduğu canlı türü (renk ve boss ölçeğini belirler).")]
    private CanliTipi canliTipi = CanliTipi.Dusman;
    [SerializeField, Tooltip("Kurucunun ürettiği yumuşak radyal gölge malzemesi (boşsa koddan yedek üretilir).")]
    private Material golgeMalzemesi;
    [SerializeField, Tooltip("Kurucunun ürettiği halka malzemesi (boşsa koddan yedek üretilir).")]
    private Material halkaMalzemesi;

    [Header("Görsel Referanslar")]
    [SerializeField, Tooltip("Gölge diski quad'ının dönüştürme bileşeni.")]
    private Transform golgeTransform;
    [SerializeField, Tooltip("Gölge diski görsel bileşeni.")]
    private Renderer golgeRenderer;
    [SerializeField, Tooltip("Halka quad'ının dönüştürme bileşeni.")]
    private Transform halkaTransform;
    [SerializeField, Tooltip("Halka görsel bileşeni.")]
    private Renderer halkaRenderer;

    [Header("Yerleşim ve Boyut")]
    [SerializeField, Tooltip("Gölge diskinin zeminden yüksekliği (z-fighting önlemek için ~0.02-0.03).")]
    private float yerYuksekligi = 0.024f;
    [SerializeField, Tooltip("Halkanın gölge diskinin üzerindeki ek yüksekliği.")]
    private float halkaYukseklikFarki = 0.005f;
    [SerializeField, Tooltip("Canlı yarıçapına göre gölge diski yarıçap çarpanı.")]
    private float golgeYaricapCarpani = 1.30f;
    [SerializeField, Tooltip("Canlı yarıçapına göre halka yarıçap çarpanı.")]
    private float halkaYaricapCarpani = 1.35f;
    [SerializeField, Tooltip("Boss canlılar için ek boyut çarpanı.")]
    private float bossBoyutCarpani = 1.6f;
    [SerializeField, Tooltip("0'dan büyükse otomatik collider okuması yerine bu yarıçap kullanılır.")]
    private float ozelYaricap = 0f;
    [SerializeField, Tooltip("Collider bulunamadığında kullanılacak yedek yarıçap.")]
    private float varsayilanYaricap = 0.5f;

    private EnemyHealth dusmanCani;
    private PlayerHealth oyuncuCani;
    private bool canAbone;

    // Kurucu malzemesi atanmamışsa çalışma zamanında üretilen yedek varlıklar (OnDestroy'da silinir)
    private Texture2D yedekGolgeDokusu;
    private Texture2D yedekHalkaDokusu;
    private Material yedekGolgeMalzeme;
    private Material yedekHalkaMalzeme;

    /// <summary>Bu göstergenin canlı türü.</summary>
    public CanliTipi Tur => canliTipi;

    private void Awake()
    {
        dusmanCani = GetComponentInParent<EnemyHealth>();
        oyuncuCani = GetComponentInParent<PlayerHealth>();

        GorselleriGarantile();
        OlcegiGuncelle();
    }

    private void OnEnable()
    {
        CanOlaylarinaAboneOl();

        bool canli = (dusmanCani == null || dusmanCani.IsAlive)
            && (oyuncuCani == null || oyuncuCani.IsAlive);
        GorunurlukAyarla(canli);
    }

    private void OnDisable()
    {
        CanOlaylarindanAyril();
        GorunurlukAyarla(false);
    }

    private void OnDestroy()
    {
        CanOlaylarindanAyril();

        if (yedekGolgeMalzeme != null) Destroy(yedekGolgeMalzeme);
        if (yedekHalkaMalzeme != null) Destroy(yedekHalkaMalzeme);
        if (yedekGolgeDokusu != null) Destroy(yedekGolgeDokusu);
        if (yedekHalkaDokusu != null) Destroy(yedekHalkaDokusu);
    }

    /// <summary>
    /// Canlının collider veya ölçeğinden yarıçapı okuyarak gölge diski ve halka
    /// boyutlarını ile zemin yüksekliğini günceller. Editör kurucusundan da çağrılabilir.
    /// </summary>
    public void OlcegiGuncelle()
    {
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;

        float yaricap = CanliYaricapiniCoz();
        float tipCarpani = canliTipi == CanliTipi.Boss ? Mathf.Max(1f, bossBoyutCarpani) : 1f;

        float golgeCap = Mathf.Max(0.25f, yaricap * 2f * golgeYaricapCarpani * tipCarpani);
        float halkaCap = Mathf.Max(0.25f, yaricap * 2f * halkaYaricapCarpani * tipCarpani);

        if (golgeTransform != null)
        {
            golgeTransform.localPosition = new Vector3(0f, yerYuksekligi, 0f);
            golgeTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            golgeTransform.localScale = new Vector3(golgeCap, golgeCap, 1f);
        }

        if (halkaTransform != null)
        {
            halkaTransform.localPosition = new Vector3(0f, yerYuksekligi + halkaYukseklikFarki, 0f);
            halkaTransform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            halkaTransform.localScale = new Vector3(halkaCap, halkaCap, 1f);
        }
    }

    /// <summary>Gölge ve halka görsellerini açar veya gizler.</summary>
    public void GorunurlukAyarla(bool gorunur)
    {
        if (golgeRenderer != null) golgeRenderer.enabled = gorunur;
        if (halkaRenderer != null) halkaRenderer.enabled = gorunur;
    }

    private void CanOlaylarinaAboneOl()
    {
        if (canAbone) return;
        canAbone = true;

        if (dusmanCani != null) dusmanCani.OnDeath += DusmanOldu;
        if (oyuncuCani != null)
        {
            oyuncuCani.OnDeath += OyuncuOldu;
            oyuncuCani.OnReset += OyuncuYenilendi;
        }
    }

    private void CanOlaylarindanAyril()
    {
        if (!canAbone) return;
        canAbone = false;

        if (dusmanCani != null) dusmanCani.OnDeath -= DusmanOldu;
        if (oyuncuCani != null)
        {
            oyuncuCani.OnDeath -= OyuncuOldu;
            oyuncuCani.OnReset -= OyuncuYenilendi;
        }
    }

    private void DusmanOldu(EnemyHealth _)
    {
        GorunurlukAyarla(false);
    }

    private void OyuncuOldu()
    {
        GorunurlukAyarla(false);
    }

    private void OyuncuYenilendi()
    {
        if (isActiveAndEnabled) GorunurlukAyarla(true);
    }

    /// <summary>
    /// Ebeveyn canlının yerel collider yarıçapını okur; ebeveyn kök ölçeklendiğinde
    /// gösterge çocuk olduğu için ölçek kendiliğinden yansır.
    /// </summary>
    private float CanliYaricapiniCoz()
    {
        if (ozelYaricap > 0.01f) return ozelYaricap;

        Transform sahip = transform.parent != null ? transform.parent : transform;

        if (sahip.TryGetComponent(out CharacterController cc) && cc.radius > 0.01f)
        {
            return cc.radius;
        }

        if (sahip.TryGetComponent(out CapsuleCollider kapsul) && kapsul.radius > 0.01f)
        {
            return kapsul.radius;
        }

        if (sahip.TryGetComponent(out SphereCollider kure) && kure.radius > 0.01f)
        {
            return kure.radius;
        }

        if (sahip.TryGetComponent(out BoxCollider kutu))
        {
            float yari = Mathf.Max(kutu.size.x, kutu.size.z) * 0.5f;
            if (yari > 0.01f) return yari;
        }

        return Mathf.Max(0.2f, varsayilanYaricap);
    }

    private void GorselleriGarantile()
    {
        if (golgeRenderer == null || golgeTransform == null)
        {
            Transform mevcut = transform.Find("GolgeDiski");
            if (mevcut != null)
            {
                golgeTransform = mevcut;
                golgeRenderer = mevcut.GetComponent<Renderer>();
            }
            else
            {
                golgeRenderer = QuadKatmaniOlustur("GolgeDiski", out golgeTransform);
            }
        }

        if (halkaRenderer == null || halkaTransform == null)
        {
            Transform mevcut = transform.Find("Halka");
            if (mevcut != null)
            {
                halkaTransform = mevcut;
                halkaRenderer = mevcut.GetComponent<Renderer>();
            }
            else
            {
                halkaRenderer = QuadKatmaniOlustur("Halka", out halkaTransform);
            }
        }

        if (golgeRenderer != null)
        {
            Material mat = golgeMalzemesi != null ? golgeMalzemesi : YedekGolgeMalzemesiOlustur();
            if (mat != null) golgeRenderer.sharedMaterial = mat;
        }

        if (halkaRenderer != null)
        {
            Material mat = halkaMalzemesi != null ? halkaMalzemesi : YedekHalkaMalzemesiOlustur();
            if (mat != null) halkaRenderer.sharedMaterial = mat;
        }
    }

    private Renderer QuadKatmaniOlustur(string ad, out Transform katmanTransform)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = ad;
        quad.transform.SetParent(transform, false);

        if (quad.TryGetComponent(out Collider col))
        {
            Destroy(col);
        }

        katmanTransform = quad.transform;
        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        return mr;
    }

    private Material YedekGolgeMalzemesiOlustur()
    {
        if (yedekGolgeMalzeme != null) return yedekGolgeMalzeme;

        yedekGolgeDokusu = RadyalGolgeDokusuUret(64);
        yedekGolgeMalzeme = SaydamUnlitMalzemeUret("AyakAlti_GolgeYedek", yedekGolgeDokusu, GolgeRengi,
            (int)RenderQueue.Transparent - 2);
        return yedekGolgeMalzeme;
    }

    private Material YedekHalkaMalzemesiOlustur()
    {
        if (yedekHalkaMalzeme != null) return yedekHalkaMalzeme;

        bool kalin = canliTipi == CanliTipi.Boss;
        yedekHalkaDokusu = HalkaDokusuUret(128, kalin ? 0.088f : 0.055f, kalin ? 0.84f : 0.86f);
        Color renk = TipRengi(canliTipi);
        yedekHalkaMalzeme = SaydamUnlitMalzemeUret("AyakAlti_HalkaYedek", yedekHalkaDokusu, renk,
            (int)RenderQueue.Transparent - 1);
        return yedekHalkaMalzeme;
    }

    private static Color TipRengi(CanliTipi tip)
    {
        switch (tip)
        {
            case CanliTipi.Oyuncu: return OyuncuHalkaRengi;
            case CanliTipi.Boss: return BossHalkaRengi;
            case CanliTipi.Npc: return NpcHalkaRengi;
            default: return DusmanHalkaRengi;
        }
    }

    private static Material SaydamUnlitMalzemeUret(string ad, Texture2D doku, Color renk, int renderQueue)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        Material mat = new Material(shader) { name = ad };
        if (doku != null)
        {
            if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, doku);
            if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, doku);
        }

        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, renk);
        if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, renk);
        if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);
        if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 0f);
        if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
        if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty(SrcBlendAlphaId)) mat.SetFloat(SrcBlendAlphaId, (float)BlendMode.One);
        if (mat.HasProperty(DstBlendAlphaId)) mat.SetFloat(DstBlendAlphaId, (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 0f);
        if (mat.HasProperty(AlphaClipId)) mat.SetFloat(AlphaClipId, 0f);
        if (mat.HasProperty(CullId)) mat.SetFloat(CullId, 0f);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = renderQueue;
        return mat;
    }

    private static Texture2D RadyalGolgeDokusuUret(int boyut)
    {
        Texture2D tex = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            name = "AyakAltiGolgeYedek",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float yarim = (boyut - 1) * 0.5f;
        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                float dx = (x - yarim) / yarim;
                float dy = (y - yarim) / yarim;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float t = Mathf.Clamp01(1f - r);
                float alfa = t * t * (3f - 2f * t);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D HalkaDokusuUret(int boyut, float yariKalinlik, float merkezYaricap)
    {
        Texture2D tex = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            name = "AyakAltiHalkaYedek",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float yarim = (boyut - 1) * 0.5f;
        float yumusatma = 2.5f / boyut;

        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                float dx = (x - yarim) / yarim;
                float dy = (y - yarim) / yarim;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float uzaklik = Mathf.Abs(r - merkezYaricap);
                float alfa = 1f - Mathf.SmoothStep(yariKalinlik - yumusatma, yariKalinlik + yumusatma, uzaklik);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alfa)));
            }
        }

        tex.Apply(false, true);
        return tex;
    }
}
