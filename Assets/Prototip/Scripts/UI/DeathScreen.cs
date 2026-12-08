using System;
using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Elçi öldüğünde zamanı yumuşakça yavaşlatıp ekranı koyu kızıl vinyetle karartan,
/// ne kaybedildiğini / ne kaldığını ("Kırıntıların seninle kalır") ve koşu özetini gösteren,
/// onay verildiğinde lobiye dönüş geri çağrısını tetikleyen tam ekran ölüm ekranı.
/// </summary>
public class DeathScreen : MonoBehaviour
{
    /// <summary>Sahnedeki tek ölüm ekranı örneği. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static DeathScreen Instance { get; private set; }

    [Header("Referanslar")]
    [SerializeField, Tooltip("Koşu özeti için zindan yöneticisi (boşsa sahnede bulunur).")]
    private DungeonManager dungeon;
    [SerializeField, Tooltip("Kaybedilen Lütuf sayısı için koşu durumu (boşsa sahnede bulunur).")]
    private RunState runState;
    [SerializeField, Tooltip("Korunan Kırıntı ve zar yüzü için kalıcı ilerleme (boşsa sahnede bulunur).")]
    private PlayerProgress progress;

    [Header("Sıralama")]
    [SerializeField, Tooltip("Ölüm ekranı Canvas sıralama önceliği.")]
    private int canvasSortOrder = 500;

    [Header("Süreler (saniye)")]
    [SerializeField, Tooltip("Ekranın tamamen kararma süresi.")]
    private float fadeInDuration = 0.65f;

    [SerializeField, Tooltip("Ölüm anında zaman yavaşlaması rampasının süresi (gerçek saniye).")]
    private float slowMoRampDuration = 0.55f;

    [SerializeField, Range(0.02f, 0.5f), Tooltip("Zaman yavaşlamasının ineceği en düşük timeScale değeri.")]
    private float slowMoMinScale = 0.08f;

    [SerializeField, Tooltip("Özet kartının görünür olma süresi.")]
    private float textFadeDuration = 0.15f;

    [SerializeField, Tooltip("Yanlışlıkla atlamayı önlemek için girdi açılmadan önceki kısa bekleme süresi.")]
    private float holdDuration = 0.45f;

    [SerializeField, Tooltip("Geri çağrı sonrası ekranın yeniden açılma süresi.")]
    private float fadeOutDuration = 0.8f;

    [Header("Karartma Vinyeti")]
    [SerializeField, Tooltip("Ölüm anında kenarlardan kapanan koyu kızıl-siyah vinyet rengi.")]
    private Color vignetteColor = new Color(0.18f, 0.02f, 0.03f, 0.94f);

    [SerializeField, Range(0f, 1f), Tooltip("Vinyet katmanının tepe saydamlığı.")]
    private float vignettePeakAlpha = 0.96f;

    [Header("Metin")]
    [SerializeField, Tooltip("Ölüm kartının ana başlığı.")]
    private string titleText = "ZARLARIN KIRILDI";

    [SerializeField, Tooltip("Ana başlığın altındaki tek cümlelik açıklama.")]
    private string subtitleText = "Kader seni Son Sığınak'a geri çekiyor; Kırıntıların seninle kalır.";

    [SerializeField, Tooltip("Ana başlığın yazı boyutu.")]
    private float titleFontSize = 48f;

    [SerializeField, Tooltip("Açıklama satırının yazı boyutu.")]
    private float subtitleFontSize = 24f;

    private Canvas canvas;
    private CanvasGroup screenGroup;
    private CanvasGroup backdropGroup;
    private CanvasGroup vignetteGroup;
    private CanvasGroup cardGroup;
    private RectTransform cardRect;

    private TextMeshProUGUI kaybedilenYazi;
    private TextMeshProUGUI kalanYazi;
    private TextMeshProUGUI ozetYazi;
    private Button siginagaDonDugmesi;

    private Texture2D vignetteTex;
    private Sprite vignetteSprite;
    private bool timeScaleModified;
    private bool devamIstendi;

    private readonly StringBuilder sb = new StringBuilder(256);

    /// <summary>Ölüm geçişi şu anda oynatılıyorsa true döner.</summary>
    public bool IsPlaying { get; private set; }

