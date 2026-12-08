using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss arenasına veya özel karşılaşma odasına girildiğinde ekranın ortası-üstünde
/// kısa süreli koyu yatay bant ve boss başlığı/alt başlığı gösteren arayüz bileşeni.
/// Oyunu durdurmaz; zamanlamayı <see cref="Time.unscaledDeltaTime"/> ile yürütür.
/// </summary>
public class BossIntroCard : MonoBehaviour
{
    /// <summary>Sahnedeki tek boss giriş kartı örneği. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static BossIntroCard Instance { get; private set; }

    [Header("Sıralama")]
    [SerializeField, Tooltip("Boss giriş kartı Canvas sıralama önceliği.")]
    private int canvasSortOrder = 200;

    [Header("Zamanlama (saniye)")]
    [SerializeField, Tooltip("Kartın toplam ekranda kalma süresi (giriş + bekleme + çıkış).")]
    private float duration = 2.5f;

    [SerializeField, Tooltip("Bandın soldan kayarak belirme süresi.")]
    private float enterDuration = 0.35f;

    [SerializeField, Tooltip("Bandın solarak kaybolma süresi.")]
    private float exitDuration = 0.45f;

    [Header("Yerleşim ve Hareket")]
    [SerializeField, Tooltip("Bandın dikey çapa konumu (0 = alt, 1 = üst; ortası-üstü için ~0.66).")]
    [Range(0.2f, 0.9f)]
    private float bandAnchorY = 0.66f;

    [SerializeField, Tooltip("Koyu yatay bandın yüksekliği (1920x1080 referans piksel).")]
    private float bandHeight = 200f;

    [SerializeField, Tooltip("Bandın giriş animasyonuna başlayacağı yatay kayma (piksel).")]
    private float slideStartOffsetX = -180f;

    [SerializeField, Tooltip("Başlık altındaki ince çizginin genişliği (piksel).")]
    private float dividerWidth = 540f;

    [SerializeField, Tooltip("Başlık altındaki ince çizginin kalınlığı (piksel).")]
    private float dividerHeight = 2f;

    [Header("Yazı Tipi ve Renkler")]
    [SerializeField, Tooltip("Ana başlık yazı boyutu.")]
    private float titleFontSize = 72f;

    [SerializeField, Tooltip("Ana başlık harf aralığı.")]
    private float titleCharacterSpacing = 14f;

    [SerializeField, Tooltip("Alt başlık yazı boyutu.")]
    private float subtitleFontSize = 32f;

    [SerializeField, Tooltip("Alt başlık harf aralığı.")]
    private float subtitleCharacterSpacing = 4f;

    [SerializeField, Tooltip("Koyu yatay bant arka plan rengi.")]
    private Color bandColor = new Color(0.055f, 0.059f, 0.078f, 0.88f);

    [SerializeField, Tooltip("Kemik beyazı başlık rengi (altın kullanılmaz).")]
    private Color boneWhiteColor = new Color(0.92f, 0.90f, 0.85f, 1f);

    [SerializeField, Tooltip("Başlık altındaki ince ayırıcı çizgi rengi.")]
    private Color dividerColor = new Color(0.84f, 0.82f, 0.77f, 0.42f);

    [SerializeField, Tooltip("Bandın üst/alt ince kenar çizgisi rengi.")]
    private Color edgeLineColor = new Color(0.84f, 0.82f, 0.77f, 0.18f);

    [Header("Sinematik Vurgu")]
    [SerializeField, Tooltip("Hafif yakınlaştırma ve sarsıntı uygulanacak izometrik kamera (boşsa Awake'te bulunur).")]
    private IsometricCamera isoCamera;
    [SerializeField, Tooltip("Giriş kartında geçici ortografik yakınlaştırma miktarı.")]
    private float introZoomAmount = 0.75f;
    [SerializeField, Tooltip("Giriş kartı vurgu anında kamera sarsıntısı şiddeti.")]
    private float introShakeAmplitude = 0.38f;
    [SerializeField, Tooltip("Giriş kartı vurgu anında kamera sarsıntısı süresi (saniye).")]
    private float introShakeDuration = 0.32f;
    [SerializeField, Range(0f, 0.5f), Tooltip("Giriş anındaki tam ekran kemik-beyazı ışık flaşının tepe saydamlığı.")]
    private float flashMaxAlpha = 0.22f;
    [SerializeField, Tooltip("Giriş ışık flaşının sönme süresi (saniye).")]
    private float flashDuration = 0.42f;
    [SerializeField, Tooltip("Bandın ekrana vurduğundaki hafif büyüme çarpanı.")]
    private float bandPunchScale = 1.045f;

    private Canvas canvas;
    private GameObject bandRoot;
    private RectTransform bandRect;
    private CanvasGroup bandGroup;
    private Image screenFlashImage;
    private Image bandFlashImage;
    private TextMeshProUGUI titleLabel;
    private TextMeshProUGUI subtitleLabel;
    private GameObject dividerObject;

