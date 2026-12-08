using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Hasar alan canlıları kısa süre (varsayılan 0.08 sn) beyaza parlatıp orijinal
/// görünümüne geri döndüren yeniden kullanılabilir bileşen.
/// Tüm Renderer bileşenlerini Awake'te önbelleğe alır, MaterialPropertyBlock kullanır
/// ve hitstop sırasında da aksın diye ölçeklenmemiş (unscaled) zamanla çalışır.
/// </summary>
public class VurulmaParlamasi : MonoBehaviour
{
    private struct RendererKaydi
    {
        public Renderer Renderer;

        public bool BaseColorVar;
        public Color OrijinalBaseColor;

        public bool LegacyColorVar;
        public Color OrijinalLegacyColor;

        public bool EmissionColorVar;
        public Color OrijinalEmissionColor;

        public bool RimColorVar;
        public Color OrijinalRimColor;

        public bool RimStrengthVar;
        public float OrijinalRimStrength;

        public bool RimPowerVar;
        public float OrijinalRimPower;

        public bool RimThresholdVar;
        public float OrijinalRimThreshold;

        public bool ShadowColorVar;
        public Color OrijinalShadowColor;

        public bool MaxDiffuseVar;
        public float OrijinalMaxDiffuse;

        public bool FresnelColorVar;
        public Color OrijinalFresnelColor;

        public bool FresnelStrengthVar;
        public float OrijinalFresnelStrength;

        public bool FresnelPowerVar;
        public float OrijinalFresnelPower;
    }

    [Header("Parlama Ayarları")]
    [SerializeField, Min(0.01f), Tooltip("Beyaz parlamanın gerçek zamanlı süresi (saniye).")]
    private float parlamaSuresi = 0.08f;
    [SerializeField, Tooltip("Vurulma anındaki parlama rengi.")]
    private Color parlamaRengi = Color.white;
    [SerializeField, Min(1f), Tooltip("Parlama şiddeti (HDR; toon/lit yüzeylerde net beyaz vurgu için).")]
    private float parlamaSiddeti = 1.65f;

    [Header("Renderer Önbelleği")]
    [SerializeField, Tooltip("Boş bırakılırsa Awake'te 'Model' veya tüm alt mesh renderer'lar otomatik önbelleğe alınır.")]
    private Renderer[] ozelRendererlar;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
    private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
    private static readonly int RimThresholdId = Shader.PropertyToID("_RimThreshold");
    private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
    private static readonly int MaxDiffuseBrightnessId = Shader.PropertyToID("_MaxDiffuseBrightness");
    private static readonly int FresnelColorId = Shader.PropertyToID("_FresnelColor");
    private static readonly int FresnelStrengthId = Shader.PropertyToID("_FresnelStrength");
    private static readonly int FresnelPowerId = Shader.PropertyToID("_FresnelPower");

    private RendererKaydi[] kayitlar;
    private MaterialPropertyBlock blok;
    private bool parliyor;
    private float kalanSure;

    /// <summary>Vurulma parlaması şu anda aktif mi?</summary>
    public bool Parliyor => parliyor;

    /// <summary>Parlama süresi dolup orijinal malzeme değerleri geri yüklendiğinde tetiklenir.</summary>
    public event Action OnParlamaBitti;

    private void Awake()
    {
        blok = new MaterialPropertyBlock();
        RendererlariOnbellekle();
    }

    private void OnDisable()
    {
        if (parliyor) ParlamayiBitir();
    }

    private void Update()
    {
        if (!parliyor || GamePause.Paused) return;

        // Hitstop (Time.timeScale < 1) sırasında da akması için unscaledDeltaTime kullanılır.
        kalanSure -= Time.unscaledDeltaTime;
        if (kalanSure <= 0f)
        {
            ParlamayiBitir();
        }
    }

    /// <summary>Varsayılan süre (0.08 sn) boyunca tüm önbellekli renderer'ları beyaza parlatır.</summary>
    public void Parlat()
    {
        Parlat(parlamaSuresi);
    }

    /// <summary>Verilen süre boyunca tüm önbellekli renderer'ları beyaza parlatır.</summary>
    public void Parlat(float sure)
    {
        if (kayitlar == null || kayitlar.Length == 0) return;

        kalanSure = Mathf.Max(0.01f, sure);
        if (!parliyor)
        {
            parliyor = true;
            ParlamaUygula();
        }
    }

