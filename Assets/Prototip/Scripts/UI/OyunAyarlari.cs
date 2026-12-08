using UnityEngine;

/// <summary>
/// Oyuncu ayarlarını (ana ses, SFX, müzik, ambiyans, tam ekran, dikey eşitleme, hile menüsü)
/// PlayerPrefs'te saklar ve uygular. Ana menü ve duraklatma menüsü aynı ayarları paylaşır.
/// Oyun açılışında bir kez uygulanır.
/// </summary>
public static class OyunAyarlari
{
    private const string SesAnahtari = "ayar_ana_ses";
    private const string SfxSesAnahtari = "ayar_sfx_ses";
    private const string MuzikSesAnahtari = "ayar_muzik_ses";
    private const string AmbiyansSesAnahtari = "ayar_ambiyans_ses";
    private const string TamEkranAnahtari = "ayar_tam_ekran";
    private const string DikeyEsitlemeAnahtari = "ayar_dikey_esitleme";
    private const string HileMenusuAnahtari = "ayar_hile_menusu";
    private const string KameraOraniAnahtari = "ayar_kamera_yakinlik";

    /// <summary>Kamera oranı alt sınırı (daha yakın): varsayılanın %30 azı.</summary>
    public const float KameraOraniMin = 0.7f;
    /// <summary>Kamera oranı üst sınırı (daha uzak): varsayılanın %30 fazlası.</summary>
    public const float KameraOraniMax = 1.3f;

    /// <summary>
    /// Kamera ortografik boyutunun varsayılana oranı (0.7-1.3, varsayılan 1). Küçük oran = daha yakın.
    /// Değer PlayerPrefs'e kaydedilir; sahnedeki kamera varsa anında uygulanır.
    /// </summary>
    public static float KameraOrani
    {
        get => Mathf.Clamp(PlayerPrefs.GetFloat(KameraOraniAnahtari, 1f), KameraOraniMin, KameraOraniMax);
        set
        {
            PlayerPrefs.SetFloat(KameraOraniAnahtari, Mathf.Clamp(value, KameraOraniMin, KameraOraniMax));
            PlayerPrefs.Save();
            IsometricCamera kamera = Object.FindFirstObjectByType<IsometricCamera>();
            if (kamera != null) kamera.Zoom = AyarliKameraZoom;
        }
    }

    /// <summary>Kayıtlı orana göre ortografik kamera boyutu.</summary>
    public static float AyarliKameraZoom => IsometricCamera.VarsayilanZoom * KameraOrani;

    /// <summary>Ana ses düzeyi (0-1).</summary>
    public static float AnaSes
    {
        get => PlayerPrefs.GetFloat(SesAnahtari, 0.8f);
        set
        {
            float deger = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SesAnahtari, deger);
            AudioListener.volume = deger;
            AudioManager.AyarlariUygulaEgerVarsa();
            PlayerPrefs.Save();
        }
    }

    /// <summary>Ses efektleri (SFX) düzeyi (0-1).</summary>
    public static float SfxSes
    {
        get => PlayerPrefs.GetFloat(SfxSesAnahtari, 0.85f);
        set
        {
            float deger = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SfxSesAnahtari, deger);
            AudioManager.AyarlariUygulaEgerVarsa();
            PlayerPrefs.Save();
        }
    }

    /// <summary>Müzik ses düzeyi (0-1).</summary>
    public static float MuzikSes
    {
        get => PlayerPrefs.GetFloat(MuzikSesAnahtari, 0.7f);
        set
        {
            float deger = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MuzikSesAnahtari, deger);
            AudioManager.AyarlariUygulaEgerVarsa();
            PlayerPrefs.Save();
        }
    }

    /// <summary>Ambiyans ses düzeyi (0-1).</summary>
    public static float AmbiyansSes
    {
        get => PlayerPrefs.GetFloat(AmbiyansSesAnahtari, 0.75f);
        set
        {
            float deger = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(AmbiyansSesAnahtari, deger);
            AudioManager.AyarlariUygulaEgerVarsa();
            PlayerPrefs.Save();
        }
    }

    /// <summary>Tam ekran açık mı?</summary>
    public static bool TamEkran
    {
        get => PlayerPrefs.GetInt(TamEkranAnahtari, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(TamEkranAnahtari, value ? 1 : 0);
            Screen.fullScreenMode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            PlayerPrefs.Save();
        }
    }

    /// <summary>Dikey eşitleme (VSync) açık mı?</summary>
    public static bool DikeyEsitleme
    {
        get => PlayerPrefs.GetInt(DikeyEsitlemeAnahtari, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(DikeyEsitlemeAnahtari, value ? 1 : 0);
            QualitySettings.vSyncCount = value ? 1 : 0;
            PlayerPrefs.Save();
        }
    }

    /// <summary>Oyun içi F1 hile menüsü ve F5-F9 kısayolları açık mı? (Varsayılan açık.)</summary>
    public static bool HileMenusuAcik
    {
        get => PlayerPrefs.GetInt(HileMenusuAnahtari, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(HileMenusuAnahtari, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Kayıtlı bütün ayarları motora uygular.</summary>
    public static void Uygula()
    {
        AudioListener.volume = AnaSes;
        AudioManager.AyarlariUygulaEgerVarsa();
        QualitySettings.vSyncCount = DikeyEsitleme ? 1 : 0;

        // Editörde pencere modunu değiştirmek oyun görünümünü bozmasın
        if (!Application.isEditor)
        {
            Screen.fullScreenMode = TamEkran ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }
    }

    // Oyun hangi sahneden başlarsa başlasın ayarlar ilk sahne yüklenmeden uygulanır
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AcilistaUygula()
    {
        Uygula();
    }
}
