using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD'un alt ortasında yer alan canlı zar tepsisi.
/// Her zar kendi çokgen biçimiyle (d4 üçgen, d6 kare, d8 elmas, d10 uçurtma,
/// d12 beşgen, d20 altıgen) çizilir; içinde yüz sayısı, üstünde son gelen
/// sonuç görünür. Durumlar doğrudan <see cref="Dice"/> ve <see cref="DiceManager"/>
/// üzerinden okunur:
///   - ELDE          : dolu, parlak, altın kenar
///   - HAVADA        : soluk + küçük yukarı ok ▲
///   - DÖNÜYOR       : üstteki sonuç sayısı hızla karışır
///   - ÇATLAK/YERDE  : çatlak çizgili kırmızımsı ikon + 3 sn radyal geri sayım halkası
/// </summary>
public class ZarTepsisi : MonoBehaviour
{
    [Header("Referanslar")]
    [SerializeField, Tooltip("Zar havuzu yöneticisi (sahne kurucu bağlar).")]
    private DiceManager diceManager;

    [Header("Yerleşim (1920x1080)")]
    [SerializeField, Tooltip("Tepsinin ekran alt kenarından yüksekliği (piksel).")]
    private float bottomOffset = 44f;
    [SerializeField, Tooltip("Her zar çokgen ikonunun kenar boyutu (piksel).")]
    private float iconSize = 58f;
    [SerializeField, Tooltip("Çatlak geri sayım halkasının çapı (piksel).")]
    private float ringSize = 68f;
    [SerializeField, Tooltip("Her zar yuvasının yatay genişliği (piksel).")]
    private float slotWidth = 74f;
    [SerializeField, Tooltip("Zar yuvaları arasındaki yatay boşluk (piksel).")]
    private float slotGap = 10f;
    [SerializeField, Tooltip("Tepsi kenarlık kalınlığı (piksel).")]
    private float borderThickness = 2f;
    [SerializeField, Tooltip("Çokgen ikon kenar kalınlığı (piksel).")]
    private float polygonBorderWidth = 3f;

    [Header("Animasyon (unscaledDeltaTime)")]
    [SerializeField, Tooltip("Yeni zar eklenirken ölçek 0→1 aşımlı büyüme süresi (saniye).")]
    private float enterDuration = 0.24f;
    [SerializeField, Tooltip("Zar çıkarken ölçek 1→0 küçülme süresi (saniye).")]
    private float exitDuration = 0.18f;
    [SerializeField, Tooltip("Ekleme animasyonunun tepe ölçek aşımı.")]
    private float enterOvershoot = 1.18f;
    [SerializeField, Tooltip("Zar sayısı değişince tepsi genişliği ve yuvaların kayma hızı.")]
    private float layoutSmoothSpeed = 14f;
    [SerializeField, Tooltip("Dönerken rastgele sayının değişme aralığı (saniye).")]
    private float rollScrambleInterval = 0.055f;
    [SerializeField, Tooltip("Kritik (en yüksek yüz) geldiğinde altın parlama süresi (saniye).")]
    private float critFlashDuration = 0.55f;
    [SerializeField, Tooltip("Sonuç yazısının kısa büyüme süresi (saniye).")]
    private float resultPopDuration = 0.22f;
    [SerializeField, Tooltip("Çatlak zarın son saniyesindeki nabız hızı (rad/sn).")]
    private float crackedPulseSpeed = 10f;

