using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Son Sığınak NPC etkileşim paneli (UGUI + TextMeshPro, çalışma zamanında <see cref="UiKit"/> ile kurulur).
/// Eğitmen (stat yükseltme), Tüccar (kalıcı pasif eşya satın alma) ve Zar Ustası (zar yüzü oyma)
/// rollerini tek pencerede yönetir. Her seçenekte gerçek formüllerden hesaplanan somut etki önizlemesi,
/// <see cref="UiKit.FiyatRozeti"/> ile fiyat/eksik Kırıntı bilgisi, kısa satın alma onayı ve
/// oyun koluyla tam gezinme sunar. Açıkken oyunu <see cref="GamePause"/> üzerinden duraklatır.
/// </summary>
public class NpcPanel : MonoBehaviour
{
    /// <summary>Sahnedeki tek örnek. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static NpcPanel Instance { get; private set; }

    /// <summary>Panel içi etkileşimde (satın alma veya yetersiz Kırıntı) açık NPC'nin söyleyeceği replik.</summary>
    public static event Action<string> OnSpeak;

    private static readonly CultureInfo TrKultur = new CultureInfo("tr-TR");

    private static readonly StatType[] TrainerStats =
    {
        StatType.Strength,
        StatType.Agility,
        StatType.Intellect,
        StatType.Endurance
    };

    [Header("Canvas ve Pencere (1920x1080)")]
    [SerializeField, Tooltip("Panel Canvas sıralama önceliği (HUD ve sandık üstünde, ölüm ekranı altında).")]
    private int canvasSortOrder = 105;

    [SerializeField, Tooltip("Ana pencere genişliği (piksel).")]
    private float windowWidth = 1560f;

    [SerializeField, Tooltip("Ana pencere yüksekliği (piksel).")]
    private float windowHeight = 920f;

    [SerializeField, Tooltip("Dış çerçeve kalınlığı (piksel).")]
    private float borderThickness = 2.5f;

    [SerializeField, Tooltip("Üst başlık çubuğu yüksekliği (piksel).")]
    private float headerHeight = 128f;

    [SerializeField, Tooltip("Alt düğme ve ipucu çubuğu toplam yüksekliği (piksel).")]
    private float footerHeight = 144f;

    [SerializeField, Tooltip("Pencere içi yatay boşluk (piksel).")]
    private float contentPaddingX = 32f;

    [Header("Eğitmen Yerleşimi")]
    [SerializeField, Tooltip("Stat satırının yüksekliği (piksel).")]
    private float statRowHeight = 132f;

    [SerializeField, Tooltip("Stat satırları arası dikey boşluk (piksel).")]
    private float statRowGap = 18f;

    [Header("Tüccar Yerleşimi")]
    [SerializeField, Tooltip("Eşya ızgarasındaki sütun sayısı.")]
    private int merchantColumns = 4;

    [SerializeField, Tooltip("Bir eşya kartının genişliği (piksel).")]
    private float itemCardWidth = 356f;

    [SerializeField, Tooltip("Bir eşya kartının yüksekliği (piksel).")]
    private float itemCardHeight = 276f;

    [SerializeField, Tooltip("Eşya kartları arasındaki boşluk (piksel).")]
    private float itemCardGap = 18f;

    [Header("Zar Ustası Yerleşimi")]
    [SerializeField, Tooltip("Zar kademesi rozetinin genişliği (piksel).")]
    private float tierBadgeWidth = 156f;

    [SerializeField, Tooltip("Zar kademesi rozetinin yüksekliği (piksel).")]
    private float tierBadgeHeight = 84f;

    [SerializeField, Tooltip("Zar kademesi rozetleri arası boşluk (piksel).")]
    private float tierBadgeGap = 18f;

    [Header("Onay ve Renkler")]
    [SerializeField, Tooltip("Satın alma onay şeridinin görünür kalma süresi (saniye, unscaled).")]
    private float confirmDisplayDuration = 2.2f;

    [SerializeField, Tooltip("Soluk/kilitli düğme veya kart dolgu rengi.")]
    private Color dimFillColor = new Color(0.10f, 0.10f, 0.13f, 0.90f);

    [SerializeField, Tooltip("Mevcut zar kademesi kutusunun hafif altın tonlu dolgusu.")]
    private Color activeGoldFill = new Color(0.22f, 0.18f, 0.09f, 0.96f);

    [SerializeField, Tooltip("Aktif satın alma düğmesinin hafif vurgulu koyu dolgu rengi.")]
    private Color actionButtonFill = new Color(0.14f, 0.16f, 0.21f, 0.98f);

    private sealed class StatRowView
    {
        public StatType Stat;
        public Image Border;
        public TextMeshProUGUI NameLevelLabel;
        public TextMeshProUGUI EffectLabel;
        public TextMeshProUGUI PriceBadgeText;
        public Button Button;
        public TextMeshProUGUI ButtonLabel;
    }

    private sealed class ItemCardView
    {
        public GameObject Root;
        public RectTransform Rect;
        public CanvasGroup Group;
        public Image Border;
        public Image Fill;
        public Image AccentStrip;
        public TextMeshProUGUI NameLabel;
        public TextMeshProUGUI EffectLabel;
        public TextMeshProUGUI PreviewLabel;
        public TextMeshProUGUI RequirementLabel;
        public TextMeshProUGUI PriceBadgeText;
        public Button BuyButton;
        public TextMeshProUGUI BuyButtonLabel;
        public ItemData BoundItem;
    }

    private sealed class FaceTierBadgeView
    {
        public GameObject Root;
        public RectTransform Rect;
        public Image Border;
        public Image Fill;
        public TextMeshProUGUI Label;
    }

    private readonly StatRowView[] statRows = new StatRowView[4];
    private readonly List<ItemCardView> itemCards = new List<ItemCardView>(8);
    private readonly List<FaceTierBadgeView> faceBadges = new List<FaceTierBadgeView>(6);
    private readonly List<Selectable> navBuffer = new List<Selectable>(12);

    private Canvas canvas;
    private GameObject backdropRoot;
    private CanvasGroup backdropGroup;
    private RectTransform windowRect;
    private Image npcAccentStrip;
    private TextMeshProUGUI headerTitleLabel;
    private TextMeshProUGUI headerDescLabel;
    private TextMeshProUGUI shardsLabel;
    private TextMeshProUGUI footerQuoteLabel;
    private CanvasGroup confirmGroup;
    private TextMeshProUGUI confirmLabel;
    private Button closeButton;

    // Eğitmen bölümü
    private GameObject trainerRoot;

    // Tüccar bölümü
    private GameObject merchantRoot;
    private TextMeshProUGUI merchantCountLabel;
    private RectTransform merchantGridRoot;
    private TextMeshProUGUI merchantEmptyLabel;

    // Zar Ustası bölümü
    private GameObject diceMasterRoot;
    private TextMeshProUGUI currentFaceLabel;
    private TextMeshProUGUI nextFaceLabel;
    private TextMeshProUGUI faceImpactLabel;
    private TextMeshProUGUI facePriceBadgeText;
    private TextMeshProUGUI faceMaxInfoLabel;
    private Button carveButton;
    private TextMeshProUGUI carveButtonLabel;
    private RectTransform tierRowRoot;

    private NpcData currentNpc;
    private Selectable defaultSelectable;
    private bool isOpen;
    private float confirmTimeLeft;

    private float EtkinPencereGenislik => Mathf.Max(1540f, windowWidth);
    private float EtkinPencereYukseklik => Mathf.Max(900f, windowHeight);
    private float EtkinBaslikYukseklik => Mathf.Max(126f, headerHeight);
    private float EtkinAltYukseklik => Mathf.Max(138f, footerHeight);
    private float EtkinStatYukseklik => Mathf.Max(124f, statRowHeight);
    private float EtkinStatAralik => Mathf.Max(16f, statRowGap);
    private float EtkinKartGenislik => Mathf.Max(348f, itemCardWidth);
    private float EtkinKartYukseklik => Mathf.Max(270f, itemCardHeight);
    private float EtkinKartAralik => Mathf.Max(16f, itemCardGap);
    private float EtkinRozetGenislik => Mathf.Max(148f, tierBadgeWidth);
    private float EtkinRozetYukseklik => Mathf.Max(80f, tierBadgeHeight);

    /// <summary>NPC paneli şu anda açık mı?</summary>
    public bool IsOpen => isOpen;

