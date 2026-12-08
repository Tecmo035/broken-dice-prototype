using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Oyun içi F1 hile ve test menüsü. Derlemede de çalışır; ayarlarda "Hile Menüsü"
/// kapalıysa F1 açmaz. Arayüzün tamamı <see cref="UiKit"/> ile çalışma zamanında kurulur.
///
/// Sekmeler:
///   Bölüm    : diyar/zindan/oda ışınlanma, boss'a git, Sığınak'a dön, odayı yeniden başlat
///   Karakter : ölümsüzlük, tek vuruşta öldürme, 4 stat (+/-), zar sayısı (1-5), yüz tipi (d4-d20), +Kırıntı
///   Lütuf    : 20 Lütuf'un kaydırılabilir listesi (şart yok sayılarak ver/kaldır)
///   Dünya    : düşmanları öldür, düşman doğur, zaman hızı, FPS, hitbox, hasar formülü, kamera zoom, zemin kontrastı
///   Kayıt    : kaydı sıfırla, tüm zindanları aç, tüm parçaları ver, tüm kostümleri aç
/// </summary>
public class HileMenusu : MonoBehaviour
{
    /// <summary>Sahnedeki etkin hile menüsü örneği. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static HileMenusu Instance { get; private set; }

    private const int SekmeBolum = 0;
    private const int SekmeKarakter = 1;
    private const int SekmeLutuf = 2;
    private const int SekmeDunya = 3;
    private const int SekmeKayit = 4;
#if UNITY_EDITOR
    private const int SekmeFragman = 5;
    private const int SekmeSayisi = 6;
#else
    private const int SekmeSayisi = 5;
#endif

    private static readonly string[] SekmeAdlari =
    {
        "Bölüm",
        "Karakter",
        "Lütuf",
        "Dünya",
        "Kayıt"
#if UNITY_EDITOR
        , "Fragman"
#endif
    };

    private static readonly float[] ZamanHizlari = { 0.25f, 0.5f, 1f, 2f };
    private static readonly string[] ZamanEtiketleri = { "0,25x", "0,5x", "1x", "2x" };
    private static readonly int[] ZarYuzleri = { 4, 6, 8, 10, 12, 20 };

    private static readonly Color AktifDolgu = new Color(0.24f, 0.21f, 0.14f, 0.98f);
    private static readonly Color PasifDolgu = new Color(0.11f, 0.11f, 0.14f, 0.90f);
    private static readonly Color KutuDolgu = new Color(0.11f, 0.12f, 0.16f, 0.96f);
    private static readonly Color FpsArkaPlan = new Color(0.055f, 0.059f, 0.078f, 0.84f);
    private static readonly Color HitboxOyuncuRenk = new Color(0.30f, 0.95f, 0.45f, 0.95f);
    private static readonly Color HitboxDusmanRenk = new Color(0.96f, 0.28f, 0.25f, 0.95f);
    private static readonly Color HitboxTetikRenk = new Color(0.95f, 0.82f, 0.25f, 0.90f);
    private static readonly Color HitboxOrtamRenk = new Color(0.45f, 0.72f, 0.95f, 0.48f);

    [Header("Sahne Referansları")]
    [SerializeField, Tooltip("Zindan ve oda akışı yöneticisi (boşsa sahnede bulunur).")]
    private DungeonManager dungeon;
    [SerializeField, Tooltip("Oyuncu hareket ve nişan bileşeni.")]
    private PlayerController player;
    [SerializeField, Tooltip("Oyuncu canı bileşeni.")]
    private PlayerHealth playerHealth;
    [SerializeField, Tooltip("Oyuncu zar havuzu.")]
    private DiceManager diceManager;
    [SerializeField, Tooltip("Koşu içi Lütuf durumu.")]
    private RunState runState;
    [SerializeField, Tooltip("Kalıcı ilerleme yöneticisi.")]
    private PlayerProgress progress;
    [SerializeField, Tooltip("Kalıcı eşya donanımı.")]
    private PlayerLoadout loadout;
    [SerializeField, Tooltip("Hasar hesaplama bileşeni.")]
    private CombatModifiers combatModifiers;
    [SerializeField, Tooltip("İzometrik takip kamerası.")]
    private IsometricCamera isoCamera;

    [Header("Düşman Doğurma")]
    [SerializeField, Tooltip("Dünya sekmesinden doğurulabilecek düşman prefabları.")]
    private GameObject[] enemyPrefabs;

    [Header("Görünüm ve Ayarlar")]
    [SerializeField, Tooltip("Hile menüsü Canvas sıralama önceliği.")]
    private int canvasSortOrder = 600;
    [SerializeField, Tooltip("Açılış ve kapanış solma süresi (saniye).")]
    private float fadeSuresi = 0.14f;
    [SerializeField, Range(0.35f, 0.95f), Tooltip("Zemin kontrastını düşür seçeneğinin renk parlaklık çarpanı.")]
    private float zeminParlaklikCarpani = 0.68f;
    [SerializeField, Range(0.45f, 0.95f), Tooltip("Toon shader kullanan zeminlerde _Parlaklik çarpanı.")]
    private float zeminToonParlaklikCarpani = 0.78f;

    // --- Yardımcı görünümler ---------------------------------------------

    private sealed class DugmeVurgu : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private Image cerceve;
        private Color temelCerceve;
        private Color odakCerceve;
        private bool secili;
        private bool uzerinde;
        private Action onSelected;

        public void Bagla(Image hedefCerceve, Color normalRenk, Color vurguRenk, Action secilince = null)
        {
            cerceve = hedefCerceve;
            temelCerceve = normalRenk;
            odakCerceve = vurguRenk;
            onSelected = secilince;
            Yenile();
        }

        public void TemelRengiGuncelle(Color yeniNormal)
        {
            temelCerceve = yeniNormal;
            Yenile();
        }

        public void OnSelect(BaseEventData eventData)
        {
            secili = true;
            Yenile();
            onSelected?.Invoke();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            secili = false;
            Yenile();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            uzerinde = true;
            Yenile();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            uzerinde = false;
            Yenile();
        }

        private void OnDisable()
        {
            secili = false;
            uzerinde = false;
            Yenile();
        }

