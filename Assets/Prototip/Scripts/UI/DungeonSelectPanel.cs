using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Lobideki Zindan Kapısı seçim paneli (UGUI + TextMeshPro, çalışma zamanında <see cref="UiKit"/> ile kurulur).
/// Her diyar için bir sütun ve diyar içinde 3x3 düzeninde 9 zindan düğmesi gösterir; seçili ya da
/// üzerine gelinen her zindanın diyarını, adını, tamamlandı/kilitli durumunu, kilit nedenini,
/// önerilen güç/zorluğunu ve ödül ipucunu alt bilgi şeridinde sergiler. Oyun koluyla tam gezinir.
/// </summary>
public class DungeonSelectPanel : MonoBehaviour
{
    private const int DungeonsPerRealm = 9;
    private const int GridColumns = 3;
    private const int GridRows = 3;
    private const int DiceMasterIndex = 7;
    private const int BossDungeonIndex = 8;

    /// <summary>Sahnedeki tek örnek. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static DungeonSelectPanel Instance { get; private set; }

    [Header("Referanslar")]
    [SerializeField, Tooltip("Seçilen zindanı başlatacak zindan yöneticisi.")]
    private DungeonManager dungeon;

    [Header("Canvas ve Yerleşim (1920x1080)")]
    [SerializeField, Tooltip("Panel Canvas sıralama önceliği (HUD ve sandık üstünde, ölüm ekranı altında).")]
    private int canvasSortOrder = 110;
    [SerializeField, Tooltip("Ana pencere yüksekliği (piksel).")]
    private float windowHeight = 940f;
    [SerializeField, Tooltip("Bir diyar sütununun genişliği (piksel).")]
    private float columnWidth = 768f;
    [SerializeField, Tooltip("Diyar sütunları arasındaki yatay boşluk (piksel).")]
    private float columnGap = 36f;
    [SerializeField, Tooltip("Ana pencerenin yatay iç boşluğu (piksel).")]
    private float windowHorizontalPadding = 40f;
    [SerializeField, Tooltip("Zindan düğmesinin genişliği (piksel).")]
    private float cellWidth = 236f;
    [SerializeField, Tooltip("Zindan düğmesinin yüksekliği (piksel).")]
    private float cellHeight = 114f;
    [SerializeField, Tooltip("3x3 ızgaradaki düğmeler arası boşluk (piksel).")]
    private float cellGap = 14f;
    [SerializeField, Tooltip("Kenarlık kalınlığı (piksel).")]
    private float borderThickness = 2.5f;
    [SerializeField, Range(0.1f, 1f), Tooltip("Kilitli diyar sütununun başlık/çerçeve solukluk oranı.")]
    private float lockedRealmAlpha = 0.72f;

    [Header("Renkler")]
    [SerializeField, Tooltip("9. (Boss) zindan düğmesinin koyu kırmızı kenar rengi.")]
    private Color bossBorderColor = new Color(0.56f, 0.14f, 0.14f, 1f);
    [SerializeField, Tooltip("Tamamlanan zindan durum metni rengi.")]
    private Color completedStatusColor = new Color(0.52f, 0.74f, 0.56f, 1f);
    [SerializeField, Tooltip("Kilitli düğme dolgu rengi.")]
    private Color lockedFillColor = new Color(0.10f, 0.10f, 0.13f, 0.90f);

    private sealed class DungeonButtonView
    {
        public Image Border;
        public Image Fill;
        public Button Button;
        public TextMeshProUGUI TagLabel;
        public TextMeshProUGUI CodeLabel;
        public TextMeshProUGUI StatusLabel;
        public RealmData BoundRealm;
        public DungeonData BoundData;
        public int RealmIndex;
        public int DungeonIndex;
        public bool Unlocked;
        public bool Completed;
        public bool IsBoss;
        public bool IsNextTarget;
        public Color BaseBorderColor;
        public string LockReason;
        public string DifficultyText;
        public string RewardHint;
        public int RecommendedStrength;
    }

    private sealed class RealmColumnView
    {
        public GameObject Root;
        public RectTransform Rect;
        public CanvasGroup Group;
        public TextMeshProUGUI TitleLabel;
        public TextMeshProUGUI SubtitleLabel;
        public DungeonButtonView[] Cells;
    }

    /// <summary>Zindan hücresine fareyle gelindiğinde veya oyun koluyla odaklanıldığında bilgi şeridini günceller.</summary>
    private sealed class CellFocusRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private Action<DungeonButtonView, bool> callback;
        private DungeonButtonView cell;

        public void Bind(DungeonButtonView targetCell, Action<DungeonButtonView, bool> onFocusChanged)
        {
            cell = targetCell;
            callback = onFocusChanged;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            callback?.Invoke(cell, true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            callback?.Invoke(cell, false);
        }

        public void OnSelect(BaseEventData eventData)
        {
            callback?.Invoke(cell, true);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            callback?.Invoke(cell, false);
        }
    }

    private readonly List<RealmColumnView> columnViews = new List<RealmColumnView>(2);
    private readonly List<Selectable> navGridBuffer = new List<Selectable>(18);