    /// <summary>Panel açıkken etkin olan NPC verisi; kapalıysa null.</summary>
    public NpcData CurrentNpc => isOpen ? currentNpc : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        Instance = null;
        OnSpeak = null;
    }

    private void Awake()
    {
        Instance = this;
        BuildUi();
        GizleAninda();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (isOpen)
        {
            isOpen = false;
            currentNpc = null;
            GamePause.ForceResume();
        }

        if (canvas != null) Destroy(canvas.gameObject);
    }

    /// <summary>Verilen NPC için paneli animasyon ve sesle açar, oyunu duraklatır.</summary>
    public void Open(NpcData npc)
    {
        if (npc == null) return;
        if (npc.Role != NpcRole.Egitmen && npc.Role != NpcRole.Tuccar && npc.Role != NpcRole.ZarUstasi) return;

        if (canvas == null) BuildUi();

        currentNpc = npc;
        isOpen = true;
        confirmTimeLeft = 0f;
        if (confirmGroup != null) confirmGroup.alpha = 0f;
        if (footerQuoteLabel != null) footerQuoteLabel.text = string.Empty;

        Refresh(null);
        GamePause.Set(true);
        UiKit.Ac(backdropGroup, windowRect, UiKit.PanelGecisSuresi, true);
        OdaklaVarsayilan(null);
    }

    /// <summary>Paneli animasyon ve sesle kapatır, oyunu devam ettirir.</summary>
    public void Close()
    {
        if (!isOpen) return;

        isOpen = false;
        currentNpc = null;
        defaultSelectable = null;
        confirmTimeLeft = 0f;
        if (confirmGroup != null) confirmGroup.alpha = 0f;

        ClearEventSystemSelection();
        GamePause.Set(false);
        UiKit.Kapat(backdropGroup, windowRect, UiKit.PanelGecisSuresi, true);
    }

    private void Update()
    {
        if (!isOpen) return;

        // Satın alma onay şeridinin ölçeklenmemiş zamanda yumuşak sönmesi (sıfır GC).
        if (confirmTimeLeft > 0f && confirmGroup != null)
        {
            confirmTimeLeft -= Time.unscaledDeltaTime;
            if (confirmTimeLeft <= 0f)
            {
                confirmTimeLeft = 0f;
                confirmGroup.alpha = 0f;
            }
            else if (confirmTimeLeft < 0.45f)
            {
                confirmGroup.alpha = Mathf.Clamp01(confirmTimeLeft / 0.45f);
            }
            else
            {
                confirmGroup.alpha = 1f;
            }
        }

        // Açılma karesindeki aynı tuş basımını yok say.
        if (GamePause.ChangedThisFrame) return;

        if (UiKit.GeriTusuBasildiMi())
        {
            Close();
            return;
        }

        UiKit.SecimiCanliTut(defaultSelectable);
    }

    // =====================================================================
    // UI Kurulumu (Awake'te bir kez)
    // =====================================================================

    private void BuildUi()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("NpcPanelCanvas", canvasSortOrder);
        Transform root = canvas.transform;

        // Tam ekran koyu arka plan; açıkken arkaya tıklamaları engeller ve UiKit.Ac/Kapat ile yönetilir.
        Image backdrop = UiKit.Panel(root, "Backdrop", UiKit.Bg);
        backdrop.raycastTarget = true;
        backdropRoot = backdrop.gameObject;
        backdropGroup = UiKit.Fader(backdropRoot);

        // Ortalanmış ana pencere
        Image windowBorder = UiKit.Panel(backdrop.transform, "WindowBorder", UiKit.PanelBorder);
        windowBorder.raycastTarget = false;
        windowRect = windowBorder.rectTransform;
        windowRect.anchorMin = new Vector2(0.5f, 0.5f);
        windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        windowRect.pivot = new Vector2(0.5f, 0.5f);
        windowRect.sizeDelta = new Vector2(EtkinPencereGenislik, EtkinPencereYukseklik);

        Image windowFill = UiKit.Panel(windowRect, "WindowFill", UiKit.PanelBg);
        UiKit.Anchor(
            windowFill.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(borderThickness, borderThickness),
            new Vector2(-borderThickness, -borderThickness));

        BuildHeader(windowFill.transform);

        RectTransform bodyRoot = UiKit.Rect(windowFill.transform, "BodyRoot");
        UiKit.Anchor(
            bodyRoot,
            Vector2.zero,
            Vector2.one,
            new Vector2(contentPaddingX, EtkinAltYukseklik + 6f),
            new Vector2(-contentPaddingX, -EtkinBaslikYukseklik - 6f));

        BuildTrainerSection(bodyRoot);
        BuildMerchantSection(bodyRoot);
        BuildDiceMasterSection(bodyRoot);

        BuildFooter(windowFill.transform);
    }

    private void BuildHeader(Transform parent)
    {
        // Ortak başlık kabuğu (UiKit.EkranBasligi) — NPC rolüne göre başlık ve tek cümle açıklama güncellenir.
        RectTransform baslikKabugu = UiKit.EkranBasligi(
            parent,
            "SIĞINAK",
            "Kader Kırıntılarını harcayarak kalıcı güçlenmeler kazan.",
            TextAlignmentOptions.Left,
            44f,
            UiKit.GovdeYaziBoyutu);

        // Sol kenarda NPC rengi dikey şerit için metinlere küçük iç boşluk ve sağda Kırıntı rozeti için yer bırak.
        npcAccentStrip = UiKit.Panel(baslikKabugu, "NpcAccentStrip", UiKit.Gold);
        npcAccentStrip.raycastTarget = false;
        UiKit.Anchor(
            npcAccentStrip.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, 12f),
            new Vector2(6f, -6f));

        Transform baslikT = baslikKabugu.Find("Baslik");
        if (baslikT != null)
        {
            headerTitleLabel = baslikT.GetComponent<TextMeshProUGUI>();
            if (headerTitleLabel != null)
            {
                headerTitleLabel.characterSpacing = 3f;
                UiKit.Anchor(
                    headerTitleLabel.rectTransform,
                    new Vector2(0f, 1f),
                    new Vector2(0.70f, 1f),
                    new Vector2(20f, -56f),
                    new Vector2(-12f, 0f));
            }
        }

        Transform aciklamaT = baslikKabugu.Find("Aciklama");
        if (aciklamaT != null)
        {
            headerDescLabel = aciklamaT.GetComponent<TextMeshProUGUI>();
            if (headerDescLabel != null)
            {
                headerDescLabel.textWrappingMode = TextWrappingModes.NoWrap;
                headerDescLabel.overflowMode = TextOverflowModes.Ellipsis;
                UiKit.Anchor(
                    headerDescLabel.rectTransform,
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(20f, -96f),
                    new Vector2(0f, -58f));
            }
        }

        // Sağ üstte oyuncunun mevcut Kader Kırıntısı kutusu
        Image shardBox = UiKit.Panel(baslikKabugu, "ShardsBox", new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.55f));
        shardBox.raycastTarget = false;
        UiKit.Anchor(
            shardBox.rectTransform,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-360f, -54f),
            new Vector2(0f, -2f));

        Image shardFill = UiKit.Panel(shardBox.transform, "Fill", UiKit.Bg);
        shardFill.raycastTarget = false;
        UiKit.Anchor(shardFill.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        shardsLabel = UiKit.Label(shardFill.transform, "ShardsLabel", "Kader Kırıntısı: 0", 24f, UiKit.Gold, TextAlignmentOptions.Center);
        shardsLabel.fontStyle = FontStyles.Bold;
        shardsLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(shardsLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
    }

    private void BuildFooter(Transform parent)
    {
        float altYukseklik = EtkinAltYukseklik;
        RectTransform footer = UiKit.Rect(parent, "Footer");
        UiKit.Anchor(footer, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, altYukseklik));

        Image divider = UiKit.Panel(footer, "FooterDivider", UiKit.PanelBorder);
        divider.raycastTarget = false;
        UiKit.Anchor(
            divider.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(contentPaddingX, -2f),
            new Vector2(-contentPaddingX, 0f));

        // Sol tarafta NPC repliği (italik)
        footerQuoteLabel = UiKit.Label(footer, "FooterQuote", string.Empty, 19f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        footerQuoteLabel.fontStyle = FontStyles.Italic;
        footerQuoteLabel.textWrappingMode = TextWrappingModes.NoWrap;
        footerQuoteLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            footerQuoteLabel.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(0.42f, 0f),
            new Vector2(contentPaddingX, 62f),
            new Vector2(-12f, 126f));

        // Ortada Kapat düğmesi
        closeButton = UiKit.Button(footer, "CloseButton", "Kapat", 24f, Close);
        TextMeshProUGUI closeLabel = closeButton.GetComponentInChildren<TextMeshProUGUI>();
        if (closeLabel != null) closeLabel.fontStyle = FontStyles.Bold;
        UiKit.Anchor(
            (RectTransform)closeButton.transform,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(-120f, 66f),
            new Vector2(120f, 122f));

        // Sağ tarafta kısa satın alma onay şeridi (altın çerçeveli)
        Image confirmBorder = UiKit.Panel(footer, "ConfirmBanner", UiKit.Gold);
        confirmBorder.raycastTarget = false;
        confirmGroup = UiKit.Fader(confirmBorder.gameObject);
        confirmGroup.alpha = 0f;
        confirmGroup.blocksRaycasts = false;
        confirmGroup.interactable = false;
        UiKit.Anchor(
            confirmBorder.rectTransform,
            new Vector2(0.59f, 0f),
            new Vector2(1f, 0f),
            new Vector2(12f, 68f),
            new Vector2(-contentPaddingX, 120f));

        Image confirmFill = UiKit.Panel(confirmBorder.transform, "Fill", activeGoldFill);
        confirmFill.raycastTarget = false;
        UiKit.Anchor(confirmFill.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        confirmLabel = UiKit.Label(confirmFill.transform, "ConfirmLabel", string.Empty, 20f, UiKit.Gold, TextAlignmentOptions.Center);
        confirmLabel.fontStyle = FontStyles.Bold;
        confirmLabel.textWrappingMode = TextWrappingModes.NoWrap;
        confirmLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(confirmLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));

        // En altta klavye / oyun kolu tuş ipucu çubuğu
        UiKit.TusIpucuSatiri(
            footer,
            "Ok/WASD: Gez  ·  Enter/Tık: Satın Al  ·  Esc: Kapat",
            "D-Pad/Sol Çubuk: Gez  ·  A: Satın Al  ·  B: Kapat",
            UiKit.GovdeYaziBoyutu);
    }

    // ---------------------------------------------------------------------
    // Eğitmen Bölümü
    // ---------------------------------------------------------------------

    private void BuildTrainerSection(Transform parent)
    {
        RectTransform container = UiKit.Rect(parent, "TrainerSection");
        trainerRoot = container.gameObject;

        float rowH = EtkinStatYukseklik;
        float rowGap = EtkinStatAralik;
        float totalHeight = TrainerStats.Length * rowH + (TrainerStats.Length - 1) * rowGap;
        float topY = totalHeight * 0.5f;

        for (int i = 0; i < TrainerStats.Length; i++)
        {
            StatType stat = TrainerStats[i];
            float rowCenterY = topY - rowH * 0.5f - i * (rowH + rowGap);
            statRows[i] = CreateStatRow(container, stat, rowCenterY, rowH);
        }

        trainerRoot.SetActive(false);
    }

    private StatRowView CreateStatRow(Transform parent, StatType stat, float centerY, float rowH)
    {
        Image border = UiKit.Panel(parent, "StatRow_" + stat, UiKit.PanelBorder);
        border.raycastTarget = false;
        RectTransform rowRect = border.rectTransform;
        rowRect.anchorMin = new Vector2(0f, 0.5f);
        rowRect.anchorMax = new Vector2(1f, 0.5f);
        rowRect.pivot = new Vector2(0.5f, 0.5f);
        rowRect.offsetMin = new Vector2(0f, centerY - rowH * 0.5f);
        rowRect.offsetMax = new Vector2(0f, centerY + rowH * 0.5f);

        Image fill = UiKit.Panel(rowRect, "Fill", UiKit.Bg);
        fill.raycastTarget = false;
        UiKit.Anchor(fill.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        // Sol üst: Stat adı ve seviyesi ("Güç · Sv. 2 / 30")
        TextMeshProUGUI nameLevelLabel = UiKit.Label(fill.transform, "StatNameLevel", string.Empty, 28f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        nameLevelLabel.fontStyle = FontStyles.Bold;
        nameLevelLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(nameLevelLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0.60f, 1f), new Vector2(26f, -56f), new Vector2(-12f, -14f));

        // Sol alt: Gerçek formülden hesaplanan somut etki ("Güç 2 → 3: taban hasar 14 → 16")
        TextMeshProUGUI effectLabel = UiKit.Label(fill.transform, "StatEffect", string.Empty, UiKit.GovdeYaziBoyutu, UiKit.Gold, TextAlignmentOptions.MidlineLeft);
        effectLabel.textWrappingMode = TextWrappingModes.NoWrap;
        effectLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(effectLabel.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 0f), new Vector2(26f, 16f), new Vector2(-12f, 58f));

        // Sağ-orta: Her zaman görünen fiyat rozeti (UiKit.FiyatRozeti)
        TextMeshProUGUI priceBadge = UiKit.FiyatRozeti(fill.transform, 0, 0, null, UiKit.GovdeYaziBoyutu);
        RectTransform badgeRoot = (RectTransform)priceBadge.transform.parent.parent;
        UiKit.Anchor(badgeRoot, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-560f, -26f), new Vector2(-318f, 26f));

        // En sağ: Geliştir düğmesi (Kırıntı yetmiyorsa soluk ve "X Kırıntı eksik" yazar)
        StatType capturedStat = stat;
        Button button = UiKit.Button(fill.transform, "UpgradeButton", "Geliştir", 22f, () => OnUpgradeStatClicked(capturedStat));
        UiKit.Anchor((RectTransform)button.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-298f, -30f), new Vector2(-24f, 30f));
        TextMeshProUGUI btnLabel = button.GetComponentInChildren<TextMeshProUGUI>();
        if (btnLabel != null)
        {
            btnLabel.fontStyle = FontStyles.Bold;
            btnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            btnLabel.overflowMode = TextOverflowModes.Ellipsis;
        }

        return new StatRowView
        {
            Stat = stat,
            Border = border,
            NameLevelLabel = nameLevelLabel,
            EffectLabel = effectLabel,
            PriceBadgeText = priceBadge,
            Button = button,
            ButtonLabel = btnLabel
        };
    }

    // ---------------------------------------------------------------------
    // Tüccar Bölümü
    // ---------------------------------------------------------------------

    private void BuildMerchantSection(Transform parent)
    {
        RectTransform container = UiKit.Rect(parent, "MerchantSection");
        merchantRoot = container.gameObject;

        merchantCountLabel = UiKit.Label(container, "OwnedCount", "Sahip Olunan Eşyalar: 0 / 6", 24f, UiKit.Gold, TextAlignmentOptions.MidlineLeft);
        merchantCountLabel.fontStyle = FontStyles.Bold;
        merchantCountLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(merchantCountLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(4f, -36f), new Vector2(-4f, -2f));

        merchantGridRoot = UiKit.Rect(container, "MerchantGrid");
        UiKit.Anchor(merchantGridRoot, Vector2.zero, Vector2.one, new Vector2(0f, 2f), new Vector2(0f, -42f));

        merchantEmptyLabel = UiKit.Label(merchantGridRoot, "EmptyLabel", "Tüccar'ın tezgâhında şu an eşya yok.", 24f, UiKit.TextDim, TextAlignmentOptions.Center);
        merchantEmptyLabel.gameObject.SetActive(false);

        EnsureItemCards(8);
        merchantRoot.SetActive(false);
    }

    private void EnsureItemCards(int required)
    {
        while (itemCards.Count < required)
        {
            itemCards.Add(CreateItemCard(itemCards.Count));
        }
    }

    private ItemCardView CreateItemCard(int index)
    {
        float kartW = EtkinKartGenislik;
        float kartH = EtkinKartYukseklik;

        Image border = UiKit.Panel(merchantGridRoot, "ItemCard_" + index, UiKit.PanelBorder);
        border.raycastTarget = false;
        RectTransform rect = border.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(kartW, kartH);

        CanvasGroup group = UiKit.Fader(border.gameObject);

        Image fill = UiKit.Panel(rect, "Fill", UiKit.Bg);
        fill.raycastTarget = false;
        UiKit.Anchor(fill.rectTransform, Vector2.zero, Vector2.one, new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        Image accentStrip = UiKit.Panel(fill.transform, "AccentStrip", UiKit.PanelBorder);
        accentStrip.raycastTarget = false;
        UiKit.Anchor(accentStrip.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), Vector2.zero);

        TextMeshProUGUI nameLabel = UiKit.Label(fill.transform, "Name", string.Empty, 24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        nameLabel.fontStyle = FontStyles.Bold;
        nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
        nameLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(nameLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -44f), new Vector2(-14f, -12f));

        TextMeshProUGUI effectLabel = UiKit.Label(fill.transform, "Effect", string.Empty, 17f, UiKit.TextDim, TextAlignmentOptions.TopLeft);
        effectLabel.lineSpacing = 1f;
        effectLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(effectLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -92f), new Vector2(-14f, -46f));

        // Gerçek formülden hesaplanan somut etki satırı (ör. "Zar sayısı 3 → 4", "Taban hasar 12 → 14")
        TextMeshProUGUI previewLabel = UiKit.Label(fill.transform, "Preview", string.Empty, 19f, UiKit.Gold, TextAlignmentOptions.MidlineLeft);
        previewLabel.fontStyle = FontStyles.Bold;
        previewLabel.textWrappingMode = TextWrappingModes.NoWrap;
        previewLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(previewLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -128f), new Vector2(-14f, -94f));

        // Stat şartı veya kilit nedeni
        TextMeshProUGUI reqLabel = UiKit.Label(fill.transform, "Requirement", string.Empty, 17f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        reqLabel.fontStyle = FontStyles.Bold;
        reqLabel.textWrappingMode = TextWrappingModes.NoWrap;
        reqLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(reqLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 108f), new Vector2(-14f, 134f));

        // Fiyat rozeti (UiKit.FiyatRozeti) — her zaman görünür
        TextMeshProUGUI priceBadge = UiKit.FiyatRozeti(fill.transform, 0, 0, null, UiKit.GovdeYaziBoyutu);
        RectTransform badgeRoot = (RectTransform)priceBadge.transform.parent.parent;
        UiKit.Anchor(badgeRoot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(12f, 60f), new Vector2(-12f, 104f));

        ItemCardView view = new ItemCardView
        {
            Root = border.gameObject,
            Rect = rect,
            Group = group,
            Border = border,
            Fill = fill,
            AccentStrip = accentStrip,
            NameLabel = nameLabel,
            EffectLabel = effectLabel,
            PreviewLabel = previewLabel,
            RequirementLabel = reqLabel,
            PriceBadgeText = priceBadge
        };

        Button buyButton = UiKit.Button(fill.transform, "BuyButton", "Satın al", 20f, () => OnBuyItemClicked(view.BoundItem));
        UiKit.Anchor((RectTransform)buyButton.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(12f, 10f), new Vector2(-12f, 54f));
        TextMeshProUGUI btnLabel = buyButton.GetComponentInChildren<TextMeshProUGUI>();
        if (btnLabel != null)
        {
            btnLabel.fontStyle = FontStyles.Bold;
            btnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            btnLabel.overflowMode = TextOverflowModes.Ellipsis;
        }

        view.BuyButton = buyButton;
        view.BuyButtonLabel = btnLabel;
        return view;
    }

    // ---------------------------------------------------------------------
    // Zar Ustası Bölümü
    // ---------------------------------------------------------------------

    private void BuildDiceMasterSection(Transform parent)
    {
        RectTransform container = UiKit.Rect(parent, "DiceMasterSection");
        diceMasterRoot = container.gameObject;

        // Üst ana kutu: mevcut zar, sonraki kademe etkisi, fiyat rozeti ve "Zar Oy" düğmesi
        Image heroBorder = UiKit.Panel(container, "HeroBorder", UiKit.PanelBorder);
        heroBorder.raycastTarget = false;
        UiKit.Anchor(heroBorder.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-520f, -408f), new Vector2(520f, -14f));

        Image heroFill = UiKit.Panel(heroBorder.transform, "HeroFill", UiKit.Bg);
        heroFill.raycastTarget = false;
        UiKit.Anchor(heroFill.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        currentFaceLabel = UiKit.Label(heroFill.transform, "CurrentFace", "Şu an: d4", 54f, UiKit.Gold, TextAlignmentOptions.Center);
        currentFaceLabel.fontStyle = FontStyles.Bold;
        currentFaceLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(currentFaceLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -92f), new Vector2(-24f, -18f));

        // Somut etki 1: "d6 → d8: en yüksek atış 6 → 8"
        nextFaceLabel = UiKit.Label(heroFill.transform, "NextFace", string.Empty, 28f, UiKit.Text, TextAlignmentOptions.Center);
        nextFaceLabel.fontStyle = FontStyles.Bold;
        nextFaceLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(nextFaceLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -142f), new Vector2(-24f, -98f));

        // Somut etki 2: gerçek CombatModifiers formülünden çarpan ve kritik hasar değişimi
        faceImpactLabel = UiKit.Label(heroFill.transform, "FaceImpact", string.Empty, UiKit.GovdeYaziBoyutu, UiKit.TextDim, TextAlignmentOptions.Center);
        faceImpactLabel.textWrappingMode = TextWrappingModes.NoWrap;
        faceImpactLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(faceImpactLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -186f), new Vector2(-24f, -146f));

        // Fiyat rozeti (UiKit.FiyatRozeti) — her zaman görünür
        facePriceBadgeText = UiKit.FiyatRozeti(heroFill.transform, 0, 0, null, UiKit.GovdeYaziBoyutu);
        RectTransform faceBadgeRoot = (RectTransform)facePriceBadgeText.transform.parent.parent;
        UiKit.Anchor(faceBadgeRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, -252f), new Vector2(170f, -200f));

        faceMaxInfoLabel = UiKit.Label(heroFill.transform, "FaceMaxInfo", "Kemikten daha iyisini oyamam — azami zar kademesindesin.", 24f, UiKit.TextDim, TextAlignmentOptions.Center);
        faceMaxInfoLabel.fontStyle = FontStyles.Italic;
        UiKit.Anchor(faceMaxInfoLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -210f), new Vector2(-36f, -116f));
        faceMaxInfoLabel.gameObject.SetActive(false);

        carveButton = UiKit.Button(heroFill.transform, "CarveButton", "Zar Oy", 24f, OnCarveFaceClicked);
        UiKit.Anchor((RectTransform)carveButton.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-210f, 24f), new Vector2(210f, 88f));
        carveButtonLabel = carveButton.GetComponentInChildren<TextMeshProUGUI>();
        if (carveButtonLabel != null)
        {
            carveButtonLabel.fontStyle = FontStyles.Bold;
            carveButtonLabel.textWrappingMode = TextWrappingModes.NoWrap;
            carveButtonLabel.overflowMode = TextOverflowModes.Ellipsis;
        }

        // Alt bölüm: kademe sırası (d4 d6 d8 d10 d12 d20)
        TextMeshProUGUI tiersHeader = UiKit.Label(container, "TiersHeader", "ZAR YÜZÜ KADEMELERİ", 20f, UiKit.TextDim, TextAlignmentOptions.Center);
        tiersHeader.fontStyle = FontStyles.Bold;
        tiersHeader.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(tiersHeader.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 134f), new Vector2(-20f, 170f));

        tierRowRoot = UiKit.Rect(container, "TierRow");
        UiKit.Anchor(tierRowRoot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 24f), new Vector2(-20f, 126f));

        EnsureFaceBadges(6);
        diceMasterRoot.SetActive(false);
    }

    private void EnsureFaceBadges(int required)
    {
        while (faceBadges.Count < required)
        {
            faceBadges.Add(CreateFaceBadge(faceBadges.Count));
        }
    }

    private FaceTierBadgeView CreateFaceBadge(int index)
    {
        Image border = UiKit.Panel(tierRowRoot, "Tier_" + index, UiKit.PanelBorder);
        border.raycastTarget = false;
        RectTransform rect = border.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(EtkinRozetGenislik, EtkinRozetYukseklik);

        Image fill = UiKit.Panel(rect, "Fill", UiKit.Bg);
        fill.raycastTarget = false;
        UiKit.Anchor(fill.rectTransform, Vector2.zero, Vector2.one, new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        TextMeshProUGUI label = UiKit.Label(fill.transform, "Label", string.Empty, 30f, UiKit.TextDim, TextAlignmentOptions.Center);
        label.fontStyle = FontStyles.Bold;
        label.textWrappingMode = TextWrappingModes.NoWrap;

        return new FaceTierBadgeView
        {
            Root = border.gameObject,
            Rect = rect,
            Border = border,
            Fill = fill,
            Label = label
        };
    }

    // =====================================================================
    // Yenileme ve Gezinme Bağlama
    // =====================================================================

    private void Refresh(Selectable tercihOdak)
    {
        if (currentNpc == null) return;

        PlayerProgress progress = PlayerProgress.Instance;
        int shards = progress != null ? progress.Shards : 0;

        if (npcAccentStrip != null) npcAccentStrip.color = currentNpc.Color;
        if (headerTitleLabel != null)
        {
            string ad = string.IsNullOrEmpty(currentNpc.NpcName) ? "SIĞINAK SAKİNİ" : currentNpc.NpcName.ToUpper(TrKultur);
            headerTitleLabel.text = ad;
        }
        if (headerDescLabel != null)
        {
            headerDescLabel.text = RolAciklamasi(currentNpc);
        }
        if (shardsLabel != null) shardsLabel.text = "Kader Kırıntısı: " + shards;

        bool isTrainer = currentNpc.Role == NpcRole.Egitmen;
        bool isMerchant = currentNpc.Role == NpcRole.Tuccar;
        bool isDiceMaster = currentNpc.Role == NpcRole.ZarUstasi;

        if (trainerRoot != null) trainerRoot.SetActive(isTrainer);
        if (merchantRoot != null) merchantRoot.SetActive(isMerchant);
        if (diceMasterRoot != null) diceMasterRoot.SetActive(isDiceMaster);

        if (isTrainer) RefreshTrainer(progress);
        else if (isMerchant) RefreshMerchant(progress);
        else if (isDiceMaster) RefreshDiceMaster(progress);

        BaglaGezinme();
        if (tercihOdak != null) OdaklaVarsayilan(tercihOdak);
    }

    private void RefreshTrainer(PlayerProgress progress)
    {
        GameBalance balance = GameBalance.Get();
        PlayerLoadout loadout = PlayerLoadout.Instance;
        int maxLevel = Mathf.Max(1, balance.StatMaxLevel);
        int shards = progress != null ? progress.Shards : 0;
        bool hasSpareBag = loadout != null && loadout.Has(ItemId.SpareDiceBag);

        for (int i = 0; i < statRows.Length; i++)
        {
            StatRowView row = statRows[i];
            if (row == null) continue;

            int level = progress != null ? progress.GetStat(row.Stat) : 0;
            int cost = progress != null ? progress.StatCost(row.Stat) : balance.StatCost(level);
            bool atMax = cost < 0 || level >= maxLevel;
            bool canAfford = !atMax && shards >= cost;

            row.NameLevelLabel.text = PlayerProgress.StatName(row.Stat) + "  ·  Sv. " + level + " / " + maxLevel;
            row.EffectLabel.text = StatEtkiOnizlemeMetni(row.Stat, level, maxLevel, hasSpareBag, balance);
            row.EffectLabel.color = atMax ? UiKit.TextDim : UiKit.Text;

            if (atMax)
            {
                UiKit.FiyatRozetiDurumYaz(row.PriceBadgeText, "Azami", UiKit.TextDim, UiKit.PanelBorder);
                UiKit.DugmeEtkinAyarla(row.Button, false);
                if (row.ButtonLabel != null)
                {
                    row.ButtonLabel.text = "Azami";
                    row.ButtonLabel.color = UiKit.Locked;
                }
            }
            else if (canAfford)
            {
                UiKit.FiyatRozetiGuncelle(row.PriceBadgeText, cost, shards, row.Button, true);
                if (row.ButtonLabel != null)
                {
                    row.ButtonLabel.text = "Geliştir";
                    row.ButtonLabel.color = UiKit.Gold;
                }
            }
            else
            {
                int eksik = Mathf.Max(1, cost - shards);
                UiKit.FiyatRozetiGuncelle(row.PriceBadgeText, cost, shards, row.Button, true);
                if (row.ButtonLabel != null)
                {
                    row.ButtonLabel.text = eksik + " Kırıntı eksik";
                    row.ButtonLabel.color = UiKit.Text;
                }
            }
        }
    }

    private void RefreshMerchant(PlayerProgress progress)
    {
        PlayerLoadout loadout = PlayerLoadout.Instance;
        int ownedCount = loadout != null ? loadout.Count : 0;
        int maxSlots = loadout != null ? loadout.Slots : 6;

        if (merchantCountLabel != null)
        {
            merchantCountLabel.text = "Sahip Olunan Eşyalar: " + ownedCount + " / " + maxSlots;
        }

        ItemDatabase db = ItemDatabase.Current;
        IReadOnlyList<ItemData> allItems = db != null ? db.All : null;

        int validCount = 0;
        if (allItems != null)
        {
            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i] != null) validCount++;
            }
        }

        if (validCount == 0)
        {
            for (int i = 0; i < itemCards.Count; i++)
            {
                itemCards[i].Root.SetActive(false);
            }
            if (merchantEmptyLabel != null) merchantEmptyLabel.gameObject.SetActive(true);
            return;
        }

        if (merchantEmptyLabel != null) merchantEmptyLabel.gameObject.SetActive(false);

        EnsureItemCards(validCount);

        int cols = Mathf.Max(1, merchantColumns);
        int rows = Mathf.CeilToInt((float)validCount / cols);
        float kartW = EtkinKartGenislik;
        float kartH = EtkinKartYukseklik;
        float kartAralik = EtkinKartAralik;
        float totalW = cols * kartW + (cols - 1) * kartAralik;
        float totalH = rows * kartH + (rows - 1) * kartAralik;
        float startX = -totalW * 0.5f + kartW * 0.5f;
        float startY = totalH * 0.5f - kartH * 0.5f;

        int shards = progress != null ? progress.Shards : 0;
        bool slotsFull = loadout != null && loadout.IsFull;

        int slot = 0;
        for (int i = 0; i < allItems.Count; i++)
        {
            ItemData item = allItems[i];
            if (item == null) continue;

            ItemCardView card = itemCards[slot];
            card.Root.SetActive(true);
            card.BoundItem = item;

            int col = slot % cols;
            int row = slot / cols;
            card.Rect.anchoredPosition = new Vector2(
                startX + col * (kartW + kartAralik),
                startY - row * (kartH + kartAralik));

            PopulateItemCard(card, item, progress, loadout, shards, slotsFull);
            slot++;
        }

        for (int i = slot; i < itemCards.Count; i++)
        {
            itemCards[i].BoundItem = null;
            itemCards[i].Root.SetActive(false);
        }
    }

    private void PopulateItemCard(
        ItemCardView card,
        ItemData item,
        PlayerProgress progress,
        PlayerLoadout loadout,
        int shards,
        bool slotsFull)
    {
        bool owned = loadout != null && loadout.Owns(item);
        bool meetsReq = item.MeetsRequirement;
        bool canAfford = shards >= item.Price;

        card.NameLabel.text = string.IsNullOrEmpty(item.DisplayName) ? item.Id : item.DisplayName;
        card.EffectLabel.text = item.EffectText ?? string.Empty;
        card.PreviewLabel.text = EsyaEtkiOnizlemeMetni(item, progress, loadout, owned);

        string statAdi = PlayerProgress.StatName(item.RequiredStat);
        int mevcutStat = progress != null ? progress.GetStat(item.RequiredStat) : 0;
        string shortReq = "Şart: " + statAdi + " " + item.RequiredLevel;

        if (owned)
        {
            card.Group.alpha = 1f;
            card.Border.color = UiKit.Gold;
            card.Fill.color = UiKit.Bg;
            card.AccentStrip.color = item.Color;
            card.NameLabel.color = UiKit.Text;
            card.EffectLabel.color = UiKit.TextDim;
            card.PreviewLabel.color = UiKit.Gold;
            card.RequirementLabel.text = item.RequiredLevel > 0 ? shortReq : "Kuşanıldı";
            card.RequirementLabel.color = UiKit.TextDim;

            UiKit.FiyatRozetiDurumYaz(card.PriceBadgeText, "Sahipsin", UiKit.Gold, UiKit.Gold);
            UiKit.DugmeEtkinAyarla(card.BuyButton, false);
            if (card.BuyButtonLabel != null)
            {
                card.BuyButtonLabel.text = "Sahipsin";
                card.BuyButtonLabel.color = UiKit.Gold;
            }
            return;
        }

        if (!meetsReq)
        {
            card.Group.alpha = 0.64f;
            card.Border.color = UiKit.PanelBorder;
            card.Fill.color = dimFillColor;
            card.AccentStrip.color = Color.Lerp(item.Color, UiKit.Locked, 0.7f);
            card.NameLabel.color = UiKit.TextDim;
            card.EffectLabel.color = UiKit.TextDim;
            card.PreviewLabel.color = UiKit.TextDim;
            card.RequirementLabel.text = "Kilitli: " + statAdi + " " + mevcutStat + "/" + item.RequiredLevel;
            card.RequirementLabel.color = UiKit.Danger;

            UiKit.FiyatRozetiGuncelle(card.PriceBadgeText, item.Price, shards, null, true);
            UiKit.DugmeEtkinAyarla(card.BuyButton, false);
            if (card.BuyButtonLabel != null)
            {
                card.BuyButtonLabel.text = "Kilitli (" + statAdi + " " + item.RequiredLevel + ")";
                card.BuyButtonLabel.color = UiKit.Locked;
            }
            return;
        }

        if (slotsFull)
        {
            card.Group.alpha = 0.78f;
            card.Border.color = UiKit.PanelBorder;
            card.Fill.color = dimFillColor;
            card.AccentStrip.color = item.Color;
            card.NameLabel.color = UiKit.Text;
            card.EffectLabel.color = UiKit.TextDim;
            card.PreviewLabel.color = UiKit.TextDim;
            card.RequirementLabel.text = "Eşya yuvaların dolu";
            card.RequirementLabel.color = UiKit.Danger;

            UiKit.FiyatRozetiGuncelle(card.PriceBadgeText, item.Price, shards, null, true);
            UiKit.DugmeEtkinAyarla(card.BuyButton, false);
            if (card.BuyButtonLabel != null)
            {
                card.BuyButtonLabel.text = "Yuvalar Dolu";
                card.BuyButtonLabel.color = UiKit.Locked;
            }
            return;
        }

        card.Group.alpha = 1f;
        card.Border.color = UiKit.PanelBorder;
        card.Fill.color = UiKit.Bg;
        card.AccentStrip.color = item.Color;
        card.NameLabel.color = UiKit.Text;
        card.EffectLabel.color = UiKit.TextDim;
        card.PreviewLabel.color = UiKit.Gold;
        card.RequirementLabel.text = item.RequiredLevel > 0 ? shortReq : string.Empty;
        card.RequirementLabel.color = UiKit.TextDim;

        if (canAfford)
        {
            UiKit.FiyatRozetiGuncelle(card.PriceBadgeText, item.Price, shards, card.BuyButton, true);
            if (card.BuyButtonLabel != null)
            {
                card.BuyButtonLabel.text = "Satın al";
                card.BuyButtonLabel.color = UiKit.Gold;
            }
        }
        else
        {
            int eksik = Mathf.Max(1, item.Price - shards);
            UiKit.FiyatRozetiGuncelle(card.PriceBadgeText, item.Price, shards, card.BuyButton, true);
            if (card.BuyButtonLabel != null)
            {
                card.BuyButtonLabel.text = eksik + " Kırıntı eksik";
                card.BuyButtonLabel.color = UiKit.Text;
            }
        }
    }

    private void RefreshDiceMaster(PlayerProgress progress)
    {
        GameBalance balance = GameBalance.Get();
        PlayerLoadout loadout = PlayerLoadout.Instance;
        int currentTier = progress != null ? progress.FaceTier : 0;
        int currentFaces = progress != null ? progress.FaceCount : Mathf.Max(4, balance.FaceCountForTier(0));
        int maxTier = Mathf.Max(0, balance.MaxFaceTier);
        int nextTier = currentTier + 1;
        int nextFaces = balance.FaceCountForTier(nextTier);
        int nextCost = progress != null ? progress.NextFaceCost : balance.FaceUpgradeCost(nextTier);
        int shards = progress != null ? progress.Shards : 0;

        bool atMax = currentTier >= maxTier || nextFaces <= 0 || nextCost < 0;
        bool canAfford = !atMax && shards >= nextCost;

        if (currentFaceLabel != null)
        {
            currentFaceLabel.text = "Şu an: d" + currentFaces;
        }

        if (atMax)
        {
            if (nextFaceLabel != null) nextFaceLabel.gameObject.SetActive(false);
            if (faceImpactLabel != null) faceImpactLabel.gameObject.SetActive(false);
            if (faceMaxInfoLabel != null) faceMaxInfoLabel.gameObject.SetActive(true);

            UiKit.FiyatRozetiDurumYaz(facePriceBadgeText, "Azami (d" + currentFaces + ")", UiKit.Gold, UiKit.Gold);
            UiKit.DugmeEtkinAyarla(carveButton, false);
            if (carveButtonLabel != null)
            {
                carveButtonLabel.text = "Azami";
                carveButtonLabel.color = UiKit.Locked;
            }
        }
        else
        {
            if (nextFaceLabel != null)
            {
                nextFaceLabel.gameObject.SetActive(true);
                nextFaceLabel.text = "d" + currentFaces + " → d" + nextFaces + ": en yüksek atış " + currentFaces + " → " + nextFaces;
            }

            if (faceImpactLabel != null)
            {
                faceImpactLabel.gameObject.SetActive(true);
                int guc = progress != null ? progress.Strength : 1;
                bool hancer = loadout != null && loadout.Has(ItemId.RustyDagger);
                bool kilic = loadout != null && loadout.Has(ItemId.PlainSword);
                bool tilsim = loadout != null && loadout.Has(ItemId.LuckCharm);

                float eskiCarpan = CombatModifiers.ZarCarpaniHesapla(currentFaces, balance);
                float yeniCarpan = CombatModifiers.ZarCarpaniHesapla(nextFaces, balance);
                int eskiKritik = CombatModifiers.AtisHasariOnizle(guc, currentFaces, currentFaces, hancer, kilic, tilsim, balance);
                int yeniKritik = CombatModifiers.AtisHasariOnizle(guc, nextFaces, nextFaces, hancer, kilic, tilsim, balance);

                faceImpactLabel.text =
                    "En yüksek zar çarpanı ×" + OndalikYaz(eskiCarpan) + " → ×" + OndalikYaz(yeniCarpan)
                    + "  ·  Kritik hasar " + eskiKritik + " → " + yeniKritik;
            }

            if (faceMaxInfoLabel != null) faceMaxInfoLabel.gameObject.SetActive(false);

            if (canAfford)
            {
                UiKit.FiyatRozetiGuncelle(facePriceBadgeText, nextCost, shards, carveButton, true);
                if (carveButtonLabel != null)
                {
                    carveButtonLabel.text = "Zar Oy (d" + currentFaces + " → d" + nextFaces + ")";
                    carveButtonLabel.color = UiKit.Gold;
                }
            }
            else
            {
                int eksik = Mathf.Max(1, nextCost - shards);
                UiKit.FiyatRozetiGuncelle(facePriceBadgeText, nextCost, shards, carveButton, true);
                if (carveButtonLabel != null)
                {
                    carveButtonLabel.text = eksik + " Kırıntı eksik";
                    carveButtonLabel.color = UiKit.Text;
                }
            }
        }

        // Kademe sırası (d4 d6 d8 d10 d12 d20)
        int tierCount = maxTier + 1;
        EnsureFaceBadges(tierCount);

        float rozetW = EtkinRozetGenislik;
        float totalW = tierCount * rozetW + (tierCount - 1) * tierBadgeGap;
        float startX = -totalW * 0.5f + rozetW * 0.5f;

        for (int i = 0; i < faceBadges.Count; i++)
        {
            FaceTierBadgeView badge = faceBadges[i];
            bool active = i < tierCount;
            badge.Root.SetActive(active);
            if (!active) continue;

            int faces = balance.FaceCountForTier(i);
            badge.Rect.anchoredPosition = new Vector2(startX + i * (rozetW + tierBadgeGap), 0f);
            badge.Label.text = faces > 0 ? "d" + faces : "-";

            bool owned = i <= currentTier;
            bool isCurrent = i == currentTier;

            if (isCurrent)
            {
                badge.Border.color = UiKit.Gold;
                badge.Fill.color = activeGoldFill;
                badge.Label.color = UiKit.Gold;
            }
            else if (owned)
            {
                badge.Border.color = UiKit.Gold;
                badge.Fill.color = UiKit.Bg;
                badge.Label.color = UiKit.Gold;
            }
            else
            {
                badge.Border.color = UiKit.PanelBorder;
                badge.Fill.color = dimFillColor;
                badge.Label.color = UiKit.Locked;
            }
        }
    }

    private void BaglaGezinme()
    {
        navBuffer.Clear();
        if (currentNpc == null)
        {
            defaultSelectable = closeButton;
            return;
        }

        if (currentNpc.Role == NpcRole.Egitmen)
        {
            for (int i = 0; i < statRows.Length; i++)
            {
                if (statRows[i] != null && statRows[i].Button != null)
                {
                    navBuffer.Add(statRows[i].Button);
                }
            }
            if (closeButton != null) navBuffer.Add(closeButton);
            defaultSelectable = UiKit.GezinmeBagla(navBuffer, true, true);
            return;
        }

        if (currentNpc.Role == NpcRole.Tuccar)
        {
            for (int i = 0; i < itemCards.Count; i++)
            {
                ItemCardView card = itemCards[i];
                if (card == null || !card.Root.activeSelf) continue;
                navBuffer.Add(card.BuyButton);
            }
            defaultSelectable = UiKit.GezinmeBaglaIzgara(navBuffer, Mathf.Max(1, merchantColumns), closeButton);
            return;
        }

        if (carveButton != null) navBuffer.Add(carveButton);
        if (closeButton != null) navBuffer.Add(closeButton);
        defaultSelectable = UiKit.GezinmeBagla(navBuffer, true, true);
    }

    private void OdaklaVarsayilan(Selectable tercih)
    {
        if (tercih != null && tercih.gameObject.activeInHierarchy && tercih.IsInteractable())
        {
            UiKit.Sec(tercih);
            return;
        }

        if (defaultSelectable != null && defaultSelectable.gameObject.activeInHierarchy && defaultSelectable.IsInteractable())
        {
            UiKit.Sec(defaultSelectable);
        }
        else if (closeButton != null)
        {
            UiKit.Sec(closeButton);
        }
    }

    // =====================================================================
    // Düğme İşleyicileri
    // =====================================================================

    private void OnUpgradeStatClicked(StatType stat)
    {
        if (!isOpen || currentNpc == null) return;

        PlayerProgress progress = PlayerProgress.Instance;
        if (progress == null) return;

        int cost = progress.StatCost(stat);
        if (cost < 0) return;

        if (progress.Shards < cost)
        {
            EmitSpeak(currentNpc.RandomPoor());
            return;
        }

        GameBalance balance = GameBalance.Get();
        PlayerLoadout loadout = PlayerLoadout.Instance;
        int oncekiSeviye = progress.GetStat(stat);
        bool hasSpareBag = loadout != null && loadout.Has(ItemId.SpareDiceBag);
        string onayOzet = StatEtkiOnizlemeMetni(stat, oncekiSeviye, Mathf.Max(1, balance.StatMaxLevel), hasSpareBag, balance);

        if (progress.TryBuyStat(stat))
        {
            if (stat == StatType.Endurance && DiceManager.Instance != null)
            {
                DiceManager.Instance.RefillToMax();
            }

            AudioManager.Cal(SesId.SatinAlma);
            OnayGoster("Geliştirildi! " + onayOzet);
            EmitSpeak(currentNpc.RandomPurchase());

            Selectable kaynakDugme = StatDugmesiBul(stat);
            Refresh(kaynakDugme);
        }
    }

    private void OnBuyItemClicked(ItemData item)
    {
        if (!isOpen || currentNpc == null || item == null) return;

        PlayerLoadout loadout = PlayerLoadout.Instance;
        if (loadout == null) return;

        if (loadout.Owns(item) || !item.MeetsRequirement || loadout.IsFull)
        {
            Refresh(null);
            return;
        }

        PlayerProgress progress = PlayerProgress.Instance;
        if (progress != null && progress.Shards < item.Price)
        {
            EmitSpeak(currentNpc.RandomPoor());
            return;
        }

        string etkiOzet = EsyaEtkiOnizlemeMetni(item, progress, loadout, false);

        if (loadout.TryBuy(item, out string reason))
        {
            if (item.Effect == ItemId.SpareDiceBag && DiceManager.Instance != null)
            {
                DiceManager.Instance.RefillToMax();
            }

            AudioManager.Cal(SesId.SatinAlma);
            OnayGoster("Satın alındı: " + item.DisplayName + " (" + etkiOzet + ")");
            EmitSpeak(currentNpc.RandomPurchase());
            Refresh(null);
            OdaklaVarsayilan(null);
            return;
        }

        if (progress != null && progress.Shards < item.Price)
        {
            EmitSpeak(currentNpc.RandomPoor());
        }
        else if (!string.IsNullOrEmpty(reason) && PrototipHud.Instance != null)
        {
            PrototipHud.Instance.ShowMessage(reason, 2f);
        }

        Refresh(null);
    }

    private void OnCarveFaceClicked()
    {
        if (!isOpen || currentNpc == null) return;

        PlayerProgress progress = PlayerProgress.Instance;
        if (progress == null) return;

        int cost = progress.NextFaceCost;
        if (cost < 0) return;

        if (progress.Shards < cost)
        {
            EmitSpeak(currentNpc.RandomPoor());
            return;
        }

        int eskiYuz = progress.FaceCount;

        if (progress.TryUpgradeFace())
        {
            int yeniYuz = progress.FaceCount;
            AudioManager.Cal(SesId.SatinAlma);
            OnayGoster("Zar oyuldu! d" + eskiYuz + " → d" + yeniYuz + " (en yüksek atış " + eskiYuz + " → " + yeniYuz + ")");
            EmitSpeak(currentNpc.RandomPurchase());
            Refresh(carveButton);
        }
    }

    // =====================================================================
    // Somut Etki Hesaplama ve Yardımcılar (gerçek formülleri kullanır)
    // =====================================================================

    private static string StatEtkiOnizlemeMetni(
        StatType stat,
        int mevcutSeviye,
        int maxSeviye,
        bool yedekZarKesesiVar,
        GameBalance balance)
    {
        bool tavanda = mevcutSeviye >= maxSeviye;
        int sonraki = mevcutSeviye + 1;
        string ad = PlayerProgress.StatName(stat);

        switch (stat)
        {
            case StatType.Strength:
            {
                int eskiHasar = CombatModifiers.EtkinTabanHasar(mevcutSeviye, balance);
                if (tavanda) return ad + " " + mevcutSeviye + ": taban hasar " + eskiHasar + " (azami)";
                int yeniHasar = CombatModifiers.EtkinTabanHasar(sonraki, balance);
                return ad + " " + mevcutSeviye + " → " + sonraki + ": hasar " + eskiHasar + " → " + yeniHasar;
            }

            case StatType.Agility:
            {
                int eskiYuzde = Mathf.RoundToInt(CombatModifiers.CeviklikHizCarpani(mevcutSeviye, balance) * 100f);
                if (tavanda) return ad + " " + mevcutSeviye + ": zar hızı %" + eskiYuzde + " (azami)";
                int yeniYuzde = Mathf.RoundToInt(CombatModifiers.CeviklikHizCarpani(sonraki, balance) * 100f);
                return ad + " " + mevcutSeviye + " → " + sonraki + ": zar hızı %" + eskiYuzde + " → %" + yeniYuzde;
            }

            case StatType.Intellect:
            {
                int eskiYuzde = Mathf.RoundToInt(CombatModifiers.ZekaDonmeSuresiCarpani(mevcutSeviye, balance) * 100f);
                if (tavanda) return ad + " " + mevcutSeviye + ": dönme süresi %" + eskiYuzde + " (azami)";
                int yeniYuzde = Mathf.RoundToInt(CombatModifiers.ZekaDonmeSuresiCarpani(sonraki, balance) * 100f);
                if (yeniYuzde == eskiYuzde)
                {
                    return ad + " " + mevcutSeviye + " → " + sonraki + ": dönme süresi %" + eskiYuzde + " (alt sınır, şart açar)";
                }
                return ad + " " + mevcutSeviye + " → " + sonraki + ": dönme süresi %" + eskiYuzde + " → %" + yeniYuzde;
            }

            default:
            {
                int eskiZar = DiceManager.AzamiZarOnizle(mevcutSeviye, yedekZarKesesiVar, balance);
                int ustSinir = DiceManager.EtkinZarUstSiniri(balance);
                if (tavanda) return ad + " " + mevcutSeviye + ": zar sayısı " + eskiZar + " (azami)";

                int yeniZar = DiceManager.AzamiZarOnizle(sonraki, yedekZarKesesiVar, balance);
                if (yeniZar > eskiZar)
                {
                    return ad + " " + mevcutSeviye + " → " + sonraki + ": zar sayısı " + eskiZar + " → " + yeniZar;
                }

                if (eskiZar >= ustSinir)
                {
                    return ad + " " + mevcutSeviye + " → " + sonraki + ": zar sayısı " + eskiZar + " (tavan, şart açar)";
                }

                int adim = DiceManager.EtkinDayaniklilikAdimi(balance);
                int sonrakiEsik = ((mevcutSeviye / adim) + 1) * adim;
                int kalan = Mathf.Max(1, sonrakiEsik - sonraki);
                return ad + " " + mevcutSeviye + " → " + sonraki + ": zar sayısı " + eskiZar + " (" + kalan + " sv sonra " + (eskiZar + 1) + ")";
            }
        }
    }

    private static string EsyaEtkiOnizlemeMetni(ItemData item, PlayerProgress progress, PlayerLoadout loadout, bool sahip)
    {
        if (item == null) return string.Empty;

        GameBalance balance = GameBalance.Get();
        int guc = progress != null ? progress.Strength : 1;
        int ceviklik = progress != null ? progress.Agility : 1;
        int zeka = progress != null ? progress.Intellect : 1;
        int dayaniklilik = progress != null ? progress.Endurance : 1;
        int yuz = progress != null ? progress.FaceCount : Mathf.Max(4, balance.FaceCountForTier(0));

        bool hancer = loadout != null && loadout.Has(ItemId.RustyDagger);
        bool kilic = loadout != null && loadout.Has(ItemId.PlainSword);
        bool eldiven = loadout != null && loadout.Has(ItemId.SwiftGauntlet);
        bool kese = loadout != null && loadout.Has(ItemId.SpareDiceBag);
        bool tilsim = loadout != null && loadout.Has(ItemId.LuckCharm);
        bool yuzuk = loadout != null && loadout.Has(ItemId.BoneRing);

        switch (item.Effect)
        {
            case ItemId.RustyDagger:
            {
                if (sahip)
                {
                    int aktif = CombatModifiers.AtisHasariOnizle(guc, 1, yuz, true, kilic, tilsim, balance);
                    return "Etkin · 1 atışta hasar " + aktif;
                }
                int once = CombatModifiers.AtisHasariOnizle(guc, 1, yuz, false, kilic, tilsim, balance);
                int sonra = CombatModifiers.AtisHasariOnizle(guc, 1, yuz, true, kilic, tilsim, balance);
                return "Taban hasar " + once + " → " + sonra;
            }

            case ItemId.PlainSword:
            {
                int hedefYuz = Mathf.Max(2, yuz - 1);
                if (sahip)
                {
                    int aktif = CombatModifiers.AtisHasariOnizle(guc, hedefYuz, yuz, hancer, true, tilsim, balance);
                    return "Etkin · " + hedefYuz + " atışta hasar " + aktif;
                }
                int once = CombatModifiers.AtisHasariOnizle(guc, hedefYuz, yuz, hancer, false, tilsim, balance);
                int sonra = CombatModifiers.AtisHasariOnizle(guc, hedefYuz, yuz, hancer, true, tilsim, balance);
                return hedefYuz + " atışta hasar " + once + " → " + sonra;
            }

            case ItemId.SwiftGauntlet:
            {
                if (sahip)
                {
                    int aktif = Mathf.RoundToInt(CombatModifiers.HizCarpaniOnizle(ceviklik, true, yuzuk, balance) * 100f);
                    return "Etkin · zar hızı %" + aktif;
                }
                int once = Mathf.RoundToInt(CombatModifiers.HizCarpaniOnizle(ceviklik, false, yuzuk, balance) * 100f);
                int sonra = Mathf.RoundToInt(CombatModifiers.HizCarpaniOnizle(ceviklik, true, yuzuk, balance) * 100f);
                return "Zar hızı %" + once + " → %" + sonra;
            }

            case ItemId.SpareDiceBag:
            {
                if (sahip)
                {
                    int aktif = DiceManager.AzamiZarOnizle(dayaniklilik, true, balance);
                    return "Etkin · zar sayısı " + aktif;
                }
                int once = DiceManager.AzamiZarOnizle(dayaniklilik, false, balance);
                int sonra = DiceManager.AzamiZarOnizle(dayaniklilik, true, balance);
                return once == sonra
                    ? "Zar sayısı " + once + " (azami sınırda)"
                    : "Zar sayısı " + once + " → " + sonra;
            }

            case ItemId.EmberStone:
            {
                CombatModifiers cm = CombatModifiers.Instance;
                int tikHasar = cm != null ? cm.BurnDamagePerTick : 10;
                float sure = cm != null ? cm.BurnDuration : 3f;
                float aralik = cm != null ? Mathf.Max(0.1f, cm.BurnInterval) : 1f;
                int toplam = Mathf.RoundToInt(sure / aralik) * tikHasar;
                return (sahip ? "Etkin · +" : "Vuruşta +") + toplam + " yanma (" + Mathf.RoundToInt(sure) + " sn)";
            }

            case ItemId.LuckCharm:
            {
                int once = CombatModifiers.KritikEsigiOnizle(yuz, false);
                int sonra = CombatModifiers.KritikEsigiOnizle(yuz, true);
                return sahip
                    ? "Etkin · kritik eşiği " + sonra + "+"
                    : "Kritik eşiği " + once + " → " + sonra + "+";
            }

            case ItemId.BoneRing:
            {
                if (sahip)
                {
                    int hiz = Mathf.RoundToInt(CombatModifiers.HizCarpaniOnizle(ceviklik, eldiven, true, balance) * 100f);
                    int donme = Mathf.RoundToInt(CombatModifiers.DonmeCarpaniOnizle(zeka, true, balance) * 100f);
                    return "Etkin · hız %" + hiz + " · dönme %" + donme;
                }
                int hizOnce = Mathf.RoundToInt(CombatModifiers.HizCarpaniOnizle(ceviklik, eldiven, false, balance) * 100f);
                int hizSonra = Mathf.RoundToInt(CombatModifiers.HizCarpaniOnizle(ceviklik, eldiven, true, balance) * 100f);
                int donmeOnce = Mathf.RoundToInt(CombatModifiers.DonmeCarpaniOnizle(zeka, false, balance) * 100f);
                int donmeSonra = Mathf.RoundToInt(CombatModifiers.DonmeCarpaniOnizle(zeka, true, balance) * 100f);
                return "Hız %" + hizOnce + "→%" + hizSonra + " · Dönme %" + donmeOnce + "→%" + donmeSonra;
            }

            default:
                return item.EffectText ?? string.Empty;
        }
    }

    private static string RolAciklamasi(NpcData npc)
    {
        if (npc == null) return string.Empty;

        switch (npc.Role)
        {
            case NpcRole.Egitmen:
                return "Kader Kırıntısı harcayarak kalıcı statlarını yükselt; yeni eşya ve Lütuf şartlarını aç.";
            case NpcRole.Tuccar:
                return "Koşular arasında kalıcı olan pasif eşyalar satın al; alınan eşyalar anında etkinleşir.";
            case NpcRole.ZarUstasi:
                return "Zarının yüz sayısını kalıcı olarak artır; en yüksek atışını ve kritik hasarını büyüt.";
            default:
                return npc.Title ?? string.Empty;
        }
    }

    private Selectable StatDugmesiBul(StatType stat)
    {
        for (int i = 0; i < statRows.Length; i++)
        {
            if (statRows[i] != null && statRows[i].Stat == stat) return statRows[i].Button;
        }
        return null;
    }

    private void OnayGoster(string mesaj)
    {
        if (string.IsNullOrEmpty(mesaj)) return;
        if (confirmLabel != null) confirmLabel.text = mesaj;
        if (confirmGroup != null) confirmGroup.alpha = 1f;
        confirmTimeLeft = Mathf.Max(0.8f, confirmDisplayDuration);
    }

    private void EmitSpeak(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        if (footerQuoteLabel != null) footerQuoteLabel.text = "\"" + line + "\"";
        OnSpeak?.Invoke(line);
    }

    private void GizleAninda()
    {
        if (backdropGroup != null)
        {
            backdropGroup.alpha = 0f;
            backdropGroup.interactable = false;
            backdropGroup.blocksRaycasts = false;
        }
        if (windowRect != null) windowRect.localScale = Vector3.one;
        if (backdropRoot != null) backdropRoot.SetActive(false);
    }

    private static string OndalikYaz(float deger)
    {
        return deger.ToString("0.0#", CultureInfo.InvariantCulture).Replace('.', ',');
    }

    private static void ClearEventSystemSelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