        private void Yenile()
        {
            if (cerceve == null) return;
            cerceve.color = (secili || uzerinde) ? odakCerceve : temelCerceve;
        }
    }

    private sealed class LutufSatirGorunumu
    {
        public LutufData Veri;
        public Button Dugme;
        public Image Cerceve;
        public DugmeVurgu Vurgu;
        public TextMeshProUGUI DurumYazisi;
        public TextMeshProUGUI AdYazisi;
        public RectTransform Rect;
    }

    private sealed class DusmanGirdisi
    {
        public string Ad;
        public GameObject Prefab;
    }

    private sealed class ZeminKaydi
    {
        public Renderer Renderer;
        public Material Orijinal;
        public Material Karartilmis;
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int ParlaklikId = Shader.PropertyToID("_Parlaklik");

    // --- Önbelleğe alınmış bileşenler ve durumlar ------------------------

    private Camera anaKamera;
    private Canvas canvas;
    private GameObject menuKok;
    private CanvasGroup menuGrubu;

    private GameObject fpsKok;
    private TextMeshProUGUI fpsYazisi;

    private readonly Button[] sekmeDugmeleri = new Button[SekmeSayisi];
    private readonly Image[] sekmeCerceveleri = new Image[SekmeSayisi];
    private readonly TextMeshProUGUI[] sekmeYazilari = new TextMeshProUGUI[SekmeSayisi];
    private readonly DugmeVurgu[] sekmeVurgulari = new DugmeVurgu[SekmeSayisi];
    private readonly GameObject[] sekmePanelleri = new GameObject[SekmeSayisi];
    private readonly Selectable[] sekmeIlkSecimleri = new Selectable[SekmeSayisi];

    // Bölüm sekmesi
    private readonly List<RealmData> diyarListesi = new List<RealmData>(4);
    private readonly List<DungeonData> zindanListesi = new List<DungeonData>(12);
    private readonly List<DungeonRoom> odaListesi = new List<DungeonRoom>(32);
    private int seciliDiyarIndeks;
    private int seciliZindanIndeks;
    private int seciliOdaIndeks;
    private TextMeshProUGUI diyarDegerYazisi;
    private TextMeshProUGUI zindanDegerYazisi;
    private TextMeshProUGUI odaDegerYazisi;
    private TextMeshProUGUI bolumDurumYazisi;

    // Karakter sekmesi
    private Button olumsuzlukDugmesi;
    private TextMeshProUGUI olumsuzlukYazisi;
    private DugmeVurgu olumsuzlukVurgu;
    private Button tekVurusDugmesi;
    private TextMeshProUGUI tekVurusYazisi;
    private DugmeVurgu tekVurusVurgu;
    private readonly TextMeshProUGUI[] statDegerYazilari = new TextMeshProUGUI[4];
    private readonly Button[] zarSayiDugmeleri = new Button[5];
    private readonly DugmeVurgu[] zarSayiVurgulari = new DugmeVurgu[5];
    private readonly Button[] zarYuzDugmeleri = new Button[6];
    private readonly DugmeVurgu[] zarYuzVurgulari = new DugmeVurgu[6];
    private TextMeshProUGUI kirintiDegerYazisi;

    // Lütuf sekmesi
    private TextMeshProUGUI lutufBaslikYazisi;
    private ScrollRect lutufScroll;
    private RectTransform lutufIcerik;
    private readonly List<LutufSatirGorunumu> lutufSatirlari = new List<LutufSatirGorunumu>(24);

    // Dünya sekmesi
    private readonly List<DusmanGirdisi> dusmanListesi = new List<DusmanGirdisi>(12);
    private int seciliDusmanIndeks;
    private TextMeshProUGUI dusmanDegerYazisi;
    private readonly Button[] zamanDugmeleri = new Button[4];
    private readonly DugmeVurgu[] zamanVurgulari = new DugmeVurgu[4];
    private Button fpsDugmesi;
    private TextMeshProUGUI fpsDugmeYazisi;
    private DugmeVurgu fpsVurgu;
    private Button hitboxDugmesi;
    private TextMeshProUGUI hitboxDugmeYazisi;
    private DugmeVurgu hitboxVurgu;
    private Button formuluGosterDugmesi;
    private TextMeshProUGUI formuluGosterYazisi;
    private DugmeVurgu formuluGosterVurgu;
    private Button zeminKontrastDugmesi;
    private TextMeshProUGUI zeminKontrastYazisi;
    private DugmeVurgu zeminKontrastVurgu;
    private Slider zoomKaydirici;
    private TextMeshProUGUI zoomDegerYazisi;
    private float varsayilanZoom = IsometricCamera.VarsayilanZoom;

    // Kayıt sekmesi
    private TextMeshProUGUI kayitDurumYazisi;

#if UNITY_EDITOR
    // Fragman sekmesi (yalnızca editörde)
    private Button fragmanHudDugmesi;
    private TextMeshProUGUI fragmanHudYazisi;
    private DugmeVurgu fragmanHudVurgu;
    private Button fragmanTumUiDugmesi;
    private TextMeshProUGUI fragmanTumUiYazisi;
    private DugmeVurgu fragmanTumUiVurgu;
    private Button fragmanBotDugmesi;
    private TextMeshProUGUI fragmanBotYazisi;
    private DugmeVurgu fragmanBotVurgu;
    private Button fragmanZamanYarimDugme;
    private DugmeVurgu fragmanZamanYarimVurgu;
    private Button fragmanZamanBirDugme;
    private DugmeVurgu fragmanZamanBirVurgu;
    private Button fragmanKayitDugmesi;
    private TextMeshProUGUI fragmanKayitYazisi;
    private DugmeVurgu fragmanKayitVurgu;
    private readonly Button[] fragmanKameraDugmeleri = new Button[5];
    private readonly DugmeVurgu[] fragmanKameraVurgulari = new DugmeVurgu[5];
    private Button fragmanKameraBirakDugmesi;
    private DugmeVurgu fragmanKameraBirakVurgu;
    private TextMeshProUGUI fragmanDurumYazisi;
#endif

    // Çalışma durumu
    private bool acik;
    private int aktifSekme;
    private float oncekiTimeScale = 1f;
    private bool fpsGoster;
    private float fpsSayac;
    private int fpsKareSayisi;
    private int sonYazilanFps = -1;

    private bool hitboxGoster;
    private readonly List<Collider> hitboxColliderlar = new List<Collider>(128);
    private readonly List<Color> hitboxRenkler = new List<Color>(128);
    private DungeonRoom hitboxSonOda;
    private int hitboxSonDusmanSayisi = -1;
    private Texture2D beyazPiksel;

    private bool zeminKontrastiDusuk;
    private bool zeminTarandi;
    private readonly List<ZeminKaydi> zeminKayitlari = new List<ZeminKaydi>(64);
    private readonly Dictionary<Material, Material> zeminKarartmaHaritasi = new Dictionary<Material, Material>(8);
    private readonly List<EnemyHealth> oldurmeTamponu = new List<EnemyHealth>(32);

    /// <summary>Hile menüsü şu anda açık mı?</summary>
    public bool Acik => acik;

    // =====================================================================
    // Yaşam Döngüsü
    // =====================================================================

    private void Awake()
    {
        Instance = this;
        ReferanslariCoz();
        ArayuzuKur();
    }

    private void Start()
    {
        // Diğer yöneticilerin Awake'leri bizden sonra çalışmış olabilir.
        ReferanslariCoz();
        // Sıfırla düğmesi her zaman kod varsayılanına (oran 1) döner; kaydırıcı ayarlardaki değerle başlar.
        varsayilanZoom = IsometricCamera.VarsayilanZoom;
        DiyarListesiniHazirla();
        DusmanListesiniHazirla();
        LutufListesiniKur();
        if (zoomKaydirici != null && isoCamera != null)
        {
            zoomKaydirici.SetValueWithoutNotify(isoCamera.Zoom);
            ZoomYazisiniGuncelle(isoCamera.Zoom);
        }
        AktifSekmeyiYenile();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        // Sahne değişirken ya da çıkışta hata ayıklama etkilerini temizle.
        ZeminKontrastiniTemizle();
        PlayerHealth.DebugInvulnerable = false;
        EnemyHealth.DebugOneHitKill = false;
        CombatModifiers.DebugShowBreakdown = false;
        GamePause.DebugSetTimeScale(1f);
#if UNITY_EDITOR
        FragmanKontrol.HepsiniSifirla();
#endif

        if (acik)
        {
            acik = false;
            GamePause.Set(false);
        }

        if (beyazPiksel != null)
        {
            Destroy(beyazPiksel);
            beyazPiksel = null;
        }

        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        GirdileriIsle();
        SolmayiGuncelle(dt);
        FpsGuncelle(dt);

        if (hitboxGoster)
        {
            HitboxOnbelleginiKontrolEt();
        }
    }

    // =====================================================================
    // Genel Statik Kısayol API (DebugKeys F5-F9 ve Menü ortak kullanır)
    // =====================================================================

    /// <summary>F5 kısayolu ve Bölüm sekmesi: doğrudan boss odasına ışınlar.</summary>
    public static void JumpToBoss()
    {
        DungeonManager hedefZindan = Instance != null && Instance.dungeon != null
            ? Instance.dungeon
            : FindFirstObjectByType<DungeonManager>();

        if (hedefZindan == null)
        {
            MesajGoster("[F5] Zindan yöneticisi yok.");
            return;
        }

        if (Instance != null && Instance.acik) Instance.Kapat();

        int diyarSlot = Instance != null ? Instance.seciliDiyarIndeks : 0;
        hedefZindan.DebugJumpToBoss(diyarSlot);
        MesajGoster("[F5] Boss odası");
    }

    /// <summary>F6 kısayolu ve Karakter sekmesi: belirtilen miktarda Kader Kırıntısı ekler.</summary>
    public static void AddShards(int amount)
    {
        if (amount <= 0) return;

        PlayerProgress ilerleme = Instance != null && Instance.progress != null
            ? Instance.progress
            : PlayerProgress.Instance;
        if (ilerleme == null) return;

        ilerleme.AddShards(amount);
        MesajGoster("+" + amount + " Kader Kırıntısı");

        if (Instance != null && Instance.acik) Instance.AktifSekmeyiYenile();
    }

    /// <summary>F7 kısayolu: havuz üst sınırda değilse elde yeni bir zar ekler.</summary>
    public static void GiveExtraDie()
    {
        DiceManager havuz = Instance != null && Instance.diceManager != null
            ? Instance.diceManager
            : DiceManager.Instance;
        if (havuz == null) return;

        if (!havuz.CanAddDice)
        {
            MesajGoster("[F7] Zar üst sınırda.");
            return;
        }

        havuz.AddDie();
        MesajGoster("[F7] Ek Zar — toplam " + havuz.TotalDice);

        if (Instance != null && Instance.acik) Instance.AktifSekmeyiYenile();
    }

    /// <summary>F8 kısayolu: stat şartını yok sayarak sıradaki alınabilir Lütfu verir.</summary>
    public static void GiveNextBuff()
    {
        RunState kosu = Instance != null && Instance.runState != null
            ? Instance.runState
            : RunState.Instance;
        if (kosu == null) return;

        LutufDatabase db = LutufDatabase.Current;
        if (db != null && db.All != null && db.All.Count > 0)
        {
            IReadOnlyList<LutufData> hepsi = db.All;
            for (int i = 0; i < hepsi.Count; i++)
            {
                LutufData lutuf = hepsi[i];
                if (lutuf == null) continue;
                if (!kosu.AddLutuf(lutuf, true)) continue;

                MesajGoster("[F8] " + lutuf.DisplayName + " — " + lutuf.EffectText);
                if (Instance != null && Instance.acik) Instance.AktifSekmeyiYenile();
                return;
            }
        }
        else
        {
            for (int i = 0; i < BuffCatalog.All.Length; i++)
            {
                BuffDefinition def = BuffCatalog.All[i];
                if (!kosu.AddBuff(def.Id, true)) continue;

                MesajGoster("[F8] " + def.Name + " — " + def.Effect);
                if (Instance != null && Instance.acik) Instance.AktifSekmeyiYenile();
                return;
            }
        }

        MesajGoster("[F8] Verilecek Lütuf kalmadı.");
    }

    /// <summary>F9 kısayolu ve Kayıt sekmesi: tüm kalıcı kaydı, eşyaları ve koşu Lütuflarını sıfırlar.</summary>
    public static void ResetSave()
    {
        PlayerProgress ilerleme = Instance != null && Instance.progress != null
            ? Instance.progress
            : PlayerProgress.Instance;
        if (ilerleme != null) ilerleme.ResetAll();

        PlayerLoadout donanim = Instance != null && Instance.loadout != null
            ? Instance.loadout
            : PlayerLoadout.Instance;
        if (donanim != null) donanim.ClearAll();

        RunState kosu = Instance != null && Instance.runState != null
            ? Instance.runState
            : RunState.Instance;
        if (kosu != null) kosu.ClearRun();

        DiceManager havuz = Instance != null && Instance.diceManager != null
            ? Instance.diceManager
            : DiceManager.Instance;
        if (havuz != null)
        {
            havuz.DebugSetDiceCount(0);
            havuz.ResetAll();
        }

        MesajGoster("[F9] Kayıt sıfırlandı (statlar ve eşyalar)");

        if (Instance != null && Instance.acik) Instance.AktifSekmeyiYenile();
    }

    // =====================================================================
    // Girdi, Açma ve Kapama
    // =====================================================================

    private void GirdileriIsle()
    {
        Keyboard kb = Keyboard.current;
        Gamepad gp = Gamepad.current;

        bool f1Basildi = kb != null && kb.f1Key.wasPressedThisFrame;

        if (!acik)
        {
            if (!f1Basildi) return;
            if (!OyunAyarlari.HileMenusuAcik) return;
            if (GamePause.Paused || GamePause.ChangedThisFrame) return;
            if (DeathScreen.Instance != null && DeathScreen.Instance.IsPlaying) return;

            Ac();
            return;
        }

        // Açılma karesinde aynı tuşun hemen kapatmasını önle.
        if (GamePause.ChangedThisFrame) return;

        bool escBasildi = kb != null && kb.escapeKey.wasPressedThisFrame;
        bool bBasildi = gp != null && gp.buttonEast.wasPressedThisFrame;

        if (f1Basildi || escBasildi || bBasildi)
        {
            Kapat();
            return;
        }

        // Q/E veya oyun kolu LB/RB ile sekme değiştirme.
        bool oncekiSekme = (kb != null && kb.qKey.wasPressedThisFrame) || (gp != null && gp.leftShoulder.wasPressedThisFrame);
        bool sonrakiSekme = (kb != null && kb.eKey.wasPressedThisFrame) || (gp != null && gp.rightShoulder.wasPressedThisFrame);

        if (oncekiSekme)
        {
            SekmeSec((aktifSekme + SekmeSayisi - 1) % SekmeSayisi);
            return;
        }

        if (sonrakiSekme)
        {
            SekmeSec((aktifSekme + 1) % SekmeSayisi);
            return;
        }

        SecimiCanliTut(kb, gp);
    }

    private void SecimiCanliTut(Keyboard kb, Gamepad gp)
    {
        EventSystem es = EventSystem.current;
        if (es == null) return;

        GameObject secili = es.currentSelectedGameObject;
        if (secili != null && secili.activeInHierarchy) return;

        bool yonGirdisi = false;
        if (kb != null)
        {
            yonGirdisi = kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ||
                         kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame ||
                         kb.wKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ||
                         kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;
        }

        if (!yonGirdisi && gp != null)
        {
            yonGirdisi = gp.dpad.up.wasPressedThisFrame || gp.dpad.down.wasPressedThisFrame ||
                         gp.dpad.left.wasPressedThisFrame || gp.dpad.right.wasPressedThisFrame ||
                         gp.leftStick.ReadValue().sqrMagnitude > 0.25f;
        }

        if (yonGirdisi)
        {
            SekmeIlkOgesiniSec();
        }
    }

    private void Ac()
    {
        if (acik) return;

        // Kısa kritik hit-stop (0.04) sırasında F1 açılırsa oyun kalıcı yavaşlamasın diye alt eşik uygulanır.
        oncekiTimeScale = !GamePause.Paused && Time.timeScale >= 0.2f
            ? Time.timeScale
            : GamePause.UnpausedTimeScale;

        acik = true;
        GamePause.Set(true);

        if (diyarListesi.Count == 0) DiyarListesiniHazirla();
        if (dusmanListesi.Count == 0) DusmanListesiniHazirla();
        if (lutufSatirlari.Count == 0) LutufListesiniKur();

        menuKok.SetActive(true);
        menuGrubu.interactable = true;
        menuGrubu.blocksRaycasts = true;

        AktifSekmeyiYenile();
        SekmeIlkOgesiniSec();
        AudioManager.Cal(SesId.PanelAcilis);
    }

    private void Kapat()
    {
        if (!acik) return;

        acik = false;
        menuGrubu.interactable = false;
        menuGrubu.blocksRaycasts = false;

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        GamePause.Set(false);
        Time.timeScale = oncekiTimeScale;
        AudioManager.Cal(SesId.PanelKapanis);
    }

    private void SolmayiGuncelle(float dt)
    {
        if (menuGrubu == null || menuKok == null) return;

        float hedef = acik ? 1f : 0f;
        if (Mathf.Approximately(menuGrubu.alpha, hedef))
        {
            if (!acik && menuKok.activeSelf) menuKok.SetActive(false);
            return;
        }

        float hiz = fadeSuresi > 0.001f ? (1f / fadeSuresi) : 100f;
        menuGrubu.alpha = Mathf.MoveTowards(menuGrubu.alpha, hedef, dt * hiz);

        if (!acik && menuGrubu.alpha <= 0.001f)
        {
            menuGrubu.alpha = 0f;
            menuKok.SetActive(false);
        }
    }

    // =====================================================================
    // Referans Önbellekleme (Awake / Start)
    // =====================================================================

    private void ReferanslariCoz()
    {
        if (dungeon == null) dungeon = FindFirstObjectByType<DungeonManager>();
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (playerHealth == null)
        {
            if (player != null) playerHealth = player.GetComponent<PlayerHealth>();
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        }

        if (diceManager == null) diceManager = DiceManager.Instance != null ? DiceManager.Instance : FindFirstObjectByType<DiceManager>();
        if (runState == null) runState = RunState.Instance != null ? RunState.Instance : FindFirstObjectByType<RunState>();
        if (progress == null) progress = PlayerProgress.Instance != null ? PlayerProgress.Instance : FindFirstObjectByType<PlayerProgress>();
        if (loadout == null) loadout = PlayerLoadout.Instance != null ? PlayerLoadout.Instance : FindFirstObjectByType<PlayerLoadout>();
        if (combatModifiers == null) combatModifiers = CombatModifiers.Instance != null ? CombatModifiers.Instance : FindFirstObjectByType<CombatModifiers>();
        if (isoCamera == null) isoCamera = FindFirstObjectByType<IsometricCamera>();
        if (anaKamera == null) anaKamera = isoCamera != null ? isoCamera.Cam : Camera.main;
    }

    // =====================================================================
    // Arayüz Kurulumu (Tamamı UiKit ile, yazı boyutları >= 22px)
    // =====================================================================

    private void ArayuzuKur()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("HileMenusuCanvas", canvasSortOrder);
        Transform root = canvas.transform;

        FpsKatmaniniKur(root);

        // Tam ekran koyu perde + CanvasGroup solma kökü
        Image perde = UiKit.Panel(root, "HilePerde", new Color(0.02f, 0.02f, 0.03f, 0.78f));
        perde.raycastTarget = true;
        menuKok = perde.gameObject;
        menuGrubu = UiKit.Fader(menuKok);
        menuGrubu.alpha = 0f;
        menuGrubu.interactable = false;
        menuGrubu.blocksRaycasts = false;

        // Orta ana pencere (1180 x 820, 1920x1080 referansı)
        Image cerceve = UiKit.Panel(perde.transform, "PencereCerceve", UiKit.PanelBorder);
        cerceve.raycastTarget = false;
        UiKit.Anchor(cerceve.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-590f, -410f), new Vector2(590f, 410f));

        Image icerikPanel = UiKit.Panel(cerceve.transform, "PencereIc", UiKit.PanelBg);
        UiKit.Anchor(icerikPanel.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(2f, 2f), new Vector2(-2f, -2f));

        // Başlık satırı
        TextMeshProUGUI baslik = UiKit.Label(icerikPanel.transform, "Baslik", "HİLE MENÜSÜ", 32f, UiKit.Gold, TextAlignmentOptions.MidlineLeft);
        baslik.fontStyle = FontStyles.Bold;
        baslik.characterSpacing = 5f;
        UiKit.Anchor(baslik.rectTransform, new Vector2(0f, 1f), new Vector2(0.6f, 1f),
            new Vector2(28f, -66f), new Vector2(0f, -14f));

        TextMeshProUGUI kapatIpucu = UiKit.Label(icerikPanel.transform, "KapatIpucu", "F1 / Esc / B: Kapat", 22f, UiKit.TextDim, TextAlignmentOptions.MidlineRight);
        UiKit.Anchor(kapatIpucu.rectTransform, new Vector2(0.5f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -66f), new Vector2(-28f, -14f));

        // Sekme çubuğu
        RectTransform sekmeCubugu = UiKit.Rect(icerikPanel.transform, "SekmeCubugu");
        UiKit.Anchor(sekmeCubugu, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(24f, -130f), new Vector2(-24f, -72f));

        float sekmeGenislik = (1132f - (SekmeSayisi - 1) * 10f) / SekmeSayisi;
        for (int i = 0; i < SekmeSayisi; i++)
        {
            int indeks = i;
            float sol = i * (sekmeGenislik + 10f);
            Button d = CerceveliDugme(sekmeCubugu, "Sekme_" + SekmeAdlari[i], SekmeAdlari[i], 24f,
                () => SekmeSec(indeks), out Image c, out DugmeVurgu v, out TextMeshProUGUI y);
            y.fontStyle = FontStyles.Bold;
            UiKit.Anchor((RectTransform)c.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(sol, 0f), new Vector2(sol + sekmeGenislik, 0f));

            sekmeDugmeleri[i] = d;
            sekmeCerceveleri[i] = c;
            sekmeVurgulari[i] = v;
            sekmeYazilari[i] = y;
        }

        // Üst ayırıcı çizgi
        Image ustCizgi = UiKit.Panel(icerikPanel.transform, "UstAyirici", UiKit.PanelBorder);
        ustCizgi.raycastTarget = false;
        UiKit.Anchor(ustCizgi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(24f, -142f), new Vector2(-24f, -140f));

        // İçerik alanı (1132 x 610)
        RectTransform icerikAlani = UiKit.Rect(icerikPanel.transform, "IcerikAlani");
        UiKit.Anchor(icerikAlani, Vector2.zero, Vector2.one,
            new Vector2(24f, 58f), new Vector2(-24f, -152f));

        BolumSekmesiniKur(icerikAlani);
        KarakterSekmesiniKur(icerikAlani);
        LutufSekmesiniKur(icerikAlani);
        DunyaSekmesiniKur(icerikAlani);
        KayitSekmesiniKur(icerikAlani);
