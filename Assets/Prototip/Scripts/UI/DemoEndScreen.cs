using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Demo sonu sekansında ekranın alt bölümünü aşağıdan yukarı karartan gradyan üzerinde
/// kapanış satırlarını sırayla belirginleştiren, ardından demo sonu özet kartını gösterip
/// herhangi bir tuş, fare tıklaması veya oyun kolu düğmesiyle solarak kapanan arayüz ekranı.
/// </summary>
public class DemoEndScreen : MonoBehaviour
{
    /// <summary>Sahnedeki tek demo sonu ekranı örneği. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static DemoEndScreen Instance { get; private set; }

    [Header("Referanslar")]
    [SerializeField, Tooltip("Parça ve Kırıntı özeti için kalıcı ilerleme (boşsa sahnede bulunur).")]
    private PlayerProgress progress;

    [Header("Sıralama ve Arka Plan")]
    [SerializeField, Tooltip("Demo sonu Canvas sıralama önceliği (yüksek tutulur).")]
    private int canvasSortOrder = 600;

    [SerializeField, Range(0.4f, 0.85f), Tooltip("Alt karartma gradyanının ekran yüksekliğine oranı.")]
    private float gradientHeightRatio = 0.64f;

    [SerializeField, Range(0.2f, 0.9f), Tooltip("Gradyanın tam opaklıkta kaldığı alt kesim oranı.")]
    private float gradientSolidRatio = 0.65f;

    [SerializeField, Tooltip("Alt karartma panelinin temel rengi (#0E0F14, ~%90 koyu).")]
    private Color gradientBaseColor = new Color(0.055f, 0.059f, 0.078f, 0.90f);

    [SerializeField, Min(8), Tooltip("Dikey gradyan dokusunun piksel yüksekliği.")]
    private int gradientTextureHeight = 64;

    [Header("Metinler")]
    [SerializeField, Tooltip("İlk kapanış satırı.")]
    private string firstLine = "BİR PARÇA DAHA DÖNDÜ.";

    [SerializeField, Tooltip("İkinci kapanış satırı.")]
    private string secondLine = "SUNAKTA HÂLÂ DÖRT BOŞLUK VAR...";

    [SerializeField, Tooltip("Üçüncü kapanış satırı.")]
    private string thirdLine = "VE KADER, SENİ İZLİYOR.";

    [SerializeField, Tooltip("Demo sonu kartı başlığı.")]
    private string demoEndTag = "DEMO SONU";

    [SerializeField, Tooltip("Demo sonu kartı tek cümlelik açıklaması.")]
    private string continuePrompt = "İlk diyar tamamlandı; Sığınak'a dönüp güçlenmeye devam edebilirsin.";

    [Header("Yazı Tipi ve Renkler")]
    [SerializeField, Tooltip("Ana kapanış satırlarının yazı boyutu.")]
    private float lineFontSize = 40f;

    [SerializeField, Tooltip("Ana kapanış satırlarının harf aralığı.")]
    private float lineCharacterSpacing = 8f;

    [SerializeField, Tooltip("Demo sonu başlığının yazı boyutu.")]
    private float tagFontSize = 40f;

    [SerializeField, Tooltip("Demo sonu başlığının harf aralığı.")]
    private float tagCharacterSpacing = 8f;

    [SerializeField, Tooltip("Devam açıklaması ve ipucunun yazı boyutu.")]
    private float promptFontSize = 24f;

    [SerializeField, Tooltip("Devam ipucunun harf aralığı.")]
    private float promptCharacterSpacing = 2f;

    [SerializeField, Tooltip("Ana satırların kemik beyazı rengi.")]
    private Color boneWhiteColor = new Color(0.92f, 0.90f, 0.85f, 1f);

    [Header("Yerleşim (Dikey Çapalar)")]
    [SerializeField, Range(0f, 1f), Tooltip("1. satırın dikey ekran oranı.")]
    private float firstLineAnchorY = 0.45f;

    [SerializeField, Range(0f, 1f), Tooltip("2. satırın dikey ekran oranı.")]
    private float secondLineAnchorY = 0.39f;

    [SerializeField, Range(0f, 1f), Tooltip("3. satırın dikey ekran oranı.")]
    private float thirdLineAnchorY = 0.33f;

    [SerializeField, Tooltip("Ana satır kutularının dikey yüksekliği (referans piksel).")]
    private float lineBoxHeight = 60f;

    [Header("Zamanlama (saniye, unscaled)")]
    [SerializeField, Tooltip("Alt karartma gradyanının belirme süresi.")]
    private float backdropFadeInDuration = 0.8f;

