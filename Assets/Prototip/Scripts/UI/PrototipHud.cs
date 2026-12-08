using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UGUI ve TextMeshPro tabanlı oyun içi HUD.
/// Canvas çalışma zamanında <see cref="UiKit"/> ile 1920x1080 referansında kurulur.
///
/// Sol üst   : Kader Kırıntısı (+N artışı), konum, kalan düşman
/// Sağ üst   : dört stat seviyesi, kuşanılmış eşyalar
/// Sağ alt   : koşu lütuf yuvaları
/// Sol alt   : son atış dökümü (yalnızca hile menüsünden açılınca görünür)
/// Üst orta  : boss can çubuğu ve kısa süreli tost mesajları
/// Alt orta  : zar tepsisi, etkileşim ipucu ve temel kontrol özeti
/// </summary>
public class PrototipHud : MonoBehaviour
{
    /// <summary>Sahnedeki tek HUD örneği. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static PrototipHud Instance { get; private set; }

    [Header("Referanslar")]
    [SerializeField, Tooltip("Oyuncu canı referansı (sahne kurucu bağlar).")]
    private PlayerHealth playerHealth;
    [SerializeField, Tooltip("Zar tepsisi için zar havuzu.")]
    private DiceManager diceManager;
    [SerializeField, Tooltip("Alt ortadaki zar tepsisi bileşeni (sahne kurucu bağlar).")]
    private ZarTepsisi zarTepsisi;
    [SerializeField, Tooltip("Konum ve oda bilgisi için zindan yöneticisi.")]
    private DungeonManager dungeon;
    [SerializeField, Tooltip("Etkileşim ipucu için oyuncunun etkileşim bileşeni.")]
    private PlayerInteractor interactor;
    [SerializeField, Tooltip("Lütuf yuvaları için koşu durumu.")]
    private RunState runState;
    [SerializeField, Tooltip("Kuşanılmış eşya listesi için kalıcı donanım.")]
    private PlayerLoadout loadout;
    [SerializeField, Tooltip("Kırıntı dünya→ekran uçuşu için izometrik kamera.")]
    private IsometricCamera isoCamera;

    [Header("Canvas ve Güncelleme")]
    [SerializeField, Tooltip("HUD Canvas sıralama önceliği.")]
    private int canvasSortOrder = 10;
    [SerializeField, Tooltip("Olayı olmayan verilerin okunma aralığı (saniye, ~10 Hz).")]
    private float pollInterval = 0.1f;

    [Header("Kader Kırıntısı Artışı")]
    [SerializeField, Tooltip("Kırıntı artınca çıkan +N yazısının görünme süresi (saniye).")]
    private float shardPopupDuration = 1.1f;
    [SerializeField, Tooltip("+N yazısının yukarı kayma mesafesi (piksel).")]
    private float shardPopupRise = 26f;

    [Header("Lütuf Yuvaları")]
    [SerializeField, Tooltip("Lütuf kutusunun genişliği (piksel).")]
    private float buffBoxWidth = 112f;
    [SerializeField, Tooltip("Lütuf kutusunun yüksekliği (piksel).")]
    private float buffBoxHeight = 40f;
    [SerializeField, Tooltip("Lütuf kutuları arası boşluk (piksel).")]
    private float buffBoxGap = 8f;
    [SerializeField, Tooltip("Bir satırdaki en fazla lütuf kutusu sayısı.")]
    private int buffColumns = 4;
    [SerializeField, Tooltip("Kısaltılmış lütuf adı karakter üst sınırı.")]
    private int buffNameMaxChars = 10;
    [SerializeField, Tooltip("Yeni alınan lütuf yuvasının parlama süresi (saniye).")]
    private float slotFlashDuration = 1.2f;

    [Header("Tost Mesajı ve Kenar Vinyeti")]
    [SerializeField, Tooltip("Tost mesajının sönme süresi (saniye).")]
    private float messageFadeDuration = 0.4f;
    [SerializeField, Tooltip("Hasar/çatlama anında tam ekran kırmızı kenar vinyetinin sönme süresi (saniye).")]
    private float hurtFlashDuration = 0.42f;
    [SerializeField, Range(0f, 1f), Tooltip("Kenar vinyeti CanvasGroup başlangıç saydamlığı.")]
    private float hurtFlashAlpha = 0.78f;

    [Header("Zar Çatladı Bildirimi")]
    [SerializeField, Tooltip("Oyuncu hasar alınca beliren 'ZAR ÇATLADI' yazısının solma süresi (saniye).")]
    private float diceCrackedBannerDuration = 1f;
    [SerializeField, Tooltip("'ZAR ÇATLADI' yazısının boyutu (piksel).")]
    private float diceCrackedFontSize = 54f;

    // --- Koyu tema yardımcı renkleri (altın yalnızca oyuncuya ait öğelerde) ---
    private static readonly Color BossEnragedBar = new Color(0.90f, 0.22f, 0.16f, 1f);
    private static readonly Color SoftPanelBg = new Color(0.055f, 0.059f, 0.078f, 0.78f);
    private static readonly Color StatAdRengi = new Color(UiKit.Text.r, UiKit.Text.g, UiKit.Text.b, 0.86f);
    private static readonly Color IkincilBaslikRengi = new Color(UiKit.TextDim.r, UiKit.TextDim.g, UiKit.TextDim.b, 0.72f);
    private static readonly Color IkincilIpucuRengi = new Color(UiKit.TextDim.r, UiKit.TextDim.g, UiKit.TextDim.b, 0.62f);
    private static readonly Color IkincilEsyaRengi = new Color(UiKit.Text.r, UiKit.Text.g, UiKit.Text.b, 0.78f);
    private static readonly Color BosYuvaCerceveRengi = new Color(UiKit.PanelBorder.r, UiKit.PanelBorder.g, UiKit.PanelBorder.b, 0.34f);
    private static readonly Color BosYuvaDolguRengi = new Color(UiKit.Bg.r, UiKit.Bg.g, UiKit.Bg.b, 0.30f);
    private static readonly Color BosYuvaYaziRengi = new Color(UiKit.TextDim.r, UiKit.TextDim.g, UiKit.TextDim.b, 0.28f);
    private static readonly Color BosPanelCerceveRengi = new Color(UiKit.PanelBorder.r, UiKit.PanelBorder.g, UiKit.PanelBorder.b, 0.48f);

    private const float EdgeMargin = 24f;
    private const float BorderThickness = 2f;
    private const float TopLeftWidth = 436f;
    private const float TopRightWidth = 296f;
    private const int KirintiNoktaHavuzBoyutu = 24;

    // --- Yardımcı slot yapıları ------------------------------------------

    private struct UiKirintiNokta
    {
        public GameObject Nesne;
        public RectTransform Rect;
        public Image Gorsel;
        public Vector2 Baslangic;
        public Vector2 Kontrol;
        public Vector2 Hedef;
        public float GecenSure;
        public float ToplamSure;
        public bool Aktif;
    }

    private sealed class BuffSlotView
    {
        public GameObject Root;
        public RectTransform Rect;
        public Image Border;
        public Image Fill;
        public TextMeshProUGUI Label;
        public bool Filled;
        public BuffId BuffId;
        public Color BorderColor;
    }

    // --- Önbelleğe alınmış dış referanslar -------------------------------
    private PlayerProgress progress;
    private CombatModifiers combatModifiers;
    private PlayerController playerController;

    private PlayerProgress subscribedProgress;
    private RunState subscribedRunState;
    private PlayerLoadout subscribedLoadout;
    private PlayerHealth subscribedPlayerHealth;
    private DungeonManager subscribedDungeon;

    // --- Kurulmuş UI bileşenleri -----------------------------------------
    private Canvas canvas;
    private RectTransform canvasRect;
    private Camera cachedMainCamera;
    private Image hurtFlashImage;
    private CanvasGroup hurtFlashGroup;
    private Texture2D kenarVinyetDoku;
    private Sprite kenarVinyetSprite;
    private Texture2D kirintiNoktaDoku;
    private Sprite kirintiNoktaSprite;
    private UiKirintiNokta[] kirintiNoktalari;
    private int kirintiNoktaImlec;
    private float aktifVinyetSuresi;
    private float shardLabelPunchTimeLeft;

    // Sol üst
    private RectTransform topLeftPanelRect;
    private TextMeshProUGUI shardsLabel;
    private TextMeshProUGUI shardPopupLabel;
    private RectTransform shardPopupRect;
    private Vector2 shardPopupBasePos;
    private TextMeshProUGUI locationLabel;
    private TextMeshProUGUI enemyCountLabel;

    // Sağ üst
    private RectTransform topRightPanelRect;
    private TextMeshProUGUI strengthValueLabel;
    private TextMeshProUGUI agilityValueLabel;
    private TextMeshProUGUI intellectValueLabel;
    private TextMeshProUGUI enduranceValueLabel;
    private TextMeshProUGUI itemsHeaderLabel;
    private TextMeshProUGUI itemsListLabel;