#if UNITY_EDITOR
        FragmanSekmesiniKur(icerikAlani);
#endif

        // Alt ayırıcı ve kısayol ipucu çubuğu
        Image altCizgi = UiKit.Panel(icerikPanel.transform, "AltAyirici", UiKit.PanelBorder);
        altCizgi.raycastTarget = false;
        UiKit.Anchor(altCizgi.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(24f, 52f), new Vector2(-24f, 54f));

        TextMeshProUGUI altIpucu = UiKit.Label(icerikPanel.transform, "AltIpucu",
            "Q/E veya LB/RB: Sekme  ·  Ok/WASD: Gez  ·  Enter/A: Seç  ·  F1/Esc/B: Kapat",
            22f, UiKit.TextDim, TextAlignmentOptions.Center);
        altIpucu.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(altIpucu.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(20f, 8f), new Vector2(-20f, 48f));

        SekmeGoster(SekmeBolum);
        menuKok.SetActive(false);
    }

    private void FpsKatmaniniKur(Transform root)
    {
        Image cerceve = UiKit.Panel(root, "FpsPanel", UiKit.PanelBorder);
        cerceve.raycastTarget = false;
        UiKit.Anchor(cerceve.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-130f, -64f), new Vector2(130f, -16f));

        Image ic = UiKit.Panel(cerceve.transform, "Fill", FpsArkaPlan);
        ic.raycastTarget = false;
        UiKit.Anchor(ic.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        fpsYazisi = UiKit.Label(ic.transform, "FpsYazi", "FPS: --", 24f, UiKit.Gold, TextAlignmentOptions.Center);
        fpsYazisi.fontStyle = FontStyles.Bold;
        fpsYazisi.textWrappingMode = TextWrappingModes.NoWrap;

        fpsKok = cerceve.gameObject;
        fpsKok.SetActive(false);
    }

    // =====================================================================
    // Sekme 1: Bölüm
    // =====================================================================

    private void BolumSekmesiniKur(Transform parent)
    {
        RectTransform panel = UiKit.Rect(parent, "SekmeBolum");
        sekmePanelleri[SekmeBolum] = panel.gameObject;

        Button ilkDugme = SeciciSatiriKur(panel, "Diyar", "Diyar", -10f,
            () => DiyarDegistir(-1), () => DiyarDegistir(1), out diyarDegerYazisi);

        SeciciSatiriKur(panel, "Zindan", "Zindan", -84f,
            () => ZindanDegistir(-1), () => ZindanDegistir(1), out zindanDegerYazisi);

        SeciciSatiriKur(panel, "Oda", "Oda", -158f,
            () => OdaDegistir(-1), () => OdaDegistir(1), out odaDegerYazisi);

        // Işınlan düğmesi
        Button isinlan = CerceveliDugme(panel, "IsinlanDugme", "SEÇİLİ ODAYA IŞINLAN", 25f,
            SeciliOdayaIsinlan, out Image isinlanCerceve, out DugmeVurgu isinlanVurgu, out TextMeshProUGUI isinlanYazi);
        isinlanYazi.fontStyle = FontStyles.Bold;
        isinlanYazi.color = UiKit.Gold;
        isinlanVurgu.TemelRengiGuncelle(UiKit.Gold);
        UiKit.Anchor((RectTransform)isinlanCerceve.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-280f, -306f), new Vector2(280f, -240f));

        AyiriciEkle(panel, -328f);

        TextMeshProUGUI hizliBaslik = UiKit.Label(panel, "HizliBaslik", "Hızlı Geçişler", 24f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        hizliBaslik.fontStyle = FontStyles.Bold;
        UiKit.Anchor(hizliBaslik.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -378f), new Vector2(0f, -342f));

        float dugmeEn = (1132f - 32f) / 3f;
        Button bossDugme = CerceveliDugme(panel, "BossaGit", "Boss'a Git (F5)", 23f,
            JumpToBoss, out Image bossCerceve, out _, out _);
        UiKit.Anchor((RectTransform)bossCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -456f), new Vector2(dugmeEn, -390f));

        Button siginakDugme = CerceveliDugme(panel, "SiginagaDon", "Sığınak'a Dön", 23f,
            SiginagaDon, out Image siginakCerceve, out _, out _);
        UiKit.Anchor((RectTransform)siginakCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(dugmeEn + 16f, -456f), new Vector2(dugmeEn * 2f + 16f, -390f));

        Button yenidenDugme = CerceveliDugme(panel, "OdayiYenidenBaslat", "Odayı Yeniden Başlat", 23f,
            OdayiYenidenBaslat, out Image yenidenCerceve, out _, out _);
        UiKit.Anchor((RectTransform)yenidenCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2((dugmeEn + 16f) * 2f, -456f), new Vector2(1132f, -390f));

        bolumDurumYazisi = UiKit.Label(panel, "BolumDurum", string.Empty, 22f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        UiKit.Anchor(bolumDurumYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -530f), new Vector2(0f, -482f));

        sekmeIlkSecimleri[SekmeBolum] = ilkDugme;
    }

    private Button SeciciSatiriKur(
        Transform parent,
        string anahtar,
        string baslik,
        float ustY,
        Action onceki,
        Action sonraki,
        out TextMeshProUGUI degerYazisi)
    {
        float altY = ustY - 60f;

        TextMeshProUGUI etiket = UiKit.Label(parent, anahtar + "Etiket", baslik, 24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        etiket.fontStyle = FontStyles.Bold;
        UiKit.Anchor(etiket.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, altY), new Vector2(220f, ustY));

        Button sol = CerceveliDugme(parent, anahtar + "Onceki", "<", 28f, onceki, out Image solCerceve, out _, out _);
        UiKit.Anchor((RectTransform)solCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(230f, altY), new Vector2(304f, ustY));

        Image kutuCerceve = UiKit.Panel(parent, anahtar + "Kutu", UiKit.PanelBorder);
        kutuCerceve.raycastTarget = false;
        UiKit.Anchor(kutuCerceve.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(316f, altY), new Vector2(1046f, ustY));

        Image kutuIc = UiKit.Panel(kutuCerceve.transform, "Fill", KutuDolgu);
        kutuIc.raycastTarget = false;
        UiKit.Anchor(kutuIc.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        degerYazisi = UiKit.Label(kutuIc.transform, "Deger", "-", 23f, UiKit.Text, TextAlignmentOptions.Center);
        degerYazisi.textWrappingMode = TextWrappingModes.NoWrap;
        degerYazisi.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(degerYazisi.rectTransform, Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f));

        CerceveliDugme(parent, anahtar + "Sonraki", ">", 28f, sonraki, out Image sagCerceve, out _, out _);
        UiKit.Anchor((RectTransform)sagCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(1058f, altY), new Vector2(1132f, ustY));

        return sol;
    }

    // =====================================================================
    // Sekme 2: Karakter
    // =====================================================================

    private void KarakterSekmesiniKur(Transform parent)
    {
        RectTransform panel = UiKit.Rect(parent, "SekmeKarakter");
        sekmePanelleri[SekmeKarakter] = panel.gameObject;

        // Ölümsüzlük & Tek vuruşta öldürme
        olumsuzlukDugmesi = CerceveliDugme(panel, "Olumsuzluk", string.Empty, 23f,
            OlumsuzlukDegistir, out Image olumCerceve, out olumsuzlukVurgu, out olumsuzlukYazisi);
        UiKit.Anchor((RectTransform)olumCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -68f), new Vector2(554f, -8f));

        tekVurusDugmesi = CerceveliDugme(panel, "TekVurus", string.Empty, 23f,
            TekVurusDegistir, out Image tekCerceve, out tekVurusVurgu, out tekVurusYazisi);
        UiKit.Anchor((RectTransform)tekCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(578f, -68f), new Vector2(1132f, -8f));

        AyiriciEkle(panel, -82f);

        TextMeshProUGUI statBaslik = UiKit.Label(panel, "StatBaslik", "Kalıcı Statlar", 23f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        statBaslik.fontStyle = FontStyles.Bold;
        UiKit.Anchor(statBaslik.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -124f), new Vector2(0f, -92f));

        // 4 stat (2x2)
        StatSatiriKur(panel, StatType.Strength, "Güç", 0f, -132f, out statDegerYazilari[0]);
        StatSatiriKur(panel, StatType.Agility, "Çeviklik", 578f, -132f, out statDegerYazilari[1]);
        StatSatiriKur(panel, StatType.Intellect, "Zekâ", 0f, -204f, out statDegerYazilari[2]);
        StatSatiriKur(panel, StatType.Endurance, "Dayanıklılık", 578f, -204f, out statDegerYazilari[3]);

        AyiriciEkle(panel, -278f);

        // Zar sayısı (1-5)
        TextMeshProUGUI zarSayiEtiket = UiKit.Label(panel, "ZarSayisiEtiket", "Zar Sayısı", 24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        zarSayiEtiket.fontStyle = FontStyles.Bold;
        UiKit.Anchor(zarSayiEtiket.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -350f), new Vector2(230f, -290f));

        float zarDugmeEn = (1132f - 240f - 4f * 12f) / 5f;
        for (int i = 0; i < 5; i++)
        {
            int adet = i + 1;
            float sol = 240f + i * (zarDugmeEn + 12f);
            zarSayiDugmeleri[i] = CerceveliDugme(panel, "ZarAdet_" + adet, adet.ToString(), 24f,
                () => ZarSayisiSec(adet), out Image c, out zarSayiVurgulari[i], out TextMeshProUGUI y);
            y.fontStyle = FontStyles.Bold;
            UiKit.Anchor((RectTransform)c.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(sol, -350f), new Vector2(sol + zarDugmeEn, -290f));
        }

        // Zar yüz tipi (d4-d20)
        TextMeshProUGUI zarYuzEtiket = UiKit.Label(panel, "ZarYuzEtiket", "Zar Yüz Tipi", 24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        zarYuzEtiket.fontStyle = FontStyles.Bold;
        UiKit.Anchor(zarYuzEtiket.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -424f), new Vector2(230f, -364f));

        float yuzDugmeEn = (1132f - 240f - 5f * 10f) / 6f;
        for (int i = 0; i < ZarYuzleri.Length; i++)
        {
            int kademe = i;
            float sol = 240f + i * (yuzDugmeEn + 10f);
            zarYuzDugmeleri[i] = CerceveliDugme(panel, "ZarYuz_" + ZarYuzleri[i], "d" + ZarYuzleri[i], 23f,
                () => ZarYuzuSec(kademe), out Image c, out zarYuzVurgulari[i], out TextMeshProUGUI y);
            y.fontStyle = FontStyles.Bold;
            UiKit.Anchor((RectTransform)c.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(sol, -424f), new Vector2(sol + yuzDugmeEn, -364f));
        }

        AyiriciEkle(panel, -442f);

        // Kader Kırıntısı +100 / +1000
        kirintiDegerYazisi = UiKit.Label(panel, "KirintiDeger", "Kırıntı: 0", 24f, UiKit.Gold, TextAlignmentOptions.MidlineLeft);
        kirintiDegerYazisi.fontStyle = FontStyles.Bold;
        UiKit.Anchor(kirintiDegerYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -522f), new Vector2(390f, -458f));

        CerceveliDugme(panel, "Kirinti100", "+100 Kırıntı (F6)", 23f,
            () => AddShards(100), out Image k100Cerceve, out _, out _);
        UiKit.Anchor((RectTransform)k100Cerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(406f, -522f), new Vector2(760f, -458f));

        CerceveliDugme(panel, "Kirinti1000", "+1000 Kırıntı", 23f,
            () => AddShards(1000), out Image k1000Cerceve, out _, out _);
        UiKit.Anchor((RectTransform)k1000Cerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(776f, -522f), new Vector2(1132f, -458f));

        sekmeIlkSecimleri[SekmeKarakter] = olumsuzlukDugmesi;
    }

    private void StatSatiriKur(Transform parent, StatType stat, string ad, float solX, float ustY, out TextMeshProUGUI degerYazisi)
    {
        float altY = ustY - 58f;

        TextMeshProUGUI etiket = UiKit.Label(parent, "Stat_" + stat, ad, 23f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        UiKit.Anchor(etiket.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(solX, altY), new Vector2(solX + 220f, ustY));

        CerceveliDugme(parent, "StatAzalt_" + stat, "-", 28f,
            () => StatDegistir(stat, -1), out Image eksiCerceve, out _, out _);
        UiKit.Anchor((RectTransform)eksiCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(solX + 230f, altY), new Vector2(solX + 306f, ustY));

        Image kutu = UiKit.Panel(parent, "StatDegerKutu_" + stat, KutuDolgu);
        kutu.raycastTarget = false;
        UiKit.Anchor(kutu.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(solX + 318f, altY), new Vector2(solX + 466f, ustY));

        degerYazisi = UiKit.Label(kutu.transform, "Deger", "1", 24f, UiKit.Text, TextAlignmentOptions.Center);
        degerYazisi.fontStyle = FontStyles.Bold;

        CerceveliDugme(parent, "StatArttir_" + stat, "+", 28f,
            () => StatDegistir(stat, 1), out Image artiCerceve, out _, out _);
        UiKit.Anchor((RectTransform)artiCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(solX + 478f, altY), new Vector2(solX + 554f, ustY));
    }

    // =====================================================================
    // Sekme 3: Lütuf (20 Lütuf kaydırılabilir liste)
    // =====================================================================

    private void LutufSekmesiniKur(Transform parent)
    {
        RectTransform panel = UiKit.Rect(parent, "SekmeLutuf");
        sekmePanelleri[SekmeLutuf] = panel.gameObject;

        lutufBaslikYazisi = UiKit.Label(panel, "LutufBaslik",
            "Aktif Lütuflar: 0 / 8  (tıkla: ver veya kaldır, stat şartı yok sayılır)",
            22f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        UiKit.Anchor(lutufBaslikYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -42f), new Vector2(0f, -4f));

        // Kaydırılabilir alan çerçevesi
        Image listeCerceve = UiKit.Panel(panel, "LutufListeCerceve", UiKit.PanelBorder);
        listeCerceve.raycastTarget = false;
        UiKit.Anchor(listeCerceve.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(0f, 6f), new Vector2(0f, -52f));

        Image listeArka = UiKit.Panel(listeCerceve.transform, "LutufListeArka", KutuDolgu);
        UiKit.Anchor(listeArka.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(2f, 2f), new Vector2(-2f, -2f));

        // Viewport (RectMask2D ile kırpma)
        RectTransform viewport = UiKit.Rect(listeArka.transform, "Viewport");
        UiKit.Anchor(viewport, Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-28f, -8f));
        viewport.gameObject.AddComponent<RectMask2D>();

        lutufIcerik = UiKit.Rect(viewport, "Icerik");
        lutufIcerik.anchorMin = new Vector2(0f, 1f);
        lutufIcerik.anchorMax = new Vector2(1f, 1f);
        lutufIcerik.pivot = new Vector2(0.5f, 1f);
        lutufIcerik.offsetMin = Vector2.zero;
        lutufIcerik.offsetMax = Vector2.zero;

        // Dikey kaydırma çubuğu
        Image kaydirmaYolu = UiKit.Panel(listeArka.transform, "KaydirmaCubugu", UiKit.Bg);
        UiKit.Anchor(kaydirmaYolu.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f),
            new Vector2(-20f, 8f), new Vector2(-6f, -8f));

        RectTransform tutamacAlani = UiKit.Rect(kaydirmaYolu.transform, "TutamacAlani");
        Image tutamac = UiKit.Panel(tutamacAlani, "Tutamac", UiKit.Gold);

        Scrollbar cubuk = kaydirmaYolu.gameObject.AddComponent<Scrollbar>();
        cubuk.direction = Scrollbar.Direction.BottomToTop;
        cubuk.handleRect = tutamac.rectTransform;
        cubuk.targetGraphic = tutamac;
        Navigation cubukNav = cubuk.navigation;
        cubukNav.mode = Navigation.Mode.None;
        cubuk.navigation = cubukNav;

        lutufScroll = listeArka.gameObject.AddComponent<ScrollRect>();
        lutufScroll.viewport = viewport;
        lutufScroll.content = lutufIcerik;
        lutufScroll.horizontal = false;
        lutufScroll.vertical = true;
        lutufScroll.movementType = ScrollRect.MovementType.Clamped;
        lutufScroll.scrollSensitivity = 48f;
        lutufScroll.verticalScrollbar = cubuk;
        lutufScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
    }

    private void LutufListesiniKur()
    {
        if (lutufIcerik == null || lutufSatirlari.Count > 0) return;

        LutufDatabase db = LutufDatabase.Current;
        if (db == null || db.All == null || db.All.Count == 0)
        {
            TextMeshProUGUI bos = UiKit.Label(lutufIcerik, "LutufYok", "Lütuf veritabanı bulunamadı.", 23f, UiKit.TextDim, TextAlignmentOptions.Center);
            UiKit.Anchor(bos.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -80f), Vector2.zero);
            lutufIcerik.sizeDelta = new Vector2(0f, 80f);
            return;
        }

        const float satirYukseklik = 68f;
        const float satirAralik = 8f;
        IReadOnlyList<LutufData> hepsi = db.All;
        int sayac = 0;

        for (int i = 0; i < hepsi.Count; i++)
        {
            LutufData lutuf = hepsi[i];
            if (lutuf == null) continue;

            int sira = sayac++;
            float ustY = -sira * (satirYukseklik + satirAralik);
            LutufData yakalanan = lutuf;

            Button dugme = CerceveliDugme(lutufIcerik, "Lutuf_" + lutuf.Id, string.Empty, 22f,
                () => LutufDegistir(yakalanan), out Image cerceve, out DugmeVurgu vurgu, out TextMeshProUGUI eskiEtiket);
            eskiEtiket.gameObject.SetActive(false);

            RectTransform satirRect = cerceve.rectTransform;
            satirRect.anchorMin = new Vector2(0f, 1f);
            satirRect.anchorMax = new Vector2(1f, 1f);
            satirRect.pivot = new Vector2(0.5f, 1f);
            satirRect.offsetMin = new Vector2(0f, ustY - satirYukseklik);
            satirRect.offsetMax = new Vector2(0f, ustY);

            // Sol renk şeridi (stat rengi)
            Image renkSerit = UiKit.Panel(dugme.transform, "StatSerit", lutuf.Color);
            renkSerit.raycastTarget = false;
            UiKit.Anchor(renkSerit.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(8f, 0f));

            TextMeshProUGUI durum = UiKit.Label(dugme.transform, "Durum", "—", 22f, UiKit.TextDim, TextAlignmentOptions.Center);
            durum.fontStyle = FontStyles.Bold;
            durum.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Anchor(durum.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(14f, 0f), new Vector2(114f, 0f));

            TextMeshProUGUI ad = UiKit.Label(dugme.transform, "Ad", lutuf.DisplayName, 23f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
            ad.fontStyle = FontStyles.Bold;
            ad.textWrappingMode = TextWrappingModes.NoWrap;
            ad.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Anchor(ad.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(124f, 0f), new Vector2(396f, 0f));

            TextMeshProUGUI etki = UiKit.Label(dugme.transform, "Etki", lutuf.EffectText, 22f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
            etki.textWrappingMode = TextWrappingModes.NoWrap;
            etki.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Anchor(etki.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(408f, 0f), new Vector2(-16f, 0f));

            RectTransform odakRect = satirRect;
            vurgu.Bagla(cerceve, UiKit.PanelBorder, UiKit.Gold, () => LutufSatirinaKaydir(odakRect));

            lutufSatirlari.Add(new LutufSatirGorunumu
            {
                Veri = lutuf,
                Dugme = dugme,
                Cerceve = cerceve,
                Vurgu = vurgu,
                DurumYazisi = durum,
                AdYazisi = ad,
                Rect = satirRect
            });
        }

        float toplamYukseklik = sayac > 0 ? sayac * satirYukseklik + (sayac - 1) * satirAralik : 0f;
        lutufIcerik.sizeDelta = new Vector2(0f, toplamYukseklik);

        if (lutufSatirlari.Count > 0)
        {
            sekmeIlkSecimleri[SekmeLutuf] = lutufSatirlari[0].Dugme;
        }
    }

    private void LutufSatirinaKaydir(RectTransform hedefSatir)
    {
        if (lutufScroll == null || lutufIcerik == null || hedefSatir == null) return;

        float icerikYukseklik = lutufIcerik.rect.height;
        float gorunumYukseklik = lutufScroll.viewport != null ? lutufScroll.viewport.rect.height : 500f;
        float kaydirilabilir = icerikYukseklik - gorunumYukseklik;
        if (kaydirilabilir <= 1f) return;

        float satirMerkezY = -hedefSatir.anchoredPosition.y + hedefSatir.rect.height * 0.5f;
        float hedefUst = Mathf.Clamp(satirMerkezY - gorunumYukseklik * 0.5f, 0f, kaydirilabilir);
        lutufScroll.verticalNormalizedPosition = 1f - (hedefUst / kaydirilabilir);
    }

    // =====================================================================
    // Sekme 4: Dünya
    // =====================================================================

    private void DunyaSekmesiniKur(Transform parent)
    {
        RectTransform panel = UiKit.Rect(parent, "SekmeDunya");
        sekmePanelleri[SekmeDunya] = panel.gameObject;

        // Satır 1: Odadaki düşmanları öldür + Düşman doğur
        Button oldurDugme = CerceveliDugme(panel, "DusmanOldur", "Odadaki Düşmanları Öldür", 23f,
            OdadakiDusmanlariOldur, out Image oldurCerceve, out DugmeVurgu oldurVurgu, out TextMeshProUGUI oldurYazi);
        oldurYazi.fontStyle = FontStyles.Bold;
        oldurVurgu.TemelRengiGuncelle(UiKit.Danger);
        UiKit.Anchor((RectTransform)oldurCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -66f), new Vector2(360f, -6f));

        CerceveliDugme(panel, "DusmanOnceki", "<", 26f, () => DusmanSecDegistir(-1), out Image dSol, out _, out _);
        UiKit.Anchor((RectTransform)dSol.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(382f, -66f), new Vector2(442f, -6f));

        Image dusmanKutu = UiKit.Panel(panel, "DusmanSecimKutu", UiKit.PanelBorder);
        dusmanKutu.raycastTarget = false;
        UiKit.Anchor(dusmanKutu.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(452f, -66f), new Vector2(822f, -6f));
        Image dusmanIc = UiKit.Panel(dusmanKutu.transform, "Fill", KutuDolgu);
        dusmanIc.raycastTarget = false;
        UiKit.Anchor(dusmanIc.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));
        dusmanDegerYazisi = UiKit.Label(dusmanIc.transform, "DusmanAd", "-", 22f, UiKit.Text, TextAlignmentOptions.Center);
        dusmanDegerYazisi.textWrappingMode = TextWrappingModes.NoWrap;
        dusmanDegerYazisi.overflowMode = TextOverflowModes.Ellipsis;

        CerceveliDugme(panel, "DusmanSonraki", ">", 26f, () => DusmanSecDegistir(1), out Image dSag, out _, out _);
        UiKit.Anchor((RectTransform)dSag.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(832f, -66f), new Vector2(892f, -6f));

        CerceveliDugme(panel, "DusmanDogur", "Düşman Doğur", 23f,
            SeciliDusmaniDogur, out Image dogurCerceve, out _, out _);
        UiKit.Anchor((RectTransform)dogurCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(904f, -66f), new Vector2(1132f, -6f));

        // Satır 2: Zaman hızı (0,25x / 0,5x / 1x / 2x)
        TextMeshProUGUI zamanEtiket = UiKit.Label(panel, "ZamanEtiket", "Zaman Hızı", 24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        zamanEtiket.fontStyle = FontStyles.Bold;
        UiKit.Anchor(zamanEtiket.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -142f), new Vector2(240f, -82f));

        float zamanEn = (1132f - 250f - 3f * 14f) / 4f;
        for (int i = 0; i < ZamanHizlari.Length; i++)
        {
            float hiz = ZamanHizlari[i];
            float sol = 250f + i * (zamanEn + 14f);
            zamanDugmeleri[i] = CerceveliDugme(panel, "Zaman_" + ZamanEtiketleri[i], ZamanEtiketleri[i], 23f,
                () => ZamanHiziSec(hiz), out Image c, out zamanVurgulari[i], out TextMeshProUGUI y);
            y.fontStyle = FontStyles.Bold;
            UiKit.Anchor((RectTransform)c.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(sol, -142f), new Vector2(sol + zamanEn, -82f));
        }

        AyiriciEkle(panel, -160f);

        // Satır 3: FPS göster + Hitbox göster
        fpsDugmesi = CerceveliDugme(panel, "FpsGoster", string.Empty, 23f,
            FpsDegistir, out Image fpsCerceve, out fpsVurgu, out fpsDugmeYazisi);
        UiKit.Anchor((RectTransform)fpsCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -234f), new Vector2(554f, -174f));

        hitboxDugmesi = CerceveliDugme(panel, "HitboxGoster", string.Empty, 23f,
            HitboxDegistir, out Image hitboxCerceve, out hitboxVurgu, out hitboxDugmeYazisi);
        UiKit.Anchor((RectTransform)hitboxCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(578f, -234f), new Vector2(1132f, -174f));

        // Satır 4: Hasar formülü dökümü + Zemin kontrastını düşür
        formuluGosterDugmesi = CerceveliDugme(panel, "HasarFormulu", string.Empty, 23f,
            HasarFormuluDegistir, out Image formulCerceve, out formuluGosterVurgu, out formuluGosterYazisi);
        UiKit.Anchor((RectTransform)formulCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -310f), new Vector2(554f, -250f));

        zeminKontrastDugmesi = CerceveliDugme(panel, "ZeminKontrast", string.Empty, 23f,
            ZeminKontrastiDegistir, out Image zeminCerceve, out zeminKontrastVurgu, out zeminKontrastYazisi);
        UiKit.Anchor((RectTransform)zeminCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(578f, -310f), new Vector2(1132f, -250f));

        AyiriciEkle(panel, -332f);

        // Satır 5: Kamera zoom kaydırıcısı
        zoomDegerYazisi = UiKit.Label(panel, "ZoomDeger", "Kamera Zoom: 5,6", 24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        zoomDegerYazisi.fontStyle = FontStyles.Bold;
        UiKit.Anchor(zoomDegerYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -412f), new Vector2(290f, -352f));

        zoomKaydirici = ZoomKaydiriciKur(panel, 304f, -352f, 650f, 60f);

        CerceveliDugme(panel, "ZoomSifirla", "Sıfırla", 23f,
            () =>
            {
                if (zoomKaydirici != null) zoomKaydirici.value = varsayilanZoom;
                ZoomUygula(varsayilanZoom);
            }, out Image sifirlaCerceve, out _, out _);
        UiKit.Anchor((RectTransform)sifirlaCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(972f, -412f), new Vector2(1132f, -352f));

        sekmeIlkSecimleri[SekmeDunya] = oldurDugme;
    }

    private Slider ZoomKaydiriciKur(Transform parent, float solX, float ustY, float genislik, float yukseklik)
    {
        Image cerceve = UiKit.Panel(parent, "ZoomKaydiriciCerceve", UiKit.PanelBorder);
        cerceve.raycastTarget = false;
        UiKit.Anchor(cerceve.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(solX, ustY - yukseklik), new Vector2(solX + genislik, ustY));

        Image arka = UiKit.Panel(cerceve.transform, "ZoomKaydirici", KutuDolgu);
        UiKit.Anchor(arka.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        // Kaydırıcı yolu
        Image yol = UiKit.Panel(arka.transform, "Yol", UiKit.Bg);
        yol.raycastTarget = false;
        UiKit.Anchor(yol.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(18f, -6f), new Vector2(-18f, 6f));

        RectTransform dolguAlani = UiKit.Rect(arka.transform, "DolguAlani");
        UiKit.Anchor(dolguAlani, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(18f, -6f), new Vector2(-18f, 6f));

        Image dolgu = UiKit.Panel(dolguAlani, "Dolgu", UiKit.Gold);
        dolgu.raycastTarget = false;

        RectTransform tutamacAlani = UiKit.Rect(arka.transform, "TutamacAlani");
        UiKit.Anchor(tutamacAlani, Vector2.zero, Vector2.one, new Vector2(18f, 6f), new Vector2(-18f, -6f));

        Image tutamac = UiKit.Panel(tutamacAlani, "Tutamac", Color.white);
        tutamac.rectTransform.sizeDelta = new Vector2(24f, 0f);

        Slider slider = arka.gameObject.AddComponent<Slider>();
        slider.fillRect = dolgu.rectTransform;
        slider.handleRect = tutamac.rectTransform;
        slider.targetGraphic = tutamac;
        slider.direction = Slider.Direction.LeftToRight;
        // Ayarlar panelindeki "Kamera yakınlığı" ile aynı aralık (varsayılanın ±%30'u) ve aynı kayıtlı değer.
        slider.minValue = IsometricCamera.VarsayilanZoom * OyunAyarlari.KameraOraniMin;
        slider.maxValue = IsometricCamera.VarsayilanZoom * OyunAyarlari.KameraOraniMax;
        slider.wholeNumbers = false;
        slider.value = OyunAyarlari.AyarliKameraZoom;
        slider.onValueChanged.AddListener(ZoomUygula);

        ColorBlock renkler = ColorBlock.defaultColorBlock;
        renkler.normalColor = UiKit.Text;
        renkler.highlightedColor = UiKit.Gold;
        renkler.selectedColor = UiKit.Gold;
        renkler.pressedColor = UiKit.Gold;
        renkler.fadeDuration = 0.06f;
        slider.colors = renkler;

        DugmeVurgu vurgu = arka.gameObject.AddComponent<DugmeVurgu>();
        vurgu.Bagla(cerceve, UiKit.PanelBorder, UiKit.Gold);

        return slider;
    }

    // =====================================================================
    // Sekme 5: Kayıt
    // =====================================================================

    private void KayitSekmesiniKur(Transform parent)
    {
        RectTransform panel = UiKit.Rect(parent, "SekmeKayit");
        sekmePanelleri[SekmeKayit] = panel.gameObject;

        float y = -26f;

        Button sifirla = CerceveliDugme(panel, "KaydiSifirla", "Kaydı Sıfırla (F9)", 24f,
            ResetSave, out Image sifirlaCerceve, out DugmeVurgu sifirlaVurgu, out TextMeshProUGUI sifirlaYazi);
        sifirlaYazi.fontStyle = FontStyles.Bold;
        sifirlaVurgu.TemelRengiGuncelle(UiKit.Danger);
        UiKit.Anchor((RectTransform)sifirlaCerceve.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-380f, y - 70f), new Vector2(380f, y));
        y -= 92f;

        CerceveliDugme(panel, "TumZindanlariAc", "Bütün Zindanları Aç", 24f,
            TumZindanlariAc, out Image zindanCerceve, out _, out TextMeshProUGUI zindanYazi);
        zindanYazi.fontStyle = FontStyles.Bold;
        UiKit.Anchor((RectTransform)zindanCerceve.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-380f, y - 70f), new Vector2(380f, y));
        y -= 92f;

        CerceveliDugme(panel, "TumParcalariVer", "Bütün Parçaları Ver", 24f,
            TumParcalariVer, out Image parcaCerceve, out _, out TextMeshProUGUI parcaYazi);
        parcaYazi.fontStyle = FontStyles.Bold;
        UiKit.Anchor((RectTransform)parcaCerceve.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-380f, y - 70f), new Vector2(380f, y));
        y -= 92f;

        CerceveliDugme(panel, "TumKostumleriAc", "Bütün Kostümleri Aç", 24f,
            TumKostumleriAc, out Image kostumCerceve, out _, out TextMeshProUGUI kostumYazi);
        kostumYazi.fontStyle = FontStyles.Bold;
        UiKit.Anchor((RectTransform)kostumCerceve.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-380f, y - 70f), new Vector2(380f, y));

        kayitDurumYazisi = UiKit.Label(panel, "KayitDurum", string.Empty, 22f, UiKit.TextDim, TextAlignmentOptions.Center);
        UiKit.Anchor(kayitDurumYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(20f, -490f), new Vector2(-20f, -420f));

        sekmeIlkSecimleri[SekmeKayit] = sifirla;
    }