    private Coroutine showRoutine;
    private bool isShowing;

    /// <summary>Kartın ekranda kalma süresi (saniye).</summary>
    public float Duration => Mathf.Max(0.1f, duration);

    /// <summary>Giriş kartı şu anda ekranda görünüyorsa true döner.</summary>
    public bool IsShowing => isShowing;

    private void Awake()
    {
        Instance = this;
        if (isoCamera == null) isoCamera = FindFirstObjectByType<IsometricCamera>();
        BuildUi();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (canvas != null) Destroy(canvas.gameObject);
    }

    /// <summary>
    /// Verilen başlık ve alt başlıkla boss giriş kartını gösterir.
    /// Zaten açıksa önceki akışı kesip baştan oynatır.
    /// </summary>
    public void Show(string title, string subtitle)
    {
        if (string.IsNullOrEmpty(title)) return;
        if (bandRoot == null) BuildUi();
        if (bandRoot == null) return;

        if (showRoutine != null)
        {
            StopCoroutine(showRoutine);
            showRoutine = null;
        }

        titleLabel.text = ToUpperTurkish(title);

        bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
        if (dividerObject != null) dividerObject.SetActive(hasSubtitle);
        if (subtitleLabel != null)
        {
            subtitleLabel.text = hasSubtitle ? subtitle : string.Empty;
            subtitleLabel.gameObject.SetActive(hasSubtitle);
        }

        showRoutine = StartCoroutine(ShowRoutine());
        AudioManager.Cal(SesId.BossGiris);
    }

    private IEnumerator ShowRoutine()
    {
        isShowing = true;
        bandRoot.SetActive(true);

        float total = Duration;
        float enter = Mathf.Min(Mathf.Max(0.01f, enterDuration), total * 0.4f);
        float exit = Mathf.Min(Mathf.Max(0.01f, exitDuration), total * 0.4f);
        float hold = Mathf.Max(0f, total - enter - exit);

        // Sinematik vurgu: hafif kamera yakınlaştırması + kısa kamera sarsıntısı.
        if (isoCamera != null)
        {
            isoCamera.Sars(introShakeAmplitude, introShakeDuration);
            isoCamera.SinematikYakinlastir(introZoomAmount, enter, hold * 0.45f, exit);
        }

        float flashSure = Mathf.Max(0.05f, flashDuration);
        float flashGecen = 0f;

        try
        {
            // 1) Soldan kayarak, hafif ölçek vuruşu ve kemik-beyazı ışık flaşıyla giriş
            float elapsed = 0f;
            SetBandVisual(slideStartOffsetX, 0f, bandPunchScale);
            SetFlashVisual(1f);

            while (elapsed < enter)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                flashGecen += udt;

                float t = Mathf.Clamp01(elapsed / enter);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float scale = Mathf.Lerp(bandPunchScale, 1f, eased);
                SetBandVisual(Mathf.Lerp(slideStartOffsetX, 0f, eased), eased, scale);

                float flashT = Mathf.Clamp01(flashGecen / flashSure);
                SetFlashVisual((1f - flashT) * (1f - flashT));
                yield return null;
            }

            SetBandVisual(0f, 1f, 1f);

            // 2) Ekranda bekleme (kalan ışık flaşı yumuşakça söner)
            elapsed = 0f;
            while (elapsed < hold)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                if (flashGecen < flashSure)
                {
                    flashGecen += udt;
                    float flashT = Mathf.Clamp01(flashGecen / flashSure);
                    SetFlashVisual((1f - flashT) * (1f - flashT));
                }
                else
                {
                    SetFlashVisual(0f);
                }
                yield return null;
            }

            SetFlashVisual(0f);

