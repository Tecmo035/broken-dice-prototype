using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Lütuf sandığından çıkan tek bir Lütuf teklifi.</summary>
public class ChestOffer
{
    public readonly LutufData Lutuf;

    /// <summary>Stat şartı tutmuyorsa kart kilitli olur ve seçilemez.</summary>
    public readonly bool Locked;

    public ChestOffer(LutufData lutuf, bool locked)
    {
        Lutuf = lutuf;
        Locked = locked;
    }
}

/// <summary>
/// UGUI + TextMeshPro tabanlı Lütuf seçim paneli.
/// Açılınca oyun <see cref="GamePause"/> üzerinden durur ve sahip olunmayan Lütuflardan 3 kart
/// gösterilir (en fazla 1 kart kilitli olabilir). Her kartta ikon (<see cref="BuffIcons"/>), ad,
/// etki metni, stat şartı ve kilitliyse nedeni yer alır. Klavye (1/2/3, Ok/WASD, Enter), fare ve
/// oyun koluyla tam gezinmeyi destekler. Yuvalar doluysa mevcut 8 Lütuftan birini bırakma ya da
/// reddetme ekranı açılır.
/// </summary>
public class ChestPanel : MonoBehaviour
{
    /// <summary>Sahnedeki tek örnek. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static ChestPanel Instance { get; private set; }

    [Header("Sıralama ve Teklif")]
    [SerializeField, Tooltip("Panel Canvas sıralama önceliği (HUD üstünde, ölüm ekranı altında).")]
    private int canvasSortOrder = 100;
    [SerializeField, Tooltip("Sandıkta gösterilecek azami Lütuf kartı sayısı.")]
    private int offerCount = 3;
    [SerializeField, Tooltip("En fazla kaç kart kilitli gösterilebilir.")]
    private int maxLockedOffers = 1;
    [SerializeField, Range(0f, 1f), Tooltip("Kilitli aday varken 1 kilitli kart gösterilme olasılığı.")]
    private float lockedOfferChance = 0.5f;
    [SerializeField, Tooltip("Hiç seçilebilir Lütuf kalmadığında verilen Kader Kırıntısı miktarı.")]
    private int fallbackShards = 25;
    [SerializeField, Tooltip("Kırıntı yazısının sandık üstündeki dikey kayması (birim).")]
    private float fallbackShardTextHeight = 0.8f;

    [Header("Kart Yerleşimi (1920x1080)")]
    [SerializeField, Tooltip("Bir Lütuf kartının genişliği (piksel).")]
    private float cardWidth = 460f;
    [SerializeField, Tooltip("Bir Lütuf kartının yüksekliği (piksel).")]
    private float cardHeight = 550f;
    [SerializeField, Tooltip("Kartlar arası yatay boşluk (piksel).")]
    private float cardGap = 32f;
    [SerializeField, Tooltip("Kart kenarlık kalınlığı (piksel).")]
    private float cardBorderThickness = 4f;
    [SerializeField, Tooltip("Kart üstündeki stat rengi şeridinin yüksekliği (piksel).")]
    private float statStripHeight = 8f;

    [Header("Kart Altın Parıltısı")]
    [SerializeField, Tooltip("Altın parıltı katmanının kart kenarından dışarı taşma payı (piksel).")]
    private float cardGlowPadding = 24f;
    [SerializeField, Tooltip("Kart parıltısının ölçeklenmemiş nefes alma hızı (rad/sn).")]
    private float cardGlowPulseSpeed = 4.2f;
    [SerializeField, Range(0f, 1f), Tooltip("Seçili/hover kart parıltısının taban saydamlığı.")]
    private float cardGlowBaseAlpha = 0.64f;
    [SerializeField, Range(0f, 0.4f), Tooltip("Kart parıltısının nabız saydamlık genliği.")]
    private float cardGlowPulseAmplitude = 0.22f;
    [SerializeField, Tooltip("Kart parıltısının belirme/sönme geçiş hızı.")]
    private float cardGlowFadeSpeed = 10f;

    [Header("Değişim Ekranı Yerleşimi")]
    [SerializeField, Tooltip("Değişim ekranındaki yuva butonunun genişliği (piksel).")]
    private float slotButtonWidth = 370f;
    [SerializeField, Tooltip("Değişim ekranındaki yuva butonunun yüksekliği (piksel).")]
    private float slotButtonHeight = 168f;
    [SerializeField, Tooltip("Yuva butonları arası boşluk (piksel).")]
    private float slotButtonGap = 18f;
    [SerializeField, Tooltip("Değişim ızgarasındaki sütun sayısı.")]
    private int replaceColumns = 4;

    private static readonly Color LockedFillColor = new Color(0.10f, 0.10f, 0.13f, 0.90f);
    private static readonly Color LockedStripTint = new Color(0.33f, 0.32f, 0.30f, 0.75f);
    private static readonly Color IconBoxBgColor = new Color(0.08f, 0.09f, 0.12f, 0.95f);

    private sealed class CardView
    {
        public GameObject Root;
        public RectTransform Rect;
        public CanvasGroup Group;
        public Image Glow;
        public RectTransform GlowRect;
        public Image Border;
        public Image Fill;
        public Image StatStrip;
        public Image IconFrame;
        public RawImage IconImage;
        public Button Button;
        public TextMeshProUGUI KeyLabel;
        public TextMeshProUGUI TitleLabel;
        public TextMeshProUGUI EffectLabel;
        public TextMeshProUGUI FlavorLabel;
        public Image Divider;
        public TextMeshProUGUI RequirementLabel;
        public TextMeshProUGUI LockReasonLabel;
        public float GlowAlpha;
        public bool Locked;
    }

    private sealed class ReplaceSlotView
    {
        public GameObject Root;
        public RectTransform Rect;
        public Image Glow;
        public RectTransform GlowRect;
        public Image Border;
        public Image Fill;
        public Image StatStrip;
        public Image IconFrame;
        public RawImage IconImage;
        public Button Button;
        public TextMeshProUGUI TitleLabel;
        public TextMeshProUGUI EffectLabel;
        public float GlowAlpha;
    }

    /// <summary>Hem fare üzerine gelme hem de klavye/oyun kolu odaklanma olaylarını iletir.</summary>
    private sealed class FocusRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private Action<int, bool, bool> callback;
        private int index;

        public void Bind(int targetIndex, Action<int, bool, bool> onStateChanged)
        {
            index = targetIndex;
            callback = onStateChanged;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            callback?.Invoke(index, false, true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            callback?.Invoke(index, false, false);
        }

        public void OnSelect(BaseEventData eventData)
        {
            callback?.Invoke(index, true, true);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            callback?.Invoke(index, true, false);
        }
    }