#if UNITY_EDITOR
    // =====================================================================
    // Sekme 6: Fragman (yalnızca Unity Editörde)
    // =====================================================================

    private void FragmanSekmesiniKur(Transform parent)
    {
        RectTransform panel = UiKit.Rect(parent, "SekmeFragman");
        sekmePanelleri[SekmeFragman] = panel.gameObject;

        // Satır 1: HUD Gizle, Tüm UI Gizle, Fragman Botu
        float ucluEn = (1132f - 32f) / 3f;
        fragmanHudDugmesi = CerceveliDugme(panel, "FragmanHudGizle", string.Empty, 22f,
            FragmanHudDegistir, out Image hudCerceve, out fragmanHudVurgu, out fragmanHudYazisi);
        UiKit.Anchor((RectTransform)hudCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -64f), new Vector2(ucluEn, -6f));

        fragmanTumUiDugmesi = CerceveliDugme(panel, "FragmanTumUiGizle", string.Empty, 22f,
            FragmanTumUiDegistir, out Image tumUiCerceve, out fragmanTumUiVurgu, out fragmanTumUiYazisi);
        UiKit.Anchor((RectTransform)tumUiCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(ucluEn + 16f, -64f), new Vector2(ucluEn * 2f + 16f, -6f));

        fragmanBotDugmesi = CerceveliDugme(panel, "FragmanBot", string.Empty, 22f,
            FragmanBotDegistir, out Image botCerceve, out fragmanBotVurgu, out fragmanBotYazisi);
        UiKit.Anchor((RectTransform)botCerceve.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2((ucluEn + 16f) * 2f, -64f), new Vector2(1132f, -6f));

        // Satır 2: Zaman hızı (0,5x / 1x) + 4K Görüntü + MP4 Kayıt
        TextMeshProUGUI zamanEtiket = UiKit.Label(panel, "FragmanZamanEtiket", "Zaman Hızı", 23f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        zamanEtiket.fontStyle = FontStyles.Bold;
        UiKit.Anchor(zamanEtiket.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, -134f), new Vector2(180f, -78f));

        fragmanZamanYarimDugme = CerceveliDugme(panel, "FragmanZamanYarim", "0,5x", 23f,
            () => FragmanZamanHiziSec(0.5f), out Image zYarimC, out fragmanZamanYarimVurgu, out TextMeshProUGUI zYarimY);
        zYarimY.fontStyle = FontStyles.Bold;
        UiKit.Anchor((RectTransform)zYarimC.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(190f, -134f), new Vector2(330f, -78f));

        fragmanZamanBirDugme = CerceveliDugme(panel, "FragmanZamanBir", "1x", 23f,
            () => FragmanZamanHiziSec(1f), out Image zBirC, out fragmanZamanBirVurgu, out TextMeshProUGUI zBirY);
        zBirY.fontStyle = FontStyles.Bold;
        UiKit.Anchor((RectTransform)zBirC.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(344f, -134f), new Vector2(484f, -78f));

        CerceveliDugme(panel, "FragmanGoruntu4K", "4K Ekran Görüntüsü", 22f,
            FragmanGoruntuAl, out Image goruntuC, out _, out _);
        UiKit.Anchor((RectTransform)goruntuC.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(516f, -134f), new Vector2(816f, -78f));

        fragmanKayitDugmesi = CerceveliDugme(panel, "FragmanMp4Kayit", string.Empty, 22f,
            FragmanKayitDegistir, out Image kayitC, out fragmanKayitVurgu, out fragmanKayitYazisi);
        UiKit.Anchor((RectTransform)kayitC.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(832f, -134f), new Vector2(1132f, -78f));

        AyiriciEkle(panel, -148f);

        TextMeshProUGUI kameraBaslik = UiKit.Label(panel, "FragmanKameraBaslik", "Sinematik Kamera", 23f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        kameraBaslik.fontStyle = FontStyles.Bold;
        UiKit.Anchor(kameraBaslik.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -190f), new Vector2(0f, -158f));

        // 5 sinematik kamera hareketi + Kamerayı bırak (3x2 düzen)
        IReadOnlyList<string> hareketler = FragmanKamera.HareketAdlari;
        for (int i = 0; i < hareketler.Count && i < fragmanKameraDugmeleri.Length; i++)
        {
            string hareketAdi = hareketler[i];
            int satir = i / 2;
            int sutun = i % 2;
            float solX = sutun == 0 ? 0f : 578f;
            float sagX = sutun == 0 ? 554f : 1132f;
            float ustY = -198f - satir * 72f;
            float altY = ustY - 58f;

            fragmanKameraDugmeleri[i] = CerceveliDugme(panel, "FragmanKamera_" + i, hareketAdi, 22f,
                () => FragmanKameraSec(hareketAdi), out Image c, out fragmanKameraVurgulari[i], out _);
            UiKit.Anchor((RectTransform)c.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(solX, altY), new Vector2(sagX, ustY));
        }

        fragmanKameraBirakDugmesi = CerceveliDugme(panel, "FragmanKameraBirak", "Kamerayı bırak", 22f,
            FragmanKameraBirak, out Image birakC, out fragmanKameraBirakVurgu, out TextMeshProUGUI birakY);
        birakY.fontStyle = FontStyles.Bold;
        UiKit.Anchor((RectTransform)birakC.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(578f, -400f), new Vector2(1132f, -342f));

        AyiriciEkle(panel, -416f);

        CerceveliDugme(panel, "FragmanHepsiniSifirla", "Tüm Fragman Modlarını Sıfırla", 22f,
            FragmanHepsiniSifirla, out Image sifirlaC, out DugmeVurgu sifirlaV, out TextMeshProUGUI sifirlaY);
        sifirlaY.fontStyle = FontStyles.Bold;
        sifirlaV.TemelRengiGuncelle(UiKit.Danger);
        UiKit.Anchor((RectTransform)sifirlaC.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(-300f, -486f), new Vector2(300f, -430f));

        fragmanDurumYazisi = UiKit.Label(panel, "FragmanDurum", string.Empty, 22f, UiKit.TextDim, TextAlignmentOptions.Center);
        UiKit.Anchor(fragmanDurumYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(12f, -594f), new Vector2(-12f, -502f));

        sekmeIlkSecimleri[SekmeFragman] = fragmanHudDugmesi;
    }