            // 3) Solarak çıkış
            elapsed = 0f;
            while (elapsed < exit)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / exit);
                SetBandVisual(0f, 1f - t, 1f);
                yield return null;
            }
        }
        finally
        {
            SetFlashVisual(0f);
            SetBandVisual(0f, 0f, 1f);
            if (bandRoot != null) bandRoot.SetActive(false);
            isShowing = false;
            showRoutine = null;
        }
    }

    private void SetBandVisual(float offsetX, float alpha, float scale = 1f)
    {
        if (bandRect != null)
        {
            bandRect.anchoredPosition = new Vector2(offsetX, 0f);
            bandRect.localScale = new Vector3(scale, scale, 1f);
        }

        if (bandGroup != null)
        {
            bandGroup.alpha = alpha;
        }
    }

    private void SetFlashVisual(float intensity)
    {
        bool gorunur = intensity > 0.003f;

        if (screenFlashImage != null)
        {
            if (screenFlashImage.enabled != gorunur) screenFlashImage.enabled = gorunur;
            if (gorunur)
            {
                Color c = boneWhiteColor;
                c.a = flashMaxAlpha * intensity;
                screenFlashImage.color = c;
            }
        }

        if (bandFlashImage != null)
        {
            if (bandFlashImage.enabled != gorunur) bandFlashImage.enabled = gorunur;
            if (gorunur)
            {
                Color c = boneWhiteColor;
                c.a = Mathf.Clamp01(intensity * 0.55f);
                bandFlashImage.color = c;
            }
        }
    }

    private void BuildUi()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("BossIntroCardCanvas", canvasSortOrder);

        GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
        if (raycaster != null) raycaster.enabled = false;

        // Tam ekran kısa sinematik kemik-beyazı ışık flaşı (altın kullanılmaz).
        screenFlashImage = UiKit.Panel(canvas.transform, "SinematikFlas", new Color(boneWhiteColor.r, boneWhiteColor.g, boneWhiteColor.b, 0f));
        screenFlashImage.raycastTarget = false;
        screenFlashImage.enabled = false;

        Image bandImage = UiKit.Panel(canvas.transform, "BossIntroBand", bandColor);
        bandImage.raycastTarget = false;

        bandRoot = bandImage.gameObject;
        bandRect = bandImage.rectTransform;

        float halfHeight = bandHeight * 0.5f;
        UiKit.Anchor(
            bandRect,
            new Vector2(0f, bandAnchorY),
            new Vector2(1f, bandAnchorY),
            new Vector2(0f, -halfHeight),
            new Vector2(0f, halfHeight));

        // Bant içi ışık flaşı katmanı (girişte parlayıp hızla söner).
        bandFlashImage = UiKit.Panel(bandRect, "BantFlas", new Color(boneWhiteColor.r, boneWhiteColor.g, boneWhiteColor.b, 0f));
        bandFlashImage.raycastTarget = false;
        bandFlashImage.enabled = false;

        bandGroup = UiKit.Fader(bandRoot);
        bandGroup.alpha = 0f;
        bandGroup.blocksRaycasts = false;
        bandGroup.interactable = false;

        // Bandın üst ve alt kenarındaki ince soluk çizgiler
        Image topEdge = UiKit.Panel(bandRect, "TopEdge", edgeLineColor);
        topEdge.raycastTarget = false;
        UiKit.Anchor(topEdge.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), Vector2.zero);

        Image bottomEdge = UiKit.Panel(bandRect, "BottomEdge", edgeLineColor);
        bottomEdge.raycastTarget = false;
        UiKit.Anchor(bottomEdge.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f));

        // Büyük kemik beyazı başlık
        titleLabel = UiKit.Label(
            bandRect,
            "Title",
            string.Empty,
            titleFontSize,
            boneWhiteColor,
            TextAlignmentOptions.Center);
        titleLabel.fontStyle = FontStyles.Bold;
        titleLabel.characterSpacing = titleCharacterSpacing;
        titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        titleLabel.overflowMode = TextOverflowModes.Overflow;
        UiKit.Anchor(
            titleLabel.rectTransform,
            new Vector2(0.05f, 0.5f),
            new Vector2(0.95f, 0.5f),
            new Vector2(0f, -6f),
            new Vector2(0f, 86f));

        // Başlık altındaki ince yatay çizgi
        Image divider = UiKit.Panel(bandRect, "Divider", dividerColor);
        divider.raycastTarget = false;
        dividerObject = divider.gameObject;
        float halfDivW = dividerWidth * 0.5f;
        float halfDivH = Mathf.Max(1f, dividerHeight) * 0.5f;
        UiKit.Anchor(
            divider.rectTransform,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(-halfDivW, -16f - halfDivH),
            new Vector2(halfDivW, -16f + halfDivH));

        // Soluk alt başlık
        subtitleLabel = UiKit.Label(
            bandRect,
            "Subtitle",
            string.Empty,
            subtitleFontSize,
            UiKit.TextDim,
            TextAlignmentOptions.Center);
        subtitleLabel.characterSpacing = subtitleCharacterSpacing;
        subtitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        subtitleLabel.overflowMode = TextOverflowModes.Overflow;
        UiKit.Anchor(
            subtitleLabel.rectTransform,
            new Vector2(0.05f, 0.5f),
            new Vector2(0.95f, 0.5f),
            new Vector2(0f, -78f),
            new Vector2(0f, -26f));

        bandRoot.SetActive(false);
    }

    /// <summary>Türkçe i/İ ve ı/I kurallarına uygun büyük harf dönüşümü.</summary>
    private static string ToUpperTurkish(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        char[] chars = value.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            char c = chars[i];
            if (c == 'i') chars[i] = 'İ';
            else if (c == 'ı') chars[i] = 'I';
            else chars[i] = char.ToUpperInvariant(c);
        }

        return new string(chars);
    }
}