    private readonly List<ChestOffer> offers = new List<ChestOffer>(3);
    private readonly List<LutufData> unlockedBuffer = new List<LutufData>(24);
    private readonly List<LutufData> lockedBuffer = new List<LutufData>(24);
    private readonly List<CardView> cardViews = new List<CardView>(3);
    private readonly List<ReplaceSlotView> replaceSlotViews = new List<ReplaceSlotView>(8);
    private readonly List<Selectable> navBuffer = new List<Selectable>(10);

    private Canvas canvas;
    private GameObject backdropRoot;
    private CanvasGroup backdropGroup;
    private RectTransform animRoot;
    private Texture2D cardGlowTexture;
    private Sprite cardGlowSprite;
    private GameObject selectionRoot;
    private RectTransform cardsContainer;

    private GameObject replaceRoot;
    private Image previewStatStrip;
    private Image previewIconFrame;
    private RawImage previewIconImage;
    private TextMeshProUGUI previewTitleLabel;
    private TextMeshProUGUI previewEffectLabel;
    private TextMeshProUGUI previewReqLabel;
    private RectTransform replaceGridRoot;
    private Button rejectButton;

    private TreasureChest source;
    private LutufData pendingLutuf;
    private Selectable defaultSelectable;
    private bool isOpen;
    private bool inReplaceScreen;
    private int hoveredCardIndex = -1;
    private int selectedCardIndex = -1;
    private int hoveredSlotIndex = -1;
    private int selectedSlotIndex = -1;
    private float glowTimer;

    private float EtkinKartGenislik => Mathf.Max(430f, cardWidth);
    private float EtkinKartYukseklik => Mathf.Max(520f, cardHeight);
    private float EtkinKartAralik => Mathf.Max(26f, cardGap);
    private float EtkinYuvaGenislik => Mathf.Max(350f, slotButtonWidth);
    private float EtkinYuvaYukseklik => Mathf.Max(156f, slotButtonHeight);
    private float EtkinYuvaAralik => Mathf.Max(16f, slotButtonGap);

    /// <summary>Sandık seçim paneli şu anda açık mı?</summary>
    public bool IsOpen => isOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        Instance = null;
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

        // Panel açıkken sahne değişirse oyun donmuş kalmasın.
        if (isOpen)
        {
            isOpen = false;
            GamePause.ForceResume();
        }