#endif

    // =====================================================================
    // Sekme Geçişi ve Yenileme
    // =====================================================================

    private void SekmeSec(int indeks)
    {
        if (indeks < 0 || indeks >= SekmeSayisi) return;

        SekmeGoster(indeks);
        AktifSekmeyiYenile();
        SekmeIlkOgesiniSec();
    }

    private void SekmeGoster(int indeks)
    {
        aktifSekme = indeks;

        for (int i = 0; i < SekmeSayisi; i++)
        {
            bool bu = i == aktifSekme;
            if (sekmePanelleri[i] != null) sekmePanelleri[i].SetActive(bu);
            if (sekmeYazilari[i] != null) sekmeYazilari[i].color = bu ? UiKit.Gold : UiKit.Text;
            if (sekmeVurgulari[i] != null) sekmeVurgulari[i].TemelRengiGuncelle(bu ? UiKit.Gold : UiKit.PanelBorder);
            if (sekmeDugmeleri[i] != null) DugmeDolgusunuAyarla(sekmeDugmeleri[i], bu ? AktifDolgu : UiKit.PanelBg);
        }
    }

    private void SekmeIlkOgesiniSec()
    {
        EventSystem es = EventSystem.current;
        if (es == null) return;

        Selectable hedef = sekmeIlkSecimleri[aktifSekme];
        if (hedef == null || !hedef.gameObject.activeInHierarchy || !hedef.interactable)
        {
            hedef = sekmeDugmeleri[aktifSekme];
        }

        if (hedef != null) es.SetSelectedGameObject(hedef.gameObject);
    }

    private void AktifSekmeyiYenile()
    {
        switch (aktifSekme)
        {
            case SekmeBolum: BolumSekmesiniYenile(); break;
            case SekmeKarakter: KarakterSekmesiniYenile(); break;
            case SekmeLutuf: LutufSekmesiniYenile(); break;
            case SekmeDunya: DunyaSekmesiniYenile(); break;
            case SekmeKayit: KayitSekmesiniYenile(); break;
#if UNITY_EDITOR
            case SekmeFragman: FragmanSekmesiniYenile(); break;
#endif
        }
    }

    // =====================================================================
    // Bölüm Sekmesi İşlevleri
    // =====================================================================

    private void DiyarListesiniHazirla()
    {
        diyarListesi.Clear();
        if (dungeon != null && dungeon.Realms != null)
        {
            RealmData[] kaynak = dungeon.Realms;
            for (int i = 0; i < kaynak.Length; i++)
            {
                if (kaynak[i] != null) diyarListesi.Add(kaynak[i]);
            }
        }

        seciliDiyarIndeks = Mathf.Clamp(seciliDiyarIndeks, 0, Mathf.Max(0, diyarListesi.Count - 1));
        ZindanVeOdaListeleriniYenile();
    }

    private void ZindanVeOdaListeleriniYenile()
    {
        zindanListesi.Clear();
        odaListesi.Clear();

        RealmData seciliDiyar = seciliDiyarIndeks < diyarListesi.Count ? diyarListesi[seciliDiyarIndeks] : null;
        if (seciliDiyar != null && seciliDiyar.Dungeons != null)
        {
            for (int i = 0; i < seciliDiyar.Dungeons.Length; i++)
            {
                if (seciliDiyar.Dungeons[i] != null) zindanListesi.Add(seciliDiyar.Dungeons[i]);
            }
        }

        int hedefDiyarNo = seciliDiyar != null ? seciliDiyar.RealmIndex : -1;
        DungeonRoom[] tumOdalar = dungeon != null ? dungeon.DebugRooms : null;
        if (tumOdalar != null)
        {
            for (int i = 0; i < tumOdalar.Length; i++)
            {
                DungeonRoom oda = tumOdalar[i];
                if (oda == null) continue;
                if (hedefDiyarNo < 0 || oda.Realm < 0 || oda.Realm == hedefDiyarNo)
                {
                    odaListesi.Add(oda);
                }
            }

            if (odaListesi.Count == 0)
            {
                for (int i = 0; i < tumOdalar.Length; i++)
                {
                    if (tumOdalar[i] != null) odaListesi.Add(tumOdalar[i]);
                }
            }
        }

        seciliZindanIndeks = Mathf.Clamp(seciliZindanIndeks, 0, Mathf.Max(0, zindanListesi.Count - 1));
        seciliOdaIndeks = Mathf.Clamp(seciliOdaIndeks, 0, Mathf.Max(0, odaListesi.Count - 1));
    }

    private void DiyarDegistir(int fark)
    {
        if (diyarListesi.Count == 0) return;
        seciliDiyarIndeks = (seciliDiyarIndeks + fark + diyarListesi.Count) % diyarListesi.Count;
        seciliZindanIndeks = 0;
        seciliOdaIndeks = 0;
        ZindanVeOdaListeleriniYenile();
        BolumSekmesiniYenile();
    }

    private void ZindanDegistir(int fark)
    {
        if (zindanListesi.Count == 0) return;
        seciliZindanIndeks = (seciliZindanIndeks + fark + zindanListesi.Count) % zindanListesi.Count;
        BolumSekmesiniYenile();
    }

    private void OdaDegistir(int fark)
    {
        if (odaListesi.Count == 0) return;
        seciliOdaIndeks = (seciliOdaIndeks + fark + odaListesi.Count) % odaListesi.Count;
        BolumSekmesiniYenile();
    }

    private void SeciliOdayaIsinlan()
    {
        if (dungeon == null)
        {
            MesajGoster("Zindan yöneticisi bulunamadı.");
            return;
        }

        DungeonData zindan = seciliZindanIndeks < zindanListesi.Count ? zindanListesi[seciliZindanIndeks] : null;
        DungeonRoom oda = seciliOdaIndeks < odaListesi.Count ? odaListesi[seciliOdaIndeks] : null;
        if (zindan == null)
        {
            MesajGoster("Seçili zindan verisi yok.");
            return;
        }

        Kapat();
        dungeon.DebugTeleportToRoom(zindan, oda);
    }

    private void SiginagaDon()
    {
        if (dungeon == null) return;
        Kapat();
        dungeon.GoToLobby();
        MesajGoster("Son Sığınak'a dönüldü.");
    }

    private void OdayiYenidenBaslat()
    {
        if (dungeon == null) return;
        Kapat();
        if (dungeon.DebugRestartCurrentRoom())
        {
            MesajGoster("Oda yeniden başlatıldı.");
        }
    }

    private void BolumSekmesiniYenile()
    {
        if (diyarDegerYazisi != null)
        {
            RealmData diyar = seciliDiyarIndeks < diyarListesi.Count ? diyarListesi[seciliDiyarIndeks] : null;
            diyarDegerYazisi.text = diyar != null
                ? (diyar.RealmIndex + 1) + " — " + (string.IsNullOrEmpty(diyar.RealmName) ? "Diyar" : diyar.RealmName)
                : "Diyar bulunamadı";
        }

        if (zindanDegerYazisi != null)
        {
            DungeonData zindan = seciliZindanIndeks < zindanListesi.Count ? zindanListesi[seciliZindanIndeks] : null;
            zindanDegerYazisi.text = zindan != null
                ? zindan.DisplayName + (zindan.IsBossDungeon ? "  [BOSS]" : string.Empty)
                : "Zindan bulunamadı";
        }

        if (odaDegerYazisi != null)
        {
            DungeonRoom oda = seciliOdaIndeks < odaListesi.Count ? odaListesi[seciliOdaIndeks] : null;
            odaDegerYazisi.text = oda != null
                ? (seciliOdaIndeks + 1) + "/" + odaListesi.Count + "  " + oda.RoomName
                : "Oda bulunamadı";
        }

        if (bolumDurumYazisi != null)
        {
            if (dungeon == null || !dungeon.InDungeon)
            {
                bolumDurumYazisi.text = "Şu anki konum: Son Sığınak";
            }
            else
            {
                string zindanAd = dungeon.CurrentDungeon != null ? dungeon.CurrentDungeon.DisplayName : "Zindan";
                bolumDurumYazisi.text = "Şu anki konum: " + zindanAd + "  ·  Oda " +
                    dungeon.CurrentRoomNumber + "/" + dungeon.TotalRooms + " (" + dungeon.CurrentRoomName + ")";
            }
        }
    }

    // =====================================================================
    // Karakter Sekmesi İşlevleri
    // =====================================================================

    private void OlumsuzlukDegistir()
    {
        PlayerHealth.DebugInvulnerable = !PlayerHealth.DebugInvulnerable;
        KarakterSekmesiniYenile();
    }

    private void TekVurusDegistir()
    {
        EnemyHealth.DebugOneHitKill = !EnemyHealth.DebugOneHitKill;
        KarakterSekmesiniYenile();
    }

    private void StatDegistir(StatType stat, int fark)
    {
        if (progress == null) return;
        progress.DebugAdjustStat(stat, fark);
        KarakterSekmesiniYenile();
    }

    private void ZarSayisiSec(int adet)
    {
        if (diceManager == null) return;
        diceManager.DebugSetDiceCount(adet);
        KarakterSekmesiniYenile();
    }

    private void ZarYuzuSec(int kademe)
    {
        if (progress == null) return;
        progress.DebugSetFaceTier(kademe);
        KarakterSekmesiniYenile();
    }

    private void KarakterSekmesiniYenile()
    {
        DurumDugmesiYenile(olumsuzlukDugmesi, olumsuzlukYazisi, olumsuzlukVurgu,
            "Ölümsüzlük", PlayerHealth.DebugInvulnerable);
        DurumDugmesiYenile(tekVurusDugmesi, tekVurusYazisi, tekVurusVurgu,
            "Tek Vuruşta Öldür", EnemyHealth.DebugOneHitKill);

        if (progress != null)
        {
            if (statDegerYazilari[0] != null) statDegerYazilari[0].text = progress.Strength.ToString();
            if (statDegerYazilari[1] != null) statDegerYazilari[1].text = progress.Agility.ToString();
            if (statDegerYazilari[2] != null) statDegerYazilari[2].text = progress.Intellect.ToString();
            if (statDegerYazilari[3] != null) statDegerYazilari[3].text = progress.Endurance.ToString();
            if (kirintiDegerYazisi != null) kirintiDegerYazisi.text = "Kırıntı: " + progress.Shards;
        }

        int mevcutZar = diceManager != null ? diceManager.MaxDice : 3;
        for (int i = 0; i < zarSayiDugmeleri.Length; i++)
        {
            bool aktif = (i + 1) == mevcutZar;
            SecimDugmesiStili(zarSayiDugmeleri[i], zarSayiVurgulari[i], aktif);
        }

        int mevcutYuz = progress != null ? progress.FaceCount : (combatModifiers != null ? combatModifiers.FaceCount : 6);
        for (int i = 0; i < zarYuzDugmeleri.Length; i++)
        {
            bool aktif = ZarYuzleri[i] == mevcutYuz;
            SecimDugmesiStili(zarYuzDugmeleri[i], zarYuzVurgulari[i], aktif);
        }
    }

    // =====================================================================
    // Lütuf Sekmesi İşlevleri
    // =====================================================================

    private void LutufDegistir(LutufData lutuf)
    {
        if (runState == null || lutuf == null) return;
        runState.DebugToggleLutuf(lutuf);
        LutufSekmesiniYenile();
    }

    private void LutufSekmesiniYenile()
    {
        if (lutufBaslikYazisi != null)
        {
            int adet = runState != null ? runState.BuffCount : 0;
            int yuva = runState != null ? runState.BuffSlots : 8;
            lutufBaslikYazisi.text = "Aktif Lütuflar: " + adet + " / " + yuva +
                "  (tıkla: ver veya kaldır, stat şartı yok sayılır)";
        }

        for (int i = 0; i < lutufSatirlari.Count; i++)
        {
            LutufSatirGorunumu satir = lutufSatirlari[i];
            bool sahip = runState != null && runState.HasLutuf(satir.Veri);

            satir.DurumYazisi.text = sahip ? "AÇIK" : "—";
            satir.DurumYazisi.color = sahip ? UiKit.Gold : UiKit.TextDim;
            satir.AdYazisi.color = sahip ? UiKit.Gold : UiKit.Text;
            satir.Vurgu.TemelRengiGuncelle(sahip ? UiKit.Gold : UiKit.PanelBorder);
            DugmeDolgusunuAyarla(satir.Dugme, sahip ? AktifDolgu : UiKit.PanelBg);
        }
    }

    // =====================================================================
    // Dünya Sekmesi İşlevleri
    // =====================================================================

    private void DusmanListesiniHazirla()
    {
        dusmanListesi.Clear();

        if (enemyPrefabs != null)
        {
            for (int i = 0; i < enemyPrefabs.Length; i++)
            {
                DusmanPrefabEkle(enemyPrefabs[i]);
            }
        }

        if (dungeon != null && dungeon.Realms != null)
        {
            RealmData[] diyarlar = dungeon.Realms;
            for (int r = 0; r < diyarlar.Length; r++)
            {
                RealmData diyar = diyarlar[r];
                if (diyar == null) continue;

                DusmanPrefabEkle(diyar.MeleeEnemy);
                DusmanPrefabEkle(diyar.RangedEnemy);
                DusmanPrefabEkle(diyar.EliteEnemy);

                if (diyar.Dungeons == null) continue;
                for (int d = 0; d < diyar.Dungeons.Length; d++)
                {
                    DungeonData zindan = diyar.Dungeons[d];
                    if (zindan == null) continue;
                    DusmanPrefabEkle(zindan.EliteOverridePrefab);
                    DusmanPrefabEkle(zindan.BossPrefab);
                }
            }
        }

        seciliDusmanIndeks = Mathf.Clamp(seciliDusmanIndeks, 0, Mathf.Max(0, dusmanListesi.Count - 1));
    }

    private void DusmanPrefabEkle(GameObject prefab)
    {
        if (prefab == null) return;

        for (int i = 0; i < dusmanListesi.Count; i++)
        {
            if (dusmanListesi[i].Prefab == prefab) return;
        }

        dusmanListesi.Add(new DusmanGirdisi
        {
            Prefab = prefab,
            Ad = DusmanGorunenAdi(prefab)
        });
    }

    private static string DusmanGorunenAdi(GameObject prefab)
    {
        if (prefab == null) return "-";
        if (prefab.TryGetComponent(out BossEnemy boss) && !string.IsNullOrEmpty(boss.BossName))
        {
            return boss.BossName + " (Boss)";
        }

        string ad = prefab.name;
        switch (ad)
        {
            case "Dusman_IskeletGardiyan": return "İskelet Gardiyan";
            case "Dusman_ZincirliMahkum": return "Zincirli Mahkûm";
            case "Dusman_MantarKulu": return "Mantar Kulu";
            case "Dusman_DikenKusu": return "Diken Kuşu";
            case "Boss_ZarUstasi": return "Zar Ustası (Boss)";
            case "Boss_SahtePeygamber": return "Sahte Peygamber (Boss)";
            case "Boss_CurukCadi": return "Çürük Cadı (Boss)";
            default:
                if (ad.StartsWith("Dusman_", StringComparison.Ordinal)) return ad.Substring(7);
                if (ad.StartsWith("Boss_", StringComparison.Ordinal)) return ad.Substring(5) + " (Boss)";
                return ad;
        }
    }

    private void DusmanSecDegistir(int fark)
    {
        if (dusmanListesi.Count == 0) return;
        seciliDusmanIndeks = (seciliDusmanIndeks + fark + dusmanListesi.Count) % dusmanListesi.Count;
        DunyaSekmesiniYenile();
    }

    private void OdadakiDusmanlariOldur()
    {
        oldurmeTamponu.Clear();
        for (int i = 0; i < EnemyHealth.All.Count; i++)
        {
            EnemyHealth e = EnemyHealth.All[i];
            if (e != null && e.IsAlive) oldurmeTamponu.Add(e);
        }

        int oldurulen = 0;
        for (int i = 0; i < oldurmeTamponu.Count; i++)
        {
            EnemyHealth e = oldurmeTamponu[i];
            if (e == null || !e.IsAlive) continue;
            e.DebugKill();
            oldurulen++;
        }
        oldurmeTamponu.Clear();

        MesajGoster(oldurulen > 0 ? oldurulen + " düşman öldürüldü." : "Odada yaşayan düşman yok.");
    }

    private void SeciliDusmaniDogur()
    {
        if (dusmanListesi.Count == 0)
        {
            MesajGoster("Doğurulacak düşman prefabı bulunamadı.");
            return;
        }

        DusmanGirdisi secili = dusmanListesi[seciliDusmanIndeks];
        if (secili.Prefab == null) return;

        Vector3 merkez = player != null ? player.transform.position : Vector3.zero;
        Vector3 ileri = player != null ? player.AimDirection : Vector3.forward;
        ileri.y = 0f;
        if (ileri.sqrMagnitude < 0.01f) ileri = Vector3.forward;
        ileri.Normalize();

        Vector3 hedefKonum = merkez + ileri * 3.8f;
        if (NavMesh.SamplePosition(hedefKonum, out NavMeshHit hit, 5f, NavMesh.AllAreas))
        {
            hedefKonum = hit.position;
        }

        if (dungeon != null && dungeon.CurrentRoom != null)
        {
            dungeon.CurrentRoom.DebugSpawnEnemy(secili.Prefab, playerHealth, hedefKonum);
        }
        else
        {
            GameObject go = Instantiate(secili.Prefab, hedefKonum, Quaternion.identity);
            if (go.TryGetComponent(out ChaserEnemy chaser)) chaser.SetTarget(playerHealth);
            if (go.TryGetComponent(out ShooterEnemy shooter)) shooter.SetTarget(playerHealth);
            if (go.TryGetComponent(out BossEnemy boss)) boss.SetTarget(playerHealth);
        }

        if (hitboxGoster) HitboxOnbelleginiYenile();
        MesajGoster(secili.Ad + " doğuruldu.");
    }

    private void ZamanHiziSec(float hiz)
    {
        oncekiTimeScale = hiz;
        GamePause.DebugSetTimeScale(hiz);
        DunyaSekmesiniYenile();
    }

    private void FpsDegistir()
    {
        fpsGoster = !fpsGoster;
        if (fpsKok != null) fpsKok.SetActive(fpsGoster);
        fpsSayac = 0f;
        fpsKareSayisi = 0;
        sonYazilanFps = -1;
        DunyaSekmesiniYenile();
    }

    private void HitboxDegistir()
    {
        hitboxGoster = !hitboxGoster;
        if (hitboxGoster)
        {
            HitboxOnbelleginiYenile();
        }
        else
        {
            hitboxColliderlar.Clear();
            hitboxRenkler.Clear();
        }
        DunyaSekmesiniYenile();
    }

    private void HasarFormuluDegistir()
    {
        CombatModifiers.DebugShowBreakdown = !CombatModifiers.DebugShowBreakdown;
        DunyaSekmesiniYenile();
    }

    private void ZoomUygula(float deger)
    {
        // Kayıtlı oran güncellenir (PlayerPrefs) ve kamera aynı değere ayarlanır.
        OyunAyarlari.KameraOrani = deger / IsometricCamera.VarsayilanZoom;
        if (isoCamera != null) isoCamera.Zoom = OyunAyarlari.AyarliKameraZoom;
        ZoomYazisiniGuncelle(deger);
    }

    private void ZoomYazisiniGuncelle(float deger)
    {
        if (zoomDegerYazisi == null) return;
        zoomDegerYazisi.text = "Kamera Zoom: " + deger.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');
    }

    private void ZeminKontrastiDegistir()
    {
        zeminKontrastiDusuk = !zeminKontrastiDusuk;
        ZeminKontrastiniUygula(zeminKontrastiDusuk);
        DunyaSekmesiniYenile();
    }

    private void DunyaSekmesiniYenile()
    {
        if (dusmanDegerYazisi != null)
        {
            dusmanDegerYazisi.text = dusmanListesi.Count > 0 ? dusmanListesi[seciliDusmanIndeks].Ad : "Düşman yok";
        }

        float aktifHiz = GamePause.UnpausedTimeScale;
        for (int i = 0; i < ZamanHizlari.Length; i++)
        {
            bool aktif = Mathf.Abs(aktifHiz - ZamanHizlari[i]) < 0.02f;
            SecimDugmesiStili(zamanDugmeleri[i], zamanVurgulari[i], aktif);
        }

        DurumDugmesiYenile(fpsDugmesi, fpsDugmeYazisi, fpsVurgu, "FPS Göster", fpsGoster);
        DurumDugmesiYenile(hitboxDugmesi, hitboxDugmeYazisi, hitboxVurgu, "Hitbox Göster", hitboxGoster);
        DurumDugmesiYenile(formuluGosterDugmesi, formuluGosterYazisi, formuluGosterVurgu,
            "Hasar Formülü Dökümü", CombatModifiers.DebugShowBreakdown, "GÖSTER", "GİZLİ");
        DurumDugmesiYenile(zeminKontrastDugmesi, zeminKontrastYazisi, zeminKontrastVurgu,
            "Zemin Kontrastını Düşür", zeminKontrastiDusuk);

        if (zoomKaydirici != null && isoCamera != null)
        {
            zoomKaydirici.SetValueWithoutNotify(isoCamera.Zoom);
            ZoomYazisiniGuncelle(isoCamera.Zoom);
        }
    }

    // =====================================================================
    // Zemin Kontrastı (yalnızca çalışma zamanı kopyası, orijinal korunur)
    // =====================================================================

    private void ZeminKontrastiniUygula(bool dusuk)
    {
        if (!zeminTarandi) ZeminRendererlariniTara();

        for (int i = 0; i < zeminKayitlari.Count; i++)
        {
            ZeminKaydi kayit = zeminKayitlari[i];
            if (kayit.Renderer == null) continue;
            kayit.Renderer.sharedMaterial = dusuk ? kayit.Karartilmis : kayit.Orijinal;
        }
    }

    private void ZeminRendererlariniTara()
    {
        zeminTarandi = true;
        zeminKayitlari.Clear();

        Renderer[] tumRendererlar = FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < tumRendererlar.Length; i++)
        {
            Renderer r = tumRendererlar[i];
            if (!ZeminRendereriMi(r)) continue;

            Material orijinal = r.sharedMaterial;
            if (orijinal == null) continue;

            if (!zeminKarartmaHaritasi.TryGetValue(orijinal, out Material karartilmis))
            {
                karartilmis = KarartilmisZeminMateryaliOlustur(orijinal);
                zeminKarartmaHaritasi[orijinal] = karartilmis;
            }

            zeminKayitlari.Add(new ZeminKaydi
            {
                Renderer = r,
                Orijinal = orijinal,
                Karartilmis = karartilmis
            });
        }
    }

    private Material KarartilmisZeminMateryaliOlustur(Material orijinal)
    {
        Material kopya = new Material(orijinal)
        {
            name = orijinal.name + "_HileDusukKontrast"
        };

        float carpan = Mathf.Clamp(zeminParlaklikCarpani, 0.35f, 0.95f);

        if (kopya.HasProperty(BaseColorId))
        {
            Color c = kopya.GetColor(BaseColorId);
            kopya.SetColor(BaseColorId, new Color(c.r * carpan, c.g * carpan, c.b * carpan, c.a));
        }

        if (kopya.HasProperty(LegacyColorId))
        {
            Color c = kopya.GetColor(LegacyColorId);
            kopya.SetColor(LegacyColorId, new Color(c.r * carpan, c.g * carpan, c.b * carpan, c.a));
        }

        if (kopya.HasProperty(ParlaklikId))
        {
            float p = kopya.GetFloat(ParlaklikId);
            kopya.SetFloat(ParlaklikId, p * Mathf.Clamp(zeminToonParlaklikCarpani, 0.45f, 0.95f));
        }

        return kopya;
    }

    private static bool ZeminRendereriMi(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;

        string ad = r.gameObject.name;
        if (ad.IndexOf("Zemin", StringComparison.OrdinalIgnoreCase) >= 0) return true;

        Transform ebeveyn = r.transform.parent;
        if (ebeveyn != null && ebeveyn.name.IndexOf("Zemin", StringComparison.OrdinalIgnoreCase) >= 0) return true;

        return false;
    }

    private void ZeminKontrastiniTemizle()
    {
        if (zeminKontrastiDusuk)
        {
            zeminKontrastiDusuk = false;
            ZeminKontrastiniUygula(false);
        }

        foreach (KeyValuePair<Material, Material> cift in zeminKarartmaHaritasi)
        {
            if (cift.Value != null) Destroy(cift.Value);
        }
        zeminKarartmaHaritasi.Clear();
        zeminKayitlari.Clear();
        zeminTarandi = false;
    }

    // =====================================================================
    // Kayıt Sekmesi İşlevleri
    // =====================================================================

    private void TumZindanlariAc()
    {
        if (progress == null) return;
        progress.DebugUnlockAllDungeons();
        MesajGoster("Bütün diyarlar ve zindanlar açıldı.");
        KayitSekmesiniYenile();
    }

    private void TumParcalariVer()
    {
        if (progress == null) return;
        progress.DebugGrantAllFragments();
        MesajGoster("Bütün Tanrısal Zar parçaları verildi.");
        KayitSekmesiniYenile();
    }

    private void TumKostumleriAc()
    {
        if (progress == null) return;
        progress.DebugUnlockAllCostumes();
        MesajGoster("Bütün kostümler açıldı (" + KostumKatalogu.Sayi + "/" + KostumKatalogu.Sayi + ").");
        KayitSekmesiniYenile();
    }

    private void KayitSekmesiniYenile()
    {
        if (kayitDurumYazisi == null) return;
        if (progress == null)
        {
            kayitDurumYazisi.text = "Kayıt yöneticisi bulunamadı.";
            return;
        }

        int esya = loadout != null ? loadout.Count : progress.OwnedItemCount;
        int esyaYuva = loadout != null ? loadout.Slots : 6;
        kayitDurumYazisi.text = "Kırıntı: " + progress.Shards +
            "  ·  Parça: " + progress.FragmentCount + "/" + SaveData.RealmCount +
            "  ·  Zar: d" + progress.FaceCount +
            "  ·  Eşya: " + esya + "/" + esyaYuva +
            "  ·  Kostüm: " + progress.UnlockedCostumeCount + "/" + KostumKatalogu.Sayi;
    }