    /// <summary>Çalışma zamanında model değişirse renderer önbelleğini yeniden kurar.</summary>
    public void RendererlariYenile()
    {
        if (parliyor) ParlamayiBitir();
        RendererlariOnbellekle();
    }

    private void RendererlariOnbellekle()
    {
        Renderer[] kaynak = GecerliOzelRendererVarMi()
            ? ozelRendererlar
            : ModelRendererlariniTopla();

        int adet = 0;
        for (int i = 0; i < kaynak.Length; i++)
        {
            if (ModelRendereriMi(kaynak[i])) adet++;
        }

        kayitlar = new RendererKaydi[adet];
        int indeks = 0;

        for (int i = 0; i < kaynak.Length; i++)
        {
            Renderer r = kaynak[i];
            if (!ModelRendereriMi(r)) continue;

            Material mat = r.sharedMaterial;
            RendererKaydi k = new RendererKaydi { Renderer = r };

            if (mat != null)
            {
                if (mat.HasProperty(BaseColorId))
                {
                    k.BaseColorVar = true;
                    k.OrijinalBaseColor = mat.GetColor(BaseColorId);
                }

                if (mat.HasProperty(LegacyColorId))
                {
                    k.LegacyColorVar = true;
                    k.OrijinalLegacyColor = mat.GetColor(LegacyColorId);
                }

                if (mat.HasProperty(EmissionColorId))
                {
                    k.EmissionColorVar = true;
                    k.OrijinalEmissionColor = mat.GetColor(EmissionColorId);
                }

                if (mat.HasProperty(RimColorId))
                {
                    k.RimColorVar = true;
                    k.OrijinalRimColor = mat.GetColor(RimColorId);
                }

                if (mat.HasProperty(RimStrengthId))
                {
                    k.RimStrengthVar = true;
                    k.OrijinalRimStrength = mat.GetFloat(RimStrengthId);
                }

                if (mat.HasProperty(RimPowerId))
                {
                    k.RimPowerVar = true;
                    k.OrijinalRimPower = mat.GetFloat(RimPowerId);
                }

                if (mat.HasProperty(RimThresholdId))
                {
                    k.RimThresholdVar = true;
                    k.OrijinalRimThreshold = mat.GetFloat(RimThresholdId);
                }

                if (mat.HasProperty(ShadowColorId))
                {
                    k.ShadowColorVar = true;
                    k.OrijinalShadowColor = mat.GetColor(ShadowColorId);
                }

                if (mat.HasProperty(MaxDiffuseBrightnessId))
                {
                    k.MaxDiffuseVar = true;
                    k.OrijinalMaxDiffuse = mat.GetFloat(MaxDiffuseBrightnessId);
                }

                if (mat.HasProperty(FresnelColorId))
                {
                    k.FresnelColorVar = true;
                    k.OrijinalFresnelColor = mat.GetColor(FresnelColorId);
                }

                if (mat.HasProperty(FresnelStrengthId))
                {
                    k.FresnelStrengthVar = true;
                    k.OrijinalFresnelStrength = mat.GetFloat(FresnelStrengthId);
                }

                if (mat.HasProperty(FresnelPowerId))
                {
                    k.FresnelPowerVar = true;
                    k.OrijinalFresnelPower = mat.GetFloat(FresnelPowerId);
                }
            }

            kayitlar[indeks++] = k;
        }
    }

    private bool GecerliOzelRendererVarMi()
    {
        if (ozelRendererlar == null || ozelRendererlar.Length == 0) return false;
        for (int i = 0; i < ozelRendererlar.Length; i++)
        {
            if (ozelRendererlar[i] != null) return true;
        }
        return false;
    }