        if (canvas != null) Destroy(canvas.gameObject);
        if (cardGlowSprite != null) Destroy(cardGlowSprite);
        if (cardGlowTexture != null) Destroy(cardGlowTexture);
    }

    /// <summary>
    /// Lütuf seçim panelini açar. Hiç seçilebilir Lütuf yoksa Kırıntı verip sandığı kapatır.
    /// Panel zaten açıksa false döner.
    /// </summary>
    public bool Open(TreasureChest chest)
    {
        if (isOpen) return false;
        if (canvas == null) BuildUi();

        BuildOffers();

        // Hiç seçilebilir Lütuf yoksa sessizce Kırıntı ver ve kapat.
        if (!HasAnyUnlockedOffer())
        {
            offers.Clear();
            GrantFallbackShards(chest);
            return true;
        }

        source = chest;
        pendingLutuf = null;
        isOpen = true;
        inReplaceScreen = false;
        hoveredCardIndex = -1;
        selectedCardIndex = -1;
        hoveredSlotIndex = -1;
        selectedSlotIndex = -1;

        ShowSelectionScreen();
        GamePause.Set(true);
        UiKit.Ac(backdropGroup, animRoot, UiKit.PanelGecisSuresi, true);
        BaglaVeOdaklaSecim();
        return true;
    }

    private void Update()
    {
        if (!isOpen) return;

        // Oyun duraklatılmışken bile seçili/hover kart parıltısı ölçeklenmemiş zamanla akar.
        UpdateCardGlows(Time.unscaledDeltaTime);

        // Açılma/kapanma karesindeki aynı tuş basımını yok say.
        if (GamePause.ChangedThisFrame) return;

        // Oyun kolu veya klavye odağı boşluğa düştüyse yön tuşuyla geri kazan.
        UiKit.SecimiCanliTut(defaultSelectable);

        if (inReplaceScreen)
        {
            if (UiKit.GeriTusuBasildiMi())
            {
                RejectPending();
            }
            return;
        }

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) ChooseCard(0);
        else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) ChooseCard(1);
        else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) ChooseCard(2);
    }

    // =====================================================================
    // Teklif Havuzu
    // =====================================================================

    private void BuildOffers()
    {
        offers.Clear();
        unlockedBuffer.Clear();
        lockedBuffer.Clear();

        LutufDatabase database = LutufDatabase.Current;
        if (database == null || database.All == null) return;

        RunState run = RunState.Instance;
        IReadOnlyList<LutufData> all = database.All;
        IReadOnlyList<BuffId> ownedEffects = run != null ? run.Buffs : null;

        for (int i = 0; i < all.Count; i++)
        {
            LutufData lutuf = all[i];
            if (lutuf == null) continue;
            if (run != null && run.HasLutuf(lutuf)) continue;
            if (ownedEffects != null && BuffCatalog.ConflictsWith(lutuf.Effect, ownedEffects)) continue;

            if (lutuf.IsUnlocked) unlockedBuffer.Add(lutuf);
            else lockedBuffer.Add(lutuf);
        }

        if (unlockedBuffer.Count == 0) return;

        Shuffle(unlockedBuffer);
        Shuffle(lockedBuffer);

        int total = Mathf.Max(1, offerCount);
        int lockedCap = Mathf.Max(0, maxLockedOffers);

        // En fazla 1 kilitli kart: kilitli adaylar varsa %50 olasılıkla 1 tane ayrılır.
        // Şartı tutan aday 3'ten azsa elde ne varsa gösterilir, boş yuva bırakılmaz.
        bool includeLocked = false;
        if (lockedBuffer.Count > 0 && lockedCap > 0)
        {
            if (unlockedBuffer.Count >= total)
            {
                includeLocked = UnityEngine.Random.value < lockedOfferChance;
            }
            else
            {
                includeLocked = true;
            }
        }

        int lockedCount = includeLocked ? Mathf.Min(1, Mathf.Min(lockedCap, lockedBuffer.Count)) : 0;
        int unlockedTarget = Mathf.Max(1, total - lockedCount);
        int unlockedTake = Mathf.Min(unlockedBuffer.Count, unlockedTarget);

        for (int i = 0; i < unlockedTake; i++)
        {
            offers.Add(new ChestOffer(unlockedBuffer[i], false));
        }

        for (int i = 0; i < lockedCount && offers.Count < total; i++)
        {
            offers.Add(new ChestOffer(lockedBuffer[i], true));
        }

        Shuffle(offers);
    }

    private bool HasAnyUnlockedOffer()
    {
        for (int i = 0; i < offers.Count; i++)
        {
            if (!offers[i].Locked && offers[i].Lutuf != null) return true;
        }
        return false;
    }

    private void GrantFallbackShards(TreasureChest chest)
    {
        int amount = Mathf.Max(1, fallbackShards);

        if (PlayerProgress.Instance != null)
        {
            PlayerProgress.Instance.AddShards(amount);
        }

        if (chest != null)
        {
            Fx.ShardText(chest.transform.position + Vector3.up * fallbackShardTextHeight, amount);
            chest.Consume();
        }

        if (PrototipHud.Instance != null)
        {
            PrototipHud.Instance.ShowMessage("Kader bu kez sessiz. +" + amount + " Kırıntı", 2.4f);
        }
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    // =====================================================================
    // Seçim ve Değişim Akışı
    // =====================================================================

    private void ChooseCard(int index)
    {
        if (!isOpen || inReplaceScreen) return;
        if (index < 0 || index >= offers.Count) return;

        ChestOffer offer = offers[index];
        if (offer == null || offer.Lutuf == null) return;

        // Kilitli kart seçilemez; nedenini bildir.
        if (offer.Locked)
        {
            if (PrototipHud.Instance != null)
            {
                PrototipHud.Instance.ShowMessage(KilitNedeniMetni(offer.Lutuf), 2f);
            }
            return;
        }

        RunState run = RunState.Instance;
        LutufData chosen = offer.Lutuf;

        // Oyuncunun seçtiği kartı altın çerçeveyle işaretle.
        HighlightSelectedCard(index);

        if (run == null)
        {
            AudioManager.Cal(SesId.LutufSecimi);
            CloseAndConsume(chosen.DisplayName + " — " + chosen.EffectText);
            return;
        }

        // Yuvalar doluysa ikinci ekrana geç: bırakılacak Lütfu seç ya da reddet.
        if (run.SlotsFull)
        {
            pendingLutuf = chosen;
            inReplaceScreen = true;
            hoveredSlotIndex = -1;
            selectedSlotIndex = -1;
            ShowReplaceScreen();
            BaglaVeOdaklaDegisim();
            return;
        }

        if (run.AddLutuf(chosen, false))
        {
            AudioManager.Cal(SesId.LutufSecimi);
            CloseAndConsume(chosen.DisplayName + " — " + chosen.EffectText);
        }
        else if (PrototipHud.Instance != null)
        {
            PrototipHud.Instance.ShowMessage("Bu Lütuf şu an alınamıyor.", 2f);
        }
    }

    private void ReplaceSlot(int slotIndex)
    {
        if (!isOpen || !inReplaceScreen || pendingLutuf == null) return;

        RunState run = RunState.Instance;
        if (run == null || run.Lutuflar == null || slotIndex < 0 || slotIndex >= run.Lutuflar.Count) return;

        LutufData oldLutuf = run.Lutuflar[slotIndex];
        string oldName = oldLutuf != null ? oldLutuf.DisplayName : "Lütuf";

        if (!run.ReplaceLutuf(slotIndex, pendingLutuf))
        {
            if (PrototipHud.Instance != null)
            {
                PrototipHud.Instance.ShowMessage("Bu yuva ile değiştirilemiyor.", 2f);
            }
            return;
        }

        AudioManager.Cal(SesId.LutufSecimi);
        CloseAndConsume(oldName + " bırakıldı — " + pendingLutuf.DisplayName + " alındı.");
    }

    private void RejectPending()
    {
        if (!isOpen || !inReplaceScreen) return;
        CloseAndConsume("Yeni Lütuf reddedildi.");
    }

    private void CloseAndConsume(string message)
    {
        TreasureChest chest = source;
        source = null;
        pendingLutuf = null;
        offers.Clear();
        defaultSelectable = null;
        isOpen = false;
        inReplaceScreen = false;
        hoveredCardIndex = -1;
        selectedCardIndex = -1;
        hoveredSlotIndex = -1;
        selectedSlotIndex = -1;

        ClearEventSystemSelection();
        GamePause.Set(false);
        UiKit.Kapat(backdropGroup, animRoot, UiKit.PanelGecisSuresi, true);

        if (chest != null) chest.Consume();
        if (!string.IsNullOrEmpty(message) && PrototipHud.Instance != null)
        {
            PrototipHud.Instance.ShowMessage(message, 2.4f);
        }
    }

    // =====================================================================
    // UI Kurulumu (Awake'te bir kez)
    // =====================================================================

    private void BuildUi()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("ChestPanelCanvas", canvasSortOrder);
        Transform root = canvas.transform;
        EnsureCardGlowSprite();

        // Tam ekran koyu arka plan; açıkken arkaya tıklamaları engeller ve UiKit.Ac/Kapat ile solup belirir.
        Image backdrop = UiKit.Panel(root, "Backdrop", UiKit.Bg);
        backdrop.raycastTarget = true;
        backdropRoot = backdrop.gameObject;
        backdropGroup = UiKit.Fader(backdropRoot);

        animRoot = UiKit.Rect(backdrop.transform, "AnimRoot");

        BuildSelectionScreen(animRoot);
        BuildReplaceScreen(animRoot);
    }

    private void BuildSelectionScreen(Transform parent)
    {
        RectTransform container = UiKit.Rect(parent, "SelectionScreen");
        selectionRoot = container.gameObject;

        // Standart başlık + tek cümle açıklama
        UiKit.EkranBasligi(
            container,
            "KADER SANDIĞI",
            "Bu koşu boyunca tüm zarlarını güçlendirecek bir Lütuf seç.",
            TextAlignmentOptions.Center,
            46f,
            UiKit.GovdeYaziBoyutu);

        float kartH = EtkinKartYukseklik;
        cardsContainer = UiKit.Rect(container, "CardsContainer");
        UiKit.Anchor(
            cardsContainer,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(-780f, -kartH * 0.5f - 8f),
            new Vector2(780f, kartH * 0.5f - 8f));

        EnsureCardViews(Mathf.Max(3, offerCount));

        // Alt tuş ipucu çubuğu (klavye / oyun kolu otomatik değişir)
        UiKit.TusIpucuSatiri(
            container,
            "Sol/Sağ veya 1-2-3: Gez  ·  Enter/Tık: Lütuf Seç",
            "D-Pad/Sol Çubuk: Gez  ·  A: Lütuf Seç",
            UiKit.GovdeYaziBoyutu);
    }

    private void EnsureCardViews(int required)
    {
        while (cardViews.Count < required)
        {
            int index = cardViews.Count;
            cardViews.Add(CreateCardView(index));
        }
    }

    private CardView CreateCardView(int index)
    {
        float kartW = EtkinKartGenislik;
        float kartH = EtkinKartYukseklik;
        float kenarKalinlik = Mathf.Max(3.5f, cardBorderThickness);

        RectTransform rect = UiKit.Rect(cardsContainer, "Card_" + index);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(kartW, kartH);

        CanvasGroup group = UiKit.Fader(rect.gameObject);

        // Kartın arkasında duran yumuşak altın parıltı katmanı (hover/seçimde unscaled parlar).
        Image glow = CreateGlowImage(rect, cardGlowPadding);

        Image border = UiKit.Panel(rect, "Border", UiKit.PanelBorder);
        border.raycastTarget = false;
        UiKit.Anchor(border.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // ColorTint düğmesi için temel renk beyaz bırakılır; durum renkleri ColorBlock'ta ayarlanır.
        Image fill = UiKit.Panel(border.transform, "Fill", Color.white);
        UiKit.Anchor(
            fill.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(kenarKalinlik, kenarKalinlik),
            new Vector2(-kenarKalinlik, -kenarKalinlik));

        Button button = fill.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        button.transition = Selectable.Transition.ColorTint;
        ApplyDarkButtonColors(button, UiKit.PanelBg);

        int capturedIndex = index;
        button.onClick.AddListener(() => ChooseCard(capturedIndex));
        UiKit.BaglaDugmeSesleri(button);

        FocusRelay focusRelay = fill.gameObject.AddComponent<FocusRelay>();
        focusRelay.Bind(capturedIndex, HandleCardFocus);

        // Üstte stat rengi şeridi.
        Image statStrip = UiKit.Panel(fill.transform, "StatStrip", UiKit.PanelBorder);
        statStrip.raycastTarget = false;
        UiKit.Anchor(
            statStrip.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -statStripHeight),
            Vector2.zero);

        // Sol üstte kısayol tuşu veya KİLİTLİ etiketi.
        TextMeshProUGUI keyLabel = UiKit.Label(
            fill.transform,
            "KeyLabel",
            string.Empty,
            20f,
            UiKit.Gold,
            TextAlignmentOptions.MidlineLeft);
        keyLabel.fontStyle = FontStyles.Bold;
        keyLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(
            keyLabel.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(22f, -52f),
            new Vector2(160f, -18f));

        // Üst ortada Lütuf ikonu (BuffIcons.cs)
        Image iconFrame = UiKit.Panel(fill.transform, "IconFrame", UiKit.PanelBorder);
        iconFrame.raycastTarget = false;
        UiKit.Anchor(
            iconFrame.rectTransform,
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(-38f, -96f),
            new Vector2(38f, -20f));

        Image iconBg = UiKit.Panel(iconFrame.transform, "IconBg", IconBoxBgColor);
        iconBg.raycastTarget = false;
        UiKit.Anchor(iconBg.rectTransform, Vector2.zero, Vector2.one, new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        RectTransform iconRect = UiKit.Rect(iconBg.transform, "IconTexture");
        UiKit.Anchor(iconRect, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
        RawImage iconImage = iconRect.gameObject.AddComponent<RawImage>();
        iconImage.raycastTarget = false;

        // Lütuf adı.
        TextMeshProUGUI titleLabel = UiKit.Label(
            fill.transform,
            "TitleLabel",
            string.Empty,
            30f,
            UiKit.Text,
            TextAlignmentOptions.Center);
        titleLabel.fontStyle = FontStyles.Bold;
        titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        titleLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            titleLabel.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(20f, -150f),
            new Vector2(-20f, -106f));

        // Mekanik etki açıklaması.
        TextMeshProUGUI effectLabel = UiKit.Label(
            fill.transform,
            "EffectLabel",
            string.Empty,
            UiKit.GovdeYaziBoyutu,
            UiKit.Text,
            TextAlignmentOptions.TopLeft);
        effectLabel.lineSpacing = 4f;
        effectLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            effectLabel.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(24f, -322f),
            new Vector2(-24f, -162f));

        // Tat metni (italik, soluk).
        TextMeshProUGUI flavorLabel = UiKit.Label(
            fill.transform,
            "FlavorLabel",
            string.Empty,
            18f,
            UiKit.TextDim,
            TextAlignmentOptions.TopLeft);
        flavorLabel.fontStyle = FontStyles.Italic;
        flavorLabel.lineSpacing = 3f;
        flavorLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            flavorLabel.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(24f, 120f),
            new Vector2(-24f, 206f));

        // Alt ayırıcı çizgi.
        Image divider = UiKit.Panel(fill.transform, "Divider", UiKit.PanelBorder);
        divider.raycastTarget = false;
        UiKit.Anchor(
            divider.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(22f, 108f),
            new Vector2(-22f, 110f));

        // Stat şartı satırı ("Şart: Güç 3").
        TextMeshProUGUI reqLabel = UiKit.Label(
            fill.transform,
            "RequirementLabel",
            string.Empty,
            22f,
            UiKit.TextDim,
            TextAlignmentOptions.MidlineLeft);
        reqLabel.fontStyle = FontStyles.Bold;
        reqLabel.textWrappingMode = TextWrappingModes.NoWrap;
        reqLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            reqLabel.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(24f, 60f),
            new Vector2(-24f, 98f));

        // Kilit nedeni satırı ("Kilitli: Güç 2/3") veya açık durum etiketi.
        TextMeshProUGUI lockReasonLabel = UiKit.Label(
            fill.transform,
            "LockReasonLabel",
            string.Empty,
            22f,
            UiKit.Danger,
            TextAlignmentOptions.MidlineLeft);
        lockReasonLabel.fontStyle = FontStyles.Bold;
        lockReasonLabel.textWrappingMode = TextWrappingModes.NoWrap;
        lockReasonLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            lockReasonLabel.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(24f, 18f),
            new Vector2(-24f, 56f));

        return new CardView
        {
            Root = rect.gameObject,
            Rect = rect,
            Group = group,
            Glow = glow,
            GlowRect = glow != null ? glow.rectTransform : null,
            Border = border,
            Fill = fill,
            StatStrip = statStrip,
            IconFrame = iconFrame,
            IconImage = iconImage,
            Button = button,
            KeyLabel = keyLabel,
            TitleLabel = titleLabel,
            EffectLabel = effectLabel,
            FlavorLabel = flavorLabel,
            Divider = divider,
            RequirementLabel = reqLabel,
            LockReasonLabel = lockReasonLabel
        };
    }

    private void BuildReplaceScreen(Transform parent)
    {
        RectTransform container = UiKit.Rect(parent, "ReplaceScreen");
        replaceRoot = container.gameObject;

        // Standart başlık + tek cümle açıklama
        UiKit.EkranBasligi(
            container,
            "LÜTUF DEĞİŞİMİ",
            "8 Lütuf yuvan dolu; değiştirmek istediğin mevcut Lütfu seç ya da yenisini reddet.",
            TextAlignmentOptions.Center,
            44f,
            UiKit.GovdeYaziBoyutu);

        // Oyuncunun seçtiği yeni Lütuf önizlemesi (altın çerçeveli + ikonlu).
        Image previewBorder = UiKit.Panel(container, "PendingPreview", UiKit.Gold);
        previewBorder.raycastTarget = false;
        UiKit.Anchor(
            previewBorder.rectTransform,
            new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(-430f, -278f),
            new Vector2(430f, -142f));

        Image previewFill = UiKit.Panel(previewBorder.transform, "Fill", UiKit.PanelBg);
        previewFill.raycastTarget = false;
        UiKit.Anchor(
            previewFill.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(3f, 3f),
            new Vector2(-3f, -3f));

        previewStatStrip = UiKit.Panel(previewFill.transform, "StatStrip", UiKit.Gold);
        previewStatStrip.raycastTarget = false;
        UiKit.Anchor(
            previewStatStrip.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -6f),
            Vector2.zero);

        previewIconFrame = UiKit.Panel(previewFill.transform, "PreviewIconFrame", UiKit.Gold);
        previewIconFrame.raycastTarget = false;
        UiKit.Anchor(
            previewIconFrame.rectTransform,
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(22f, -38f),
            new Vector2(98f, 38f));

        Image previewIconBg = UiKit.Panel(previewIconFrame.transform, "IconBg", IconBoxBgColor);
        previewIconBg.raycastTarget = false;
        UiKit.Anchor(previewIconBg.rectTransform, Vector2.zero, Vector2.one, new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        RectTransform previewIconRect = UiKit.Rect(previewIconBg.transform, "IconTexture");
        UiKit.Anchor(previewIconRect, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f));
        previewIconImage = previewIconRect.gameObject.AddComponent<RawImage>();
        previewIconImage.raycastTarget = false;

        TextMeshProUGUI previewTag = UiKit.Label(
            previewFill.transform,
            "Tag",
            "SEÇİLEN YENİ LÜTUF",
            16f,
            UiKit.Gold,
            TextAlignmentOptions.MidlineLeft);
        previewTag.fontStyle = FontStyles.Bold;
        UiKit.Anchor(
            previewTag.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(0.6f, 1f),
            new Vector2(118f, -34f),
            new Vector2(-12f, -10f));

        previewReqLabel = UiKit.Label(
            previewFill.transform,
            "PreviewReq",
            string.Empty,
            18f,
            UiKit.TextDim,
            TextAlignmentOptions.MidlineRight);
        previewReqLabel.fontStyle = FontStyles.Bold;
        previewReqLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(
            previewReqLabel.rectTransform,
            new Vector2(0.55f, 1f),
            new Vector2(1f, 1f),
            new Vector2(8f, -34f),
            new Vector2(-20f, -10f));

        previewTitleLabel = UiKit.Label(
            previewFill.transform,
            "Title",
            string.Empty,
            26f,
            UiKit.Text,
            TextAlignmentOptions.MidlineLeft);
        previewTitleLabel.fontStyle = FontStyles.Bold;
        previewTitleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        previewTitleLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            previewTitleLabel.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(118f, -72f),
            new Vector2(-20f, -36f));

        previewEffectLabel = UiKit.Label(
            previewFill.transform,
            "Effect",
            string.Empty,
            20f,
            UiKit.TextDim,
            TextAlignmentOptions.TopLeft);
        previewEffectLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            previewEffectLabel.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(118f, 10f),
            new Vector2(-20f, -74f));

        // Mevcut Lütuflar ızgarası.
        replaceGridRoot = UiKit.Rect(container, "ReplaceGrid");
        UiKit.Anchor(
            replaceGridRoot,
            Vector2.zero,
            Vector2.one,
            new Vector2(80f, 166f),
            new Vector2(-80f, -296f));

        EnsureReplaceSlots(8);

        // Reddet butonu.
        rejectButton = UiKit.Button(container, "RejectButton", "Yeni Lütfu Reddet", 24f, RejectPending);
        TextMeshProUGUI rejectLabel = rejectButton.GetComponentInChildren<TextMeshProUGUI>();
        if (rejectLabel != null) rejectLabel.fontStyle = FontStyles.Bold;
        UiKit.Anchor(
            (RectTransform)rejectButton.transform,
            new Vector2(0.5f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(-180f, 76f),
            new Vector2(180f, 136f));

        // Alt tuş ipucu çubuğu
        UiKit.TusIpucuSatiri(
            container,
            "Ok/WASD: Gez  ·  Enter: Değiştir  ·  Esc: Reddet",
            "D-Pad/Sol Çubuk: Gez  ·  A: Değiştir  ·  B: Reddet",
            UiKit.GovdeYaziBoyutu);

        replaceRoot.SetActive(false);
    }

    private void EnsureReplaceSlots(int required)
    {
        while (replaceSlotViews.Count < required)
        {
            int index = replaceSlotViews.Count;
            replaceSlotViews.Add(CreateReplaceSlotView(index));
        }
    }

    private ReplaceSlotView CreateReplaceSlotView(int index)
    {
        float yuvaW = EtkinYuvaGenislik;
        float yuvaH = EtkinYuvaYukseklik;

        RectTransform rect = UiKit.Rect(replaceGridRoot, "ReplaceSlot_" + index);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(yuvaW, yuvaH);

        Image glow = CreateGlowImage(rect, cardGlowPadding * 0.65f);

        Image border = UiKit.Panel(rect, "Border", UiKit.PanelBorder);
        border.raycastTarget = false;
        UiKit.Anchor(border.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        Image fill = UiKit.Panel(border.transform, "Fill", Color.white);
        UiKit.Anchor(
            fill.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(3f, 3f),
            new Vector2(-3f, -3f));

        Button button = fill.gameObject.AddComponent<Button>();
        button.targetGraphic = fill;
        button.transition = Selectable.Transition.ColorTint;
        ApplyDarkButtonColors(button, UiKit.PanelBg);

        int capturedIndex = index;
        button.onClick.AddListener(() => ReplaceSlot(capturedIndex));
        UiKit.BaglaDugmeSesleri(button);

        FocusRelay focusRelay = fill.gameObject.AddComponent<FocusRelay>();
        focusRelay.Bind(capturedIndex, HandleSlotFocus);

        Image statStrip = UiKit.Panel(fill.transform, "StatStrip", UiKit.PanelBorder);
        statStrip.raycastTarget = false;
        UiKit.Anchor(
            statStrip.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -6f),
            Vector2.zero);

        Image iconFrame = UiKit.Panel(fill.transform, "IconFrame", UiKit.PanelBorder);
        iconFrame.raycastTarget = false;
        UiKit.Anchor(
            iconFrame.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(14f, -68f),
            new Vector2(64f, -18f));

        Image iconBg = UiKit.Panel(iconFrame.transform, "IconBg", IconBoxBgColor);
        iconBg.raycastTarget = false;
        UiKit.Anchor(iconBg.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        RectTransform iconRect = UiKit.Rect(iconBg.transform, "IconTexture");
        UiKit.Anchor(iconRect, Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -6f));
        RawImage iconImage = iconRect.gameObject.AddComponent<RawImage>();
        iconImage.raycastTarget = false;

        TextMeshProUGUI titleLabel = UiKit.Label(
            fill.transform,
            "Title",
            string.Empty,
            22f,
            UiKit.Text,
            TextAlignmentOptions.MidlineLeft);
        titleLabel.fontStyle = FontStyles.Bold;
        titleLabel.textWrappingMode = TextWrappingModes.NoWrap;
        titleLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            titleLabel.rectTransform,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(76f, -56f),
            new Vector2(-14f, -16f));

        TextMeshProUGUI effectLabel = UiKit.Label(
            fill.transform,
            "Effect",
            string.Empty,
            18f,
            UiKit.TextDim,
            TextAlignmentOptions.TopLeft);
        effectLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(
            effectLabel.rectTransform,
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(14f, 10f),
            new Vector2(-14f, -74f));

        return new ReplaceSlotView
        {
            Root = rect.gameObject,
            Rect = rect,
            Glow = glow,
            GlowRect = glow != null ? glow.rectTransform : null,
            Border = border,
            Fill = fill,
            StatStrip = statStrip,
            IconFrame = iconFrame,
            IconImage = iconImage,
            Button = button,
            TitleLabel = titleLabel,
            EffectLabel = effectLabel
        };
    }

    // =====================================================================
    // Ekran Doldurma, Gezinme ve Vurgulama
    // =====================================================================

    private void ShowSelectionScreen()
    {
        if (selectionRoot != null) selectionRoot.SetActive(true);
        if (replaceRoot != null) replaceRoot.SetActive(false);

        int count = offers.Count;
        EnsureCardViews(count);

        float kartW = EtkinKartGenislik;
        float aralik = EtkinKartAralik;
        float totalWidth = count * kartW + Mathf.Max(0, count - 1) * aralik;
        float startX = -totalWidth * 0.5f + kartW * 0.5f;

        for (int i = 0; i < cardViews.Count; i++)
        {
            CardView view = cardViews[i];
            bool active = i < count;
            view.Root.SetActive(active);
            view.GlowAlpha = 0f;
            SetGlowVisual(view.Glow, view.GlowRect, 0f, 1f);
            if (!active) continue;

            view.Rect.anchoredPosition = new Vector2(startX + i * (kartW + aralik), 0f);
            PopulateCardView(view, offers[i], i);
        }
    }

    private void PopulateCardView(CardView view, ChestOffer offer, int index)
    {
        LutufData lutuf = offer.Lutuf;
        bool locked = offer.Locked;
        view.Locked = locked;

        view.Button.interactable = !locked;
        ApplyDarkButtonColors(view.Button, locked ? LockedFillColor : UiKit.PanelBg);

        Texture2D iconTex = BuffIcons.Get(lutuf.Effect);
        if (view.IconImage != null)
        {
            view.IconImage.texture = iconTex;
            view.IconImage.color = locked ? UiKit.Locked : lutuf.Color;
        }

        string statSartMetni = "Şart: " + lutuf.ShortRequirement;

        if (locked)
        {
            view.Group.alpha = 0.66f;
            view.Border.color = UiKit.Locked;
            view.StatStrip.color = Color.Lerp(lutuf.Color, LockedStripTint, 0.72f);
            if (view.IconFrame != null) view.IconFrame.color = UiKit.Locked;
            view.KeyLabel.color = UiKit.Locked;
            view.KeyLabel.text = "KİLİTLİ";
            view.TitleLabel.color = UiKit.Locked;
            view.TitleLabel.text = lutuf.DisplayName ?? string.Empty;
            view.EffectLabel.color = UiKit.Locked;
            view.EffectLabel.text = lutuf.EffectText ?? string.Empty;
            view.FlavorLabel.color = UiKit.Locked;
            view.FlavorLabel.text = lutuf.Flavor ?? string.Empty;
            view.Divider.color = UiKit.Locked;
            view.RequirementLabel.color = UiKit.TextDim;
            view.RequirementLabel.text = statSartMetni;
            view.LockReasonLabel.gameObject.SetActive(true);
            view.LockReasonLabel.color = new Color(0.94f, 0.42f, 0.38f, 1f);
            view.LockReasonLabel.text = KilitNedeniMetni(lutuf);
            return;
        }

        view.Group.alpha = 1f;
        view.Border.color = UiKit.PanelBorder;
        view.StatStrip.color = lutuf.Color;
        if (view.IconFrame != null) view.IconFrame.color = lutuf.Color;
        view.KeyLabel.color = UiKit.Gold;
        view.KeyLabel.text = "[" + (index + 1) + "]";
        view.TitleLabel.color = UiKit.Text;
        view.TitleLabel.text = lutuf.DisplayName ?? string.Empty;
        view.EffectLabel.color = UiKit.Text;
        view.EffectLabel.text = lutuf.EffectText ?? string.Empty;
        view.FlavorLabel.color = UiKit.TextDim;
        view.FlavorLabel.text = lutuf.Flavor ?? string.Empty;
        view.Divider.color = UiKit.PanelBorder;
        view.RequirementLabel.color = UiKit.TextDim;
        view.RequirementLabel.text = statSartMetni;
        view.LockReasonLabel.gameObject.SetActive(true);
        view.LockReasonLabel.color = UiKit.Gold;
        view.LockReasonLabel.text = "Açık · Seçilebilir";
    }

    private void BaglaVeOdaklaSecim()
    {
        navBuffer.Clear();
        int ilkAcikIndeks = -1;

        for (int i = 0; i < offers.Count && i < cardViews.Count; i++)
        {
            CardView view = cardViews[i];
            if (!view.Root.activeSelf || view.Locked || !view.Button.interactable) continue;
            navBuffer.Add(view.Button);
            if (ilkAcikIndeks < 0) ilkAcikIndeks = i;
        }

        defaultSelectable = UiKit.GezinmeBagla(navBuffer, false, true);
        if (defaultSelectable != null)
        {
            selectedCardIndex = ilkAcikIndeks;
            UiKit.Sec(defaultSelectable);
            RefreshCardBorders();
        }
    }

    private void ShowReplaceScreen()
    {
        if (selectionRoot != null) selectionRoot.SetActive(false);
        if (replaceRoot != null) replaceRoot.SetActive(true);
        ClearEventSystemSelection();

        if (pendingLutuf != null)
        {
            if (previewStatStrip != null) previewStatStrip.color = pendingLutuf.Color;
            if (previewIconFrame != null) previewIconFrame.color = pendingLutuf.Color;
            if (previewIconImage != null)
            {
                previewIconImage.texture = BuffIcons.Get(pendingLutuf.Effect);
                previewIconImage.color = pendingLutuf.Color;
            }
            if (previewTitleLabel != null) previewTitleLabel.text = pendingLutuf.DisplayName ?? string.Empty;
            if (previewEffectLabel != null) previewEffectLabel.text = pendingLutuf.EffectText ?? string.Empty;
            if (previewReqLabel != null) previewReqLabel.text = "Şart: " + pendingLutuf.ShortRequirement;
        }

        RunState run = RunState.Instance;
        IReadOnlyList<LutufData> owned = run != null ? run.Lutuflar : null;
        int count = owned != null ? owned.Count : 0;

        EnsureReplaceSlots(count);

        int cols = Mathf.Max(1, replaceColumns);
        int rows = Mathf.Max(1, Mathf.CeilToInt((float)count / cols));
        int usedCols = Mathf.Min(cols, Mathf.Max(1, count));
        float yuvaW = EtkinYuvaGenislik;
        float yuvaH = EtkinYuvaYukseklik;
        float yuvaAralik = EtkinYuvaAralik;

        float totalWidth = usedCols * yuvaW + Mathf.Max(0, usedCols - 1) * yuvaAralik;
        float totalHeight = rows * yuvaH + Mathf.Max(0, rows - 1) * yuvaAralik;
        float startX = -totalWidth * 0.5f + yuvaW * 0.5f;
        float startY = totalHeight * 0.5f - yuvaH * 0.5f;

        for (int i = 0; i < replaceSlotViews.Count; i++)
        {
            ReplaceSlotView view = replaceSlotViews[i];
            bool active = i < count;
            view.Root.SetActive(active);
            view.GlowAlpha = 0f;
            SetGlowVisual(view.Glow, view.GlowRect, 0f, 1f);
            if (!active) continue;

            int col = i % cols;
            int row = i / cols;
            view.Rect.anchoredPosition = new Vector2(
                startX + col * (yuvaW + yuvaAralik),
                startY - row * (yuvaH + yuvaAralik));

            LutufData lutuf = owned[i];
            view.Border.color = UiKit.PanelBorder;
            view.StatStrip.color = lutuf != null ? lutuf.Color : UiKit.PanelBorder;
            if (view.IconFrame != null) view.IconFrame.color = lutuf != null ? lutuf.Color : UiKit.PanelBorder;
            if (view.IconImage != null)
            {
                view.IconImage.texture = lutuf != null ? BuffIcons.Get(lutuf.Effect) : BuffIcons.EmptySlot();
                view.IconImage.color = lutuf != null ? lutuf.Color : UiKit.TextDim;
            }
            view.TitleLabel.text = lutuf != null ? (lutuf.DisplayName ?? string.Empty) : string.Empty;
            view.EffectLabel.text = lutuf != null ? (lutuf.EffectText ?? string.Empty) : string.Empty;
        }
    }

    private void BaglaVeOdaklaDegisim()
    {
        navBuffer.Clear();
        for (int i = 0; i < replaceSlotViews.Count; i++)
        {
            ReplaceSlotView view = replaceSlotViews[i];
            if (!view.Root.activeSelf) continue;
            navBuffer.Add(view.Button);
        }

        int sutun = Mathf.Max(1, replaceColumns);
        defaultSelectable = UiKit.GezinmeBaglaIzgara(navBuffer, sutun, rejectButton);
        if (defaultSelectable != null)
        {
            selectedSlotIndex = navBuffer.Count > 0 ? 0 : -1;
            UiKit.Sec(defaultSelectable);
            RefreshSlotBorders();
        }
    }

    private void HandleCardFocus(int index, bool isSelectEvent, bool active)
    {
        if (!isOpen || inReplaceScreen) return;
        if (index < 0 || index >= cardViews.Count) return;

        CardView view = cardViews[index];
        if (view.Locked) return;

        if (isSelectEvent)
        {
            if (active) selectedCardIndex = index;
            else if (selectedCardIndex == index) selectedCardIndex = -1;
        }
        else
        {
            if (active) hoveredCardIndex = index;
            else if (hoveredCardIndex == index) hoveredCardIndex = -1;
        }

        RefreshCardBorders();
    }

    private void HighlightSelectedCard(int selectedIndex)
    {
        selectedCardIndex = selectedIndex;
        hoveredCardIndex = selectedIndex;
        RefreshCardBorders();
    }

    private void RefreshCardBorders()
    {
        for (int i = 0; i < cardViews.Count; i++)
        {
            CardView view = cardViews[i];
            if (!view.Root.activeSelf) continue;

            if (view.Locked)
            {
                view.Border.color = UiKit.Locked;
            }
            else
            {
                bool vurgulu = i == hoveredCardIndex || i == selectedCardIndex;
                view.Border.color = vurgulu ? UiKit.Gold : UiKit.PanelBorder;
            }
        }
    }

    private void HandleSlotFocus(int index, bool isSelectEvent, bool active)
    {
        if (!isOpen || !inReplaceScreen) return;
        if (index < 0 || index >= replaceSlotViews.Count) return;

        if (isSelectEvent)
        {
            if (active) selectedSlotIndex = index;
            else if (selectedSlotIndex == index) selectedSlotIndex = -1;
        }
        else
        {
            if (active) hoveredSlotIndex = index;
            else if (hoveredSlotIndex == index) hoveredSlotIndex = -1;
        }

        RefreshSlotBorders();
    }

    private void RefreshSlotBorders()
    {
        for (int i = 0; i < replaceSlotViews.Count; i++)
        {
            ReplaceSlotView view = replaceSlotViews[i];
            if (!view.Root.activeSelf) continue;
            bool vurgulu = i == hoveredSlotIndex || i == selectedSlotIndex;
            view.Border.color = vurgulu ? UiKit.Gold : UiKit.PanelBorder;
        }
    }

    private void UpdateCardGlows(float udt)
    {
        if (udt <= 0f) return;

        glowTimer += udt;
        float nabiz = 0.5f + 0.5f * Mathf.Sin(glowTimer * cardGlowPulseSpeed);
        float hedefAlfa = Mathf.Clamp01(cardGlowBaseAlpha + nabiz * cardGlowPulseAmplitude);
        float hedefOlcek = 1f + nabiz * 0.024f;
        float adim = Mathf.Clamp01(udt * cardGlowFadeSpeed);

        if (!inReplaceScreen)
        {
            for (int i = 0; i < cardViews.Count; i++)
            {
                CardView view = cardViews[i];
                if (view.Glow == null || !view.Root.activeSelf) continue;

                bool vurgulu = !view.Locked && (i == hoveredCardIndex || i == selectedCardIndex);
                float hedef = vurgulu ? hedefAlfa : 0f;
                view.GlowAlpha = Mathf.Lerp(view.GlowAlpha, hedef, adim);
                if (view.GlowAlpha < 0.004f && !vurgulu) view.GlowAlpha = 0f;

                SetGlowVisual(view.Glow, view.GlowRect, view.GlowAlpha, vurgulu ? hedefOlcek : 1f);
            }
            return;
        }

        for (int i = 0; i < replaceSlotViews.Count; i++)
        {
            ReplaceSlotView view = replaceSlotViews[i];
            if (view.Glow == null || !view.Root.activeSelf) continue;

            bool vurgulu = i == hoveredSlotIndex || i == selectedSlotIndex;
            float hedef = vurgulu ? hedefAlfa * 0.9f : 0f;
            view.GlowAlpha = Mathf.Lerp(view.GlowAlpha, hedef, adim);
            if (view.GlowAlpha < 0.004f && !vurgulu) view.GlowAlpha = 0f;

            SetGlowVisual(view.Glow, view.GlowRect, view.GlowAlpha, vurgulu ? hedefOlcek : 1f);
        }
    }

    /// <summary>Kilitli Lütuf için "Kilitli: Güç 2/3" biçiminde kilit nedenini üretir.</summary>
    private static string KilitNedeniMetni(LutufData lutuf)
    {
        if (lutuf == null) return "Kilitli";
        PlayerProgress progress = PlayerProgress.Instance;
        int mevcut = progress != null ? progress.GetStat(lutuf.RequiredStat) : 0;
        return "Kilitli: " + PlayerProgress.StatName(lutuf.RequiredStat) + " " + mevcut + "/" + lutuf.RequiredLevel;
    }

    private static void SetGlowVisual(Image glow, RectTransform glowRect, float alpha, float scale)
    {
        if (glow == null) return;

        bool gorunur = alpha > 0.003f;
        if (glow.enabled != gorunur) glow.enabled = gorunur;
        if (!gorunur) return;

        Color c = UiKit.Gold;
        c.a = alpha;
        glow.color = c;

        if (glowRect != null)
        {
            glowRect.localScale = new Vector3(scale, scale, 1f);
        }
    }

    private Image CreateGlowImage(RectTransform parent, float padding)
    {
        EnsureCardGlowSprite();
        Image glow = UiKit.Panel(parent, "AltinParilti", new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0f));
        glow.raycastTarget = false;
        glow.sprite = cardGlowSprite;
        glow.type = Image.Type.Sliced;
        glow.enabled = false;
        UiKit.Anchor(
            glow.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(-padding, -padding),
            new Vector2(padding, padding));
        return glow;
    }

    private void EnsureCardGlowSprite()
    {
        if (cardGlowSprite != null) return;

        const int boyut = 64;
        const int kenar = 20;
        cardGlowTexture = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            name = "T_ChestPanel_KartParilti",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                // 9-slice iç dikdörtgenden kenara doğru yumuşak altın hale.
                float dx = x < kenar ? (float)(kenar - x) / kenar : (x >= boyut - kenar ? (float)(x - (boyut - 1 - kenar)) / kenar : 0f);
                float dy = y < kenar ? (float)(kenar - y) / kenar : (y >= boyut - kenar ? (float)(y - (boyut - 1 - kenar)) / kenar : 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float disSolma = Mathf.Clamp01(1f - d);
                float alfa = disSolma * disSolma * (3f - 2f * disSolma);
                cardGlowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        cardGlowTexture.Apply(false, true);
        cardGlowSprite = Sprite.Create(
            cardGlowTexture,
            new Rect(0f, 0f, boyut, boyut),
            new Vector2(0.5f, 0.5f),
            100f,
            0u,
            SpriteMeshType.FullRect,
            new Vector4(kenar, kenar, kenar, kenar));
    }

    private void GizleAninda()
    {
        if (backdropGroup != null)
        {
            backdropGroup.alpha = 0f;
            backdropGroup.interactable = false;
            backdropGroup.blocksRaycasts = false;
        }
        if (animRoot != null) animRoot.localScale = Vector3.one;
        if (backdropRoot != null) backdropRoot.SetActive(false);
    }

    private static void ClearEventSystemSelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private static void ApplyDarkButtonColors(Button button, Color normal)
    {
        Color highlighted = Color.Lerp(normal, Color.white, 0.14f);
        highlighted.a = normal.a;

        Color selected = UiKit.PanelSeciliBg;

        Color pressed = Color.Lerp(normal, Color.black, 0.22f);
        pressed.a = normal.a;

        Color disabled = normal;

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