#if UNITY_EDITOR
    // =====================================================================
    // Fragman Sekmesi İşlevleri (yalnızca Unity Editörde)
    // =====================================================================

    private void FragmanHudDegistir()
    {
        FragmanKontrol.HudGizle(!FragmanKontrol.HudGizli);
        FragmanSekmesiniYenile();
    }

    private void FragmanTumUiDegistir()
    {
        FragmanKontrol.TumUiGizle(!FragmanKontrol.TumUiGizli);
        FragmanSekmesiniYenile();
    }

    private void FragmanBotDegistir()
    {
        FragmanKontrol.BotAc(!FragmanKontrol.BotAktif);
        FragmanSekmesiniYenile();
    }

    private void FragmanZamanHiziSec(float hiz)
    {
        oncekiTimeScale = hiz;
        FragmanKontrol.ZamanHizi(hiz);
        FragmanSekmesiniYenile();
    }

    private void FragmanGoruntuAl()
    {
        // F1 menüsü kapatılıp zaman ölçeği 1x'e dönünce temiz karede 4K ekran görüntüsü alınır.
        if (Mathf.Abs(oncekiTimeScale - 1f) > 0.01f)
        {
            MesajGoster("4K görüntü için zaman hızı 1x olmalı.");
            return;
        }

        Kapat();
        FragmanKayit.GoruntuGecikmeli(null, 3);
    }

    private void FragmanKayitDegistir()
    {
        if (FragmanKayit.KayitSuruyor)
        {
            FragmanKayit.KlipDurdur();
            FragmanSekmesiniYenile();
        }
        else
        {
            Kapat();
            FragmanKayit.KlipBaslat(null, null);
        }
    }

    private void FragmanKameraSec(string hareketAdi)
    {
        Kapat();
        if (!FragmanKamera.Baslat(hareketAdi))
        {
            MesajGoster("Kamera hareketi başlatılamadı: " + hareketAdi);
        }
    }

    private void FragmanKameraBirak()
    {
        FragmanKamera.Durdur();
        FragmanSekmesiniYenile();
    }

    private void FragmanHepsiniSifirla()
    {
        oncekiTimeScale = 1f;
        FragmanKontrol.HepsiniSifirla();
        FragmanSekmesiniYenile();
    }

    private void FragmanSekmesiniYenile()
    {
        DurumDugmesiYenile(fragmanHudDugmesi, fragmanHudYazisi, fragmanHudVurgu,
            "HUD", FragmanKontrol.HudGizli, "GİZLİ", "GÖRÜNÜR");
        DurumDugmesiYenile(fragmanTumUiDugmesi, fragmanTumUiYazisi, fragmanTumUiVurgu,
            "Tüm UI", FragmanKontrol.TumUiGizli, "GİZLİ", "GÖRÜNÜR");
        DurumDugmesiYenile(fragmanBotDugmesi, fragmanBotYazisi, fragmanBotVurgu,
            "Fragman Botu", FragmanKontrol.BotAktif);

        float aktifHiz = GamePause.UnpausedTimeScale;
        SecimDugmesiStili(fragmanZamanYarimDugme, fragmanZamanYarimVurgu, Mathf.Abs(aktifHiz - 0.5f) < 0.02f);
        SecimDugmesiStili(fragmanZamanBirDugme, fragmanZamanBirVurgu, Mathf.Abs(aktifHiz - 1f) < 0.02f);

        DurumDugmesiYenile(fragmanKayitDugmesi, fragmanKayitYazisi, fragmanKayitVurgu,
            "MP4 Kayıt", FragmanKayit.KayitSuruyor, "DURDUR", "BAŞLAT");

        IReadOnlyList<string> hareketler = FragmanKamera.HareketAdlari;
        string aktifKamera = FragmanKamera.AktifHareketAdi;
        for (int i = 0; i < hareketler.Count && i < fragmanKameraDugmeleri.Length; i++)
        {
            bool secili = FragmanKamera.Aktif && string.Equals(aktifKamera, hareketler[i], StringComparison.Ordinal);
            SecimDugmesiStili(fragmanKameraDugmeleri[i], fragmanKameraVurgulari[i], secili);
        }

        SecimDugmesiStili(fragmanKameraBirakDugmesi, fragmanKameraBirakVurgu, FragmanKamera.Aktif);

        if (fragmanDurumYazisi != null)
        {
            string kameraBilgi = FragmanKamera.Aktif ? aktifKamera : "Normal (IsometricCamera)";
            string kayitBilgi = FragmanKayit.KayitSuruyor ? "KAYITTA" : "Kapalı";
            fragmanDurumYazisi.text = "Kamera: " + kameraBilgi +
                "  ·  Zaman: " + aktifHiz.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',') + "x" +
                "  ·  Kayıt: " + kayitBilgi;
        }
    }