    private void Awake()
    {
        Instance = this;
        ReferanslariCoz();
        BuildUi();
    }

    private void Start()
    {
        ReferanslariCoz();
    }

    private void OnDisable()
    {
        RestoreTimeScale();
    }

    private void OnDestroy()
    {
        RestoreTimeScale();
        if (Instance == this) Instance = null;
        if (canvas != null) Destroy(canvas.gameObject);
        if (vignetteSprite != null) Destroy(vignetteSprite);
        if (vignetteTex != null) Destroy(vignetteTex);
    }

    /// <summary>
    /// Ölüm ekranı geçişini oynatır: önce zamanı yumuşakça yavaşlatıp kenarlardan koyu
    /// vinyetle ekranı karartır, kaybedilen/kalan ve koşu özeti kartını açar, oyuncu devam
    /// ettiğinde timeScale'i geri yükleyip <paramref name="onBlackout"/> geri çağrısını
    /// çalıştırır, ardından ekranı yumuşakça açar.
    /// </summary>
    public IEnumerator Play(Action onBlackout)
    {
        if (IsPlaying) yield break;
        ReferanslariCoz();
        if (screenGroup == null || cardGroup == null) BuildUi();

        IsPlaying = true;
        devamIstendi = false;

        try
        {
            // Koşu sıfırlanmadan hemen önce özet verilerini doldur.
            OzetMetinleriniDoldur();

            screenGroup.alpha = 1f;
            screenGroup.blocksRaycasts = true;
            screenGroup.interactable = true;
            if (backdropGroup != null) backdropGroup.alpha = 0f;
            if (vignetteGroup != null) vignetteGroup.alpha = 0f;

            cardGroup.alpha = 0f;
            cardGroup.interactable = false;
            cardGroup.blocksRaycasts = false;
            cardRect.gameObject.SetActive(false);

            // 1) Zaman yavaşlaması rampası + kenardan kapanan koyu vinyet + tam kararma.
            yield return SlowMoAndDarken();

            // 2) Ölüm özeti kartı 0.15 sn alfa + hafif ölçek animasyonuyla açılır.
            float acilisSure = textFadeDuration > 0.01f ? textFadeDuration : UiKit.PanelGecisSuresi;
            UiKit.Ac(cardGroup, cardRect, acilisSure, true);
            UiKit.Sec(siginagaDonDugmesi);

            // Yanlışlıkla ilk karede atlamayı önlemek için kısa bekleme.
            yield return WaitUnscaled(Mathf.Max(acilisSure, Mathf.Min(0.6f, holdDuration)));
            devamIstendi = false;

            // 3) Oyuncu Sığınak'a Dön düğmesine veya onay/geri tuşuna basana kadar bekle.
            while (!devamIstendi)
            {
                UiKit.SecimiCanliTut(siginagaDonDugmesi);

                if (OnayVeyaGeriBasildiMi())
                {
                    devamIstendi = true;
                    break;
                }

                yield return null;
            }

            // 4) Kart kapanış animasyonu.
            UiKit.Kapat(cardGroup, cardRect, UiKit.PanelGecisSuresi, true);
            yield return WaitUnscaled(UiKit.PanelGecisSuresi);

            // 5) Tam karanlık anında timeScale'i mutlaka geri yükle, sonra Sığınak geçişini yap.
            RestoreTimeScale();
            onBlackout?.Invoke();

            // 6) Ekran yumuşakça yeniden açılır.
            screenGroup.interactable = false;
            yield return Fade(screenGroup, 1f, 0f, fadeOutDuration);
        }
        finally
        {
            RestoreTimeScale();

            if (screenGroup != null)
            {
                screenGroup.alpha = 0f;
                screenGroup.blocksRaycasts = false;
                screenGroup.interactable = false;
            }

            if (backdropGroup != null) backdropGroup.alpha = 0f;
            if (vignetteGroup != null) vignetteGroup.alpha = 0f;

            if (cardGroup != null)
            {
                cardGroup.alpha = 0f;
                cardGroup.interactable = false;
                cardGroup.blocksRaycasts = false;
            }

            if (cardRect != null)
            {
                cardRect.localScale = Vector3.one;
                cardRect.gameObject.SetActive(false);
            }

            devamIstendi = false;
            IsPlaying = false;
        }
    }