    // --- Koyu tema renkleri (altın yalnızca oyuncuya/zarlara aittir) ---
    private static readonly Color HeldFill = new Color(0.30f, 0.23f, 0.12f, 0.98f);
    private static readonly Color AirFill = new Color(0.11f, 0.12f, 0.15f, 0.56f);
    private static readonly Color AirBorder = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.34f);
    private static readonly Color AirFaceText = new Color(0.54f, 0.53f, 0.50f, 0.62f);
    private static readonly Color RollingFill = new Color(0.28f, 0.21f, 0.11f, 0.94f);
    private static readonly Color CrackedFillDim = new Color(0.25f, 0.09f, 0.10f, 0.94f);
    private static readonly Color CrackedFillBright = new Color(0.48f, 0.15f, 0.15f, 0.98f);
    private static readonly Color CrackedFaceText = new Color(0.84f, 0.56f, 0.54f, 0.92f);
    private static readonly Color CrackedLineColor = new Color(0.96f, 0.36f, 0.32f, 1f);
    private static readonly Color RingTrackColor = new Color(0.38f, 0.12f, 0.12f, 0.42f);
    private static readonly Color CritWhiteGold = new Color(1f, 0.94f, 0.72f, 1f);

    // 0..20 sayıları için GC önleyen sabit metin tablosu.
    private static readonly string[] SayiMetinleri =
    {
        "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10",
        "11", "12", "13", "14", "15", "16", "17", "18", "19", "20"
    };

    // Koddan üretilen radyal geri sayım halkası için ortak önbellek (sprite dosyası gerekmez).
    private static Texture2D halkaDoku;
    private static Sprite halkaSprite;

    private sealed class ZarYuva
    {
        public RectTransform Root;
        public RectTransform AnimRoot;
        public TextMeshProUGUI ResultLabel;
        public RectTransform IconHolder;
        public Image RingTrack;
        public Image RingFill;
        public ZarCokgenGrafik Polygon;
        public TextMeshProUGUI FaceLabel;
        public ZarCokgenGrafik FlightArrow;

        public Dice Die;
        public DiceState LastState;
        public int FaceCount;
        public int LastRollSequence;
        public int LastResult;
        public bool LastWasCrit;

        public bool Active;
        public bool Exiting;
        public float AnimTimer;
        public float CurrentX;
        public float TargetX;
        public bool HasPosition;

        public float ScrambleTimer;
        public int ScrambleValue;
        public float CritFlashTimer;
        public float ResultPopTimer;
        public bool ResultPopWasCrit;
    }

    private readonly List<ZarYuva> yuvalar = new List<ZarYuva>(6);
    private readonly List<Dice> gorulenZarlar = new List<Dice>(6);

    private PlayerProgress progress;
    private CombatModifiers combatModifiers;
    private DiceManager aboneManager;
    private PlayerProgress aboneProgress;

    private RectTransform trayPanel;
    private RectTransform slotsContainer;
    private TextMeshProUGUI unarmedLabel;
    private Canvas kendiCanvas;

    private float currentTrayWidth;
    private bool trayWidthInit;
    private bool cachedUnarmed;
    private bool ilkEslemeTamam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikSifirla()
    {
        halkaDoku = null;
        halkaSprite = null;
    }

    // =====================================================================
    // Dış Kurulum ve Bağlama
    // =====================================================================

    /// <summary>
    /// Tepsi arayüzünü verilen HUD Canvas kökü altında kurar (genellikle <see cref="PrototipHud"/> çağırır).
    /// </summary>
    public void Kur(Transform hudRoot, DiceManager manager = null)
    {
        if (manager != null) diceManager = manager;
        if (trayPanel != null || hudRoot == null) return;

        BuildUi(hudRoot);
        AbonelikleriGuncelle();
        Esle(true);
    }

    /// <summary>Yönetici referanslarını sonradan bağlar (Start aşamasında güvenli senkronizasyon için).</summary>
    public void Bagla(DiceManager manager, PlayerProgress playerProgress, CombatModifiers modifiers)
    {
        if (manager != null) diceManager = manager;
        if (playerProgress != null) progress = playerProgress;
        if (modifiers != null) combatModifiers = modifiers;

        AbonelikleriGuncelle();
        Esle(!ilkEslemeTamam);
    }

    /// <summary>Yüz sayısı veya havuz değişikliğinde tepsiyi anında günceller.</summary>
    public void Yenile()
    {
        Esle(false);
    }

    // =====================================================================
    // Yaşam Döngüsü
    // =====================================================================

    private void OnEnable()
    {
        AbonelikleriGuncelle();
    }

    private void Start()
    {
        if (diceManager == null)
        {
            diceManager = DiceManager.Instance != null ? DiceManager.Instance : FindFirstObjectByType<DiceManager>();
        }
        if (progress == null) progress = PlayerProgress.Instance;
        if (combatModifiers == null) combatModifiers = CombatModifiers.Instance;

        // PrototipHud tarafından kurulmadıysa tek başına da çalışabilsin.
        if (trayPanel == null)
        {
            kendiCanvas = UiKit.CreateCanvas("ZarTepsisiCanvas", 11);
            BuildUi(kendiCanvas.transform);
        }

        AbonelikleriGuncelle();
        Esle(!ilkEslemeTamam);
    }

    private void OnDisable()
    {
        TumAbonelikleriKaldir();
    }

    private void OnDestroy()
    {
        TumAbonelikleriKaldir();
        if (kendiCanvas != null) Destroy(kendiCanvas.gameObject);
    }

    private void Update()
    {
        if (trayPanel == null) return;

        // Singleton referanslarını Find çağırmadan tamamla.
        if (diceManager == null && DiceManager.Instance != null)
        {
            diceManager = DiceManager.Instance;
            AbonelikleriGuncelle();
            Esle(!ilkEslemeTamam);
        }
        if (progress == null && PlayerProgress.Instance != null)
        {
            progress = PlayerProgress.Instance;
            AbonelikleriGuncelle();
        }
        if (combatModifiers == null && CombatModifiers.Instance != null)
        {
            combatModifiers = CombatModifiers.Instance;
        }

        // Aktif zar listesiyle olası tutarsızlıkları (yok edilen zar vb.) kontrol et.
        if (ListeDegistiMi())
        {
            Esle(false);
        }

        float dt = Time.unscaledDeltaTime;
        GuncelleYuvalar(dt);
        GuncelleTepsiYerlesimi(dt);
        GuncelleSilahsizEtiketi();
    }

    // =====================================================================
    // UI Kurulumu (tek seferlik)
    // =====================================================================

    private void BuildUi(Transform hudRoot)
    {
        float panelHeight = 108f;
        float initialWidth = 276f;

        Image border = UiKit.Panel(hudRoot, "ZarTepsisi", UiKit.PanelBorder);
        border.raycastTarget = false;
        trayPanel = border.rectTransform;
        trayPanel.anchorMin = new Vector2(0.5f, 0f);
        trayPanel.anchorMax = new Vector2(0.5f, 0f);
        trayPanel.pivot = new Vector2(0.5f, 0f);
        trayPanel.anchoredPosition = new Vector2(0f, bottomOffset);
        trayPanel.sizeDelta = new Vector2(initialWidth, panelHeight);

        Image fill = UiKit.Panel(trayPanel, "Fill", UiKit.Bg);
        fill.raycastTarget = false;
        UiKit.Anchor(
            fill.rectTransform,
            Vector2.zero,
            Vector2.one,
            new Vector2(borderThickness, borderThickness),
            new Vector2(-borderThickness, -borderThickness));

        slotsContainer = UiKit.Rect(trayPanel, "Slots");
        UiKit.Anchor(slotsContainer, Vector2.zero, Vector2.one, new Vector2(12f, 6f), new Vector2(-12f, -6f));

        // Tüm sağlam zarlar havadayken tepsinin hemen üstünde kısa uyarı.
        unarmedLabel = UiKit.Label(trayPanel, "UnarmedLabel", "SİLAHSIZ", 14f, UiKit.Danger, TextAlignmentOptions.Center);
        unarmedLabel.fontStyle = FontStyles.Bold;
        unarmedLabel.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform uRt = unarmedLabel.rectTransform;
        uRt.anchorMin = new Vector2(0.5f, 1f);
        uRt.anchorMax = new Vector2(0.5f, 1f);
        uRt.pivot = new Vector2(0.5f, 0f);
        uRt.sizeDelta = new Vector2(160f, 22f);
        uRt.anchoredPosition = new Vector2(0f, 4f);
        unarmedLabel.gameObject.SetActive(false);

        currentTrayWidth = initialWidth;
    }

    private ZarYuva YeniYuvaOlustur(int index)
    {
        RectTransform root = UiKit.Rect(slotsContainer, "ZarYuva_" + index);
        root.anchorMin = new Vector2(0.5f, 0.5f);
        root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(slotWidth, 94f);

        RectTransform animRoot = UiKit.Rect(root, "Anim");
        animRoot.anchorMin = Vector2.zero;
        animRoot.anchorMax = Vector2.one;
        animRoot.offsetMin = Vector2.zero;
        animRoot.offsetMax = Vector2.zero;
        animRoot.pivot = new Vector2(0.5f, 0.5f);

        // Üstteki son gelen sonuç (veya dönerken karışan sayı).
        TextMeshProUGUI resultLabel = UiKit.Label(animRoot, "Sonuc", string.Empty, 20f, UiKit.Text, TextAlignmentOptions.Center);
        resultLabel.fontStyle = FontStyles.Bold;
        resultLabel.textWrappingMode = TextWrappingModes.NoWrap;
        RectTransform resRt = resultLabel.rectTransform;
        resRt.anchorMin = new Vector2(0.5f, 1f);
        resRt.anchorMax = new Vector2(0.5f, 1f);
        resRt.pivot = new Vector2(0.5f, 1f);
        resRt.sizeDelta = new Vector2(slotWidth, 26f);
        resRt.anchoredPosition = new Vector2(0f, 0f);

        // Çokgen ikon + geri sayım halkası taşıyıcısı.
        RectTransform iconHolder = UiKit.Rect(animRoot, "Ikon");
        iconHolder.anchorMin = new Vector2(0.5f, 0f);
        iconHolder.anchorMax = new Vector2(0.5f, 0f);
        iconHolder.pivot = new Vector2(0.5f, 0.5f);
        iconHolder.sizeDelta = new Vector2(iconSize, iconSize);
        iconHolder.anchoredPosition = new Vector2(0f, iconSize * 0.5f + 4f);

        // Çatlak geri sayım halkası arka izi.
        Sprite ringSp = HalkaSpritesiAl();
        Image ringTrack = OlusturHalkaResmi(iconHolder, "HalkaZemin", ringSp, RingTrackColor, false);
        ringTrack.gameObject.SetActive(false);

        // Çokgen zar gövdesi (koddan VertexHelper ile çizilir).
        GameObject polyGo = new GameObject("Cokgen", typeof(RectTransform), typeof(CanvasRenderer), typeof(ZarCokgenGrafik));
        RectTransform polyRt = polyGo.GetComponent<RectTransform>();
        polyRt.SetParent(iconHolder, false);
        polyRt.anchorMin = Vector2.zero;
        polyRt.anchorMax = Vector2.one;
        polyRt.offsetMin = Vector2.zero;
        polyRt.offsetMax = Vector2.zero;
        polyRt.localScale = Vector3.one;

        ZarCokgenGrafik polygon = polyGo.GetComponent<ZarCokgenGrafik>();
        polygon.raycastTarget = false;
        polygon.color = Color.white;
        polygon.SekliAyarla(ZarCokgenGrafik.ZarSekil.D6Kare, polygonBorderWidth);

        // İkon içindeki yüz sayısı (örn. "8").
        TextMeshProUGUI faceLabel = UiKit.Label(iconHolder, "YuzSayisi", "6", 19f, UiKit.Text, TextAlignmentOptions.Center);
        faceLabel.fontStyle = FontStyles.Bold;
        faceLabel.textWrappingMode = TextWrappingModes.NoWrap;

        // Çatlak 3 sn radyal geri sayım halkası (Image.fillAmount Radial360, ikonun üstünde).
        Image ringFill = OlusturHalkaResmi(iconHolder, "GeriSayimHalkasi", ringSp, UiKit.Danger, true);
        ringFill.gameObject.SetActive(false);

        // Havada durumu için küçük yukarı ok ▲ (font bağımlılığı olmadan üçgen çiziciyle).
        GameObject arrowGo = new GameObject("HavadaOku", typeof(RectTransform), typeof(CanvasRenderer), typeof(ZarCokgenGrafik));
        RectTransform arrowRt = arrowGo.GetComponent<RectTransform>();
        arrowRt.SetParent(iconHolder, false);
        arrowRt.anchorMin = new Vector2(1f, 1f);
        arrowRt.anchorMax = new Vector2(1f, 1f);
        arrowRt.pivot = new Vector2(0.5f, 0.5f);
        arrowRt.sizeDelta = new Vector2(13f, 11f);
        arrowRt.anchoredPosition = new Vector2(-4f, -2f);
        arrowRt.localScale = Vector3.one;

        ZarCokgenGrafik arrow = arrowGo.GetComponent<ZarCokgenGrafik>();
        arrow.raycastTarget = false;
        arrow.color = Color.white;
        arrow.SekliAyarla(ZarCokgenGrafik.ZarSekil.OkYukari, 0f);
        arrow.DolguRenginiAyarla(UiKit.Gold);
        arrowGo.SetActive(false);

        ZarYuva yuva = new ZarYuva
        {
            Root = root,
            AnimRoot = animRoot,
            ResultLabel = resultLabel,
            IconHolder = iconHolder,
            RingTrack = ringTrack,
            RingFill = ringFill,
            Polygon = polygon,
            FaceLabel = faceLabel,
            FlightArrow = arrow,
            LastState = DiceState.Held,
            FaceCount = -1,
            Active = false
        };

        root.gameObject.SetActive(false);
        return yuva;
    }

    private Image OlusturHalkaResmi(Transform parent, string ad, Sprite sprite, Color renk, bool radyalDolu)
    {
        RectTransform rt = UiKit.Rect(parent, ad);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(ringSize, ringSize);
        rt.anchoredPosition = Vector2.zero;

        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = renk;
        img.raycastTarget = false;

        if (radyalDolu)
        {
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount = 1f;
        }
        else
        {
            img.type = Image.Type.Simple;
        }

        return img;
    }

    // =====================================================================
    // Olay Abonelikleri
    // =====================================================================

    private void AbonelikleriGuncelle()
    {
        if (diceManager != null && aboneManager != diceManager)
        {
            if (aboneManager != null) aboneManager.OnDiceChanged -= HandleDicePoolChanged;
            diceManager.OnDiceChanged += HandleDicePoolChanged;
            aboneManager = diceManager;
        }

        if (progress != null && aboneProgress != progress)
        {
            if (aboneProgress != null) aboneProgress.OnProgressChanged -= HandleProgressChanged;
            progress.OnProgressChanged += HandleProgressChanged;
            aboneProgress = progress;
        }
    }

    private void TumAbonelikleriKaldir()
    {
        if (aboneManager != null)
        {
            aboneManager.OnDiceChanged -= HandleDicePoolChanged;
            aboneManager = null;
        }

        if (aboneProgress != null)
        {
            aboneProgress.OnProgressChanged -= HandleProgressChanged;
            aboneProgress = null;
        }

        for (int i = 0; i < yuvalar.Count; i++)
        {
            ZardanAyril(yuvalar[i]);
        }
    }

    private void ZaraBaglan(ZarYuva yuva, Dice die)
    {
        if (yuva.Die == die) return;
        ZardanAyril(yuva);
        if (die == null) return;

        yuva.Die = die;
        yuva.LastState = die.State;
        yuva.LastRollSequence = die.RollSequence;
        yuva.LastResult = die.LastResult;
        yuva.LastWasCrit = die.LastResultWasCrit;
        die.StateChanged += HandleDieStateChanged;
        die.Rolled += HandleDieRolled;
    }

    private void ZardanAyril(ZarYuva yuva)
    {
        if (yuva == null || yuva.Die == null) return;
        yuva.Die.StateChanged -= HandleDieStateChanged;
        yuva.Die.Rolled -= HandleDieRolled;
        yuva.Die = null;
    }

    private void HandleDicePoolChanged()
    {
        Esle(false);
    }

    private void HandleProgressChanged()
    {
        Esle(false);
    }

    private void HandleDieStateChanged(Dice die, DiceState yeniDurum)
    {
        ZarYuva yuva = YuvaBul(die);
        if (yuva == null) return;

        DurumGecisiUygula(yuva, yeniDurum);
    }

    private void HandleDieRolled(Dice die, int sonuc, bool kritik)
    {
        ZarYuva yuva = YuvaBul(die);
        if (yuva == null) return;

        SonucKaydet(yuva, sonuc, kritik, die.RollSequence);
    }

    // =====================================================================
    // Zar Listesi Eşleme (Ekleme / Çıkarma Animasyonlu)
    // =====================================================================

    private bool ListeDegistiMi()
    {
        if (diceManager == null) return false;

        IReadOnlyList<Dice> aktifZarlar = diceManager.ActiveDice;
        int beklenen = 0;
        for (int i = 0; i < aktifZarlar.Count; i++)
        {
            if (aktifZarlar[i] != null) beklenen++;
        }

        int canliYuva = 0;
        for (int i = 0; i < yuvalar.Count; i++)
        {
            ZarYuva y = yuvalar[i];
            if (!y.Active || y.Exiting) continue;
            if (y.Die == null) return true;
            canliYuva++;
        }

        return canliYuva != beklenen;
    }

    private void Esle(bool aninda)
    {
        if (trayPanel == null) return;

        gorulenZarlar.Clear();
        if (diceManager != null)
        {
            IReadOnlyList<Dice> kaynak = diceManager.ActiveDice;
            for (int i = 0; i < kaynak.Count; i++)
            {
                if (kaynak[i] != null) gorulenZarlar.Add(kaynak[i]);
            }
        }

        // RefillToMax gibi tüm zarların tek karede yenilendiği durumda mevcut yuvaları yerinde yeniden bağla,
        // yalnızca artan/azalan fark için ekleme/çıkarma animasyonu oynat.
        int canliSayisi = 0;
        bool herhangiOrtak = false;
        for (int i = 0; i < yuvalar.Count; i++)
        {
            ZarYuva y = yuvalar[i];
            if (!y.Active || y.Exiting) continue;
            canliSayisi++;
            if (y.Die != null && gorulenZarlar.Contains(y.Die)) herhangiOrtak = true;
        }

        if (!herhangiOrtak && canliSayisi > 0 && gorulenZarlar.Count > 0)
        {
            int eslenen = 0;
            for (int i = 0; i < yuvalar.Count; i++)
            {
                ZarYuva y = yuvalar[i];
                if (!y.Active || y.Exiting) continue;

                if (eslenen < gorulenZarlar.Count)
                {
                    ZaraBaglan(y, gorulenZarlar[eslenen]);
                    y.CritFlashTimer = 0f;
                    y.ResultPopTimer = 0f;
                    y.ScrambleTimer = 0f;
                    YuzVeSekilGuncelle(y, YuzSayisiOku(y.Die));
                    SonucMetniniGuncelle(y);
                    eslenen++;
                }
                else
                {
                    CikisaAl(y, aninda);
                }
            }

            for (int k = eslenen; k < gorulenZarlar.Count; k++)
            {
                YuvaAc(gorulenZarlar[k], aninda);
            }
        }
        else
        {
            // 1) Havuzdan çıkan zarların yuvalarını 1→0 animasyonla kapat.
            for (int i = 0; i < yuvalar.Count; i++)
            {
                ZarYuva y = yuvalar[i];
                if (!y.Active || y.Exiting) continue;

                if (y.Die == null || !gorulenZarlar.Contains(y.Die))
                {
                    CikisaAl(y, aninda);
                }
            }

            // 2) Yeni eklenen zarlar için 0→1 aşımlı yuva aç; mevcutların yüzünü tazele.
            for (int i = 0; i < gorulenZarlar.Count; i++)
            {
                Dice die = gorulenZarlar[i];
                ZarYuva mevcut = YuvaBul(die);
                if (mevcut != null)
                {
                    YuzVeSekilGuncelle(mevcut, YuzSayisiOku(die));
                }
                else
                {
                    YuvaAc(die, aninda);
                }
            }
        }

        if (gorulenZarlar.Count > 0) ilkEslemeTamam = true;
        HedefKonumlariHesapla(aninda);
    }

    private ZarYuva BosYuvaAl()
    {
        for (int i = 0; i < yuvalar.Count; i++)
        {
            if (!yuvalar[i].Active) return yuvalar[i];
        }

        ZarYuva yeni = YeniYuvaOlustur(yuvalar.Count);
        yuvalar.Add(yeni);
        return yeni;
    }

    private void YuvaAc(Dice die, bool aninda)
    {
        ZarYuva y = BosYuvaAl();
        ZaraBaglan(y, die);

        y.Active = true;
        y.Exiting = false;
        y.AnimTimer = aninda ? Mathf.Max(0.01f, enterDuration) : 0f;
        y.HasPosition = false;
        y.CritFlashTimer = 0f;
        y.ResultPopTimer = 0f;
        y.ScrambleTimer = 0f;
        y.ScrambleValue = 0;

        y.Root.gameObject.SetActive(true);
        y.AnimRoot.localScale = aninda ? Vector3.one : Vector3.zero;

        YuzVeSekilGuncelle(y, YuzSayisiOku(die));
        SonucMetniniGuncelle(y);
        DurumGorseliniUygula(y, die.State, 0f);
    }

    private void CikisaAl(ZarYuva y, bool aninda)
    {
        ZardanAyril(y);

        if (aninda)
        {
            y.Active = false;
            y.Exiting = false;
            y.Root.gameObject.SetActive(false);
            return;
        }

        y.Exiting = true;
        y.AnimTimer = 0f;
    }

    private ZarYuva YuvaBul(Dice die)
    {
        if (die == null) return null;
        for (int i = 0; i < yuvalar.Count; i++)
        {
            ZarYuva y = yuvalar[i];
            if (y.Active && !y.Exiting && y.Die == die) return y;
        }
        return null;
    }

    // =====================================================================
    // Kare Güncellemesi (sıfır GC, unscaledDeltaTime)
    // =====================================================================

    private void GuncelleYuvalar(float dt)
    {
        for (int i = 0; i < yuvalar.Count; i++)
        {
            ZarYuva y = yuvalar[i];
            if (!y.Active) continue;

            // Çıkış animasyonu (1 → 0)
            if (y.Exiting)
            {
                y.AnimTimer += dt;
                float sure = Mathf.Max(0.01f, exitDuration);
                float t = Mathf.Clamp01(y.AnimTimer / sure);
                float olcek = 1f - t * t;
                y.AnimRoot.localScale = Vector3.one * olcek;

                if (t >= 1f)
                {
                    y.Active = false;
                    y.Exiting = false;
                    y.Root.gameObject.SetActive(false);
                }
                continue;
            }

            // Giriş animasyonu (0 → 1 aşımlı)
            float temelOlcek = 1f;
            float girisSure = Mathf.Max(0.01f, enterDuration);
            if (y.AnimTimer < girisSure)
            {
                y.AnimTimer = Mathf.Min(girisSure, y.AnimTimer + dt);
                float t = Mathf.Clamp01(y.AnimTimer / girisSure);
                temelOlcek = AsimliOlcek(t, enterOvershoot);
            }

            Dice die = y.Die;
            if (die == null) continue;

            int yuz = YuzSayisiOku(die);
            if (yuz != y.FaceCount) YuzVeSekilGuncelle(y, yuz);

            // Olay kaçırıldıysa (ör. abonelikten önce değiştirdiyse) gerçek durumu yakala.
            DiceState durum = die.State;
            if (durum != y.LastState)
            {
                DurumGecisiUygula(y, durum);
            }

            if (die.RollSequence != y.LastRollSequence)
            {
                SonucKaydet(y, die.LastResult, die.LastResultWasCrit, die.RollSequence);
            }

            // DÖNÜYOR: üstteki sayı hızla rastgele karışır.
            if (durum == DiceState.Rolling)
            {
                y.ScrambleTimer -= dt;
                if (y.ScrambleTimer <= 0f)
                {
                    y.ScrambleTimer = Mathf.Max(0.02f, rollScrambleInterval);
                    int maks = Mathf.Max(2, y.FaceCount);
                    int rastgele = Random.Range(1, maks + 1);
                    if (rastgele == y.ScrambleValue && maks > 1)
                    {
                        rastgele = (rastgele % maks) + 1;
                    }
                    y.ScrambleValue = rastgele;
                    y.ResultLabel.text = SayiMetni(rastgele);
                    y.ResultLabel.color = UiKit.Gold;
                }
            }

            // Kritik parlaması zamanlayıcısı.
            float kritikOran = 0f;
            if (y.CritFlashTimer > 0f)
            {
                y.CritFlashTimer = Mathf.Max(0f, y.CritFlashTimer - dt);
                kritikOran = Mathf.Clamp01(y.CritFlashTimer / Mathf.Max(0.05f, critFlashDuration));
            }

            // Sonuç yazısı kısa ölçek vurgusu.
            if (y.ResultPopTimer > 0f)
            {
                y.ResultPopTimer = Mathf.Max(0f, y.ResultPopTimer - dt);
                float popT = Mathf.Clamp01(y.ResultPopTimer / Mathf.Max(0.04f, resultPopDuration));
                float tepe = y.ResultPopWasCrit ? 1.38f : 1.18f;
                y.ResultLabel.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, tepe, popT);
            }
            else if (y.ResultLabel.rectTransform.localScale.x > 1.001f)
            {
                y.ResultLabel.rectTransform.localScale = Vector3.one;
            }

            // Durum ve kritik parlamasını uygula.
            DurumGorseliniUygula(y, durum, kritikOran);

            // Kritikte ya da dönerken hafif ölçek vurgusu.
            float ekOlcek = 1f;
            if (kritikOran > 0f)
            {
                ekOlcek += 0.16f * Mathf.Sin(kritikOran * Mathf.PI);
            }
            else if (durum == DiceState.Rolling)
            {
                ekOlcek += 0.04f * Mathf.Sin(Time.unscaledTime * 16f);
            }

            y.AnimRoot.localScale = Vector3.one * (temelOlcek * ekOlcek);
        }
    }

    private void DurumGecisiUygula(ZarYuva y, DiceState yeniDurum)
    {
        DiceState eskiDurum = y.LastState;
        y.LastState = yeniDurum;

        if (yeniDurum == DiceState.Rolling)
        {
            y.ScrambleTimer = 0f;
            y.ResultLabel.color = UiKit.Gold;
        }
        else if (eskiDurum == DiceState.Rolling)
        {
            SonucMetniniGuncelle(y);
        }
    }

    private void SonucKaydet(ZarYuva y, int sonuc, bool kritik, int sira)
    {
        y.LastRollSequence = sira;
        y.LastResult = sonuc;
        y.LastWasCrit = kritik;

        SonucMetniniGuncelle(y);

        y.ResultPopTimer = Mathf.Max(0.05f, resultPopDuration);
        y.ResultPopWasCrit = kritik;

        if (kritik)
        {
            y.CritFlashTimer = Mathf.Max(0.1f, critFlashDuration);
        }
    }

    private void SonucMetniniGuncelle(ZarYuva y)
    {
        if (y.LastResult <= 0)
        {
            y.ResultLabel.text = string.Empty;
            return;
        }

        y.ResultLabel.text = SayiMetni(y.LastResult);
        y.ResultLabel.color = y.LastWasCrit ? UiKit.Gold : UiKit.Text;
    }

    private void DurumGorseliniUygula(ZarYuva y, DiceState durum, float kritikOran)
    {
        bool havada = durum == DiceState.Flying || durum == DiceState.Chaining || durum == DiceState.Returning;
        bool catlak = durum == DiceState.Cracked;
        bool donuyor = durum == DiceState.Rolling;

        Color dolgu;
        Color kenar;
        Color yuzRengi;

        if (catlak)
        {
            float kalan = y.Die != null ? y.Die.CrackedTimeRemaining : 0f;
            float nabiz = kalan <= 1f ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * crackedPulseSpeed)) : 0.25f;
            dolgu = Color.Lerp(CrackedFillDim, CrackedFillBright, nabiz);
            kenar = Color.Lerp(UiKit.Danger, CrackedLineColor, nabiz);
            yuzRengi = CrackedFaceText;
        }
        else if (donuyor)
        {
            float nabiz = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
            dolgu = Color.Lerp(RollingFill, HeldFill, nabiz);
            kenar = Color.Lerp(UiKit.Gold, CritWhiteGold, 0.35f * nabiz);
            yuzRengi = UiKit.Text;
        }
        else if (havada)
        {
            dolgu = AirFill;
            kenar = AirBorder;
            yuzRengi = AirFaceText;
        }
        else
        {
            // ELDE: dolu, parlak, altın kenar.
            dolgu = HeldFill;
            kenar = UiKit.Gold;
            yuzRengi = UiKit.Text;
        }

        // Kritik geldiğinde ikon kısa süre parlak altın ışır.
        if (kritikOran > 0f && !catlak)
        {
            float parlama = kritikOran * kritikOran;
            dolgu = Color.Lerp(dolgu, UiKit.Gold, 0.85f * parlama);
            kenar = Color.Lerp(kenar, CritWhiteGold, 0.9f * parlama);
            yuzRengi = Color.Lerp(yuzRengi, UiKit.Bg, 0.75f * parlama);
        }

        y.Polygon.GorunumuAyarla(dolgu, kenar, catlak, CrackedLineColor);
        y.FaceLabel.color = yuzRengi;

        // Havada ikonu (küçük ▲) yalnızca uçuş / zincir / dönüş sırasında görünür.
        if (y.FlightArrow.gameObject.activeSelf != havada)
        {
            y.FlightArrow.gameObject.SetActive(havada);
        }

        // Çatlak 3 sn radyal geri sayım halkası (Image.fillAmount).
        if (y.RingTrack.gameObject.activeSelf != catlak)
        {
            y.RingTrack.gameObject.SetActive(catlak);
        }
        if (y.RingFill.gameObject.activeSelf != catlak)
        {
            y.RingFill.gameObject.SetActive(catlak);
        }

        if (catlak && y.Die != null)
        {
            float oran = y.Die.CrackedProgress01;
            y.RingFill.fillAmount = oran;

            float kalan = y.Die.CrackedTimeRemaining;
            float uyari = kalan <= 1f ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * crackedPulseSpeed)) : 0f;
            y.RingFill.color = Color.Lerp(UiKit.Danger, CrackedLineColor, uyari);
        }
    }

    private void YuzVeSekilGuncelle(ZarYuva y, int yuzSayisi)
    {
        int clamped = Mathf.Clamp(yuzSayisi, 4, 20);
        if (y.FaceCount == clamped) return;

        y.FaceCount = clamped;
        ZarCokgenGrafik.ZarSekil sekil = ZarCokgenGrafik.YuzSayisindanSekil(clamped);
        y.Polygon.SekliAyarla(sekil, polygonBorderWidth);
        y.FaceLabel.text = SayiMetni(clamped);

        // Üçgen (d4) ve uçurtma (d10) gövdelerinin görsel ağırlık merkezine ince metin hizası.
        float yOfset = 0f;
        if (sekil == ZarCokgenGrafik.ZarSekil.D4Ucgen) yOfset = -5f;
        else if (sekil == ZarCokgenGrafik.ZarSekil.D10Ucurtma) yOfset = 4f;
        y.FaceLabel.rectTransform.anchoredPosition = new Vector2(0f, yOfset);
    }

    // =====================================================================
    // Yatay Yerleşim ve Silahsız Uyarısı
    // =====================================================================

    private void HedefKonumlariHesapla(bool aninda)
    {
        int canli = 0;
        for (int i = 0; i < yuvalar.Count; i++)
        {
            if (yuvalar[i].Active && !yuvalar[i].Exiting) canli++;
        }

        float adim = slotWidth + slotGap;
        float toplamGenislik = canli > 0 ? (canli * slotWidth + (canli - 1) * slotGap) : slotWidth;
        float solBaslangic = -toplamGenislik * 0.5f + slotWidth * 0.5f;

        int sira = 0;
        for (int i = 0; i < yuvalar.Count; i++)
        {
            ZarYuva y = yuvalar[i];
            if (!y.Active || y.Exiting) continue;

            float x = solBaslangic + sira * adim;
            y.TargetX = x;
            if (aninda || !y.HasPosition)
            {
                y.CurrentX = x;
                y.HasPosition = true;
                y.Root.anchoredPosition = new Vector2(x, 0f);
            }
            sira++;
        }

        if (aninda || !trayWidthInit)
        {
            currentTrayWidth = Mathf.Max(124f, toplamGenislik + 32f);
            trayWidthInit = true;
            Vector2 size = trayPanel.sizeDelta;
            size.x = currentTrayWidth;
            trayPanel.sizeDelta = size;
        }
    }

    private void GuncelleTepsiYerlesimi(float dt)
    {
        int canli = 0;
        float lerpFaktor = 1f - Mathf.Exp(-Mathf.Max(1f, layoutSmoothSpeed) * dt);

        for (int i = 0; i < yuvalar.Count; i++)
        {
            ZarYuva y = yuvalar[i];
            if (!y.Active) continue;
            if (!y.Exiting) canli++;

            if (!Mathf.Approximately(y.CurrentX, y.TargetX))
            {
                y.CurrentX = Mathf.Lerp(y.CurrentX, y.TargetX, lerpFaktor);
                if (Mathf.Abs(y.CurrentX - y.TargetX) < 0.1f) y.CurrentX = y.TargetX;
                y.Root.anchoredPosition = new Vector2(y.CurrentX, 0f);
            }
        }

        float icGenislik = canli > 0 ? (canli * slotWidth + (canli - 1) * slotGap) : slotWidth;
        float hedefGenislik = Mathf.Max(124f, icGenislik + 32f);

        if (!Mathf.Approximately(currentTrayWidth, hedefGenislik))
        {
            currentTrayWidth = Mathf.Lerp(currentTrayWidth, hedefGenislik, lerpFaktor);
            if (Mathf.Abs(currentTrayWidth - hedefGenislik) < 0.2f) currentTrayWidth = hedefGenislik;
            Vector2 size = trayPanel.sizeDelta;
            size.x = currentTrayWidth;
            trayPanel.sizeDelta = size;
        }
    }

    private void GuncelleSilahsizEtiketi()
    {
        if (unarmedLabel == null) return;

        bool silahsiz = diceManager != null && diceManager.IntactCount > 0 && diceManager.HeldCount == 0;
        if (silahsiz == cachedUnarmed) return;

        cachedUnarmed = silahsiz;
        unarmedLabel.gameObject.SetActive(silahsiz);
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    private int YuzSayisiOku(Dice die)
    {
        if (die != null) return die.FaceCount;
        if (progress != null) return progress.FaceCount;
        if (combatModifiers != null) return combatModifiers.FaceCount;
        return 6;
    }

    private static string SayiMetni(int deger)
    {
        if (deger >= 0 && deger < SayiMetinleri.Length) return SayiMetinleri[deger];
        return deger.ToString();
    }

    /// <summary>0→1 arası kısa aşımlı (overshoot) ölçek eğrisi.</summary>
    private static float AsimliOlcek(float t, float tepe)
    {
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;

        if (t < 0.72f)
        {
            float p = t / 0.72f;
            float easeOut = 1f - (1f - p) * (1f - p);
            return easeOut * tepe;
        }

        float geri = (t - 0.72f) / 0.28f;
        return Mathf.Lerp(tepe, 1f, geri * geri * (3f - 2f * geri));
    }

    /// <summary>
    /// Image.Type.Filled (Radial360) için koddan pürüzsüz beyaz halka sprite'ı üretir ve önbelleğe alır.
    /// </summary>
    private static Sprite HalkaSpritesiAl()
    {
        if (halkaSprite != null) return halkaSprite;

        const int boyut = 128;
        halkaDoku = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color32[] pikseller = new Color32[boyut * boyut];
        float yari = boyut * 0.5f;
        float disYaricap = 0.96f;
        float icYaricap = 0.80f;
        float yumusatma = 2.4f / yari;

        for (int y = 0; y < boyut; y++)
        {
            float dy = (y + 0.5f - yari) / yari;
            for (int x = 0; x < boyut; x++)
            {
                float dx = (x + 0.5f - yari) / yari;
                float r = Mathf.Sqrt(dx * dx + dy * dy);

                float dis = 1f - YumusakGecis(disYaricap - yumusatma, disYaricap + yumusatma, r);
                float ic = YumusakGecis(icYaricap - yumusatma, icYaricap + yumusatma, r);
                byte alfa = (byte)Mathf.RoundToInt(Mathf.Clamp01(dis * ic) * 255f);

                pikseller[y * boyut + x] = new Color32(255, 255, 255, alfa);
            }
        }

        halkaDoku.SetPixels32(pikseller);
        halkaDoku.Apply(false, true);

        halkaSprite = Sprite.Create(
            halkaDoku,
            new Rect(0f, 0f, boyut, boyut),
            new Vector2(0.5f, 0.5f),
            100f);
        halkaSprite.hideFlags = HideFlags.HideAndDontSave;

        return halkaSprite;
    }

    private static float YumusakGecis(float kenar0, float kenar1, float x)
    {
        float t = Mathf.Clamp01((x - kenar0) / Mathf.Max(0.0001f, kenar1 - kenar0));
        return t * t * (3f - 2f * t);
    }
}