#endif

    // =====================================================================
    // FPS ve Hitbox Katmanları
    // =====================================================================

    private void FpsGuncelle(float dt)
    {
        if (!fpsGoster || fpsYazisi == null) return;

        fpsSayac += dt;
        fpsKareSayisi++;
        if (fpsSayac < 0.25f) return;

        int fps = Mathf.RoundToInt(fpsKareSayisi / fpsSayac);
        float ms = (fpsSayac / Mathf.Max(1, fpsKareSayisi)) * 1000f;

        if (fps != sonYazilanFps)
        {
            sonYazilanFps = fps;
            fpsYazisi.text = "FPS: " + fps + " (" + ms.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " ms)";
        }

        fpsSayac = 0f;
        fpsKareSayisi = 0;
    }

    private void HitboxOnbelleginiKontrolEt()
    {
        DungeonRoom aktifOda = dungeon != null ? dungeon.CurrentRoom : null;
        int dusmanSayisi = EnemyHealth.All.Count;
        if (aktifOda != hitboxSonOda || dusmanSayisi != hitboxSonDusmanSayisi)
        {
            HitboxOnbelleginiYenile();
        }
    }

    private void HitboxOnbelleginiYenile()
    {
        hitboxColliderlar.Clear();
        hitboxRenkler.Clear();
        hitboxSonOda = dungeon != null ? dungeon.CurrentRoom : null;
        hitboxSonDusmanSayisi = EnemyHealth.All.Count;

        Collider[] hepsi = FindObjectsByType<Collider>(FindObjectsSortMode.None);
        Transform oyuncuKok = player != null ? player.transform : null;

        for (int i = 0; i < hepsi.Length; i++)
        {
            Collider c = hepsi[i];
            if (c == null || !c.enabled) continue;

            // Geniş zemin düzlemleri ekranı kaplamasın diye atlanır.
            if (c.gameObject.name.IndexOf("Zemin", StringComparison.OrdinalIgnoreCase) >= 0) continue;

            Color renk;
            if (oyuncuKok != null && (c.transform == oyuncuKok || c.transform.IsChildOf(oyuncuKok)))
            {
                renk = HitboxOyuncuRenk;
            }
            else if (c.GetComponentInParent<EnemyHealth>() != null)
            {
                renk = HitboxDusmanRenk;
            }
            else if (c.isTrigger || c.GetComponentInParent<EnemyProjectile>() != null ||
                     c.GetComponentInParent<TrapTile>() != null || c.GetComponentInParent<Interactable>() != null)
            {
                renk = HitboxTetikRenk;
            }
            else
            {
                renk = HitboxOrtamRenk;
            }

            hitboxColliderlar.Add(c);
            hitboxRenkler.Add(renk);
        }
    }

    private void OnGUI()
    {
        if (!hitboxGoster || Event.current.type != EventType.Repaint) return;
        if (anaKamera == null) return;

        if (beyazPiksel == null)
        {
            beyazPiksel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            beyazPiksel.SetPixel(0, 0, Color.white);
            beyazPiksel.Apply();
        }

        Color eskiRenk = GUI.color;
        float ekranYukseklik = Screen.height;
        float ekranGenislik = Screen.width;

        for (int i = 0; i < hitboxColliderlar.Count; i++)
        {
            Collider c = hitboxColliderlar[i];
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;

            Bounds b = c.bounds;
            if (b.size.sqrMagnitude < 0.0001f) continue;

            Vector3 min = b.min;
            Vector3 max = b.max;

            float sol = float.MaxValue;
            float sag = float.MinValue;
            float ust = float.MaxValue;
            float alt = float.MinValue;
            bool gorunur = false;

            for (int k = 0; k < 8; k++)
            {
                Vector3 kose = new Vector3(
                    (k & 1) == 0 ? min.x : max.x,
                    (k & 2) == 0 ? min.y : max.y,
                    (k & 4) == 0 ? min.z : max.z);

                Vector3 ekran = anaKamera.WorldToScreenPoint(kose);
                if (ekran.z <= 0f) continue;

                gorunur = true;
                float y = ekranYukseklik - ekran.y;
                if (ekran.x < sol) sol = ekran.x;
                if (ekran.x > sag) sag = ekran.x;
                if (y < ust) ust = y;
                if (y > alt) alt = y;
            }

            if (!gorunur) continue;
            if (sag < 0f || sol > ekranGenislik || alt < 0f || ust > ekranYukseklik) continue;

            float en = sag - sol;
            float boy = alt - ust;
            if (en < 2f || boy < 2f) continue;

            GUI.color = hitboxRenkler[i];
            const float kalinlik = 2f;
            GUI.DrawTexture(new Rect(sol, ust, en, kalinlik), beyazPiksel);
            GUI.DrawTexture(new Rect(sol, alt - kalinlik, en, kalinlik), beyazPiksel);
            GUI.DrawTexture(new Rect(sol, ust, kalinlik, boy), beyazPiksel);
            GUI.DrawTexture(new Rect(sag - kalinlik, ust, kalinlik, boy), beyazPiksel);
        }

        GUI.color = eskiRenk;
    }

    // =====================================================================
    // UiKit Stil ve Yardımcılar
    // =====================================================================

    private static Button CerceveliDugme(
        Transform parent,
        string ad,
        string metin,
        float boyut,
        Action tiklama,
        out Image cerceve,
        out DugmeVurgu vurgu,
        out TextMeshProUGUI etiket)
    {
        cerceve = UiKit.Panel(parent, ad + "_Cerceve", UiKit.PanelBorder);
        cerceve.raycastTarget = false;

        Button dugme = UiKit.Button(cerceve.transform, ad, metin, Mathf.Max(22f, boyut), tiklama);
        UiKit.Anchor((RectTransform)dugme.transform, Vector2.zero, Vector2.one,
            new Vector2(2f, 2f), new Vector2(-2f, -2f));

        DugmeDolgusunuAyarla(dugme, UiKit.PanelBg);

        etiket = dugme.GetComponentInChildren<TextMeshProUGUI>();
        if (etiket != null)
        {
            etiket.textWrappingMode = TextWrappingModes.NoWrap;
            etiket.overflowMode = TextOverflowModes.Ellipsis;
        }

        vurgu = dugme.gameObject.AddComponent<DugmeVurgu>();
        vurgu.Bagla(cerceve, UiKit.PanelBorder, UiKit.Gold);
        return dugme;
    }

    private static void DugmeDolgusunuAyarla(Button dugme, Color normal)
    {
        if (dugme == null) return;

        Color uzerinde = Color.Lerp(normal, Color.white, 0.22f);
        uzerinde.a = normal.a;

        Color secili = Color.Lerp(normal, UiKit.Gold, 0.24f);
        secili.a = normal.a;

        Color basili = Color.Lerp(normal, Color.black, 0.25f);
        basili.a = normal.a;

        Color pasif = new Color(UiKit.Locked.r, UiKit.Locked.g, UiKit.Locked.b, 0.35f);

        ColorBlock renkler = ColorBlock.defaultColorBlock;
        renkler.normalColor = normal;
        renkler.highlightedColor = uzerinde;
        renkler.selectedColor = secili;
        renkler.pressedColor = basili;
        renkler.disabledColor = pasif;
        renkler.colorMultiplier = 1f;
        renkler.fadeDuration = 0.06f;
        dugme.colors = renkler;
    }

    private static void DurumDugmesiYenile(
        Button dugme,
        TextMeshProUGUI yazi,
        DugmeVurgu vurgu,
        string baslik,
        bool acikDurum,
        string acikMetin = "AÇIK",
        string kapaliMetin = "KAPALI")
    {
        if (yazi != null)
        {
            yazi.text = baslik + ": " + (acikDurum ? acikMetin : kapaliMetin);
            yazi.color = acikDurum ? UiKit.Gold : UiKit.Text;
        }

        if (vurgu != null) vurgu.TemelRengiGuncelle(acikDurum ? UiKit.Gold : UiKit.PanelBorder);
        DugmeDolgusunuAyarla(dugme, acikDurum ? AktifDolgu : UiKit.PanelBg);
    }

    private static void SecimDugmesiStili(Button dugme, DugmeVurgu vurgu, bool aktif)
    {
        if (dugme == null) return;

        TextMeshProUGUI yazi = dugme.GetComponentInChildren<TextMeshProUGUI>();
        if (yazi != null) yazi.color = aktif ? UiKit.Gold : UiKit.Text;
        if (vurgu != null) vurgu.TemelRengiGuncelle(aktif ? UiKit.Gold : UiKit.PanelBorder);
        DugmeDolgusunuAyarla(dugme, aktif ? AktifDolgu : UiKit.PanelBg);
    }

    private static void AyiriciEkle(Transform parent, float y)
    {
        Image cizgi = UiKit.Panel(parent, "Ayirici", UiKit.PanelBorder);
        cizgi.raycastTarget = false;
        UiKit.Anchor(cizgi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, y - 2f), new Vector2(0f, y));
    }

    private static void MesajGoster(string mesaj)
    {
        if (PrototipHud.Instance != null) PrototipHud.Instance.ShowMessage(mesaj, 2f);
    }
}