    private Canvas canvas;
    private GameObject backdropRoot;
    private CanvasGroup backdropGroup;
    private RectTransform windowRect;
    private RectTransform columnsContainer;
    private TextMeshProUGUI emptyStateLabel;
    private Button closeButton;

    // Seçili zindan detay şeridi
    private Image detailBorder;
    private TextMeshProUGUI detailTitleLabel;
    private TextMeshProUGUI detailStatusLabel;
    private TextMeshProUGUI detailDifficultyLabel;
    private TextMeshProUGUI detailRewardLabel;

    private DungeonButtonView activeInspectCell;
    private Selectable defaultSelectable;
    private bool isOpen;

    private float EtkinPencereYukseklik => Mathf.Max(920f, windowHeight);
    private float EtkinSutunGenislik => Mathf.Max(748f, columnWidth);
    private float EtkinSutunAralik => Mathf.Max(32f, columnGap);
    private float EtkinHucreGenislik => Mathf.Max(228f, cellWidth);
    private float EtkinHucreYukseklik => Mathf.Max(108f, cellHeight);
    private float EtkinHucreAralik => Mathf.Max(12f, cellGap);

    /// <summary>Zindan seçim paneli şu anda açık mı?</summary>
    public bool IsOpen => isOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        ResolveReferences();
        BuildUi();
        GizleAninda();
    }

    private void Start()
    {
        ResolveReferences();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (isOpen)
        {
            isOpen = false;
            GamePause.ForceResume();
        }

        if (canvas != null) Destroy(canvas.gameObject);
    }

    /// <summary>Zindan seçim panelini animasyon ve sesle açar, oyunu duraklatır.</summary>
    public void Open()
    {
        if (isOpen) return;

        ResolveReferences();
        if (canvas == null) BuildUi();

        RefreshContent();

        isOpen = true;
        GamePause.Set(true);
        UiKit.Ac(backdropGroup, windowRect, UiKit.PanelGecisSuresi, true);

        if (defaultSelectable != null)
        {
            UiKit.Sec(defaultSelectable);
        }
    }

    /// <summary>Paneli animasyon ve sesle kapatır, oyunu devam ettirir.</summary>
    public void Close()
    {
        if (!isOpen) return;

        isOpen = false;
        defaultSelectable = null;
        activeInspectCell = null;

        ClearEventSystemSelection();
        GamePause.Set(false);
        UiKit.Kapat(backdropGroup, windowRect, UiKit.PanelGecisSuresi, true);
    }

    private void Update()
    {
        if (!isOpen) return;

        // Açılma karesindeki aynı tuş basımını yok say.
        if (GamePause.ChangedThisFrame) return;

        if (UiKit.GeriTusuBasildiMi())
        {
            Close();
            return;
        }

        UiKit.SecimiCanliTut(defaultSelectable);
    }

    private void OnCellClicked(DungeonButtonView cell)
    {
        if (!isOpen || cell == null) return;

        // Kilitli zindan başlatılmaz; kilit nedeni detay şeridinde ve HUD'da gösterilir.
        if (!cell.Unlocked || cell.BoundData == null)
        {
            UpdateDetailPanel(cell);
            if (!string.IsNullOrEmpty(cell.LockReason) && PrototipHud.Instance != null)
            {
                PrototipHud.Instance.ShowMessage(cell.LockReason, 2.2f);
            }
            return;
        }

        DungeonManager targetManager = dungeon;
        DungeonData chosen = cell.BoundData;
        Close();

        if (targetManager != null)
        {
            targetManager.StartRun(chosen);
        }
        else if (PrototipHud.Instance != null)
        {
            PrototipHud.Instance.ShowMessage("Zindan yöneticisi bağlanmamış.", 2f);
        }
    }

    // =====================================================================
    // UI Kurulumu (Awake'te bir kez)
    // =====================================================================

    private void BuildUi()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("DungeonSelectCanvas", canvasSortOrder);
        Transform root = canvas.transform;

        // Tam ekran koyu arka plan; açıkken arkaya tıklamaları engeller.
        Image backdrop = UiKit.Panel(root, "Backdrop", UiKit.Bg);
        backdrop.raycastTarget = true;
        backdropRoot = backdrop.gameObject;
        backdropGroup = UiKit.Fader(backdropRoot);

        float sutunW = EtkinSutunGenislik;
        float sutunAralik = EtkinSutunAralik;
        float pencereH = EtkinPencereYukseklik;
        float initialWidth = 2f * sutunW + sutunAralik + 2f * windowHorizontalPadding;

        Image windowBorder = UiKit.Panel(backdrop.transform, "WindowBorder", UiKit.PanelBorder);
        windowBorder.raycastTarget = false;
        windowRect = windowBorder.rectTransform;
        windowRect.anchorMin = new Vector2(0.5f, 0.5f);
        windowRect.anchorMax = new Vector2(0.5f, 0.5f);
        windowRect.pivot = new Vector2(0.5f, 0.5f);
        windowRect.sizeDelta = new Vector2(Mathf.Min(initialWidth, 1840f), pencereH);

        Image windowFill = UiKit.Panel(windowRect, "WindowFill", UiKit.PanelBg);
        UiKit.Anchor(
            windowFill.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(borderThickness, borderThickness),
            new Vector2(-borderThickness, -borderThickness));

        // Ortak başlık + tek cümle açıklama (UiKit.EkranBasligi)
        UiKit.EkranBasligi(
            windowFill.transform,
            "ZİNDAN KAPISI",
            "Girmek istediğin zindanı seç; zorluk, önerilen güç, ödül ve kilit şartını aşağıda incele.",
            TextAlignmentOptions.Center,
            44f,
            UiKit.GovdeYaziBoyutu);

        // Diyar sütunları taşıyıcısı
        columnsContainer = UiKit.Rect(windowFill.transform, "ColumnsContainer");
        UiKit.Anchor(
            columnsContainer,
            Vector2.zero,
            Vector2.one,
            new Vector2(windowHorizontalPadding, 294f),
            new Vector2(-windowHorizontalPadding, -134f));

        emptyStateLabel = UiKit.Label(
            columnsContainer,
            "EmptyState",
            "Zindan verisi bulunamadı.",
            UiKit.GovdeYaziBoyutu,
            UiKit.TextDim,
            TextAlignmentOptions.Center);
        emptyStateLabel.gameObject.SetActive(false);

        // Seçili zindan detay şeridi (diyar, ad, durum/kilit nedeni, önerilen güç/zorluk, ödül ipucu)
        BuildDetailPanel(windowFill.transform);

        // Kapat düğmesi
        closeButton = UiKit.Button(windowFill.transform, "CloseButton", "Kapat", 24f, Close);
        TextMeshProUGUI closeLabel = closeButton.GetComponentInChildren<TextMeshProUGUI>();
        if (closeLabel != null) closeLabel.fontStyle = FontStyles.Bold;
        UiKit.Anchor(
            (RectTransform)closeButton.transform,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(-125f, 64f),
            new Vector2(125f, 118f));

        // Alt tuş ipucu çubuğu (klavye / oyun kolu otomatik değişir)
        UiKit.TusIpucuSatiri(
            windowFill.transform,
            "Ok/WASD: Gez  ·  Enter/Tık: Zindana Gir  ·  Esc: Kapat",
            "D-Pad/Sol Çubuk: Gez  ·  A: Zindana Gir  ·  B: Kapat",
            UiKit.GovdeYaziBoyutu);
    }

    private void BuildDetailPanel(Transform parent)
    {
        detailBorder = UiKit.Panel(parent, "SelectedDungeonDetail", UiKit.PanelBorder);
        detailBorder.raycastTarget = false;
        UiKit.Anchor(
            detailBorder.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(windowHorizontalPadding, 130f),
            new Vector2(-windowHorizontalPadding, 282f));

        Image fill = UiKit.Panel(detailBorder.transform, "Fill", UiKit.Bg);
        fill.raycastTarget = false;
        UiKit.Anchor(fill.rectTransform, Vector2.zero, Vector2.one, new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        // Üst sol: Diyar ve zindan adı
        detailTitleLabel = UiKit.Label(fill.transform, "DetailTitle", string.Empty, 28f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        detailTitleLabel.fontStyle = FontStyles.Bold;
        detailTitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        detailTitleLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(detailTitleLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0.56f, 1f), new Vector2(24f, -50f), new Vector2(-12f, -10f));

        // Üst sağ: Tamamlandı / Açık / Kilitli + kilit nedeni
        detailStatusLabel = UiKit.Label(fill.transform, "DetailStatus", string.Empty, UiKit.GovdeYaziBoyutu, UiKit.Gold, TextAlignmentOptions.MidlineRight);
        detailStatusLabel.fontStyle = FontStyles.Bold;
        detailStatusLabel.textWrappingMode = TextWrappingModes.NoWrap;
        detailStatusLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(detailStatusLabel.rectTransform, new Vector2(0.52f, 1f), new Vector2(1f, 1f), new Vector2(12f, -50f), new Vector2(-24f, -10f));

        // Orta satır: Önerilen güç ve zorluk
        detailDifficultyLabel = UiKit.Label(fill.transform, "DetailDifficulty", string.Empty, UiKit.GovdeYaziBoyutu, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        detailDifficultyLabel.textWrappingMode = TextWrappingModes.NoWrap;
        detailDifficultyLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(detailDifficultyLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(24f, -20f), new Vector2(-24f, 18f));

        // Alt satır: Ödül ipucu
        detailRewardLabel = UiKit.Label(fill.transform, "DetailReward", string.Empty, UiKit.GovdeYaziBoyutu, UiKit.Gold, TextAlignmentOptions.MidlineLeft);
        detailRewardLabel.fontStyle = FontStyles.Bold;
        detailRewardLabel.textWrappingMode = TextWrappingModes.NoWrap;
        detailRewardLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(detailRewardLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 12f), new Vector2(-24f, 50f));
    }

    private void EnsureColumnViews(int count)
    {
        while (columnViews.Count < count)
        {
            columnViews.Add(CreateColumnView(columnViews.Count));
        }
    }

    private RealmColumnView CreateColumnView(int columnIndex)
    {
        float sutunW = EtkinSutunGenislik;
        float hucreW = EtkinHucreGenislik;
        float hucreH = EtkinHucreYukseklik;
        float hucreAralik = EtkinHucreAralik;

        Image border = UiKit.Panel(columnsContainer, "RealmColumn_" + columnIndex, UiKit.PanelBorder);
        border.raycastTarget = false;
        RectTransform rect = border.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        CanvasGroup group = UiKit.Fader(border.gameObject);

        Image fill = UiKit.Panel(rect, "ColumnFill", UiKit.Bg);
        fill.raycastTarget = false;
        UiKit.Anchor(
            fill.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(2f, 2f),
            new Vector2(-2f, -2f));

        TextMeshProUGUI titleLabel = UiKit.Label(
            fill.transform,
            "RealmTitle",
            string.Empty,
            28f,
            UiKit.Text,
            TextAlignmentOptions.Center);
        titleLabel.fontStyle = FontStyles.Bold;
        titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        titleLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            titleLabel.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(16f, -48f),
            new Vector2(-16f, -10f));

        TextMeshProUGUI subtitleLabel = UiKit.Label(
            fill.transform,
            "RealmSubtitle",
            string.Empty,
            19f,
            UiKit.TextDim,
            TextAlignmentOptions.Center);
        subtitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        subtitleLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            subtitleLabel.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(16f, -82f),
            new Vector2(-16f, -48f));

        RectTransform gridRoot = UiKit.Rect(fill.transform, "DungeonGrid");
        UiKit.Anchor(
            gridRoot,
            Vector2.zero,
            Vector2.one,
            new Vector2(12f, 12f),
            new Vector2(-12f, -88f));

        DungeonButtonView[] cells = new DungeonButtonView[DungeonsPerRealm];
        float totalGridWidth = GridColumns * hucreW + (GridColumns - 1) * hucreAralik;
        float totalGridHeight = GridRows * hucreH + (GridRows - 1) * hucreAralik;
        float startX = -totalGridWidth * 0.5f + hucreW * 0.5f;
        float startY = totalGridHeight * 0.5f - hucreH * 0.5f;

        for (int i = 0; i < DungeonsPerRealm; i++)
        {
            int col = i % GridColumns;
            int row = i / GridColumns;

            float x = startX + col * (hucreW + hucreAralik);
            float y = startY - row * (hucreH + hucreAralik);

            cells[i] = CreateDungeonCell(gridRoot, i, new Vector2(x, y), hucreW, hucreH);
        }

        return new RealmColumnView
        {
            Root = border.gameObject,
            Rect = rect,
            Group = group,
            TitleLabel = titleLabel,
            SubtitleLabel = subtitleLabel,
            Cells = cells
        };
    }

    private DungeonButtonView CreateDungeonCell(Transform parent, int index, Vector2 position, float hucreW, float hucreH)
    {
        Image border = UiKit.Panel(parent, "Dungeon_" + index, UiKit.PanelBorder);
        border.raycastTarget = false;
        RectTransform rect = border.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(hucreW, hucreH);
        rect.anchoredPosition = position;

        // ColorTint düğmesi için temel renk beyaz bırakılır.
        Image fill = UiKit.Panel(rect, "Fill", Color.white);
        UiKit.Anchor(
            fill.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(3f, 3f),
            new Vector2(-3f, -3f));

        Button button = fill.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        button.transition = Selectable.Transition.ColorTint;
        ApplyButtonColors(button, UiKit.PanelBg);

        TextMeshProUGUI tagLabel = UiKit.Label(
            fill.transform,
            "Tag",
            string.Empty,
            16f,
            UiKit.TextDim,
            TextAlignmentOptions.Center);
        tagLabel.fontStyle = FontStyles.Bold;
        tagLabel.textWrappingMode = TextWrappingModes.NoWrap;
        tagLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            tagLabel.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(8f, -30f),
            new Vector2(-8f, -6f));

        TextMeshProUGUI codeLabel = UiKit.Label(
            fill.transform,
            "Code",
            string.Empty,
            28f,
            UiKit.Text,
            TextAlignmentOptions.Center);
        codeLabel.fontStyle = FontStyles.Bold;
        codeLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(
            codeLabel.rectTransform,
            new Vector2(0f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(8f, -16f),
            new Vector2(-8f, 22f));

        TextMeshProUGUI statusLabel = UiKit.Label(
            fill.transform,
            "Status",
            string.Empty,
            16f,
            UiKit.TextDim,
            TextAlignmentOptions.Center);
        statusLabel.fontStyle = FontStyles.Bold;
        statusLabel.textWrappingMode = TextWrappingModes.NoWrap;
        statusLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            statusLabel.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(8f, 6f),
            new Vector2(-8f, 34f));

        DungeonButtonView view = new DungeonButtonView
        {
            Border = border,
            Fill = fill,
            Button = button,
            TagLabel = tagLabel,
            CodeLabel = codeLabel,
            StatusLabel = statusLabel
        };

        button.onClick.AddListener(() => OnCellClicked(view));
        UiKit.BaglaDugmeSesleri(button);

        CellFocusRelay focusRelay = fill.gameObject.AddComponent<CellFocusRelay>();
        focusRelay.Bind(view, HandleCellFocus);
        return view;
    }

    // =====================================================================
    // İçerik Güncelleme, Detay Şeridi ve 2B Oyun Kolu Gezinmesi
    // =====================================================================

    private void RefreshContent()
    {
        RealmData[] realms = dungeon != null ? dungeon.Realms : null;
        int validCount = CountValidRealms(realms);

        if (validCount == 0)
        {
            for (int i = 0; i < columnViews.Count; i++)
            {
                columnViews[i].Root.SetActive(false);
            }

            if (emptyStateLabel != null) emptyStateLabel.gameObject.SetActive(true);
            defaultSelectable = closeButton;
            UpdateDetailPanel(null);
            return;
        }

        if (emptyStateLabel != null) emptyStateLabel.gameObject.SetActive(false);

        EnsureColumnViews(validCount);
        LayoutColumns(validCount);

        PlayerProgress progress = PlayerProgress.Instance;
        FindNextTargetDungeon(realms, progress, out int targetRealmIndex, out int targetDungeonIndex);

        DungeonButtonView targetCell = null;
        DungeonButtonView firstCell = null;

        int viewSlot = 0;
        RealmData previousRealm = null;
        for (int r = 0; r < realms.Length; r++)
        {
            RealmData realm = realms[r];
            if (realm == null) continue;

            RealmColumnView col = columnViews[viewSlot++];
            col.Root.SetActive(true);
            PopulateColumn(col, realm, previousRealm, progress, targetRealmIndex, targetDungeonIndex, ref targetCell, ref firstCell);
            previousRealm = realm;
        }

        for (int i = viewSlot; i < columnViews.Count; i++)
        {
            columnViews[i].Root.SetActive(false);
        }

        BaglaIzgaraGezinmesi(viewSlot);

        DungeonButtonView baslangicHucre = targetCell != null ? targetCell : firstCell;
        defaultSelectable = baslangicHucre != null ? baslangicHucre.Button : closeButton;
        activeInspectCell = baslangicHucre;
        UpdateDetailPanel(baslangicHucre);
        RefreshCellBorders();
    }

    private void LayoutColumns(int count)
    {
        float sutunW = EtkinSutunGenislik;
        float sutunAralik = EtkinSutunAralik;
        float pencereH = EtkinPencereYukseklik;

        float contentWidth = count * sutunW + (count - 1) * sutunAralik;
        float desiredWindowWidth = contentWidth + 2f * windowHorizontalPadding;
        float clampedWindowWidth = Mathf.Clamp(desiredWindowWidth, sutunW + 2f * windowHorizontalPadding, 1840f);

        if (windowRect != null)
        {
            windowRect.sizeDelta = new Vector2(clampedWindowWidth, pencereH);
        }

        float columnHeight = Mathf.Max(460f, pencereH - 442f);
        float startX = -contentWidth * 0.5f + sutunW * 0.5f;

        for (int i = 0; i < count; i++)
        {
            RectTransform rt = columnViews[i].Rect;
            rt.sizeDelta = new Vector2(sutunW, columnHeight);
            rt.anchoredPosition = new Vector2(startX + i * (sutunW + sutunAralik), 0f);
        }
    }

    private void PopulateColumn(
        RealmColumnView col,
        RealmData realm,
        RealmData previousRealm,
        PlayerProgress progress,
        int targetRealmIndex,
        int targetDungeonIndex,
        ref DungeonButtonView targetCell,
        ref DungeonButtonView firstCell)
    {
        int rIndex = realm.RealmIndex;
        string realmName = string.IsNullOrEmpty(realm.RealmName) ? "Diyar " + (rIndex + 1) : realm.RealmName;
        string prevRealmName = previousRealm != null && !string.IsNullOrEmpty(previousRealm.RealmName)
            ? previousRealm.RealmName
            : ("Diyar " + rIndex);
        bool realmUnlocked = progress == null ? rIndex == 0 : progress.IsRealmUnlocked(rIndex);

        col.TitleLabel.text = realmName;
        col.TitleLabel.color = realmUnlocked ? UiKit.Text : UiKit.TextDim;
        col.Group.alpha = realmUnlocked ? 1f : lockedRealmAlpha;

        DungeonData[] dungeons = realm.Dungeons;
        int completedCount = 0;

        for (int i = 0; i < DungeonsPerRealm; i++)
        {
            DungeonButtonView cell = col.Cells[i];
            DungeonData data = dungeons != null && i < dungeons.Length ? dungeons[i] : null;
            int dIndex = data != null ? data.Index : i;

            bool dungeonUnlocked = realmUnlocked && data != null &&
                (progress == null ? dIndex == 0 : progress.IsDungeonUnlocked(rIndex, dIndex));
            bool dungeonCompleted = realmUnlocked && data != null && progress != null &&
                progress.IsDungeonCompleted(rIndex, dIndex);

            if (dungeonCompleted) completedCount++;

            bool isBoss = i == BossDungeonIndex || (data != null && data.IsBossDungeon);
            bool isDiceMaster = rIndex == 0 && i == DiceMasterIndex;
            bool isNextTarget = realmUnlocked && dungeonUnlocked &&
                rIndex == targetRealmIndex && dIndex == targetDungeonIndex;

            cell.BoundRealm = realm;
            cell.BoundData = data;
            cell.RealmIndex = rIndex;
            cell.DungeonIndex = dIndex;
            cell.Unlocked = dungeonUnlocked;
            cell.Completed = dungeonCompleted;
            cell.IsBoss = isBoss;
            cell.IsNextTarget = isNextTarget;
            cell.RecommendedStrength = OnerilenGucHesapla(rIndex, dIndex, isBoss);
            cell.DifficultyText = ZorlukEtiketi(data, isBoss);
            cell.RewardHint = OdulIpucuMetni(data, rIndex, dIndex, isBoss, isDiceMaster);
            cell.LockReason = KilitNedeniMetni(realmUnlocked, dungeonUnlocked, realmName, prevRealmName, rIndex, dIndex);

            // Kilitli hücreler de odaklanıp incelenebilir; tıklanınca girmek yerine kilit nedenini gösterir.
            cell.Button.interactable = true;

            if (firstCell == null) firstCell = cell;
            if (isNextTarget) targetCell = cell;

            // Kod: "1-1", "1-2", ...
            cell.CodeLabel.text = (rIndex + 1) + "-" + (dIndex + 1);
            cell.CodeLabel.color = dungeonUnlocked ? UiKit.Text : UiKit.Locked;

            // Üst etiket: BOSS / Zar Ustası / zorluk seviyesi
            if (isBoss)
            {
                cell.TagLabel.text = "BOSS · " + cell.DifficultyText;
                cell.TagLabel.color = dungeonUnlocked ? UiKit.Danger : UiKit.Locked;
            }
            else if (isDiceMaster)
            {
                cell.TagLabel.text = "Zar Ustası · " + cell.DifficultyText;
                cell.TagLabel.color = dungeonUnlocked ? UiKit.Gold : UiKit.Locked;
            }
            else
            {
                cell.TagLabel.text = cell.DifficultyText + " · Güç " + cell.RecommendedStrength;
                cell.TagLabel.color = dungeonUnlocked ? UiKit.TextDim : UiKit.Locked;
            }

            // Alt satır: durum + kısa ödül/kilit ipucu
            int odulKirinti = data != null ? data.ShardReward : 40;
            if (!dungeonUnlocked)
            {
                cell.StatusLabel.text = !realmUnlocked
                    ? "Kilitli · " + rIndex + "-9 bitir"
                    : "Kilitli · " + (rIndex + 1) + "-" + dIndex + " bitir";
                cell.StatusLabel.color = UiKit.Locked;
            }
            else if (dungeonCompleted)
            {
                cell.StatusLabel.text = "Tamamlandı · " + odulKirinti + "+ Kr.";
                cell.StatusLabel.color = completedStatusColor;
            }
            else if (isNextTarget)
            {
                cell.StatusLabel.text = "Sıradaki · " + odulKirinti + "+ Kr.";
                cell.StatusLabel.color = UiKit.Gold;
            }
            else
            {
                cell.StatusLabel.text = "Açık · " + odulKirinti + "+ Kr.";
                cell.StatusLabel.color = UiKit.TextDim;
            }

            // Kenar rengi: sıradaki hedef altın, 9. zindan koyu kırmızı, diğerleri koyu kenarlık.
            if (isNextTarget)
            {
                cell.BaseBorderColor = UiKit.Gold;
            }
            else if (isBoss)
            {
                cell.BaseBorderColor = dungeonUnlocked
                    ? bossBorderColor
                    : Color.Lerp(bossBorderColor, UiKit.Locked, 0.55f);
            }
            else
            {
                cell.BaseBorderColor = UiKit.PanelBorder;
            }

            cell.Border.color = cell.BaseBorderColor;
            ApplyButtonColors(cell.Button, dungeonUnlocked ? UiKit.PanelBg : lockedFillColor);
        }

        if (!realmUnlocked)
        {
            col.SubtitleLabel.text = "Kilitli — Önce " + prevRealmName + " " + rIndex + "-9 (Boss) tamamlanmalı";
            col.SubtitleLabel.color = UiKit.Danger;
        }
        else
        {
            col.SubtitleLabel.text = completedCount + "/" + DungeonsPerRealm + " tamamlandı";
            col.SubtitleLabel.color = UiKit.TextDim;
        }
    }

    /// <summary>Tüm diyar sütunlarını yan yana tek bir 2B ızgara olarak oyun kolu navigasyonuna bağlar.</summary>
    private void BaglaIzgaraGezinmesi(int diyarAdedi)
    {
        navGridBuffer.Clear();
        int toplamSutun = Mathf.Max(1, diyarAdedi) * GridColumns;

        for (int row = 0; row < GridRows; row++)
        {
            for (int r = 0; r < diyarAdedi; r++)
            {
                RealmColumnView colView = columnViews[r];
                for (int c = 0; c < GridColumns; c++)
                {
                    int idx = row * GridColumns + c;
                    navGridBuffer.Add(colView.Cells[idx].Button);
                }
            }
        }

        UiKit.GezinmeBaglaIzgara(navGridBuffer, toplamSutun, closeButton);
    }

    private void HandleCellFocus(DungeonButtonView cell, bool focused)
    {
        if (!isOpen || cell == null) return;

        if (focused)
        {
            activeInspectCell = cell;
            UpdateDetailPanel(cell);
        }

        RefreshCellBorders();
    }

    private void RefreshCellBorders()
    {
        for (int r = 0; r < columnViews.Count; r++)
        {
            RealmColumnView col = columnViews[r];
            if (!col.Root.activeSelf || col.Cells == null) continue;

            for (int i = 0; i < col.Cells.Length; i++)
            {
                DungeonButtonView cell = col.Cells[i];
                if (cell == null || cell.Border == null) continue;
                bool odakli = cell == activeInspectCell;
                cell.Border.color = odakli
                    ? (cell.Unlocked ? UiKit.Gold : UiKit.Danger)
                    : cell.BaseBorderColor;
            }
        }
    }

    private void UpdateDetailPanel(DungeonButtonView cell)
    {
        if (detailTitleLabel == null) return;

        if (cell == null)
        {
            detailTitleLabel.text = "Zindan seç";
            detailStatusLabel.text = string.Empty;
            detailDifficultyLabel.text = string.Empty;
            detailRewardLabel.text = string.Empty;
            if (detailBorder != null) detailBorder.color = UiKit.PanelBorder;
            return;
        }

        DungeonData data = cell.BoundData;
        string diyarAdi = cell.BoundRealm != null && !string.IsNullOrEmpty(cell.BoundRealm.RealmName)
            ? cell.BoundRealm.RealmName
            : ("Diyar " + (cell.RealmIndex + 1));
        string zindanAdi = data != null ? data.DisplayName : (diyarAdi + " " + (cell.RealmIndex + 1) + "-" + (cell.DungeonIndex + 1));

        if (data != null && !string.IsNullOrEmpty(data.BossTitle))
        {
            zindanAdi = zindanAdi + " — " + data.BossTitle;
        }

        detailTitleLabel.text = "Diyar: " + diyarAdi + "  ·  " + zindanAdi;

        if (!cell.Unlocked)
        {
            detailStatusLabel.text = cell.LockReason;
            detailStatusLabel.color = UiKit.Danger;
            if (detailBorder != null) detailBorder.color = UiKit.Danger;
        }
        else if (cell.Completed)
        {
            detailStatusLabel.text = "Durum: Tamamlandı";
            detailStatusLabel.color = completedStatusColor;
            if (detailBorder != null) detailBorder.color = completedStatusColor;
        }
        else if (cell.IsNextTarget)
        {
            detailStatusLabel.text = "Durum: Açık · Sıradaki Hedef";
            detailStatusLabel.color = UiKit.Gold;
            if (detailBorder != null) detailBorder.color = UiKit.Gold;
        }
        else
        {
            detailStatusLabel.text = "Durum: Açık";
            detailStatusLabel.color = UiKit.Text;
            if (detailBorder != null) detailBorder.color = UiKit.PanelBorder;
        }

        PlayerProgress progress = PlayerProgress.Instance;
        int oyuncuGuc = progress != null ? progress.Strength : 1;
        int odaSayisi = data != null ? (data.CombatRooms + 1) : 4;
        float canCarpani = data != null ? data.EnemyHealthMultiplier : 1f;
        string canYazi = canCarpani.ToString("0.0#", CultureInfo.InvariantCulture).Replace('.', ',');

        detailDifficultyLabel.text =
            "Önerilen Güç: " + cell.RecommendedStrength + " (Sende: " + oyuncuGuc + ")"
            + "  ·  Zorluk: " + cell.DifficultyText
            + " (" + odaSayisi + " oda, ×" + canYazi + " düşman canı)";
        detailDifficultyLabel.color = (!cell.Unlocked || oyuncuGuc < cell.RecommendedStrength) ? UiKit.TextDim : UiKit.Text;

        detailRewardLabel.text = "Ödül İpucu: " + cell.RewardHint;
        detailRewardLabel.color = cell.Unlocked ? UiKit.Gold : UiKit.TextDim;
    }

    // =====================================================================
    // Zindan Bilgi Hesaplayıcıları
    // =====================================================================

    private static int OnerilenGucHesapla(int realmIndex, int dungeonIndex, bool isBoss)
    {
        int temel = 1 + Mathf.Max(0, realmIndex) * 5 + Mathf.RoundToInt(Mathf.Max(0, dungeonIndex) * 0.55f);
        if (isBoss) temel += 1;
        return Mathf.Max(1, temel);
    }

    private static string ZorlukEtiketi(DungeonData data, bool isBoss)
    {
        float mult = data != null ? data.EnemyHealthMultiplier : 1f;
        string derece;
        if (mult < 1.25f) derece = "Kolay";
        else if (mult < 1.55f) derece = "Orta";
        else if (mult < 1.85f) derece = "Zor";
        else derece = "Çok Zor";

        return isBoss ? (derece + " (Boss)") : derece;
    }

    private static string OdulIpucuMetni(DungeonData data, int realmIndex, int dungeonIndex, bool isBoss, bool isDiceMaster)
    {
        int kirinti = data != null ? Mathf.Max(0, data.ShardReward) : 40;
        string baz = kirinti + "+ Kader Kırıntısı";

        if (data != null && data.GrantsFragment)
        {
            return baz + "  ·  Tanrısal Zar Parçası";
        }
        if (isBoss && realmIndex == 0)
        {
            return baz + "  ·  Çürük Orman Diyarı Açılır";
        }
        if (isDiceMaster)
        {
            return baz + "  ·  Zar Ustası Karşılaşması · Lütuf Sandıkları";
        }
        if (isBoss)
        {
            return baz + "  ·  Diyar Boss Ödülü";
        }

        return baz + "  ·  Lütuf Sandıkları";
    }

    private static string KilitNedeniMetni(
        bool realmUnlocked,
        bool dungeonUnlocked,
        string realmName,
        string prevRealmName,
        int rIndex,
        int dIndex)
    {
        if (dungeonUnlocked) return string.Empty;
        if (!realmUnlocked)
        {
            return "Kilitli: Önce " + prevRealmName + " " + rIndex + "-9 (Boss) tamamlanmalı";
        }
        return "Kilitli: Önce " + realmName + " " + (rIndex + 1) + "-" + dIndex + " tamamlanmalı";
    }

    /// <summary>
    /// Oyuncunun sıradaki hedefi olan açık en yüksek zindanı bulur (altın kenar vurgusu için).
    /// </summary>
    private static void FindNextTargetDungeon(
        RealmData[] realms,
        PlayerProgress progress,
        out int targetRealmIndex,
        out int targetDungeonIndex)
    {
        targetRealmIndex = -1;
        targetDungeonIndex = -1;

        if (realms == null) return;

        int highestUncompletedRealm = -1;
        int highestUncompletedDungeon = -1;
        int highestAnyRealm = -1;
        int highestAnyDungeon = -1;

        for (int r = 0; r < realms.Length; r++)
        {
            RealmData realm = realms[r];
            if (realm == null || realm.Dungeons == null) continue;

            int rIndex = realm.RealmIndex;
            bool realmUnlocked = progress == null ? rIndex == 0 : progress.IsRealmUnlocked(rIndex);
            if (!realmUnlocked) continue;

            for (int i = 0; i < realm.Dungeons.Length; i++)
            {
                DungeonData d = realm.Dungeons[i];
                if (d == null) continue;

                int dIndex = d.Index;
                bool unlocked = progress == null ? dIndex == 0 : progress.IsDungeonUnlocked(rIndex, dIndex);
                if (!unlocked) continue;

                highestAnyRealm = rIndex;
                highestAnyDungeon = dIndex;

                bool completed = progress != null && progress.IsDungeonCompleted(rIndex, dIndex);
                if (!completed)
                {
                    highestUncompletedRealm = rIndex;
                    highestUncompletedDungeon = dIndex;
                }
            }
        }

        if (highestUncompletedRealm >= 0)
        {
            targetRealmIndex = highestUncompletedRealm;
            targetDungeonIndex = highestUncompletedDungeon;
        }
        else
        {
            targetRealmIndex = highestAnyRealm;
            targetDungeonIndex = highestAnyDungeon;
        }
    }

    private static int CountValidRealms(RealmData[] realms)
    {
        if (realms == null) return 0;

        int count = 0;
        for (int i = 0; i < realms.Length; i++)
        {
            if (realms[i] != null) count++;
        }
        return count;
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    private void ResolveReferences()
    {
        if (dungeon == null) dungeon = FindFirstObjectByType<DungeonManager>();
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

    private static void ClearEventSystemSelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private static void ApplyButtonColors(Button button, Color normal)
    {
        Color highlighted = Color.Lerp(normal, Color.white, 0.14f);
        highlighted.a = normal.a;

        Color selected = UiKit.PanelSeciliBg;

        Color pressed = Color.Lerp(normal, Color.black, 0.25f);
        pressed.a = normal.a;

        Color disabled = new Color(normal.r, normal.g, normal.b, 0.72f);

        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = normal;
        colors.highlightedColor = highlighted;
        colors.selectedColor = selected;
        colors.pressedColor = pressed;
        colors.disabledColor = disabled;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }
}