    private void ReferanslariCoz()
    {
        if (dungeon == null) dungeon = FindFirstObjectByType<DungeonManager>();
        if (runState == null) runState = RunState.Instance != null ? RunState.Instance : FindFirstObjectByType<RunState>();
        if (progress == null) progress = PlayerProgress.Instance != null ? PlayerProgress.Instance : FindFirstObjectByType<PlayerProgress>();
    }

    private void OzetMetinleriniDoldur()
    {
        int lutufSayisi = runState != null ? runState.BuffCount : 0;
        int toplamKirinti = progress != null ? progress.Shards : 0;
        int zarYuz = progress != null ? progress.FaceCount : 4;
        int kosuKirinti = dungeon != null ? dungeon.RunShardsEarned : 0;

        string zindanAdi = dungeon != null && dungeon.CurrentDungeon != null
            ? dungeon.CurrentDungeon.DisplayName
            : "Zindan";
        int odaNo = dungeon != null ? dungeon.CurrentRoomNumber : 0;
        int toplamOda = dungeon != null ? dungeon.TotalRooms : 0;
        bool bossOda = dungeon != null && dungeon.InBossRoom;

        // Kaybedilenler kutusu
        if (kaybedilenYazi != null)
        {
            sb.Length = 0;
            sb.Append("• Bu koşudaki Lütuflar sıfırlandı (").Append(lutufSayisi).Append(" Lütuf)\n");
            sb.Append("• Zindan oda ilerlemesi yarım kaldı");
            kaybedilenYazi.text = sb.ToString();
        }

        // Seninle kalanlar kutusu
        if (kalanYazi != null)
        {
            sb.Length = 0;
            sb.Append("• Kırıntıların seninle kalır (Toplam: ").Append(toplamKirinti).Append(" Kırıntı)\n");
            sb.Append("• Statlar, zar yüzü (d").Append(zarYuz).Append(") ve eşyalar korunur");
            kalanYazi.text = sb.ToString();
        }

        // Koşu özeti satırı
        if (ozetYazi != null)
        {
            sb.Length = 0;
            sb.Append("Zindan: ").Append(zindanAdi);
            if (toplamOda > 0)
            {
                sb.Append("   ·   Ulaşılan Oda: ").Append(odaNo).Append('/').Append(toplamOda);
                if (bossOda) sb.Append(" (BOSS)");
            }
            sb.Append("\nBu Koşuda Kazanılan: +").Append(kosuKirinti).Append(" Kırıntı");
            sb.Append("   ·   Alınan Lütuf: ").Append(lutufSayisi);
            ozetYazi.text = sb.ToString();
        }
    }

    private void SiginagaDonTiklandi()
    {
        devamIstendi = true;
    }