    // Sağ alt (Lütuf yuvaları)
    private RectTransform buffPanelRect;
    private Image buffPanelBorder;
    private TextMeshProUGUI buffHeaderLabel;
    private RectTransform buffGridRoot;
    private readonly List<BuffSlotView> buffSlots = new List<BuffSlotView>(8);

    // Üst orta (Boss can çubuğu ve tost mesajı)
    private GameObject bossPanelRoot;
    private TextMeshProUGUI bossNameLabel;
    private RectTransform bossFillRect;
    private Image bossFillImage;
    private TextMeshProUGUI bossHpLabel;

    private GameObject messageRoot;
    private CanvasGroup messageGroup;
    private TextMeshProUGUI messageLabel;

    // Üst orta (Yeni kostüm açıldı bildirimi — nötr çerçeve, 3 sn)
    private GameObject costumeNotifyRoot;
    private CanvasGroup costumeNotifyGroup;
    private TextMeshProUGUI costumeNotifyLabel;
    private float costumeNotifyTimeLeft;
    private const float CostumeNotifyDuration = 3f;

    // Üst / orta ("ZAR ÇATLADI" oyuncu hasarı vurgusu)
    private GameObject diceCrackedRoot;
    private CanvasGroup diceCrackedGroup;
    private TextMeshProUGUI diceCrackedLabel;
    private RectTransform diceCrackedRect;

    // Alt orta (Etkileşim ipucu)
    private GameObject promptRoot;
    private Image promptBorderImage;
    private TextMeshProUGUI promptLabel;

    // Sol alt (Son atış dökümü)
    private GameObject lastShotRoot;
    private TextMeshProUGUI lastShotLabel;

    // --- Animasyon ve zamanlayıcı durumları ------------------------------
    private float pollTimer;
    private float hurtFlashTimeLeft;
    private float diceCrackedTimeLeft;
    private float messageDuration;
    private float messageTimeLeft;
    private float shardPopupTimeLeft;
    private int shardPopupAmount;
    private bool buffFlashActive;

    // --- Değişim kontrol önbellekleri (GC önleme) ------------------------
    private readonly StringBuilder textBuilder = new StringBuilder(128);

    private int cachedShards = int.MinValue;
    private int cachedStrength = int.MinValue;
    private int cachedAgility = int.MinValue;
    private int cachedIntellect = int.MinValue;
    private int cachedEndurance = int.MinValue;

    private bool cachedLocationInit;
    private bool cachedInDungeon;
    private int cachedRoomNumber = -1;
    private int cachedTotalRooms = -1;
    private bool cachedInBossRoom;
    private string cachedRoomName;

    private bool cachedEnemyVisible;
    private int cachedEnemyCount = -1;

    private ShotBreakdown cachedLastShot;
    private string cachedLastShotText;

    private bool cachedPromptVisible;
    private bool cachedPromptCanInteract;
    private string cachedPromptText;

    private bool cachedBossVisible;
    private string cachedBossName;
    private bool cachedBossEnraged;
    private int cachedBossCurrent = -1;
    private int cachedBossMax = -1;

    // =====================================================================
    // Yaşam Döngüsü
    // =====================================================================

    private void Awake()
    {
        Instance = this;
        BuildUi();
        ResolveReferences();
    }

    private void OnEnable()
    {
        SubscribeEvents();
    }

    private void Start()
    {
        // Diğer yöneticilerin Awake'leri bizden sonra çalışmış olabilir.
        ResolveReferences();
        SubscribeEvents();
        RefreshAll();
        TryShowNextPendingCostumeNotification();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
        if (Instance == this) Instance = null;
        if (canvas != null) Destroy(canvas.gameObject);
        if (kenarVinyetSprite != null) Destroy(kenarVinyetSprite);
        if (kenarVinyetDoku != null) Destroy(kenarVinyetDoku);
        if (kirintiNoktaSprite != null) Destroy(kirintiNoktaSprite);
        if (kirintiNoktaDoku != null) Destroy(kirintiNoktaDoku);
    }

    private void Update()
    {
        // Zaman yavaşlamasından ve duraklatmadan etkilenmeyen arayüz akışı.
        float dt = Time.unscaledDeltaTime;

        UpdateHurtFlash(dt);
        UpdateDiceCrackedBanner(dt);
        UpdateToastMessage(dt);
        UpdateCostumeNotification(dt);
        UpdateShardPopup(dt);
        UpdateKirintiNoktalari(dt);
        UpdateShardLabelPunch(dt);
        UpdateBuffFlash();

        if (cachedPromptVisible && (GamePause.Paused || (playerController != null && !playerController.enabled)))
        {
            cachedPromptVisible = false;
            cachedPromptText = null;
            if (promptRoot != null) promptRoot.SetActive(false);
        }

        pollTimer -= dt;
        if (pollTimer <= 0f)
        {
            pollTimer = Mathf.Max(0.02f, pollInterval);
            PollDynamicData();
        }
    }

    // =====================================================================
    // Genel API (korunan imzalar)
    // =====================================================================

    /// <summary>Oyuncu hasar alınca tam ekran kırmızı kenar vinyetini kısa süre parlatır.</summary>
    public void FlashHurt()
    {
        FlashKenarVinyet();
    }

    /// <summary>
    /// Zar çatlaması veya hasar anında tam ekran kırmızı kenar vinyetini CanvasGroup alfasıyla
    /// (ölçeklenmemiş zamanla) parlatıp yumuşakça söndürür.
    /// </summary>
    public void FlashKenarVinyet(float sure = -1f)
    {
        if (hurtFlashImage == null || hurtFlashGroup == null) return;

        aktifVinyetSuresi = Mathf.Max(0.05f, sure > 0f ? sure : hurtFlashDuration);
        hurtFlashTimeLeft = aktifVinyetSuresi;
        hurtFlashGroup.alpha = Mathf.Clamp01(hurtFlashAlpha);
        if (!hurtFlashImage.gameObject.activeSelf) hurtFlashImage.gameObject.SetActive(true);
    }