    [SerializeField, Tooltip("Her bir satırın solarak belirme süresi.")]
    private float lineFadeDuration = 0.65f;

    [SerializeField, Tooltip("Ana satırların belirme başlangıçları arasındaki süre.")]
    private float lineInterval = 1.4f;

    [SerializeField, Tooltip("3. satırdan sonra demo sonu kartı belirmeden önce bekleme süresi.")]
    private float tagDelay = 0.9f;

    [SerializeField, Tooltip("Devam düğmesi etkinleşmeden önce kısa bekleme süresi.")]
    private float promptDelay = 0.6f;

    [SerializeField, Tooltip("Tuşa basıldığında ekranın tamamen kaybolma süresi.")]
    private float fadeOutDuration = 0.7f;

    private Canvas canvas;
    private GameObject rootObject;
    private CanvasGroup rootGroup;
    private CanvasGroup backdropGroup;
    private CanvasGroup[] lineGroups;

    private RectTransform sonKartRect;
    private CanvasGroup sonKartGroup;
    private TextMeshProUGUI ilerlemeOzetiYazisi;
    private Button devamDugmesi;

    private Texture2D gradientTexture;
    private Coroutine playRoutine;
    private bool devamIstendi;

    /// <summary>Demo sonu ekranı şu anda oynatılıyorsa true döner.</summary>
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

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (gradientTexture != null)
        {
            Destroy(gradientTexture);
            gradientTexture = null;
        }
        if (canvas != null) Destroy(canvas.gameObject);
    }

    /// <summary>
    /// Demo sonu ekranını oynatır; satırlar sırayla belirir ve oyuncu düğmeye tıkladığında ya da
    /// klavye/fare/oyun kolu tuşuna bastığında ekran solarak kapanır ve <paramref name="onClosed"/> çağrılır.
    /// </summary>
    public void Play(Action onClosed)
    {
        if (IsPlaying) return;
        ReferanslariCoz();
        if (rootObject == null) BuildUi();
        if (rootObject == null)
        {
            onClosed?.Invoke();
            return;
        }

        if (playRoutine != null)
        {
            StopCoroutine(playRoutine);
            playRoutine = null;
        }

        playRoutine = StartCoroutine(PlayRoutine(onClosed));
    }

    private void ReferanslariCoz()
    {
        if (progress == null) progress = PlayerProgress.Instance != null ? PlayerProgress.Instance : FindFirstObjectByType<PlayerProgress>();
    }

    private IEnumerator PlayRoutine(Action onClosed)
    {
        IsPlaying = true;
        devamIstendi = false;
        bool completedNormally = false;

        try
        {
            IlerlemeOzetiniGuncelle();
            ResetVisualsForStart();
            rootObject.SetActive(true);
            rootGroup.alpha = 1f;
            rootGroup.blocksRaycasts = true;
            rootGroup.interactable = true;

            // 1) Alt yarı karartma gradyanı belirir (üstte sunak görünür kalır).
            yield return Fade(backdropGroup, 0f, 1f, backdropFadeInDuration);

            // 2) Üç ana satır ~1.4 sn arayla sırayla solarak belirir.
            float fadeDuration = Mathf.Max(0.01f, lineFadeDuration);
            float postFadeWait = Mathf.Max(0f, lineInterval - fadeDuration);

            for (int i = 0; i < lineGroups.Length; i++)
            {
                yield return Fade(lineGroups[i], 0f, 1f, fadeDuration);
                if (i < lineGroups.Length - 1)
                {
                    yield return WaitUnscaled(postFadeWait);
                }
            }

            // 3) Demo sonu özet kartı 0.15 sn alfa + hafif ölçekle açılır.
            yield return WaitUnscaled(tagDelay);
            UiKit.Ac(sonKartGroup, sonKartRect, UiKit.PanelGecisSuresi, true);
            UiKit.Sec(devamDugmesi);

            yield return WaitUnscaled(Mathf.Max(UiKit.PanelGecisSuresi, promptDelay));
            devamIstendi = false;

            // Aynı karede önceden basılı kalmış tuşu atla ve girdi bekle.
            yield return null;

            while (!devamIstendi && !WasContinuePressed())
            {
                UiKit.SecimiCanliTut(devamDugmesi);
                yield return null;
            }

            // 4) Özet kartı kapanır ve tüm katman solar.
            UiKit.Kapat(sonKartGroup, sonKartRect, UiKit.PanelGecisSuresi, true);
            rootGroup.interactable = false;
            yield return Fade(rootGroup, rootGroup.alpha, 0f, fadeOutDuration);
            completedNormally = true;
        }
        finally
        {
            HideImmediate();
            devamIstendi = false;
            IsPlaying = false;
            playRoutine = null;
        }

        if (completedNormally)
        {
            onClosed?.Invoke();
        }
    }

    private void IlerlemeOzetiniGuncelle()
    {
        if (ilerlemeOzetiYazisi == null) return;

        int parca = progress != null ? progress.FragmentCount : 0;
        int kirinti = progress != null ? progress.Shards : 0;
        int yuz = progress != null ? progress.FaceCount : 4;

        ilerlemeOzetiYazisi.text = "Toplanan Parça: " + parca + " / " + SaveData.RealmCount
                                   + "   ·   Kader Kırıntısı: " + kirinti
                                   + "   ·   Zar Yüzü: d" + yuz;
    }

    private void BuildUi()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("DemoEndScreenCanvas", canvasSortOrder);

        // Kök panel: üst yarı tamamen şeffaf, sadece tıklamaları yutar.
        Image blocker = UiKit.Panel(canvas.transform, "DemoEndRoot", new Color(0f, 0f, 0f, 0f));
        blocker.raycastTarget = true;

        rootObject = blocker.gameObject;
        rootGroup = UiKit.Fader(rootObject);
        rootGroup.alpha = 0f;
        rootGroup.blocksRaycasts = false;
        rootGroup.interactable = false;

        // Alt yarı aşağıdan yukarı kararan gradyan paneli.
        RectTransform backdropRect = UiKit.Rect(rootObject.transform, "BottomGradient");
        UiKit.Anchor(
            backdropRect,
            new Vector2(0f, 0f),
            new Vector2(1f, Mathf.Clamp(gradientHeightRatio, 0.25f, 0.9f)),
            Vector2.zero,
            Vector2.zero);

        RawImage gradientImage = backdropRect.gameObject.AddComponent<RawImage>();
        gradientTexture = CreateVerticalGradientTexture();
        gradientImage.texture = gradientTexture;
        gradientImage.color = Color.white;
        gradientImage.raycastTarget = false;

        backdropGroup = UiKit.Fader(backdropRect.gameObject);
        backdropGroup.alpha = 0f;
        backdropGroup.blocksRaycasts = false;
        backdropGroup.interactable = false;

        // 3 ana kapanış satırı (ortalanmış, kemik beyazı, >=40px).
        float satBoyut = Mathf.Max(40f, lineFontSize);
        lineGroups = new CanvasGroup[3];
        lineGroups[0] = CreateCenteredLine(rootObject.transform, "Line1", firstLine, satBoyut, lineCharacterSpacing, boneWhiteColor, firstLineAnchorY, lineBoxHeight);
        lineGroups[1] = CreateCenteredLine(rootObject.transform, "Line2", secondLine, satBoyut, lineCharacterSpacing, boneWhiteColor, secondLineAnchorY, lineBoxHeight);
        lineGroups[2] = CreateCenteredLine(rootObject.transform, "Line3", thirdLine, satBoyut, lineCharacterSpacing, boneWhiteColor, thirdLineAnchorY, lineBoxHeight);

        // Alt özet kartı: ortak UiKit başlık + açıklama + ilerleme özeti + düğme + tuş ipucu.
        Image kartCerceve = UiKit.Panel(rootObject.transform, "DemoSonuKarti", UiKit.PanelBorder);
        sonKartRect = kartCerceve.rectTransform;
        UiKit.Anchor(sonKartRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-500f, 24f), new Vector2(500f, 304f));

        sonKartGroup = UiKit.Fader(kartCerceve.gameObject);
        sonKartGroup.alpha = 0f;
        sonKartGroup.interactable = false;
        sonKartGroup.blocksRaycasts = false;

        Image kartIc = UiKit.Panel(kartCerceve.transform, "Icerik", UiKit.PanelBg);
        UiKit.Anchor(kartIc.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(2f, 2f), new Vector2(-2f, -2f));

        RectTransform baslikAlani = UiKit.EkranBasligi(
            kartIc.transform,
            demoEndTag,
            continuePrompt,
            TextAlignmentOptions.Center,
            Mathf.Max(40f, tagFontSize),
            Mathf.Max(UiKit.GovdeYaziBoyutu, promptFontSize));
        Transform baslikNode = baslikAlani.Find("Baslik");
        if (baslikNode != null)
        {
            TextMeshProUGUI baslikTmp = baslikNode.GetComponent<TextMeshProUGUI>();
            if (baslikTmp != null) baslikTmp.characterSpacing = tagCharacterSpacing;
        }

        ilerlemeOzetiYazisi = UiKit.Label(
            kartIc.transform,
            "IlerlemeOzeti",
            string.Empty,
            Mathf.Max(UiKit.GovdeYaziBoyutu, promptFontSize),
            UiKit.Text,
            TextAlignmentOptions.Center);
        ilerlemeOzetiYazisi.characterSpacing = promptCharacterSpacing;
        ilerlemeOzetiYazisi.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(ilerlemeOzetiYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(24f, -158f), new Vector2(-24f, -122f));

        devamDugmesi = UiKit.Button(kartIc.transform, "SiginagaDon", "SIĞINAĞA DÖN", 26f, () => devamIstendi = true);
        UiKit.Anchor((RectTransform)devamDugmesi.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-200f, 58f), new Vector2(200f, 114f));
        TextMeshProUGUI dugmeEtiketi = devamDugmesi.GetComponentInChildren<TextMeshProUGUI>();
        if (dugmeEtiketi != null) dugmeEtiketi.fontStyle = FontStyles.Bold;

        UiKit.TusIpucuSatiri(
            kartIc.transform,
            "Herhangi Bir Tuş / Tıkla: Sığınak'a Dön",
            "A / B / Start: Sığınak'a Dön",
            UiKit.GovdeYaziBoyutu);

        HideImmediate();
    }

    private static CanvasGroup CreateCenteredLine(
        Transform parent,
        string objectName,
        string text,
        float fontSize,
        float characterSpacing,
        Color color,
        float anchorY,
        float height)
    {
        TextMeshProUGUI label = UiKit.Label(
            parent,
            objectName,
            text,
            fontSize,
            color,
            TextAlignmentOptions.Center);
        label.characterSpacing = characterSpacing;
        label.textWrappingMode = TextWrappingModes.Normal;

        float halfHeight = Mathf.Max(10f, height) * 0.5f;
        UiKit.Anchor(
            label.rectTransform,
            new Vector2(0.08f, anchorY),
            new Vector2(0.92f, anchorY),
            new Vector2(0f, -halfHeight),
            new Vector2(0f, halfHeight));

        CanvasGroup group = UiKit.Fader(label.gameObject);
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        return group;
    }

    private Texture2D CreateVerticalGradientTexture()
    {
        int height = Mathf.Clamp(gradientTextureHeight, 8, 256);
        Texture2D tex = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            name = "DemoEndGradientTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float solidEnd = Mathf.Clamp(gradientSolidRatio, 0.05f, 0.95f);

        for (int y = 0; y < height; y++)
        {
            float v = height > 1 ? (float)y / (height - 1) : 0f;
            float alphaFactor;
            if (v <= solidEnd)
            {
                alphaFactor = 1f;
            }
            else
            {
                float t = Mathf.Clamp01((v - solidEnd) / (1f - solidEnd));
                // Üst kenara doğru yumuşak sönümleme.
                alphaFactor = 1f - (t * t * (3f - 2f * t));
            }

            Color pixel = new Color(
                gradientBaseColor.r,
                gradientBaseColor.g,
                gradientBaseColor.b,
                gradientBaseColor.a * alphaFactor);
            tex.SetPixel(0, y, pixel);
        }

        tex.Apply(false, true);
        return tex;
    }

    private void ResetVisualsForStart()
    {
        if (backdropGroup != null) backdropGroup.alpha = 0f;

        if (lineGroups != null)
        {
            for (int i = 0; i < lineGroups.Length; i++)
            {
                if (lineGroups[i] != null) lineGroups[i].alpha = 0f;
            }
        }

        if (sonKartGroup != null)
        {
            sonKartGroup.alpha = 0f;
            sonKartGroup.interactable = false;
            sonKartGroup.blocksRaycasts = false;
        }
        if (sonKartRect != null)
        {
            sonKartRect.localScale = Vector3.one;
            sonKartRect.gameObject.SetActive(false);
        }
    }

    private void HideImmediate()
    {
        ResetVisualsForStart();

        if (rootGroup != null)
        {
            rootGroup.alpha = 0f;
            rootGroup.blocksRaycasts = false;
            rootGroup.interactable = false;
        }

        if (rootObject != null) rootObject.SetActive(false);
    }

    private static bool WasContinuePressed()
    {
        return UiKit.HerhangiBirTusBasildiMi();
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