    private Renderer[] ModelRendererlariniTopla()
    {
        Transform model = transform.Find("Model");
        return model != null
            ? model.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);
    }

    private static bool ModelRendereriMi(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null
            || r.GetComponentInParent<EnemyHealthBar>() != null
            || r.GetComponentInParent<AyakAltiGostergesi>() != null)
        {
            return false;
        }
        return true;
    }

    private void ParlamaUygula()
    {
        if (kayitlar == null || kayitlar.Length == 0) return;
        if (blok == null) blok = new MaterialPropertyBlock();

        float siddet = Mathf.Max(1f, parlamaSiddeti);
        Color hdrBeyaz = new Color(
            parlamaRengi.r * siddet,
            parlamaRengi.g * siddet,
            parlamaRengi.b * siddet,
            1f);

        for (int i = 0; i < kayitlar.Length; i++)
        {
            RendererKaydi k = kayitlar[i];
            if (k.Renderer == null) continue;

            // Mevcut bloğu oku ki animasyon köprüsünün _EmissionStrength değeri bozulmasın.
            k.Renderer.GetPropertyBlock(blok);

            if (k.BaseColorVar) blok.SetColor(BaseColorId, hdrBeyaz);
            if (k.LegacyColorVar) blok.SetColor(LegacyColorId, parlamaRengi);
            if (k.EmissionColorVar) blok.SetColor(EmissionColorId, hdrBeyaz);

            // BrokenDice/Toon'da gölge ve koyu palet hücreleri de tam beyaz parlasın diye
            // kenar ışığı eşiği sıfırlanır ve yayınık üst sınır parlama şiddetine çıkarılır.
            if (k.ShadowColorVar) blok.SetColor(ShadowColorId, parlamaRengi);
            if (k.RimColorVar) blok.SetColor(RimColorId, parlamaRengi);
            if (k.RimStrengthVar) blok.SetFloat(RimStrengthId, 2.0f);
            if (k.RimPowerVar) blok.SetFloat(RimPowerId, 0.05f);
            if (k.RimThresholdVar) blok.SetFloat(RimThresholdId, 0f);
            if (k.MaxDiffuseVar) blok.SetFloat(MaxDiffuseBrightnessId, siddet);

            // BrokenDice/ToonRuh fresnel parlaması
            if (k.FresnelColorVar) blok.SetColor(FresnelColorId, parlamaRengi);
            if (k.FresnelStrengthVar) blok.SetFloat(FresnelStrengthId, 2.5f);
            if (k.FresnelPowerVar) blok.SetFloat(FresnelPowerId, 0.1f);

            k.Renderer.SetPropertyBlock(blok);
        }
    }

    private void ParlamayiBitir()
    {
        parliyor = false;
        kalanSure = 0f;

        if (kayitlar != null && kayitlar.Length > 0)
        {
            if (blok == null) blok = new MaterialPropertyBlock();

            for (int i = 0; i < kayitlar.Length; i++)
            {
                RendererKaydi k = kayitlar[i];
                if (k.Renderer == null) continue;

                k.Renderer.GetPropertyBlock(blok);

                if (k.BaseColorVar) blok.SetColor(BaseColorId, k.OrijinalBaseColor);
                if (k.LegacyColorVar) blok.SetColor(LegacyColorId, k.OrijinalLegacyColor);
                if (k.EmissionColorVar) blok.SetColor(EmissionColorId, k.OrijinalEmissionColor);
                if (k.ShadowColorVar) blok.SetColor(ShadowColorId, k.OrijinalShadowColor);
                if (k.RimColorVar) blok.SetColor(RimColorId, k.OrijinalRimColor);
                if (k.RimStrengthVar) blok.SetFloat(RimStrengthId, k.OrijinalRimStrength);
                if (k.RimPowerVar) blok.SetFloat(RimPowerId, k.OrijinalRimPower);
                if (k.RimThresholdVar) blok.SetFloat(RimThresholdId, k.OrijinalRimThreshold);
                if (k.MaxDiffuseVar) blok.SetFloat(MaxDiffuseBrightnessId, k.OrijinalMaxDiffuse);
                if (k.FresnelColorVar) blok.SetColor(FresnelColorId, k.OrijinalFresnelColor);
                if (k.FresnelStrengthVar) blok.SetFloat(FresnelStrengthId, k.OrijinalFresnelStrength);
                if (k.FresnelPowerVar) blok.SetFloat(FresnelPowerId, k.OrijinalFresnelPower);

                k.Renderer.SetPropertyBlock(blok);
            }
        }

        OnParlamaBitti?.Invoke();
    }
}