    /// <summary>
    /// Dünya konumundan HUD Kader Kırıntısı sayacına uçan havuzlu küçük altın UI noktaları başlatır.
    /// </summary>
    public void KirintiNoktasiUcur(Vector3 dunyaKonumu, int adet = 3)
    {
        if (kirintiNoktalari == null || canvasRect == null || shardsLabel == null || adet <= 0) return;

        Camera cam = cachedMainCamera;
        if (cam == null)
        {
            if (isoCamera != null && isoCamera.Cam != null) cam = isoCamera.Cam;
            else cam = Camera.main;
            cachedMainCamera = cam;
        }
        if (cam == null) return;

        Vector3 ekranKonum = cam.WorldToScreenPoint(dunyaKonumu);
        if (ekranKonum.z <= 0f) return;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, ekranKonum, null, out Vector2 baslangic))
        {
            return;
        }

        // Hedef: sol üstteki Kader Kırıntısı sayacının kanvas yerel konumu.
        Vector3 sayacDunya = shardsLabel.rectTransform.TransformPoint(shardsLabel.rectTransform.rect.center);
        Vector2 hedef = canvasRect.InverseTransformPoint(sayacDunya);

        int eklenecek = Mathf.Clamp(adet, 1, 8);
        for (int i = 0; i < eklenecek; i++)
        {
            int idx = kirintiNoktaImlec;
            kirintiNoktaImlec = (kirintiNoktaImlec + 1) % kirintiNoktalari.Length;

            UiKirintiNokta slot = kirintiNoktalari[idx];
            if (slot.Nesne == null || slot.Rect == null) continue;

            Vector2 basSapma = new Vector2(Random.Range(-28f, 28f), Random.Range(-22f, 22f));
            Vector2 p0 = baslangic + basSapma;
            Vector2 orta = (p0 + hedef) * 0.5f;
            Vector2 dik = new Vector2(-(hedef.y - p0.y), hedef.x - p0.x);
            if (dik.sqrMagnitude > 0.01f) dik.Normalize();
            float kavis = Random.Range(-130f, 130f);

            slot.Baslangic = p0;
            slot.Kontrol = orta + dik * kavis + Vector2.up * Random.Range(25f, 95f);
            slot.Hedef = hedef;
            slot.GecenSure = 0f;
            slot.ToplamSure = Random.Range(0.42f, 0.62f);
            slot.Aktif = true;

            slot.Rect.anchoredPosition = p0;
            slot.Rect.localScale = Vector3.one * 0.85f;
            if (slot.Gorsel != null)
            {
                Color c = UiKit.Gold;
                c.a = 1f;
                slot.Gorsel.color = c;
            }
            if (!slot.Nesne.activeSelf) slot.Nesne.SetActive(true);

            kirintiNoktalari[idx] = slot;
        }
    }

    /// <summary>Ekranın üst ortasında kısa süreli koyu kutu mesajı gösterir; süre bitince solar.</summary>
    public void ShowMessage(string text, float duration = 2f)
    {
        if (messageRoot == null || messageLabel == null || messageGroup == null) return;

        if (string.IsNullOrEmpty(text))
        {
            messageTimeLeft = 0f;
            messageGroup.alpha = 0f;
            if (messageRoot.activeSelf) messageRoot.SetActive(false);
            return;
        }

        messageDuration = Mathf.Max(0.1f, duration);
        messageTimeLeft = messageDuration;
        messageLabel.text = text;
        messageGroup.alpha = 1f;
        if (!messageRoot.activeSelf) messageRoot.SetActive(true);
    }

    // =====================================================================
    // Referans ve Olay Yönetimi
    // =====================================================================

    private void ResolveReferences()
    {
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (diceManager == null) diceManager = DiceManager.Instance != null ? DiceManager.Instance : FindFirstObjectByType<DiceManager>();
        if (zarTepsisi == null) zarTepsisi = GetComponent<ZarTepsisi>();
        if (zarTepsisi == null) zarTepsisi = FindFirstObjectByType<ZarTepsisi>();
        if (dungeon == null) dungeon = FindFirstObjectByType<DungeonManager>();
        if (interactor == null) interactor = FindFirstObjectByType<PlayerInteractor>();
        if (runState == null) runState = RunState.Instance != null ? RunState.Instance : FindFirstObjectByType<RunState>();
        if (loadout == null) loadout = PlayerLoadout.Instance != null ? PlayerLoadout.Instance : FindFirstObjectByType<PlayerLoadout>();
        if (isoCamera == null) isoCamera = FindFirstObjectByType<IsometricCamera>();
        if (cachedMainCamera == null)
        {
            cachedMainCamera = isoCamera != null && isoCamera.Cam != null ? isoCamera.Cam : Camera.main;
        }

        if (progress == null) progress = PlayerProgress.Instance != null ? PlayerProgress.Instance : FindFirstObjectByType<PlayerProgress>();
        if (combatModifiers == null) combatModifiers = CombatModifiers.Instance != null ? CombatModifiers.Instance : FindFirstObjectByType<CombatModifiers>();
        if (playerController == null)
        {
            if (interactor != null) playerController = interactor.GetComponent<PlayerController>();
            else if (playerHealth != null) playerController = playerHealth.GetComponent<PlayerController>();
            if (playerController == null) playerController = FindFirstObjectByType<PlayerController>();
        }

        if (zarTepsisi != null)
        {
            zarTepsisi.Bagla(diceManager, progress, combatModifiers);
        }
    }

    private void SubscribeEvents()
    {
        if (progress != null && subscribedProgress != progress)
        {
            if (subscribedProgress != null)
            {
                subscribedProgress.OnShardsChanged -= HandleShardsChanged;
                subscribedProgress.OnStatsChanged -= HandleStatsChanged;
                subscribedProgress.OnProgressChanged -= HandleProgressChanged;
                subscribedProgress.OnCostumeUnlocked -= HandleCostumeUnlocked;
            }
            progress.OnShardsChanged += HandleShardsChanged;
            progress.OnStatsChanged += HandleStatsChanged;
            progress.OnProgressChanged += HandleProgressChanged;
            progress.OnCostumeUnlocked += HandleCostumeUnlocked;
            subscribedProgress = progress;
        }

        if (dungeon != null && subscribedDungeon != dungeon)
        {
            if (subscribedDungeon != null) subscribedDungeon.OnReturnedToLobby -= HandleReturnedToLobby;
            dungeon.OnReturnedToLobby += HandleReturnedToLobby;
            subscribedDungeon = dungeon;
        }

        if (runState != null && subscribedRunState != runState)
        {
            if (subscribedRunState != null) subscribedRunState.OnChanged -= HandleRunStateChanged;
            runState.OnChanged += HandleRunStateChanged;
            subscribedRunState = runState;
        }

        if (loadout != null && subscribedLoadout != loadout)
        {
            if (subscribedLoadout != null) subscribedLoadout.OnChanged -= HandleLoadoutChanged;
            loadout.OnChanged += HandleLoadoutChanged;
            subscribedLoadout = loadout;
        }

        if (playerHealth != null && subscribedPlayerHealth != playerHealth)
        {
            if (subscribedPlayerHealth != null) subscribedPlayerHealth.OnDamaged -= HandlePlayerDamaged;
            playerHealth.OnDamaged += HandlePlayerDamaged;
            subscribedPlayerHealth = playerHealth;
        }
    }

    private void UnsubscribeEvents()
    {
        if (subscribedProgress != null)
        {
            subscribedProgress.OnShardsChanged -= HandleShardsChanged;
            subscribedProgress.OnStatsChanged -= HandleStatsChanged;
            subscribedProgress.OnProgressChanged -= HandleProgressChanged;
            subscribedProgress.OnCostumeUnlocked -= HandleCostumeUnlocked;
            subscribedProgress = null;
        }

        if (subscribedDungeon != null)
        {
            subscribedDungeon.OnReturnedToLobby -= HandleReturnedToLobby;
            subscribedDungeon = null;
        }

        if (subscribedRunState != null)
        {
            subscribedRunState.OnChanged -= HandleRunStateChanged;
            subscribedRunState = null;
        }

        if (subscribedLoadout != null)
        {
            subscribedLoadout.OnChanged -= HandleLoadoutChanged;
            subscribedLoadout = null;
        }

        if (subscribedPlayerHealth != null)
        {
            subscribedPlayerHealth.OnDamaged -= HandlePlayerDamaged;
            subscribedPlayerHealth = null;
        }
    }

    private void HandlePlayerDamaged()
    {
        ShowDiceCrackedBanner();
    }

    /// <summary>Ekranın üst/orta bölgesinde kırmızımsı (#C8484A) "ZAR ÇATLADI" uyarısını 1 sn boyunca gösterir.</summary>
    public void ShowDiceCrackedBanner()
    {
        if (diceCrackedRoot == null || diceCrackedGroup == null || diceCrackedRect == null) return;

        diceCrackedTimeLeft = Mathf.Max(0.1f, diceCrackedBannerDuration);
        diceCrackedGroup.alpha = 1f;
        diceCrackedRect.localScale = Vector3.one * 1.18f;
        if (!diceCrackedRoot.activeSelf) diceCrackedRoot.SetActive(true);
    }

    private void HandleShardsChanged(int delta)
    {
        RefreshShards();
        if (delta > 0) TriggerShardPopup(delta);
    }

    private void HandleStatsChanged()
    {
        RefreshStats();
        if (zarTepsisi != null) zarTepsisi.Yenile();
    }

    private void HandleProgressChanged()
    {
        RefreshStats();
        RefreshShards();
        if (zarTepsisi != null) zarTepsisi.Yenile();
    }

    private void HandleRunStateChanged()
    {
        RefreshBuffs();
    }

    private void HandleLoadoutChanged()
    {
        RefreshItems();
        if (zarTepsisi != null) zarTepsisi.Yenile();
    }

    private void HandleReturnedToLobby()
    {
        TryShowNextPendingCostumeNotification();
    }

    private void HandleCostumeUnlocked(string costumeId)
    {
        // Zaten Sığınak'tayken açıldıysa (ör. kayıt yükleme veya Sığınak içi tetik) hemen göster.
        if (dungeon == null || !dungeon.InDungeon)
        {
            TryShowNextPendingCostumeNotification();
        }
    }

    /// <summary>
    /// Sığınak'ta bekleyen yeni kostüm bildirimi varsa sıradakini tüketir ve
    /// ekranın üstünde 3 sn süreyle nötr UiKit şeridinde sesle birlikte gösterir.
    /// </summary>
    private void TryShowNextPendingCostumeNotification()
    {
        if (costumeNotifyRoot == null || costumeNotifyGroup == null || costumeNotifyLabel == null) return;
        if (costumeNotifyTimeLeft > 0f) return;
        if (dungeon != null && dungeon.InDungeon) return;

        PlayerProgress p = progress != null ? progress : PlayerProgress.Instance;
        if (p == null) return;
        if (!p.TryConsumePendingCostumeNotification(out string kostumId)) return;

        KostumTanimi tanim = KostumKatalogu.Get(kostumId);
        costumeNotifyLabel.text = "Yeni kostüm açıldı: " + tanim.Ad;
        costumeNotifyTimeLeft = CostumeNotifyDuration;
        costumeNotifyGroup.alpha = 1f;
        if (!costumeNotifyRoot.activeSelf) costumeNotifyRoot.SetActive(true);
        AudioManager.Cal(SesId.LutufSecimi);
    }

    // =====================================================================
    // UI Kurulumu (Awake'te bir kez)
    // =====================================================================

    private void BuildUi()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("HUD", canvasSortOrder);
        canvasRect = canvas.GetComponent<RectTransform>();
        Transform root = canvas.transform;

        BuildHurtFlash(root);
        BuildTopLeftPanel(root);
        BuildTopRightPanel(root);
        BuildBuffPanel(root);
        BuildBossBar(root);
        BuildMessageToast(root);
        BuildCostumeNotification(root);
        BuildDiceCrackedBanner(root);
        BuildZarTepsisi(root);
        BuildPrompt(root);
        BuildLastShot(root);
        BuildControlsHint(root);
        BuildKirintiUcusKatmani(root);
    }

    private void BuildZarTepsisi(Transform root)
    {
        if (zarTepsisi == null) zarTepsisi = GetComponent<ZarTepsisi>();
        if (zarTepsisi == null) zarTepsisi = FindFirstObjectByType<ZarTepsisi>();
        if (zarTepsisi == null) zarTepsisi = gameObject.AddComponent<ZarTepsisi>();

        zarTepsisi.Kur(root, diceManager);
    }

    private void BuildHurtFlash(Transform root)
    {
        kenarVinyetDoku = KenarVinyetDokusuUret(128);
        kenarVinyetSprite = Sprite.Create(
            kenarVinyetDoku,
            new Rect(0f, 0f, kenarVinyetDoku.width, kenarVinyetDoku.height),
            new Vector2(0.5f, 0.5f),
            100f);

        hurtFlashImage = CreateHudPanel(root, "KenarVinyet", UiKit.HurtRed);
        hurtFlashImage.sprite = kenarVinyetSprite;
        hurtFlashImage.type = Image.Type.Simple;
        hurtFlashImage.preserveAspect = false;

        hurtFlashGroup = UiKit.Fader(hurtFlashImage.gameObject);
        hurtFlashGroup.alpha = 0f;
        hurtFlashGroup.blocksRaycasts = false;
        hurtFlashGroup.interactable = false;
        hurtFlashImage.gameObject.SetActive(false);
    }

    private void BuildKirintiUcusKatmani(Transform root)
    {
        kirintiNoktaDoku = YumusakNoktaDokusuUret(32);
        kirintiNoktaSprite = Sprite.Create(
            kirintiNoktaDoku,
            new Rect(0f, 0f, kirintiNoktaDoku.width, kirintiNoktaDoku.height),
            new Vector2(0.5f, 0.5f),
            100f);

        RectTransform katman = UiKit.Rect(root, "KirintiUcusKatmani");
        kirintiNoktalari = new UiKirintiNokta[KirintiNoktaHavuzBoyutu];

        for (int i = 0; i < KirintiNoktaHavuzBoyutu; i++)
        {
            Image img = CreateHudPanel(katman, "KirintiNokta_" + i, UiKit.Gold);
            img.sprite = kirintiNoktaSprite;

            RectTransform rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(14f, 14f);
            img.gameObject.SetActive(false);

            kirintiNoktalari[i] = new UiKirintiNokta
            {
                Nesne = img.gameObject,
                Rect = rt,
                Gorsel = img
            };
        }
    }

    private void BuildTopLeftPanel(Transform root)
    {
        topLeftPanelRect = CreateBorderedBox(root, "TopLeftPanel", UiKit.Bg, UiKit.PanelBorder);
        UiKit.Anchor(topLeftPanelRect, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(EdgeMargin, -EdgeMargin - 106f), new Vector2(EdgeMargin + TopLeftWidth, -EdgeMargin));

        // 1. Grup: Kader Kırıntısı (altın, kolay okunur)
        shardsLabel = UiKit.Label(topLeftPanelRect, "ShardsLabel", "Kader Kırıntısı: 0", 26f, UiKit.Gold, TextAlignmentOptions.MidlineLeft);
        shardsLabel.fontStyle = FontStyles.Bold;
        shardsLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(shardsLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -48f), new Vector2(-120f, -12f));

        // +N artış animasyonu etiketi
        shardPopupLabel = UiKit.Label(topLeftPanelRect, "ShardPopup", string.Empty, 24f, UiKit.Gold, TextAlignmentOptions.MidlineLeft);
        shardPopupLabel.fontStyle = FontStyles.Bold;
        shardPopupLabel.textWrappingMode = TextWrappingModes.NoWrap;
        shardPopupRect = shardPopupLabel.rectTransform;
        shardPopupRect.anchorMin = new Vector2(0f, 1f);
        shardPopupRect.anchorMax = new Vector2(0f, 1f);
        shardPopupRect.pivot = new Vector2(0f, 0.5f);
        shardPopupRect.sizeDelta = new Vector2(124f, 30f);
        shardPopupBasePos = new Vector2(308f, -30f);
        shardPopupRect.anchoredPosition = shardPopupBasePos;
        shardPopupLabel.gameObject.SetActive(false);

        // İnce yatay ayırıcı
        Image divider = CreateHudPanel(topLeftPanelRect, "Divider", UiKit.PanelBorder);
        UiKit.Anchor(divider.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -56f), new Vector2(-16f, -55f));

        // 2. Grup: Oda bilgisi (Lobi: Son Sığınak; zindanda oda adı + Oda x/y)
        locationLabel = UiKit.Label(topLeftPanelRect, "LocationLabel", "Son Sığınak", 24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        locationLabel.fontStyle = FontStyles.Bold;
        locationLabel.textWrappingMode = TextWrappingModes.NoWrap;
        locationLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(locationLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -96f), new Vector2(-16f, -62f));

        // Kalan düşman sayısı (yalnız zindanda görünür)
        enemyCountLabel = UiKit.Label(topLeftPanelRect, "EnemyCountLabel", string.Empty, 22f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        enemyCountLabel.fontStyle = FontStyles.Bold;
        enemyCountLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(enemyCountLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -134f), new Vector2(-16f, -100f));
        enemyCountLabel.gameObject.SetActive(false);
    }

    private void BuildTopRightPanel(Transform root)
    {
        topRightPanelRect = CreateBorderedBox(root, "TopRightPanel", UiKit.Bg, UiKit.PanelBorder);
        UiKit.Anchor(topRightPanelRect, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-EdgeMargin - TopRightWidth, -EdgeMargin - 234f), new Vector2(-EdgeMargin, -EdgeMargin));

        // 1. Grup: Statlar (hover gerektirmeden stat adı + değer)
        TextMeshProUGUI statsHeader = UiKit.Label(topRightPanelRect, "StatsHeader", "STATLAR", 14f, IkincilBaslikRengi, TextAlignmentOptions.MidlineLeft);
        statsHeader.fontStyle = FontStyles.Bold;
        statsHeader.characterSpacing = 3f;
        statsHeader.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(statsHeader.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -28f), new Vector2(-16f, -8f));

        strengthValueLabel = CreateStatRow(topRightPanelRect, "Strength", "Güç", -32f);
        agilityValueLabel = CreateStatRow(topRightPanelRect, "Agility", "Çeviklik", -64f);
        intellectValueLabel = CreateStatRow(topRightPanelRect, "Intellect", "Zekâ", -96f);
        enduranceValueLabel = CreateStatRow(topRightPanelRect, "Endurance", "Dayanıklılık", -128f);

        // İnce ayırıcı
        Image divider = CreateHudPanel(topRightPanelRect, "Divider", BosPanelCerceveRengi);
        UiKit.Anchor(divider.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -166f), new Vector2(-16f, -165f));

        // 2. Grup: Az kullanılan bilgi — eşya listesi ve "Tüccar'dan satın al" ipucu (küçük ve soluk)
        itemsHeaderLabel = UiKit.Label(topRightPanelRect, "ItemsHeader", "EŞYALAR 0/0", 14f, IkincilBaslikRengi, TextAlignmentOptions.MidlineLeft);
        itemsHeaderLabel.fontStyle = FontStyles.Bold;
        itemsHeaderLabel.characterSpacing = 2f;
        itemsHeaderLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(itemsHeaderLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -194f), new Vector2(-16f, -172f));

        itemsListLabel = UiKit.Label(topRightPanelRect, "ItemsList", "Tüccar'dan satın al", 15f, IkincilIpucuRengi, TextAlignmentOptions.TopLeft);
        itemsListLabel.lineSpacing = 4f;
        UiKit.Anchor(itemsListLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(16f, 12f), new Vector2(-16f, -198f));
    }

    private TextMeshProUGUI CreateStatRow(Transform parent, string key, string labelText, float topOffset)
    {
        TextMeshProUGUI nameLabel = UiKit.Label(parent, key + "Name", labelText, UiKit.GovdeYaziBoyutu, StatAdRengi, TextAlignmentOptions.MidlineLeft);
        nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(nameLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, topOffset - 30f), new Vector2(-72f, topOffset));

        TextMeshProUGUI valueLabel = UiKit.Label(parent, key + "Value", "0", UiKit.GovdeYaziBoyutu, UiKit.Text, TextAlignmentOptions.MidlineRight);
        valueLabel.fontStyle = FontStyles.Bold;
        valueLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(valueLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, topOffset - 30f), new Vector2(-16f, topOffset));

        return valueLabel;
    }

    private void BuildBuffPanel(Transform root)
    {
        int cols = Mathf.Max(1, buffColumns);
        float gridWidth = cols * buffBoxWidth + (cols - 1) * buffBoxGap;
        float panelWidth = gridWidth + 24f;
        float panelHeight = 2 * buffBoxHeight + buffBoxGap + 50f;

        buffPanelRect = CreateBorderedBox(root, "BuffPanel", UiKit.Bg, BosPanelCerceveRengi, out buffPanelBorder);
        UiKit.Anchor(
            buffPanelRect,
            new Vector2(1f, 0f),
            new Vector2(1f, 0f),
            new Vector2(-EdgeMargin - panelWidth, EdgeMargin),
            new Vector2(-EdgeMargin, EdgeMargin + panelHeight));

        buffHeaderLabel = UiKit.Label(buffPanelRect, "BuffHeader", "LÜTUFLAR 0/0", 15f, IkincilBaslikRengi, TextAlignmentOptions.MidlineLeft);
        buffHeaderLabel.fontStyle = FontStyles.Bold;
        buffHeaderLabel.characterSpacing = 2f;
        buffHeaderLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(buffHeaderLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -34f), new Vector2(-12f, -10f));

        buffGridRoot = UiKit.Rect(buffPanelRect, "BuffGrid");
        UiKit.Anchor(buffGridRoot, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(12f, 12f), new Vector2(-12f, -38f));
    }

    private void BuildBossBar(Transform root)
    {
        RectTransform panel = CreateBorderedBox(root, "BossBarPanel", UiKit.Bg, UiKit.PanelBorder);
        UiKit.Anchor(panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-310f, -86f), new Vector2(310f, -18f));
        bossPanelRoot = panel.gameObject;

        bossNameLabel = UiKit.Label(panel, "BossName", string.Empty, 20f, UiKit.Text, TextAlignmentOptions.Center);
        bossNameLabel.fontStyle = FontStyles.Bold;
        bossNameLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(bossNameLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -32f), new Vector2(-12f, -6f));

        RectTransform trackBorder = CreateBorderedBox(panel, "HealthTrack", UiKit.PanelBg, UiKit.PanelBorder);
        UiKit.Anchor(trackBorder, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 10f), new Vector2(-14f, 32f));

        RectTransform fillArea = UiKit.Rect(trackBorder, "FillArea");
        UiKit.Anchor(fillArea, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        bossFillImage = CreateHudPanel(fillArea, "Fill", UiKit.Danger);
        bossFillRect = bossFillImage.rectTransform;
        UiKit.Anchor(bossFillRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        bossHpLabel = UiKit.Label(trackBorder, "HpText", string.Empty, 14f, UiKit.Text, TextAlignmentOptions.Center);
        bossHpLabel.fontStyle = FontStyles.Bold;
        bossHpLabel.textWrappingMode = TextWrappingModes.NoWrap;

        bossPanelRoot.SetActive(false);
    }

    private void BuildMessageToast(Transform root)
    {
        RectTransform box = CreateBorderedBox(root, "MessageToast", UiKit.Bg, UiKit.PanelBorder);
        UiKit.Anchor(box, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-360f, -162f), new Vector2(360f, -98f));

        messageRoot = box.gameObject;
        messageGroup = UiKit.Fader(messageRoot);
        messageGroup.alpha = 0f;
        messageGroup.blocksRaycasts = false;
        messageGroup.interactable = false;

        messageLabel = UiKit.Label(box, "MessageText", string.Empty, 24f, UiKit.Text, TextAlignmentOptions.Center);
        messageLabel.fontStyle = FontStyles.Bold;
        UiKit.Anchor(messageLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(18f, 8f), new Vector2(-18f, -8f));

        messageRoot.SetActive(false);
    }

    private void BuildCostumeNotification(Transform root)
    {
        // Altın çerçeve DEĞİL, nötr çerçeve (altın yalnızca oyuncuya aittir).
        RectTransform box = CreateBorderedBox(root, "CostumeNotifyBanner", UiKit.PanelBg, UiKit.PanelBorder);
        UiKit.Anchor(box, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-360f, -86f), new Vector2(360f, -22f));

        costumeNotifyRoot = box.gameObject;
        costumeNotifyGroup = UiKit.Fader(costumeNotifyRoot);
        costumeNotifyGroup.alpha = 0f;
        costumeNotifyGroup.blocksRaycasts = false;
        costumeNotifyGroup.interactable = false;

        costumeNotifyLabel = UiKit.Label(box, "CostumeNotifyText", string.Empty, UiKit.GovdeYaziBoyutu, UiKit.Text, TextAlignmentOptions.Center);
        costumeNotifyLabel.fontStyle = FontStyles.Bold;
        costumeNotifyLabel.textWrappingMode = TextWrappingModes.NoWrap;
        costumeNotifyLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(costumeNotifyLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 8f), new Vector2(-20f, -8f));

        costumeNotifyRoot.SetActive(false);
    }

    private void BuildDiceCrackedBanner(Transform root)
    {
        // Ekranın üst/orta bölgesinde kırmızımsı (#C8484A) büyük "ZAR ÇATLADI" yazısı.
        diceCrackedLabel = UiKit.Label(root, "ZarCatladiYazisi", "ZAR ÇATLADI", diceCrackedFontSize, UiKit.HurtRed, TextAlignmentOptions.Center);
        diceCrackedLabel.fontStyle = FontStyles.Bold;
        diceCrackedLabel.characterSpacing = 6f;
        diceCrackedLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.ApplyOutline(diceCrackedLabel, 0.24f);

        diceCrackedRect = diceCrackedLabel.rectTransform;
        diceCrackedRect.anchorMin = new Vector2(0.5f, 0.72f);
        diceCrackedRect.anchorMax = new Vector2(0.5f, 0.72f);
        diceCrackedRect.pivot = new Vector2(0.5f, 0.5f);
        diceCrackedRect.sizeDelta = new Vector2(760f, 84f);
        diceCrackedRect.anchoredPosition = Vector2.zero;

        diceCrackedRoot = diceCrackedLabel.gameObject;
        diceCrackedGroup = UiKit.Fader(diceCrackedRoot);
        diceCrackedGroup.alpha = 0f;
        diceCrackedGroup.blocksRaycasts = false;
        diceCrackedGroup.interactable = false;
        diceCrackedRoot.SetActive(false);
    }

    private void BuildPrompt(Transform root)
    {
        RectTransform outer = CreateBorderedBox(root, "PromptPanel", UiKit.PanelBg, UiKit.Gold, out promptBorderImage);
        // Zar tepsisinin (44..152) ve SİLAHSIZ etiketinin üstünde çakışmadan konumlanır.
        UiKit.Anchor(outer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-290f, 184f), new Vector2(290f, 238f));
        promptRoot = outer.gameObject;

        promptLabel = UiKit.Label(outer, "PromptText", string.Empty, UiKit.GovdeYaziBoyutu, UiKit.Gold, TextAlignmentOptions.Center);
        promptLabel.fontStyle = FontStyles.Bold;
        promptLabel.textWrappingMode = TextWrappingModes.NoWrap;
        promptLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(promptLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 6f), new Vector2(-16f, -6f));

        promptRoot.SetActive(false);
    }

    private void BuildLastShot(Transform root)
    {
        RectTransform panel = CreateBorderedBox(root, "LastShotPanel", SoftPanelBg, UiKit.PanelBorder);
        UiKit.Anchor(panel, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(EdgeMargin, EdgeMargin), new Vector2(EdgeMargin + 560f, EdgeMargin + 64f));
        lastShotRoot = panel.gameObject;

        TextMeshProUGUI header = UiKit.Label(panel, "LastShotHeader", "SON ATIŞ", 12f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        header.fontStyle = FontStyles.Bold;
        header.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(header.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(12f, -24f), new Vector2(-12f, -6f));

        lastShotLabel = UiKit.Label(panel, "LastShotText", string.Empty, 15f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        lastShotLabel.textWrappingMode = TextWrappingModes.NoWrap;
        lastShotLabel.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(lastShotLabel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(12f, 8f), new Vector2(-12f, -26f));

        lastShotRoot.SetActive(false);
    }

    private void BuildControlsHint(Transform root)
    {
        // Az kullanılan kontrol ipucu: küçük, soluk ve aktif girdi aygıtına (klavye / kol) duyarlı.
        TextMeshProUGUI controls = UiKit.Label(
            root,
            "ControlsHint",
            string.Empty,
            15f,
            IkincilIpucuRengi,
            TextAlignmentOptions.Center);
        controls.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(controls.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-480f, 10f), new Vector2(480f, 34f));

        UiTusIpucu izleyici = controls.gameObject.AddComponent<UiTusIpucu>();
        izleyici.Bagla(
            controls,
            "WASD: Hareket · Fare: Nişan · Sol Tık: Zar At · Space: Kaçınma · E: Etkileşim · Esc: Menü",
            "Sol Çubuk: Hareket · Sağ Çubuk: Nişan · A/RT: Zar At · B: Kaçınma · E: Etkileşim · Start: Menü");
    }

    // =====================================================================
    // Veri Yenileme (yalnız değer değiştiğinde metin atar)
    // =====================================================================

    private void RefreshAll()
    {
        if (zarTepsisi != null) zarTepsisi.Yenile();
        RefreshShards();
        RefreshStats();
        RefreshItems();
        RefreshBuffs();
        PollDynamicData();
    }

    private void RefreshShards()
    {
        if (shardsLabel == null) return;

        int shards = progress != null ? progress.Shards : 0;
        if (shards == cachedShards) return;

        cachedShards = shards;
        shardsLabel.text = "Kader Kırıntısı: " + shards;
    }

    private void TriggerShardPopup(int delta)
    {
        if (shardPopupLabel == null || shardPopupRect == null || delta <= 0) return;

        shardPopupAmount = shardPopupTimeLeft > 0f ? shardPopupAmount + delta : delta;
        shardPopupTimeLeft = Mathf.Max(0.15f, shardPopupDuration);

        shardPopupLabel.text = "+" + shardPopupAmount;
        Color c = UiKit.Gold;
        c.a = 1f;
        shardPopupLabel.color = c;
        shardPopupRect.anchoredPosition = shardPopupBasePos;

        if (!shardPopupLabel.gameObject.activeSelf) shardPopupLabel.gameObject.SetActive(true);
    }

    private void RefreshStats()
    {
        if (progress == null) return;

        if (progress.Strength != cachedStrength)
        {
            cachedStrength = progress.Strength;
            if (strengthValueLabel != null) strengthValueLabel.text = cachedStrength.ToString();
        }

        if (progress.Agility != cachedAgility)
        {
            cachedAgility = progress.Agility;
            if (agilityValueLabel != null) agilityValueLabel.text = cachedAgility.ToString();
        }

        if (progress.Intellect != cachedIntellect)
        {
            cachedIntellect = progress.Intellect;
            if (intellectValueLabel != null) intellectValueLabel.text = cachedIntellect.ToString();
        }

        if (progress.Endurance != cachedEndurance)
        {
            cachedEndurance = progress.Endurance;
            if (enduranceValueLabel != null) enduranceValueLabel.text = cachedEndurance.ToString();
        }
    }

    private void RefreshItems()
    {
        if (itemsHeaderLabel == null || itemsListLabel == null) return;

        if (loadout == null)
        {
            itemsHeaderLabel.text = "EŞYALAR 0/0";
            itemsListLabel.color = IkincilIpucuRengi;
            itemsListLabel.text = "Tüccar'dan satın al";
            UpdateTopRightPanelHeight(1);
            return;
        }

        IReadOnlyList<ItemId> equipped = loadout.Equipped;
        int count = equipped != null ? equipped.Count : 0;
        itemsHeaderLabel.text = "EŞYALAR " + count + "/" + loadout.Slots;

        if (count == 0)
        {
            itemsListLabel.color = IkincilIpucuRengi;
            itemsListLabel.text = "Tüccar'dan satın al";
            UpdateTopRightPanelHeight(1);
            return;
        }

        textBuilder.Length = 0;
        for (int i = 0; i < count; i++)
        {
            if (i > 0) textBuilder.Append('\n');
            textBuilder.Append(ItemCatalog.Get(equipped[i]).Name);
        }

        // Az kullanılan eşya listesi ikincil soluk tonda kalır (ana odak statlarda).
        itemsListLabel.color = IkincilEsyaRengi;
        itemsListLabel.text = textBuilder.ToString();
        UpdateTopRightPanelHeight(count);
    }

    private void UpdateTopRightPanelHeight(int lineCount)
    {
        if (topRightPanelRect == null) return;

        int clampedLines = Mathf.Max(1, lineCount);
        float height = 212f + clampedLines * 22f;
        UiKit.Anchor(
            topRightPanelRect,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-EdgeMargin - TopRightWidth, -EdgeMargin - height),
            new Vector2(-EdgeMargin, -EdgeMargin));
    }

    private void RefreshBuffs()
    {
        if (buffGridRoot == null || buffHeaderLabel == null) return;

        int slots = runState != null ? Mathf.Max(1, runState.BuffSlots) : 0;
        IReadOnlyList<LutufData> lutuflar = runState != null ? runState.Lutuflar : null;
        int count = lutuflar != null ? lutuflar.Count : 0;

        buffHeaderLabel.text = "LÜTUFLAR " + count + "/" + slots;
        buffHeaderLabel.color = count > 0 ? UiKit.Text : IkincilBaslikRengi;
        if (buffPanelBorder != null)
        {
            buffPanelBorder.color = count > 0 ? UiKit.PanelBorder : BosPanelCerceveRengi;
        }

        if (slots <= 0)
        {
            if (buffPanelRect != null && buffPanelRect.gameObject.activeSelf) buffPanelRect.gameObject.SetActive(false);
            return;
        }

        if (buffPanelRect != null && !buffPanelRect.gameObject.activeSelf) buffPanelRect.gameObject.SetActive(true);

        EnsureBuffSlots(slots);
        ResizeBuffPanel(slots);

        for (int i = 0; i < buffSlots.Count; i++)
        {
            BuffSlotView slot = buffSlots[i];
            bool active = i < slots;
            if (slot.Root.activeSelf != active) slot.Root.SetActive(active);
            if (!active) continue;

            LutufData lutuf = i < count ? lutuflar[i] : null;
            if (lutuf != null)
            {
                Color statColor = lutuf.Color;

                slot.Filled = true;
                slot.BuffId = lutuf.Effect;
                slot.BorderColor = statColor;
                slot.Border.color = statColor;
                slot.Fill.color = UiKit.PanelBg;
                slot.Label.color = UiKit.Text;
                slot.Label.text = AbbreviateName(lutuf.DisplayName, buffNameMaxChars);
            }
            else
            {
                // Boş Lütuf yuvaları dikkat dağıtmamak için belirgin biçimde soluk gösterilir.
                slot.Filled = false;
                slot.BorderColor = BosYuvaCerceveRengi;
                slot.Border.color = BosYuvaCerceveRengi;
                slot.Fill.color = BosYuvaDolguRengi;
                slot.Label.color = BosYuvaYaziRengi;
                slot.Label.text = "—";
            }
        }

        buffFlashActive = runState != null && count > 0 && (Time.unscaledTime - runState.LastGainedTime) < slotFlashDuration;
    }

    private void EnsureBuffSlots(int required)
    {
        int cols = Mathf.Max(1, buffColumns);
        float stepX = buffBoxWidth + buffBoxGap;
        float stepY = buffBoxHeight + buffBoxGap;

        while (buffSlots.Count < required)
        {
            int index = buffSlots.Count;
            int col = index % cols;
            int row = index / cols;

            RectTransform outer = CreateBorderedBox(buffGridRoot, "BuffSlot_" + index, BosYuvaDolguRengi, BosYuvaCerceveRengi, out Image border, out Image fill);
            outer.anchorMin = new Vector2(0f, 1f);
            outer.anchorMax = new Vector2(0f, 1f);
            outer.pivot = new Vector2(0f, 1f);
            outer.sizeDelta = new Vector2(buffBoxWidth, buffBoxHeight);
            outer.anchoredPosition = new Vector2(col * stepX, -row * stepY);

            TextMeshProUGUI label = UiKit.Label(outer, "BuffName", "—", 17f, BosYuvaYaziRengi, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Anchor(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(4f, 2f), new Vector2(-4f, -2f));

            buffSlots.Add(new BuffSlotView
            {
                Root = outer.gameObject,
                Rect = outer,
                Border = border,
                Fill = fill,
                Label = label
            });
        }
    }

    private void ResizeBuffPanel(int slotCount)
    {
        if (buffPanelRect == null) return;

        int cols = Mathf.Max(1, buffColumns);
        int usedCols = Mathf.Min(cols, Mathf.Max(1, slotCount));
        int rows = Mathf.Max(1, Mathf.CeilToInt((float)slotCount / cols));

        float gridWidth = usedCols * buffBoxWidth + (usedCols - 1) * buffBoxGap;
        float gridHeight = rows * buffBoxHeight + (rows - 1) * buffBoxGap;

        float panelWidth = gridWidth + 24f;
        float panelHeight = gridHeight + 50f;

        UiKit.Anchor(
            buffPanelRect,
            new Vector2(1f, 0f),
            new Vector2(1f, 0f),
            new Vector2(-EdgeMargin - panelWidth, EdgeMargin),
            new Vector2(-EdgeMargin, EdgeMargin + panelHeight));
    }

    // =====================================================================
    // ~10 Hz Yoklama (olayı olmayan veriler)
    // =====================================================================

    private void PollDynamicData()
    {
        // Singleton'lar sonradan hazırlandıysa Find* çağırmadan bağlan.
        if (progress == null && PlayerProgress.Instance != null)
        {
            progress = PlayerProgress.Instance;
            SubscribeEvents();
            RefreshStats();
            RefreshShards();
        }

        if (combatModifiers == null && CombatModifiers.Instance != null)
        {
            combatModifiers = CombatModifiers.Instance;
        }

        PollLocationAndEnemies();
        PollLastShot();
        PollPrompt();
        PollBossBar();
    }

    private void PollLocationAndEnemies()
    {
        bool inDungeon = dungeon != null && dungeon.InDungeon;
        int roomNumber = inDungeon ? dungeon.CurrentRoomNumber : 0;
        int totalRooms = inDungeon ? dungeon.TotalRooms : 0;
        bool inBossRoom = inDungeon && dungeon.InBossRoom;
        string roomName = inDungeon ? (dungeon.CurrentRoomName ?? string.Empty) : string.Empty;

        if (!cachedLocationInit ||
            inDungeon != cachedInDungeon ||
            roomNumber != cachedRoomNumber ||
            totalRooms != cachedTotalRooms ||
            inBossRoom != cachedInBossRoom ||
            !string.Equals(roomName, cachedRoomName))
        {
            cachedLocationInit = true;
            cachedInDungeon = inDungeon;
            cachedRoomNumber = roomNumber;
            cachedTotalRooms = totalRooms;
            cachedInBossRoom = inBossRoom;
            cachedRoomName = roomName;

            if (locationLabel != null)
            {
                if (!inDungeon)
                {
                    locationLabel.text = "Son Sığınak";
                }
                else
                {
                    textBuilder.Length = 0;
                    if (!string.IsNullOrEmpty(roomName))
                    {
                        textBuilder.Append(roomName);
                        if (inBossRoom) textBuilder.Append(" (BOSS)");
                        textBuilder.Append(" · ");
                    }
                    else if (inBossRoom)
                    {
                        textBuilder.Append("BOSS · ");
                    }

                    textBuilder.Append("Oda ").Append(roomNumber).Append('/').Append(totalRooms);
                    locationLabel.text = textBuilder.ToString();
                }
            }
        }

        if (enemyCountLabel != null)
        {
            if (inDungeon != cachedEnemyVisible)
            {
                cachedEnemyVisible = inDungeon;
                enemyCountLabel.gameObject.SetActive(inDungeon);
                if (topLeftPanelRect != null)
                {
                    float panelHeight = inDungeon ? 144f : 106f;
                    UiKit.Anchor(topLeftPanelRect, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(EdgeMargin, -EdgeMargin - panelHeight), new Vector2(EdgeMargin + TopLeftWidth, -EdgeMargin));
                }
            }

            if (inDungeon)
            {
                int enemyCount = EnemyHealth.All.Count;
                if (enemyCount != cachedEnemyCount)
                {
                    cachedEnemyCount = enemyCount;
                    enemyCountLabel.text = "Kalan Düşman: " + enemyCount;
                }
            }
        }
    }

    private void PollLastShot()
    {
        if (lastShotRoot == null || lastShotLabel == null) return;

        // Hasar formülü dökümü varsayılan olarak gizlidir; hile menüsünden açılır.
        if (!CombatModifiers.DebugShowBreakdown)
        {
            if (lastShotRoot.activeSelf) lastShotRoot.SetActive(false);
            cachedLastShot = null;
            cachedLastShotText = null;
            return;
        }

        ShotBreakdown shot = combatModifiers != null ? combatModifiers.LastShot : null;
        if (shot == null || string.IsNullOrEmpty(shot.Text))
        {
            if (lastShotRoot.activeSelf) lastShotRoot.SetActive(false);
            cachedLastShot = null;
            cachedLastShotText = null;
            return;
        }

        if (!lastShotRoot.activeSelf) lastShotRoot.SetActive(true);

        if (shot != cachedLastShot || !string.Equals(shot.Text, cachedLastShotText))
        {
            cachedLastShot = shot;
            cachedLastShotText = shot.Text;
            lastShotLabel.text = shot.Text;
            lastShotLabel.color = shot.Crit ? UiKit.Text : UiKit.TextDim;
        }
    }

    private void PollPrompt()
    {
        if (promptRoot == null || promptLabel == null) return;

        bool canShowPrompt = !GamePause.Paused && (playerController == null || playerController.enabled);
        Interactable target = canShowPrompt && interactor != null ? interactor.Current : null;
        bool visible = target != null;

        if (!visible)
        {
            if (cachedPromptVisible)
            {
                cachedPromptVisible = false;
                cachedPromptText = null;
                promptRoot.SetActive(false);
            }
            return;
        }

        string prompt = target.Prompt ?? string.Empty;
        bool canInteract = target.CanInteract;

        if (!cachedPromptVisible)
        {
            cachedPromptVisible = true;
            promptRoot.SetActive(true);
        }

        if (!string.Equals(prompt, cachedPromptText) || canInteract != cachedPromptCanInteract)
        {
            cachedPromptText = prompt;
            cachedPromptCanInteract = canInteract;

            promptLabel.text = "[E]  " + prompt;
            Color accent = canInteract ? UiKit.Gold : UiKit.Danger;
            promptLabel.color = accent;
            if (promptBorderImage != null) promptBorderImage.color = accent;
        }
    }

    private void PollBossBar()
    {
        if (bossPanelRoot == null) return;

        BossEnemy boss = BossEnemy.Active;
        EnemyHealth health = boss != null ? boss.Health : null;
        bool visible = boss != null && health != null && health.IsAlive;

        if (!visible)
        {
            if (cachedBossVisible)
            {
                cachedBossVisible = false;
                bossPanelRoot.SetActive(false);
            }
            return;
        }

        if (!cachedBossVisible)
        {
            cachedBossVisible = true;
            bossPanelRoot.SetActive(true);
        }

        string bossName = boss.BossName ?? string.Empty;
        bool enraged = boss.IsEnraged;

        if (!string.Equals(bossName, cachedBossName) || enraged != cachedBossEnraged)
        {
            cachedBossName = bossName;
            cachedBossEnraged = enraged;

            if (bossNameLabel != null)
            {
                bossNameLabel.text = enraged ? bossName + "  —  ÖFKELİ" : bossName;
            }

            if (bossFillImage != null)
            {
                bossFillImage.color = enraged ? BossEnragedBar : UiKit.Danger;
            }
        }

        int current = health.Current;
        int max = health.Max;
        if (current != cachedBossCurrent || max != cachedBossMax)
        {
            cachedBossCurrent = current;
            cachedBossMax = max;

            float fraction = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            if (bossFillRect != null)
            {
                bossFillRect.anchorMax = new Vector2(fraction, 1f);
            }

            if (bossHpLabel != null)
            {
                bossHpLabel.text = current + " / " + max;
            }
        }
    }

    // =====================================================================
    // Kare Başına Hafif Animasyonlar (sıfır tahsis)
    // =====================================================================

    private void UpdateHurtFlash(float dt)
    {
        if (hurtFlashTimeLeft <= 0f || hurtFlashImage == null || hurtFlashGroup == null) return;

        hurtFlashTimeLeft -= dt;
        if (hurtFlashTimeLeft <= 0f)
        {
            hurtFlashTimeLeft = 0f;
            hurtFlashGroup.alpha = 0f;
            hurtFlashImage.gameObject.SetActive(false);
            return;
        }

        float sure = Mathf.Max(0.01f, aktifVinyetSuresi > 0f ? aktifVinyetSuresi : hurtFlashDuration);
        float t = Mathf.Clamp01(hurtFlashTimeLeft / sure);
        hurtFlashGroup.alpha = Mathf.Clamp01(hurtFlashAlpha) * t * t;
    }

    private void UpdateKirintiNoktalari(float dt)
    {
        if (kirintiNoktalari == null || dt <= 0f) return;

        for (int i = 0; i < kirintiNoktalari.Length; i++)
        {
            if (!kirintiNoktalari[i].Aktif) continue;

            UiKirintiNokta slot = kirintiNoktalari[i];
            slot.GecenSure += dt;
            float t = Mathf.Clamp01(slot.GecenSure / Mathf.Max(0.05f, slot.ToplamSure));

            if (t >= 1f)
            {
                slot.Aktif = false;
                if (slot.Nesne != null) slot.Nesne.SetActive(false);
                shardLabelPunchTimeLeft = 0.14f;
                kirintiNoktalari[i] = slot;
                continue;
            }

            // İkinci dereceden Bezier eğrisi boyunca hızlanarak sayaca uçuş.
            float e = t * t * (3f - 2f * t);
            float inv = 1f - e;
            Vector2 konum = (inv * inv) * slot.Baslangic
                            + (2f * inv * e) * slot.Kontrol
                            + (e * e) * slot.Hedef;
            slot.Rect.anchoredPosition = konum;

            float olcek = e < 0.7f
                ? Mathf.Lerp(0.85f, 1.18f, e / 0.7f)
                : Mathf.Lerp(1.18f, 0.45f, (e - 0.7f) / 0.3f);
            slot.Rect.localScale = new Vector3(olcek, olcek, 1f);

            kirintiNoktalari[i] = slot;
        }
    }

    private void UpdateShardLabelPunch(float dt)
    {
        if (shardLabelPunchTimeLeft <= 0f || shardsLabel == null) return;

        shardLabelPunchTimeLeft -= dt;
        if (shardLabelPunchTimeLeft <= 0f)
        {
            shardLabelPunchTimeLeft = 0f;
            shardsLabel.rectTransform.localScale = Vector3.one;
            return;
        }

        float t = Mathf.Clamp01(shardLabelPunchTimeLeft / 0.14f);
        float olcek = 1f + 0.12f * t;
        shardsLabel.rectTransform.localScale = new Vector3(olcek, olcek, 1f);
    }

    private void UpdateDiceCrackedBanner(float dt)
    {
        if (diceCrackedTimeLeft <= 0f || diceCrackedGroup == null || diceCrackedRoot == null) return;

        diceCrackedTimeLeft -= dt;
        if (diceCrackedTimeLeft <= 0f)
        {
            diceCrackedTimeLeft = 0f;
            diceCrackedGroup.alpha = 0f;
            if (diceCrackedRoot.activeSelf) diceCrackedRoot.SetActive(false);
            return;
        }

        float duration = Mathf.Max(0.1f, diceCrackedBannerDuration);
        float elapsed01 = 1f - Mathf.Clamp01(diceCrackedTimeLeft / duration);

        // Kısa ilk vurgu ölçeği (1.18 -> 1.0) ve 1 sn içinde yumuşak solma.
        if (diceCrackedRect != null)
        {
            float popT = Mathf.Clamp01(elapsed01 / 0.14f);
            float scale = Mathf.Lerp(1.18f, 1f, popT);
            diceCrackedRect.localScale = new Vector3(scale, scale, 1f);
        }

        diceCrackedGroup.alpha = 1f - elapsed01 * elapsed01;
    }

    private void UpdateToastMessage(float dt)
    {
        if (messageTimeLeft <= 0f || messageGroup == null || messageRoot == null) return;

        messageTimeLeft -= dt;
        if (messageTimeLeft <= 0f)
        {
            messageTimeLeft = 0f;
            messageGroup.alpha = 0f;
            if (messageRoot.activeSelf) messageRoot.SetActive(false);
            return;
        }

        float fadeWindow = Mathf.Min(Mathf.Max(0.05f, messageFadeDuration), messageDuration * 0.45f);
        messageGroup.alpha = messageTimeLeft < fadeWindow ? Mathf.Clamp01(messageTimeLeft / fadeWindow) : 1f;
    }

    private void UpdateCostumeNotification(float dt)
    {
        if (costumeNotifyTimeLeft <= 0f || costumeNotifyGroup == null || costumeNotifyRoot == null) return;

        costumeNotifyTimeLeft -= dt;
        if (costumeNotifyTimeLeft <= 0f)
        {
            costumeNotifyTimeLeft = 0f;
            costumeNotifyGroup.alpha = 0f;
            if (costumeNotifyRoot.activeSelf) costumeNotifyRoot.SetActive(false);

            // Birden fazla kostüm açıldıysa sıradakini göster.
            TryShowNextPendingCostumeNotification();
            return;
        }

        const float fadeIn = 0.20f;
        const float fadeOut = 0.45f;
        float elapsed = CostumeNotifyDuration - costumeNotifyTimeLeft;
        if (elapsed < fadeIn)
        {
            costumeNotifyGroup.alpha = Mathf.Clamp01(elapsed / fadeIn);
        }
        else if (costumeNotifyTimeLeft < fadeOut)
        {
            costumeNotifyGroup.alpha = Mathf.Clamp01(costumeNotifyTimeLeft / fadeOut);
        }
        else
        {
            costumeNotifyGroup.alpha = 1f;
        }
    }

    private void UpdateShardPopup(float dt)
    {
        if (shardPopupTimeLeft <= 0f || shardPopupLabel == null || shardPopupRect == null) return;

        shardPopupTimeLeft -= dt;
        if (shardPopupTimeLeft <= 0f)
        {
            shardPopupTimeLeft = 0f;
            shardPopupAmount = 0;
            shardPopupLabel.gameObject.SetActive(false);
            return;
        }

        float duration = Mathf.Max(0.05f, shardPopupDuration);
        float progress01 = 1f - Mathf.Clamp01(shardPopupTimeLeft / duration);

        shardPopupRect.anchoredPosition = shardPopupBasePos + new Vector2(0f, progress01 * shardPopupRise);
        Color c = UiKit.Gold;
        c.a = 1f - progress01 * progress01;
        shardPopupLabel.color = c;
    }

    private void UpdateBuffFlash()
    {
        if (!buffFlashActive || runState == null) return;

        float age = Time.unscaledTime - runState.LastGainedTime;
        float duration = Mathf.Max(0.05f, slotFlashDuration);

        if (age < 0f || age >= duration)
        {
            buffFlashActive = false;
            for (int i = 0; i < buffSlots.Count; i++)
            {
                BuffSlotView slot = buffSlots[i];
                if (!slot.Filled || !slot.Root.activeSelf) continue;
                slot.Border.color = slot.BorderColor;
                slot.Fill.color = UiKit.PanelBg;
            }
            return;
        }

        float flash = (1f - age / duration) * Mathf.Abs(Mathf.Sin(age * 14f));

        for (int i = 0; i < buffSlots.Count; i++)
        {
            BuffSlotView slot = buffSlots[i];
            if (!slot.Filled || !slot.Root.activeSelf) continue;

            if (slot.BuffId == runState.LastGained)
            {
                slot.Border.color = Color.Lerp(slot.BorderColor, Color.white, 0.7f * flash);
                slot.Fill.color = Color.Lerp(UiKit.PanelBg, slot.BorderColor, 0.28f * flash);
            }
        }
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    private static string AbbreviateName(string name, int maxChars)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;

        int limit = Mathf.Max(3, maxChars);
        if (name.Length <= limit) return name;

        int space = name.IndexOf(' ');
        if (space > 0 && space <= limit)
        {
            return name.Substring(0, space);
        }

        return name.Substring(0, limit - 1).TrimEnd() + ".";
    }

    private static Image CreateHudPanel(Transform parent, string name, Color color)
    {
        Image image = UiKit.Panel(parent, name, color);
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateBorderedBox(Transform parent, string name, Color fillColor, Color borderColor)
    {
        return CreateBorderedBox(parent, name, fillColor, borderColor, out _, out _);
    }

    private static RectTransform CreateBorderedBox(Transform parent, string name, Color fillColor, Color borderColor, out Image borderImage)
    {
        return CreateBorderedBox(parent, name, fillColor, borderColor, out borderImage, out _);
    }

    private static RectTransform CreateBorderedBox(
        Transform parent,
        string name,
        Color fillColor,
        Color borderColor,
        out Image borderImage,
        out Image fillImage)
    {
        borderImage = CreateHudPanel(parent, name, borderColor);
        fillImage = CreateHudPanel(borderImage.transform, "Fill", fillColor);
        UiKit.Anchor(
            fillImage.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(BorderThickness, BorderThickness),
            new Vector2(-BorderThickness, -BorderThickness));
        return borderImage.rectTransform;
    }

    /// <summary>Ortası tamamen saydam, dört kenarı ve köşeleri yumuşakça koyulaşan vinyet dokusu üretir.</summary>
    private static Texture2D KenarVinyetDokusuUret(int boyut)
    {
        Texture2D doku = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            name = "T_Hud_KenarVinyet",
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
                float kutu = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                float dairesel = Mathf.Sqrt(u * u + v * v);
                float uzaklik = Mathf.Lerp(kutu, dairesel, 0.45f);
                float t = Mathf.Clamp01((uzaklik - 0.52f) / 0.52f);
                float alfa = t * t * (3f - 2f * t);
                doku.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        doku.Apply(false, true);
        return doku;
    }

    /// <summary>HUD'da uçan Kırıntı noktaları için yumuşak daire dokusu üretir.</summary>
    private static Texture2D YumusakNoktaDokusuUret(int boyut)
    {
        Texture2D doku = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            name = "T_Hud_KirintiNokta",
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
                float t = Mathf.Clamp01(1f - r);
                float alfa = t * t * (3f - 2f * t);
                doku.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        doku.Apply(false, true);
        return doku;
    }
}
