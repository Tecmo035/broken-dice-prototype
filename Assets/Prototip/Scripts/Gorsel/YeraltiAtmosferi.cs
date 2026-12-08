using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Yeralti atmosferini yonetir: kamerayi duz siyah arka plana cevirir, skybox'i kaldirir,
/// duz ortam isigi ve hafif mesafe sisini ayarlar, kuresel toon yukseklik solmasi
/// parametrelerini gunceller ve aktif alana ait post-process Volume profilini uygular.
/// </summary>
[ExecuteAlways]
public class YeraltiAtmosferi : MonoBehaviour
{
    private static readonly int YeraltiUstSolmaId = Shader.PropertyToID("_YeraltiUstSolma");
    private static readonly int YeraltiUstRenkId = Shader.PropertyToID("_YeraltiUstRenk");
    private static readonly int YeraltiAltSolmaId = Shader.PropertyToID("_YeraltiAltSolma");
    private static readonly int YeraltiAltRenkId = Shader.PropertyToID("_YeraltiAltRenk");

    [Header("Alan Ayarlari")]
    [SerializeField, Tooltip("Son Siginak (lobi) gorsel ayari.")]
    private AlanGorselAyari siginakAyari;

    [SerializeField, Tooltip("Mahzen diyari gorsel ayari.")]
    private AlanGorselAyari mahzenAyari;

    [SerializeField, Tooltip("Curuk Orman diyari gorsel ayari.")]
    private AlanGorselAyari ormanAyari;

    [SerializeField, Tooltip("Sahne acildiginda uygulanacak varsayilan alan ayari (bossa Siginak).")]
    private AlanGorselAyari baslangicAyari;

    [Header("Sahne Referanslari")]
    [SerializeField, Tooltip("Alan profilinin atanacagi kuresel post-process Volume.")]
    private Volume globalVolume;

    [SerializeField, Tooltip("Duz siyah arka plana ve HDR/post-processing'e ayarlanacak kamera.")]
    private Camera hedefKamera;

    [SerializeField, Tooltip("Siddeti ve rengi alana gore dusurulecek yonlu isik.")]
    private Light yonluIsik;

    private AlanGorselAyari aktifAyar;

    /// <summary>Aktif sahnedeki tek yeralti atmosferi yoneticisi.</summary>
    public static YeraltiAtmosferi Instance { get; private set; }

    /// <summary>Su anda uygulanmis olan alan gorsel ayari.</summary>
    public AlanGorselAyari AktifAyar => aktifAyar;

    private void Awake()
    {
        if (Application.isPlaying)
        {
            Instance = this;
        }
    }

    private void OnEnable()
    {
        if (Instance == null)
        {
            Instance = this;
        }

        ReferanslariTamamla();

        AlanGorselAyari hedef = aktifAyar != null
            ? aktifAyar
            : (baslangicAyari != null ? baslangicAyari : siginakAyari);

        if (hedef != null)
        {
            Uygula(hedef);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Son Siginak (lobi) yeralti atmosferini uygular.</summary>
    public void SiginakUygula()
    {
        if (siginakAyari != null) Uygula(siginakAyari);
    }

    /// <summary>Verilen diyara (RealmData) uygun yeralti atmosferini uygular; null ise Siginak.</summary>
    public void DiyarUygula(RealmData realm)
    {
        if (realm == null)
        {
            SiginakUygula();
            return;
        }

        if (realm.RealmIndex == 0)
        {
            if (mahzenAyari != null) Uygula(mahzenAyari);
            return;
        }

        if (realm.RealmIndex == 1)
        {
            if (ormanAyari != null) Uygula(ormanAyari);
            return;
        }

        AlanAdiylaUygula(realm.RealmName);
    }

    /// <summary>Alan adina gore (Mahzen, Orman, Siginak) ilgili gorsel ayarini uygular.</summary>
    public void AlanAdiylaUygula(string alanAdi)
    {
        if (string.IsNullOrEmpty(alanAdi))
        {
            SiginakUygula();
            return;
        }

        if (alanAdi.IndexOf("Orman", StringComparison.OrdinalIgnoreCase) >= 0 && ormanAyari != null)
        {
            Uygula(ormanAyari);
        }
        else if (alanAdi.IndexOf("Mahzen", StringComparison.OrdinalIgnoreCase) >= 0 && mahzenAyari != null)
        {
            Uygula(mahzenAyari);
        }
        else if (siginakAyari != null)
        {
            Uygula(siginakAyari);
        }
    }

    /// <summary>Verilen AlanGorselAyari varligini kamera, ortam, sis, shader ve Volume'a uygular.</summary>
    public void Uygula(AlanGorselAyari ayar)
    {
        if (ayar == null) return;

        aktifAyar = ayar;
        ReferanslariTamamla();

        // 1) Kamera: duz siyah arka plan, HDR ve post-processing acik.
        if (hedefKamera != null)
        {
            hedefKamera.clearFlags = CameraClearFlags.SolidColor;
            hedefKamera.backgroundColor = Color.black;
            hedefKamera.allowHDR = true;

            if (hedefKamera.TryGetComponent(out UniversalAdditionalCameraData urpVeri))
            {
                urpVeri.renderPostProcessing = true;
            }
        }

        // 2) Yeralti ortam isigi ve sis: skybox yok, ortam modu Flat.
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ayar.OrtamIsigiRengi;
        RenderSettings.fog = ayar.SisAcik;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = ayar.SisRengi;
        RenderSettings.fogDensity = ayar.SisYogunlugu;

        // 3) Kuresel toon shader yeralti ust/alt yukseklik solmasi.
        Shader.SetGlobalVector(YeraltiUstSolmaId, new Vector4(ayar.UstSolmaBaslangic, ayar.UstSolmaBitis, 0f, 0f));
        Shader.SetGlobalColor(YeraltiUstRenkId, ayar.UstSolmaRengi);
        Shader.SetGlobalVector(YeraltiAltSolmaId, new Vector4(ayar.AltSolmaBaslangic, ayar.AltSolmaBitis, 0f, 0f));
        Shader.SetGlobalColor(YeraltiAltRenkId, ayar.AltSolmaRengi);

        // 4) Post-process Volume profili.
        if (globalVolume != null && ayar.VolumeProfili != null)
        {
            globalVolume.isGlobal = true;
            globalVolume.sharedProfile = ayar.VolumeProfili;
        }

        // 5) Yonlu isik: cok dusuk ve alana uygun tonda veya tamamen kapali.
        if (yonluIsik != null)
        {
            yonluIsik.enabled = ayar.YonluIsikAcik;
            yonluIsik.intensity = ayar.YonluIsikSiddeti;
            yonluIsik.color = ayar.YonluIsikRengi;
        }
    }

    /// <summary>Eksik sahne referanslarini tek seferlik (Update disinda) tamamlar.</summary>
    private void ReferanslariTamamla()
    {
        if (hedefKamera == null)
        {
            hedefKamera = Camera.main;
        }

        if (globalVolume == null)
        {
            Volume[] volumelar = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            for (int i = 0; i < volumelar.Length; i++)
            {
                if (volumelar[i] != null && volumelar[i].isGlobal)
                {
                    globalVolume = volumelar[i];
                    break;
                }
            }
        }

        if (yonluIsik == null)
        {
            Light[] isiklar = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < isiklar.Length; i++)
            {
                if (isiklar[i] != null && isiklar[i].type == LightType.Directional)
                {
                    yonluIsik = isiklar[i];
                    break;
                }
            }
        }
    }
}