    private static bool OnayVeyaGeriBasildiMi()
    {
        if (UiKit.GeriTusuBasildiMi()) return true;

        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame
                           || kb.numpadEnterKey.wasPressedThisFrame
                           || kb.spaceKey.wasPressedThisFrame))
        {
            return true;
        }

        Gamepad gp = Gamepad.current;
        if (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame))
        {
            return true;
        }

        return false;
    }

    private IEnumerator SlowMoAndDarken()
    {
        float baslangicOlcek = GamePause.UnpausedTimeScale;
        float hedefOlcek = Mathf.Clamp(slowMoMinScale, 0.02f, baslangicOlcek);
        float rampaSuresi = Mathf.Max(0.1f, slowMoRampDuration);
        float kararmaSuresi = Mathf.Max(rampaSuresi, fadeInDuration + 0.25f);

        timeScaleModified = true;
        float elapsed = 0f;

        while (elapsed < kararmaSuresi)
        {
            elapsed += Time.unscaledDeltaTime;

            // Zaman ölçeği yumuşakça yavaşlar (kırılan zar parçaları ağır çekimde okunur).
            if (!GamePause.Paused)
            {
                float rampaT = Mathf.Clamp01(elapsed / rampaSuresi);
                float rampaEase = 1f - Mathf.Pow(1f - rampaT, 3f);
                Time.timeScale = Mathf.Lerp(baslangicOlcek, hedefOlcek, rampaEase);
            }

            // Vinyet hızlıca kenarlardan kapanır; siyah perde ardından tam karanlığa indirir.
            float vinyetT = Mathf.Clamp01(elapsed / (kararmaSuresi * 0.55f));
            if (vignetteGroup != null)
            {
                vignetteGroup.alpha = Mathf.Lerp(0f, vignettePeakAlpha, vinyetT * (2f - vinyetT));
            }

            float perdeT = Mathf.Clamp01(elapsed / kararmaSuresi);
            if (backdropGroup != null)
            {
                backdropGroup.alpha = perdeT * perdeT;
            }

            yield return null;
        }

        if (vignetteGroup != null) vignetteGroup.alpha = vignettePeakAlpha;
        if (backdropGroup != null) backdropGroup.alpha = 1f;
    }

    private void RestoreTimeScale()
    {
        if (!timeScaleModified) return;
        timeScaleModified = false;

        if (!GamePause.Paused)
        {
            Time.timeScale = GamePause.UnpausedTimeScale;
        }
    }

    private void BuildUi()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("DeathScreenCanvas", canvasSortOrder);

        RectTransform rootRect = UiKit.Rect(canvas.transform, "DeathScreenRoot");
        screenGroup = UiKit.Fader(rootRect.gameObject);
        screenGroup.alpha = 0f;
        screenGroup.blocksRaycasts = false;
        screenGroup.interactable = false;

        // 1) Koyu tam ekran karartma perdesi.
        Image backdrop = UiKit.Panel(rootRect, "Backdrop", Color.black);
        backdrop.raycastTarget = true;
        backdropGroup = UiKit.Fader(backdrop.gameObject);
        backdropGroup.alpha = 0f;
        backdropGroup.blocksRaycasts = true;
        backdropGroup.interactable = false;

        // 2) Kenarlardan kapanan koyu kızıl-siyah vinyet katmanı.
        EnsureVignetteSprite();
        Image vignette = UiKit.Panel(rootRect, "OlumVinyet", vignetteColor);
        vignette.raycastTarget = false;
        vignette.sprite = vignetteSprite;
        vignette.type = Image.Type.Simple;
        vignetteGroup = UiKit.Fader(vignette.gameObject);
        vignetteGroup.alpha = 0f;
        vignetteGroup.blocksRaycasts = false;
        vignetteGroup.interactable = false;

        // 3) Ortalanmış ölüm özeti kartı (1060 x 680).
        Image cerceve = UiKit.Panel(rootRect, "OlumKarti", UiKit.PanelBorder);
        cardRect = cerceve.rectTransform;
        UiKit.Anchor(cardRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-530f, -340f), new Vector2(530f, 340f));

        cardGroup = UiKit.Fader(cerceve.gameObject);
        cardGroup.alpha = 0f;
        cardGroup.interactable = false;
        cardGroup.blocksRaycasts = false;

        Image ic = UiKit.Panel(cerceve.transform, "Icerik", UiKit.PanelBg);
        UiKit.Anchor(ic.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        // Ortak başlık + tek cümle açıklama
        UiKit.EkranBasligi(
            ic.transform,
            titleText,
            subtitleText,
            TextAlignmentOptions.Center,
            Mathf.Max(40f, titleFontSize),
            Mathf.Max(UiKit.GovdeYaziBoyutu, subtitleFontSize));

        // Sol kutu: Ne kaybedildi?
        kaybedilenYazi = BilgiKutusuKur(
            ic.transform,
            "Kaybedilenler",
            "KAYBEDİLENLER",
            UiKit.HurtRed,
            new Vector2(0f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(32f, -346f),
            new Vector2(-12f, -152f));

        // Sağ kutu: Ne kaldı? ("Kırıntıların seninle kalır")
        kalanYazi = BilgiKutusuKur(
            ic.transform,
            "Kalanlar",
            "SENİNLE KALANLAR",
            UiKit.Gold,
            new Vector2(0.5f, 1f),
            new Vector2(1f, 1f),
            new Vector2(12f, -346f),
            new Vector2(-32f, -152f));

        // Alt kutu: Koşu özeti
        ozetYazi = BilgiKutusuKur(
            ic.transform,
            "KosuOzeti",
            "KOŞU ÖZETİ",
            UiKit.Text,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(32f, -508f),
            new Vector2(-32f, -366f));

        // Sığınak'a Dön düğmesi
        siginagaDonDugmesi = UiKit.Button(ic.transform, "SiginagaDon", "SIĞINAĞA DÖN", 28f, SiginagaDonTiklandi);
        UiKit.Anchor((RectTransform)siginagaDonDugmesi.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-220f, 70f), new Vector2(220f, 134f));
        TextMeshProUGUI dugmeEtiketi = siginagaDonDugmesi.GetComponentInChildren<TextMeshProUGUI>();
        if (dugmeEtiketi != null) dugmeEtiketi.fontStyle = FontStyles.Bold;

        // Alt tuş ipucu çubuğu
        UiKit.TusIpucuSatiri(
            ic.transform,
            "Enter / Boşluk / Esc: Sığınak'a Dön",
            "A / B / Start: Sığınak'a Dön",
            UiKit.GovdeYaziBoyutu);

        cerceve.gameObject.SetActive(false);
    }

    private static TextMeshProUGUI BilgiKutusuKur(
        Transform parent,
        string ad,
        string baslik,
        Color baslikRengi,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 offsetMin,
        Vector2 offsetMax)
    {
        Image cerceve = UiKit.Panel(parent, ad, UiKit.PanelBorder);
        cerceve.raycastTarget = false;
        UiKit.Anchor(cerceve.rectTransform, anchorMin, anchorMax, offsetMin, offsetMax);

        Image dolgu = UiKit.Panel(cerceve.transform, "Dolgu", UiKit.Bg);
        dolgu.raycastTarget = false;
        UiKit.Anchor(dolgu.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        TextMeshProUGUI baslikYazi = UiKit.Label(dolgu.transform, "Baslik", baslik,
            UiKit.GovdeYaziBoyutu, baslikRengi, TextAlignmentOptions.MidlineLeft);
        baslikYazi.fontStyle = FontStyles.Bold;
        baslikYazi.characterSpacing = 3f;
        baslikYazi.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(baslikYazi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(20f, -44f), new Vector2(-20f, -10f));

        Image cizgi = UiKit.Panel(dolgu.transform, "Cizgi", UiKit.PanelBorder);
        cizgi.raycastTarget = false;
        UiKit.Anchor(cizgi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(20f, -50f), new Vector2(-20f, -48f));

        TextMeshProUGUI govde = UiKit.Label(dolgu.transform, "Govde", string.Empty,
            UiKit.GovdeYaziBoyutu, UiKit.Text, TextAlignmentOptions.TopLeft);
        govde.lineSpacing = 8f;
        UiKit.Anchor(govde.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(20f, 14f), new Vector2(-20f, -58f));

        return govde;
    }

    /// <summary>Merkezi şeffaf, kenarları yoğun koyulaşan dairesel ölüm vinyeti üretir.</summary>
    private void EnsureVignetteSprite()
    {
        if (vignetteSprite != null) return;

        const int boyut = 128;
        vignetteTex = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            name = "T_DeathScreen_Vinyet",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float yarim = (boyut - 1) * 0.5f;
        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                float u = (x - yarim) / yarim;
                float v = (y - yarim) / yarim;
                float r = Mathf.Sqrt(u * u + v * v);
                float t = Mathf.Clamp01((r - 0.30f) / 0.85f);
                float alfa = t * t * (3f - 2f * t);
                vignetteTex.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        vignetteTex.Apply(false, true);
        vignetteSprite = Sprite.Create(
            vignetteTex,
            new Rect(0f, 0f, boyut, boyut),
            new Vector2(0.5f, 0.5f),
            100f);
    }

    private static IEnumerator Fade(CanvasGroup group, float from, float to, float duration)
    {
        if (group == null) yield break;

        if (duration <= 0f)
        {
            group.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        group.alpha = from;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            group.alpha = Mathf.Lerp(from, to, t);
            yield return null;
        }

        group.alpha = to;
    }

    private static IEnumerator WaitUnscaled(float duration)
    {
        if (duration <= 0f) yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }
}
