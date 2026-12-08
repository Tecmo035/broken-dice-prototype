using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Savaş, hareket, çevre, boss ve oyun akışı görsel efektlerinin tamamını havuzlayarak
/// (pooling) yöneten merkezi sistem.
/// Tüm parçacık sistemleri, yumuşak daire/halka/ışık sütunu dokuları, yarı saydam materyaller,
/// kısa ömürlü nokta ışıkları, genişleyen halkalar, ışık sütunları, altın toz girdapları ve
/// kaçınma siluetleri koddan üretilir; Update içinde GC tahsisi veya Find/GetComponent çağrısı yapılmaz.
///
/// Renk kuralı:
///   - Altın (#F2B84B) yalnızca oyuncu, zar, Kırıntı, Tanrısal Zar ve Sığınak dönüşü efektlerinde kullanılır.
///   - Düşman ve boss hasar/faz/ölüm efektleri beyaz + aktif diyar/boss rengindedir (RealmData/DungeonManager).
/// </summary>
public class VfxHavuzu : MonoBehaviour
{
    /// <summary>Sahnedeki tek VfxHavuzu örneği. Kullanmadan önce null kontrolü yapılmalıdır.</summary>
    public static VfxHavuzu Instance { get; private set; }

    private const int MaksAktifIsik = 4;
    private const int EmilmeTamponBoyutu = 24;
    private const int GirdapTamponBoyutu = 48;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int BlendId = Shader.PropertyToID("_Blend");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
    private static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
    private static readonly int CullId = Shader.PropertyToID("_Cull");

    // Altın (#F2B84B) yalnızca oyuncu/zar/kırıntı için; parlak çekirdek ve koyu siluet yardımcıları.
    private static readonly Color AltinRenk = new Color(242f / 255f, 184f / 255f, 75f / 255f, 1f);
    private static readonly Color AltinParlak = new Color(1f, 0.90f, 0.62f, 1f);
    private static readonly Color AltinKoyu = new Color(0.68f, 0.44f, 0.12f, 1f);
    private static readonly Color CatlakKoyuParca = new Color(0.24f, 0.14f, 0.14f, 1f);
    private static readonly Color CatlakKizilParca = new Color(0.78f, 0.28f, 0.29f, 1f);
    private static readonly Color SiluetAltin = new Color(0.95f, 0.72f, 0.29f, 1f);
    private static readonly Color SiluetSiyah = new Color(0.07f, 0.06f, 0.05f, 1f);
    private static readonly Color VarsayilanDiyarRengi = new Color(0.357f, 0.831f, 0.416f, 1f);

    [Header("Referanslar")]
    [SerializeField, Tooltip("Havuz nesnelerinin altına yerleşeceği kök (boşsa bu nesne kullanılır).")]
    private Transform havuzKoku;
    [SerializeField, Tooltip("Sarsıntı uygulanacak izometrik kamera (boşsa Awake'te bulunur).")]
    private IsometricCamera isoKamera;
    [SerializeField, Tooltip("Aktif diyar rengini okumak için zindan yöneticisi (boşsa Awake'te bulunur).")]
    private DungeonManager dungeonManager;
    [SerializeField, Tooltip("Kritik hitstop çağrısı için Fx yöneticisi (boşsa Fx.Instance kullanılır).")]
    private Fx fxYoneticisi;
    [SerializeField, Tooltip("Kenar vinyeti ve Kırıntı uçuşu için HUD referansı (boşsa PrototipHud.Instance kullanılır).")]
    private PrototipHud hud;

    [Header("Parçacık Bütçesi")]
    [SerializeField, Min(64), Tooltip("Aynı anda sahnede bulunabilecek azami canlı parçacık sayısı (~400).")]
    private int toplamParcacikButcesi = 400;

    [Header("Kritik His")]
    [SerializeField, Tooltip("Kritik vuruşta hitstop zaman ölçeği.")]
    private float kritikHitstopOlcegi = 0.04f;
    [SerializeField, Tooltip("Kritik vuruşta hitstop süresi (gerçek saniye).")]
    private float kritikHitstopSuresi = 0.06f;
    [SerializeField, Tooltip("Kritik vuruşta hafif kamera sarsıntısı şiddeti.")]
    private float kritikSarsintiSiddet = 0.26f;
    [SerializeField, Tooltip("Kritik vuruşta kamera sarsıntısı süresi (saniye).")]
    private float kritikSarsintiSure = 0.18f;

    [Header("Normal ve Boss Sarsıntısı")]
    [SerializeField, Tooltip("Normal zar sonucunda hafif kamera sarsıntısı şiddeti.")]
    private float sonucSarsintiSiddet = 0.10f;
    [SerializeField, Tooltip("Normal zar sonucunda kamera sarsıntısı süresi (saniye).")]
    private float sonucSarsintiSure = 0.10f;
    [SerializeField, Tooltip("Boss ölümünde kamera sarsıntısı şiddeti.")]
    private float bossOlumSarsintiSiddet = 0.95f;
    [SerializeField, Tooltip("Boss ölümünde kamera sarsıntısı süresi (saniye).")]
    private float bossOlumSarsintiSure = 0.55f;
    [SerializeField, Tooltip("Boss faz geçişi şok dalgasında kamera sarsıntısı şiddeti.")]
    private float bossFazSarsintiSiddet = 0.65f;
    [SerializeField, Tooltip("Boss faz geçişi şok dalgasında kamera sarsıntısı süresi (saniye).")]
    private float bossFazSarsintiSure = 0.42f;
    [SerializeField, Tooltip("Oyuncu ölümünde zar kırılması kamera sarsıntısı şiddeti.")]
    private float oyuncuOlumSarsintiSiddet = 0.55f;
    [SerializeField, Tooltip("Oyuncu ölümünde zar kırılması kamera sarsıntısı süresi (saniye).")]
    private float oyuncuOlumSarsintiSure = 0.45f;
    [SerializeField, Tooltip("Tanrısal Zar parça yerleşiminde kamera sarsıntısı şiddeti.")]
    private float sunakSarsintiSiddet = 0.34f;
    [SerializeField, Tooltip("Tanrısal Zar parça yerleşiminde kamera sarsıntısı süresi (saniye).")]
    private float sunakSarsintiSure = 0.32f;

    [Header("Kaçınma Silueti")]
    [SerializeField, Min(0.05f), Tooltip("Kaçınma siluet izinin solma süresi (saniye).")]
    private float siluetSolmaSuresi = 0.25f;
    [SerializeField, Range(0.1f, 1f), Tooltip("Kaçınma siluetinin başlangıç saydamlığı.")]
    private float siluetBaslangicAlfa = 0.58f;

    // --- Havuz yapıları --------------------------------------------------

    private struct ParcacikHavuzu
    {
        public ParticleSystem[] Sistemler;
        public int Imlec;
    }

    private struct IsikSlotu
    {
        public GameObject Nesne;
        public Light Isik;
        public float BaslangicSiddet;
        public float ToplamSure;
        public float KalanSure;
        public bool Olceksiz;
        public bool Aktif;
    }

    private struct HalkaSlotu
    {
        public GameObject Nesne;
        public Transform Transform;
        public MeshRenderer Renderer;
        public Color Renk;
        public float BaslangicYaricap;
        public float BitisYaricap;
        public float Gecikme;
        public float ToplamSure;
        public float GecenSure;
        public bool Olceksiz;
        public bool Aktif;
    }

    private struct SutunSlotu
    {
        public GameObject Nesne;
        public Transform Transform;
        public MeshRenderer Renderer;
        public Color Renk;
        public float Genislik;
        public float Yukseklik;
        public float ToplamSure;
        public float GecenSure;
        public bool Olceksiz;
        public bool Aktif;
    }

    private struct GirdapSlotu
    {
        public ParticleSystem Sistem;
        public Transform Hedef;
        public Vector3 SonKonum;
        public float GecenSure;
        public float ToplamSure;
        public float YayinSuresi;
        public float YayinSayaci;
        public bool Aktif;
    }

    private struct SiluetSlotu
    {
        public GameObject Nesne;
        public Transform Transform;
        public MeshFilter MeshFilter;
        public MeshRenderer MeshRenderer;
        public Mesh PismisMesh;
        public float ToplamSure;
        public float GecenSure;
        public bool Aktif;
    }

    private struct EmilmeSlotu
    {
        public ParticleSystem Sistem;
        public Transform Hedef;
        public float GecenSure;
        public float ToplamSure;
        public bool Aktif;
    }

    // --- Çalışma zamanı üretilen dokular, materyaller ve kafesler --------
    private Texture2D yumusakDaireDoku;
    private Texture2D halkaDoku;
    private Texture2D isikSutunuDoku;
    private Material toplamaliParcacikMat;
    private Material alfaParcacikMat;
    private Material halkaMat;
    private Material sutunMat;
    private Material siluetMat;
    private Mesh yatayKareMesh;
    private Mesh caprazSutunMesh;
    private MaterialPropertyBlock ortakBlok;

    // --- Sabit boyutlu havuzlar (Update içinde sıfır tahsis) -------------
    private ParcacikHavuzu zarAtisHavuzu;
    private ParcacikHavuzu zarDonmeHavuzu;
    private ParcacikHavuzu zarSonucHavuzu;
    private ParcacikHavuzu kritikHavuzu;
    private ParcacikHavuzu catlakKirilmaHavuzu;
    private ParcacikHavuzu catlakSizmaHavuzu;
    private ParcacikHavuzu dusmanVurulmaHavuzu;
    private ParcacikHavuzu dusmanOlumHavuzu;
    private ParcacikHavuzu kirintiTozHavuzu;
    private ParcacikHavuzu kirintiPariltiHavuzu;
    private ParcacikHavuzu sandikAcilisHavuzu;
    private ParcacikHavuzu kapiAcilisHavuzu;
    private ParcacikHavuzu bossSokHavuzu;
    private ParcacikHavuzu bossOlumHavuzu;
    private ParcacikHavuzu oyuncuOlumZarHavuzu;
    private ParcacikHavuzu sunakPatlamaHavuzu;

    private ParticleSystem[] tumParcaciklar;
    private IsikSlotu[] isikHavuzu;
    private HalkaSlotu[] halkaHavuzu;
    private SutunSlotu[] sutunHavuzu;
    private SiluetSlotu[] siluetHavuzu;
    private EmilmeSlotu[] emilmeHavuzu;
    private GirdapSlotu[] girdapHavuzu;
    private ParticleSystem.Particle[] emilmeTampon;
    private ParticleSystem.Particle[] girdapTampon;

    private int isikImlec;
    private int halkaImlec;
    private int sutunImlec;
    private int siluetImlec;
    private int emilmeImlec;
    private int girdapImlec;
    private bool kuruldu;

    // =====================================================================
    // Yaşam Döngüsü
    // =====================================================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ReferanslariCoz();
        VarliklariUret();
        HavuzlariKur();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (siluetHavuzu != null)
        {
            for (int i = 0; i < siluetHavuzu.Length; i++)
            {
                if (siluetHavuzu[i].PismisMesh != null) Destroy(siluetHavuzu[i].PismisMesh);
            }
        }

        if (yatayKareMesh != null) Destroy(yatayKareMesh);
        if (caprazSutunMesh != null) Destroy(caprazSutunMesh);
        if (toplamaliParcacikMat != null) Destroy(toplamaliParcacikMat);
        if (alfaParcacikMat != null) Destroy(alfaParcacikMat);
        if (halkaMat != null) Destroy(halkaMat);
        if (sutunMat != null) Destroy(sutunMat);
        if (siluetMat != null) Destroy(siluetMat);
        if (yumusakDaireDoku != null) Destroy(yumusakDaireDoku);
        if (halkaDoku != null) Destroy(halkaDoku);
        if (isikSutunuDoku != null) Destroy(isikSutunuDoku);
    }

    private void Update()
    {
        if (!kuruldu) return;

        bool duraklatildi = GamePause.Paused;
        float dt = duraklatildi ? 0f : Time.deltaTime;
        float hamUdt = Time.unscaledDeltaTime;

        // Duraklatma sırasında yalnızca ölçeklenmemiş (ör. sandık açılış ışık sütunu/ışığı) yuvalar akar.
        GuncelleIsiklar(hamUdt, duraklatildi);
        GuncelleHalkalar(dt, hamUdt, duraklatildi);
        GuncelleSutunlar(dt, hamUdt, duraklatildi);

        if (!duraklatildi)
        {
            GuncelleSiluetler(dt);
            GuncelleEmilmeler(dt);
            GuncelleGirdaplar(dt);
            PasifParcaciklariKapat();
        }
    }

    // =====================================================================
    // Genel API (Oynat... imzaları)
    // =====================================================================

    /// <summary>1) Zar fırlatıldığında çıkış noktasında küçük altın kıvılcım ve hafif altın ışık oynatır.</summary>
    public void OynatZarAtis(Vector3 konum, Vector3 yon)
    {
        if (!kuruldu) return;

        ParticleSystem ps = HavuzdanAl(ref zarAtisHavuzu);
        if (ps != null)
        {
            Vector3 yatay = new Vector3(yon.x, 0f, yon.z);
            Quaternion rot = yatay.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(-yatay.normalized, Vector3.up)
                : Quaternion.identity;
            Atesle(ps, konum, rot, 6);
        }

        IsikPatlat(konum, AltinRenk, 2.2f, 3.2f, 0.10f);
    }

    /// <summary>1) Zar düşmanın başında dönerken etrafında küçük altın parıltılar üretir.</summary>
    public void OynatZarDonmeParilti(Vector3 konum)
    {
        if (!kuruldu) return;

        ParticleSystem ps = HavuzdanAl(ref zarDonmeHavuzu);
        if (ps != null)
        {
            Atesle(ps, konum, Quaternion.identity, 3);
        }
    }

    /// <summary>1) Zar sonucu belirlendiği anda küçük altın patlama ve kısa ışık oynatır.</summary>
    public void OynatZarSonuc(Vector3 konum, bool sarsintiUygula = true)
    {
        if (!kuruldu) return;

        ParticleSystem ps = HavuzdanAl(ref zarSonucHavuzu);
        if (ps != null)
        {
            Atesle(ps, konum, Quaternion.identity, 14);
        }

        IsikPatlat(konum, AltinRenk, 3.6f, 4.5f, 0.14f);

        if (sarsintiUygula)
        {
            KameraSars(sonucSarsintiSiddet, sonucSarsintiSure);
        }
    }

    /// <summary>
    /// 2) Kritik vuruş efekti: 0.06 sn hitstop (Fx üzerinden), hafif kamera sarsıntısı (unscaled),
    /// yoğun altın kıvılcım patlaması ve kısa altın ışık.
    /// </summary>
    public void OynatKritik(Vector3 konum)
    {
        if (!kuruldu) return;

        ParticleSystem ps = HavuzdanAl(ref kritikHavuzu);
        if (ps != null)
        {
            Atesle(ps, konum, Quaternion.identity, 26);
        }

        IsikPatlat(konum, AltinParlak, 6.2f, 6.8f, 0.20f);
        KameraSars(kritikSarsintiSiddet, kritikSarsintiSure);

        Fx aktifFx = fxYoneticisi != null ? fxYoneticisi : Fx.Instance;
        if (aktifFx != null)
        {
            aktifFx.HitStop(kritikHitstopOlcegi, kritikHitstopSuresi);
        }
    }

    /// <summary>
    /// 3) Kombo halkaları: ÇİFT (1 halka), SERİ (2 halka) veya ÜÇLÜ (3 halka)
    /// için giderek büyüyen altın halka dalgaları oynatır.
    /// </summary>
    public void OynatKombo(Vector3 konum, DiceComboKind tur)
    {
        if (!kuruldu || tur == DiceComboKind.None) return;

        Vector3 zeminKonum = new Vector3(konum.x, konum.y + 0.12f, konum.z);

        switch (tur)
        {
            case DiceComboKind.Pair:
                HalkaBaslat(zeminKonum, 0.45f, 2.4f, 0.42f, 0f, AltinRenk);
                IsikPatlat(zeminKonum + Vector3.up * 0.5f, AltinRenk, 3.0f, 4.6f, 0.18f);
                break;

            case DiceComboKind.Straight:
                HalkaBaslat(zeminKonum, 0.45f, 2.9f, 0.46f, 0f, AltinRenk);
                HalkaBaslat(zeminKonum + Vector3.up * 0.02f, 0.55f, 3.6f, 0.50f, 0.09f, AltinParlak);
                IsikPatlat(zeminKonum + Vector3.up * 0.5f, AltinParlak, 4.2f, 5.5f, 0.22f);
                KameraSars(0.14f, 0.12f);
                break;

            case DiceComboKind.Triple:
                HalkaBaslat(zeminKonum, 0.45f, 3.3f, 0.50f, 0f, AltinRenk);
                HalkaBaslat(zeminKonum + Vector3.up * 0.02f, 0.55f, 4.1f, 0.54f, 0.08f, AltinParlak);
                HalkaBaslat(zeminKonum + Vector3.up * 0.04f, 0.65f, 4.9f, 0.58f, 0.16f, AltinRenk);
                IsikPatlat(zeminKonum + Vector3.up * 0.6f, AltinParlak, 5.6f, 6.8f, 0.28f);
                KameraSars(0.22f, 0.16f);
                break;
        }
    }

    /// <summary>
    /// 4) Zar çatlaması efekti: kırılma parçaları, altın ışık sızması, kısa ışık ve
    /// HUD ekran kenarı kızarması (kenar vinyeti).
    /// </summary>
    public void OynatZarCatlama(Vector3 konum)
    {
        if (!kuruldu) return;

        ParticleSystem kirilma = HavuzdanAl(ref catlakKirilmaHavuzu);
        if (kirilma != null)
        {
            Atesle(kirilma, konum + Vector3.up * 0.2f, Quaternion.identity, 14);
        }

        ParticleSystem sizma = HavuzdanAl(ref catlakSizmaHavuzu);
        if (sizma != null)
        {
            Atesle(sizma, konum + Vector3.up * 0.15f, Quaternion.identity, 10);
        }

        IsikPatlat(konum + Vector3.up * 0.35f, AltinRenk, 4.2f, 5.0f, 0.28f);

        PrototipHud aktifHud = hud != null ? hud : PrototipHud.Instance;
        if (aktifHud != null)
        {
            aktifHud.FlashKenarVinyet();
        }
    }

    /// <summary>
    /// 4) Çatlak zar toplandığında parçacıkların oyuncuya doğru uçtuğu altın emilme efektini oynatır.
    /// </summary>
    public void OynatZarEmilme(Vector3 konum, Transform hedef)
    {
        if (!kuruldu || emilmeHavuzu == null || emilmeHavuzu.Length == 0) return;

        int indeks = emilmeImlec;
        emilmeImlec = (emilmeImlec + 1) % emilmeHavuzu.Length;

        EmilmeSlotu slot = emilmeHavuzu[indeks];
        if (slot.Sistem == null) return;

        int adet = ButceyeGoreAdet(16);
        if (adet <= 0) return;

        slot.Sistem.gameObject.SetActive(true);
        slot.Sistem.transform.SetPositionAndRotation(konum + Vector3.up * 0.2f, Quaternion.identity);
        slot.Sistem.Clear(false);
        slot.Sistem.Play(false);
        slot.Sistem.Emit(adet);

        slot.Hedef = hedef;
        slot.GecenSure = 0f;
        slot.ToplamSure = 0.50f;
        slot.Aktif = true;
        emilmeHavuzu[indeks] = slot;

        IsikPatlat(konum + Vector3.up * 0.35f, AltinParlak, 3.8f, 4.6f, 0.18f);
    }

    /// <summary>
    /// 5) Kaçınma (dash) sırasında oyuncunun mesh'lerinden havuzlu, yarı saydam altın-siyah
    /// anlık siluet kopyaları bırakır (0.25 sn içinde solar).
    /// </summary>
    public void OynatDashSiluet(MeshFilter[] statikFiltreler, SkinnedMeshRenderer[] iskeletRendererlar)
    {
        if (!kuruldu || siluetHavuzu == null || siluetHavuzu.Length == 0) return;

        float sure = Mathf.Max(0.05f, siluetSolmaSuresi);

        if (statikFiltreler != null)
        {
            for (int i = 0; i < statikFiltreler.Length; i++)
            {
                MeshFilter mf = statikFiltreler[i];
                if (mf == null || mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                SiluetSlotuKur(mf.sharedMesh, mf.transform, false, sure);
            }
        }

        if (iskeletRendererlar != null)
        {
            for (int i = 0; i < iskeletRendererlar.Length; i++)
            {
                SkinnedMeshRenderer smr = iskeletRendererlar[i];
                if (smr == null || !smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                SiluetSlotuKurIskelet(smr, sure);
            }
        }
    }

    /// <summary>
    /// 6) Düşman vurulduğunda mevcut beyaz parlamaya ek olarak beyaz + aktif diyar renginde
    /// küçük parçalar saçar.
    /// </summary>
    public void OynatDusmanVurulma(Vector3 konum)
    {
        if (!kuruldu) return;

        ParticleSystem ps = HavuzdanAl(ref dusmanVurulmaHavuzu);
        if (ps == null) return;

        Color diyarRengi = AktifDiyarRengi();
        ParticleSystem.MainModule ana = ps.main;
        ana.startColor = new ParticleSystem.MinMaxGradient(Color.white, diyarRengi);

        Atesle(ps, konum, Quaternion.identity, 10);
    }

    /// <summary>
    /// 6) Düşman ölümünde aktif diyar renginde dağılma parçaları, altın Kırıntı tozu ve
    /// kısa ömürlü diyar ışığı oynatır. Boss ölümünde büyük patlama (OynatBossOlum) çalışır.
    /// </summary>
    public void OynatDusmanOlum(Vector3 konum, bool bossMu = false)
    {
        if (!kuruldu) return;

        if (bossMu)
        {
            OynatBossOlum(konum);
            return;
        }

        Color diyarRengi = AktifDiyarRengi();

        ParticleSystem dagilma = HavuzdanAl(ref dusmanOlumHavuzu);
        if (dagilma != null)
        {
            Color koyuDiyar = Color.Lerp(diyarRengi, Color.black, 0.35f);
            ParticleSystem.MainModule ana = dagilma.main;
            ana.startColor = new ParticleSystem.MinMaxGradient(diyarRengi, koyuDiyar);
            ana.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 6.8f);
            ana.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);

            Atesle(dagilma, konum, Quaternion.identity, 18);
        }

        ParticleSystem toz = HavuzdanAl(ref kirintiTozHavuzu);
        if (toz != null)
        {
            Atesle(toz, konum, Quaternion.identity, 10);
        }

        IsikPatlat(konum, diyarRengi, 4.0f, 5.5f, 0.20f);
    }

    // =====================================================================
    // Çevre, Boss ve Oyun Akışı API (Görev 4b)
    // =====================================================================

    /// <summary>
    /// Sandık açılışı efekti: dikey şeffaf ışık sütunu, yükselen parıltılar,
    /// taban halkası ve kısa ömürlü nokta ışık (Lütuf paneli oyunu duraklatsa bile akar).
    /// </summary>
    public void OynatSandikAcilis(Vector3 konum, Color renk)
    {
        if (!kuruldu) return;

        Color sutunRenk = renk.a > 0.01f ? renk : AltinParlak;
        Color parlakRenk = Color.Lerp(sutunRenk, Color.white, 0.35f);

        SutunBaslat(konum + Vector3.up * 0.06f, 1.35f, 6.5f, 0.90f, sutunRenk, true);
        HalkaBaslat(konum + Vector3.up * 0.08f, 0.35f, 2.4f, 0.55f, 0f, parlakRenk, true);

        ParticleSystem ps = HavuzdanAl(ref sandikAcilisHavuzu);
        if (ps != null)
        {
            ParticleSystem.MainModule ana = ps.main;
            ana.startColor = new ParticleSystem.MinMaxGradient(parlakRenk, sutunRenk);
            Atesle(ps, konum + Vector3.up * 0.35f, Quaternion.identity, 16);
        }

        IsikPatlat(konum + Vector3.up * 1.15f, parlakRenk, 5.8f, 7.5f, 0.65f, true);
    }

    /// <summary>
    /// Kapı açılışı ve kapı üstü kader işaretinin parlaması:
    /// eşik noktasında açılış kıvılcımları, kader işareti üstünde sembol renginde parlama patlaması.
    /// </summary>
    public void OynatKapiAcilis(Vector3 kapiKonum, Vector3 isaretKonum, Color isaretRengi, bool isaretVar)
    {
        if (!kuruldu) return;

        Color acilisRengi = isaretVar ? isaretRengi : AktifDiyarRengi();
        Color parlak = Color.Lerp(acilisRengi, Color.white, 0.42f);

        ParticleSystem kapiPs = HavuzdanAl(ref kapiAcilisHavuzu);
        if (kapiPs != null)
        {
            ParticleSystem.MainModule ana = kapiPs.main;
            ana.startColor = new ParticleSystem.MinMaxGradient(parlak, acilisRengi);
            Atesle(kapiPs, kapiKonum + Vector3.up * 1.2f, Quaternion.identity, 14);
        }

        HalkaBaslat(kapiKonum + Vector3.up * 0.12f, 0.5f, 2.6f, 0.45f, 0f, acilisRengi, false);
        IsikPatlat(kapiKonum + Vector3.up * 1.4f, acilisRengi, 4.4f, 6.2f, 0.36f);

        if (isaretVar)
        {
            ParticleSystem isaretPs = HavuzdanAl(ref kapiAcilisHavuzu);
            if (isaretPs != null)
            {
                ParticleSystem.MainModule ana = isaretPs.main;
                ana.startColor = new ParticleSystem.MinMaxGradient(Color.white, acilisRengi);
                Atesle(isaretPs, isaretKonum, Quaternion.identity, 12);
            }

            IsikPatlat(isaretKonum, parlak, 5.2f, 5.6f, 0.42f);
        }
    }

    /// <summary>
    /// Boss faz geçişi şok dalgası: genişleyen çift halka, dairesel kıvılcım saçılımı,
    /// parlak nokta ışık ve ağır kamera sarsıntısı.
    /// </summary>
    public void OynatBossFazGecisi(Vector3 konum, Color renk)
    {
        if (!kuruldu) return;

        Color anaRenk = renk.a > 0.01f ? renk : AktifDiyarRengi();
        Color icRenk = Color.Lerp(anaRenk, Color.white, 0.45f);
        Vector3 zemin = new Vector3(konum.x, konum.y + 0.16f, konum.z);

        HalkaBaslat(zemin, 0.75f, 7.6f, 0.54f, 0f, icRenk, true);
        HalkaBaslat(zemin + Vector3.up * 0.04f, 1.0f, 9.6f, 0.66f, 0.09f, anaRenk, true);

        ParticleSystem sok = HavuzdanAl(ref bossSokHavuzu);
        if (sok != null)
        {
            ParticleSystem.MainModule ana = sok.main;
            ana.startColor = new ParticleSystem.MinMaxGradient(icRenk, anaRenk);
            Atesle(sok, konum + Vector3.up * 1.1f, Quaternion.identity, 24);
        }

        IsikPatlat(konum + Vector3.up * 1.5f, icRenk, 7.6f, 10.5f, 0.42f, true);
        KameraSars(bossFazSarsintiSiddet, bossFazSarsintiSure);
    }

    /// <summary>
    /// Boss ölümünde büyük patlama: 3 kademeli şok halkası, dikey ışık sütunu,
    /// yoğun çekirdek + enkaz + Kırıntı tozu parçacıkları, parlak ışık ve ağır sarsıntı.
    /// </summary>
    public void OynatBossOlum(Vector3 konum)
    {
        if (!kuruldu) return;

        Color diyarRengi = AktifDiyarRengi();
        Color parlakDiyar = Color.Lerp(diyarRengi, Color.white, 0.45f);
        Color koyuDiyar = Color.Lerp(diyarRengi, Color.black, 0.35f);
        Vector3 zemin = new Vector3(konum.x, Mathf.Max(0.12f, konum.y - 0.8f), konum.z);

        // 3 kademeli şok halkası (boss ölüm hitstop'unda da akıcı genişler).
        HalkaBaslat(zemin, 0.7f, 6.8f, 0.52f, 0f, Color.white, true);
        HalkaBaslat(zemin + Vector3.up * 0.03f, 0.9f, 9.6f, 0.66f, 0.08f, parlakDiyar, true);
        HalkaBaslat(zemin + Vector3.up * 0.06f, 1.1f, 12.0f, 0.78f, 0.16f, diyarRengi, true);

        // Kısa, güçlü dikey patlama sütunu.
        SutunBaslat(zemin, 2.2f, 9.0f, 0.72f, parlakDiyar, true);

        ParticleSystem patlama = HavuzdanAl(ref bossOlumHavuzu);
        if (patlama != null)
        {
            ParticleSystem.MainModule ana = patlama.main;
            ana.startColor = new ParticleSystem.MinMaxGradient(Color.white, diyarRengi);
            Atesle(patlama, konum, Quaternion.identity, 40);
        }

        ParticleSystem dagilma = HavuzdanAl(ref dusmanOlumHavuzu);
        if (dagilma != null)
        {
            ParticleSystem.MainModule ana = dagilma.main;
            ana.startColor = new ParticleSystem.MinMaxGradient(diyarRengi, koyuDiyar);
            ana.startSpeed = new ParticleSystem.MinMaxCurve(3.8f, 11.5f);
            ana.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            Atesle(dagilma, konum, Quaternion.identity, 28);
        }

        ParticleSystem toz = HavuzdanAl(ref kirintiTozHavuzu);
        if (toz != null)
        {
            Atesle(toz, konum, Quaternion.identity, 20);
        }

        IsikPatlat(konum + Vector3.up * 0.6f, parlakDiyar, 9.5f, 13.0f, 0.58f, true);
        KameraSars(bossOlumSarsintiSiddet, bossOlumSarsintiSure);
    }

    /// <summary>
    /// Oyuncu ölümü efekti: oyuncunun zar konumlarında kırılma parçaları saçar,
    /// solan kırılma halkası, kısa altın-kızıl ışık ve kamera sarsıntısı oynatır.
    /// </summary>
    public void OynatOyuncuOlum(Vector3 oyuncuKonum, IReadOnlyList<Dice> zarlar = null)
    {
        if (!kuruldu) return;

        int patlatilanZar = 0;
        if (zarlar != null)
        {
            int sinir = Mathf.Min(zarlar.Count, 5);
            for (int i = 0; i < sinir; i++)
            {
                Dice d = zarlar[i];
                if (d == null) continue;

                ParticleSystem parcaPs = HavuzdanAl(ref oyuncuOlumZarHavuzu);
                if (parcaPs != null)
                {
                    Atesle(parcaPs, d.transform.position + Vector3.up * 0.12f, Quaternion.identity, 10);
                    patlatilanZar++;
                }
            }
        }

        // Eldeki veya merkezdeki son kırılma patlaması (zar listesi boşsa daha yoğun).
        ParticleSystem merkezPs = HavuzdanAl(ref oyuncuOlumZarHavuzu);
        if (merkezPs != null)
        {
            int merkezAdet = patlatilanZar > 0 ? 14 : 26;
            Atesle(merkezPs, oyuncuKonum + Vector3.up * 1.0f, Quaternion.identity, merkezAdet);
        }

        ParticleSystem altinSizma = HavuzdanAl(ref catlakSizmaHavuzu);
        if (altinSizma != null)
        {
            Atesle(altinSizma, oyuncuKonum + Vector3.up * 0.9f, Quaternion.identity, 14);
        }

        Vector3 zemin = new Vector3(oyuncuKonum.x, oyuncuKonum.y + 0.14f, oyuncuKonum.z);
        HalkaBaslat(zemin, 0.45f, 4.4f, 0.55f, 0f, CatlakKizilParca, true);
        HalkaBaslat(zemin + Vector3.up * 0.03f, 0.35f, 3.2f, 0.45f, 0.06f, AltinRenk, true);

        IsikPatlat(oyuncuKonum + Vector3.up * 1.1f, AltinRenk, 5.5f, 7.5f, 0.48f, true);
        KameraSars(oyuncuOlumSarsintiSiddet, oyuncuOlumSarsintiSure);
    }

    /// <summary>
    /// Sığınak'a dönüş ("tanrının nefesi"): oyuncunun çevresinde yukarı sarmalayan
    /// altın toz girdabı, yumuşak altın zemin halkası ve sıcak ışık oynatır.
    /// </summary>
    public void OynatSiginakDonus(Transform oyuncuHedef)
    {
        if (!kuruldu || oyuncuHedef == null) return;

        Vector3 konum = oyuncuHedef.position;
        GirdapBaslat(oyuncuHedef, konum, 2.2f);
        HalkaBaslat(konum + Vector3.up * 0.10f, 0.55f, 3.2f, 0.95f, 0f, AltinParlak, false);
        IsikPatlat(konum + Vector3.up * 1.3f, AltinRenk, 4.4f, 7.2f, 1.35f);
    }

    /// <summary>
    /// Sığınak'taki Tanrısal Zar'a yeni parça yerleşince altın ışık patlaması:
    /// dikey altın sütun, çift genişleyen halka, parlak parçacık saçılımı ve nokta ışık.
    /// </summary>
    public void OynatSunakParcaPatlama(Vector3 konum)
    {
        if (!kuruldu) return;

        Vector3 taban = new Vector3(konum.x, Mathf.Max(0.10f, konum.y - 0.6f), konum.z);

        SutunBaslat(taban, 1.95f, 8.8f, 1.15f, AltinParlak, true);
        HalkaBaslat(taban + Vector3.up * 0.08f, 0.45f, 4.8f, 0.62f, 0f, AltinParlak, true);
        HalkaBaslat(taban + Vector3.up * 0.12f, 0.65f, 7.2f, 0.78f, 0.10f, AltinRenk, true);

        ParticleSystem patlama = HavuzdanAl(ref sunakPatlamaHavuzu);
        if (patlama != null)
        {
            Atesle(patlama, konum, Quaternion.identity, 34);
        }

        IsikPatlat(konum + Vector3.up * 0.4f, AltinParlak, 9.0f, 12.5f, 0.70f, true);
        KameraSars(sunakSarsintiSiddet, sunakSarsintiSure);
    }

    /// <summary>Kaçış sekansında Zar Ustası'nın belirme veya kaybolma parlamasını havuzdan oynatır.</summary>
    public void OynatUstaBelirme(Vector3 konum, Color renk)
    {
        if (!kuruldu) return;

        Color parlak = Color.Lerp(renk, Color.white, 0.35f);
        ParticleSystem ps = HavuzdanAl(ref kapiAcilisHavuzu);
        if (ps != null)
        {
            ParticleSystem.MainModule ana = ps.main;
            ana.startColor = new ParticleSystem.MinMaxGradient(parlak, renk);
            Atesle(ps, konum, Quaternion.identity, 16);
        }

        IsikPatlat(konum, parlak, 4.2f, 5.8f, 0.30f);
    }

    /// <summary>Kostüm değişiminde oyuncunun çevresinde kısa altın halka, parıltı ve ışık oynatır (duraklatmada da akar).</summary>
    public void OynatKostumDegisimi(Vector3 konum)
    {
        if (!kuruldu) return;

        Vector3 zemin = new Vector3(konum.x, konum.y + 0.12f, konum.z);
        HalkaBaslat(zemin, 0.35f, 2.25f, 0.48f, 0f, AltinParlak, true);
        HalkaBaslat(zemin + Vector3.up * 0.04f, 0.25f, 1.55f, 0.36f, 0.06f, AltinRenk, true);

        ParticleSystem ps = HavuzdanAl(ref sandikAcilisHavuzu);
        if (ps != null)
        {
            ParticleSystem.MainModule ana = ps.main;
            ana.startColor = new ParticleSystem.MinMaxGradient(AltinParlak, AltinRenk);
            Atesle(ps, konum + Vector3.up * 0.85f, Quaternion.identity, 16);
        }

        IsikPatlat(konum + Vector3.up * 1.15f, AltinParlak, 4.2f, 5.6f, 0.42f, true);
    }

    /// <summary>7) Yerde bekleyen Kırıntı kristali için hafif altın parıltı oynatır.</summary>
    public void OynatKirintiParilti(Vector3 konum)
    {
        if (!kuruldu) return;

        ParticleSystem ps = HavuzdanAl(ref kirintiPariltiHavuzu);
        if (ps != null)
        {
            Atesle(ps, konum + Vector3.up * 0.12f, Quaternion.identity, 5);
        }
    }

    /// <summary>
    /// 7) Toplanan Kırıntı için dünya konumundan HUD Kırıntı sayacına uçan
    /// havuzlu altın UI noktaları başlatır.
    /// </summary>
    public void OynatKirintiHudUcus(Vector3 dunyaKonumu, int adet = 3)
    {
        PrototipHud aktifHud = hud != null ? hud : PrototipHud.Instance;
        if (aktifHud != null)
        {
            aktifHud.KirintiNoktasiUcur(dunyaKonumu, adet);
        }
    }

    /// <summary>Havuzdan kısa ömürlü bir nokta ışığı patlatır (en fazla 4 aynı anda).</summary>
    public void IsikPatlat(Vector3 konum, Color renk, float siddet, float menzil, float sure, bool olceksiz = false)
    {
        if (!kuruldu || isikHavuzu == null || isikHavuzu.Length == 0) return;
        if (siddet <= 0f || sure <= 0f) return;

        // Önce boş bir yuva ara; hepsi doluysa sıradakini devral (en fazla 4 aktif ışık).
        int secilen = -1;
        for (int i = 0; i < isikHavuzu.Length; i++)
        {
            if (!isikHavuzu[i].Aktif)
            {
                secilen = i;
                break;
            }
        }

        if (secilen < 0)
        {
            secilen = isikImlec;
            isikImlec = (isikImlec + 1) % isikHavuzu.Length;
        }

        IsikSlotu slot = isikHavuzu[secilen];
        slot.Nesne.transform.position = konum;
        slot.Isik.color = renk;
        slot.Isik.intensity = siddet;
        slot.Isik.range = Mathf.Max(0.5f, menzil);
        slot.BaslangicSiddet = siddet;
        slot.ToplamSure = Mathf.Max(0.02f, sure);
        slot.KalanSure = slot.ToplamSure;
        slot.Olceksiz = olceksiz;
        slot.Aktif = true;
        if (!slot.Nesne.activeSelf) slot.Nesne.SetActive(true);
        isikHavuzu[secilen] = slot;
    }

    /// <summary>Aktif diyarın ışık rengini RealmData/DungeonManager üzerinden döner.</summary>
    public Color AktifDiyarRengi()
    {
        if (dungeonManager != null)
        {
            DungeonData aktifZindan = dungeonManager.CurrentDungeon;
            if (aktifZindan != null && aktifZindan.Realm != null)
            {
                return aktifZindan.Realm.LightColor;
            }

            RealmData[] diyarlar = dungeonManager.Realms;
            if (diyarlar != null && diyarlar.Length > 0 && diyarlar[0] != null)
            {
                return diyarlar[0].LightColor;
            }
        }

        return VarsayilanDiyarRengi;
    }

    // =====================================================================
    // Kurulum (Awake'te bir kez)
    // =====================================================================

    private void ReferanslariCoz()
    {
        if (havuzKoku == null) havuzKoku = transform;
        if (isoKamera == null) isoKamera = FindFirstObjectByType<IsometricCamera>();
        if (dungeonManager == null) dungeonManager = FindFirstObjectByType<DungeonManager>();
        if (fxYoneticisi == null) fxYoneticisi = Fx.Instance != null ? Fx.Instance : FindFirstObjectByType<Fx>();
        if (hud == null) hud = PrototipHud.Instance != null ? PrototipHud.Instance : FindFirstObjectByType<PrototipHud>();
    }

    private void VarliklariUret()
    {
        ortakBlok = new MaterialPropertyBlock();
        yumusakDaireDoku = YumusakDaireDokusuUret(64);
        halkaDoku = HalkaDokusuUret(128);
        isikSutunuDoku = IsikSutunuDokusuUret(64, 128);
        yatayKareMesh = YatayKareMeshUret();
        caprazSutunMesh = CaprazSutunMeshUret();

        toplamaliParcacikMat = ParcacikMateryaliUret("M_Vfx_Toplamali", yumusakDaireDoku, true);
        alfaParcacikMat = ParcacikMateryaliUret("M_Vfx_Alfa", yumusakDaireDoku, false);
        halkaMat = UnlitSaydamMateryalUret("M_Vfx_KomboHalka", halkaDoku, true, true);
        sutunMat = UnlitSaydamMateryalUret("M_Vfx_IsikSutunu", isikSutunuDoku, true, true);
        siluetMat = UnlitSaydamMateryalUret("M_Vfx_DashSiluet", null, false, false);
    }

    private void HavuzlariKur()
    {
        // Toplam eşzamanlı bütçe ~400 parçacık: her havuzun maxParticles ve yuva sayısı küçük tutulur.
        zarAtisHavuzu = ParcacikHavuzuKur("ZarAtis", 4, 10, toplamaliParcacikMat,
            minYasam: 0.14f, maxYasam: 0.26f, minHiz: 1.6f, maxHiz: 4.2f,
            minBoyut: 0.08f, maxBoyut: 0.16f, yercekimi: 0f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Cone, yaricap: 0.12f,
            uzat: true, sonBoyut: 0.1f);

        zarDonmeHavuzu = ParcacikHavuzuKur("ZarDonme", 5, 10, toplamaliParcacikMat,
            minYasam: 0.22f, maxYasam: 0.40f, minHiz: 0.35f, maxHiz: 1.2f,
            minBoyut: 0.07f, maxBoyut: 0.14f, yercekimi: -0.18f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.38f,
            uzat: false, sonBoyut: 0f);

        zarSonucHavuzu = ParcacikHavuzuKur("ZarSonuc", 5, 18, toplamaliParcacikMat,
            minYasam: 0.18f, maxYasam: 0.36f, minHiz: 2.2f, maxHiz: 5.8f,
            minBoyut: 0.10f, maxBoyut: 0.22f, yercekimi: 0.25f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.16f,
            uzat: true, sonBoyut: 0.05f);

        kritikHavuzu = ParcacikHavuzuKur("Kritik", 3, 30, toplamaliParcacikMat,
            minYasam: 0.24f, maxYasam: 0.48f, minHiz: 4.5f, maxHiz: 11.5f,
            minBoyut: 0.13f, maxBoyut: 0.30f, yercekimi: 0.35f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.20f,
            uzat: true, sonBoyut: 0.05f);

        catlakKirilmaHavuzu = ParcacikHavuzuKur("CatlakKirilma", 3, 18, alfaParcacikMat,
            minYasam: 0.32f, maxYasam: 0.60f, minHiz: 2.4f, maxHiz: 6.2f,
            minBoyut: 0.11f, maxBoyut: 0.22f, yercekimi: 1.45f,
            renkA: CatlakKoyuParca, renkB: CatlakKizilParca, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.18f,
            uzat: false, sonBoyut: 0.25f);

        catlakSizmaHavuzu = ParcacikHavuzuKur("CatlakSizma", 3, 14, toplamaliParcacikMat,
            minYasam: 0.45f, maxYasam: 0.80f, minHiz: 0.6f, maxHiz: 1.9f,
            minBoyut: 0.10f, maxBoyut: 0.20f, yercekimi: -0.45f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.22f,
            uzat: false, sonBoyut: 0f);

        dusmanVurulmaHavuzu = ParcacikHavuzuKur("DusmanVurulma", 6, 14, toplamaliParcacikMat,
            minYasam: 0.16f, maxYasam: 0.34f, minHiz: 2.2f, maxHiz: 6.0f,
            minBoyut: 0.09f, maxBoyut: 0.20f, yercekimi: 0.75f,
            renkA: Color.white, renkB: VarsayilanDiyarRengi, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.24f,
            uzat: true, sonBoyut: 0.1f);

        dusmanOlumHavuzu = ParcacikHavuzuKur("DusmanOlum", 4, 32, alfaParcacikMat,
            minYasam: 0.32f, maxYasam: 0.68f, minHiz: 2.4f, maxHiz: 6.8f,
            minBoyut: 0.10f, maxBoyut: 0.24f, yercekimi: 1.15f,
            renkA: VarsayilanDiyarRengi, renkB: Color.black, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.32f,
            uzat: false, sonBoyut: 0.15f);

        kirintiTozHavuzu = ParcacikHavuzuKur("KirintiTozu", 4, 20, toplamaliParcacikMat,
            minYasam: 0.45f, maxYasam: 0.85f, minHiz: 0.5f, maxHiz: 2.2f,
            minBoyut: 0.06f, maxBoyut: 0.14f, yercekimi: -0.22f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.35f,
            uzat: false, sonBoyut: 0f);

        kirintiPariltiHavuzu = ParcacikHavuzuKur("KirintiParilti", 4, 10, toplamaliParcacikMat,
            minYasam: 0.28f, maxYasam: 0.50f, minHiz: 0.25f, maxHiz: 0.95f,
            minBoyut: 0.06f, maxBoyut: 0.12f, yercekimi: -0.20f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.18f,
            uzat: false, sonBoyut: 0f);

        // Görev 4b: Çevre, boss ve oyun akışı havuzları (aynı ~400 bütçesini paylaşır).
        sandikAcilisHavuzu = ParcacikHavuzuKur("SandikAcilis", 2, 18, toplamaliParcacikMat,
            minYasam: 0.55f, maxYasam: 0.95f, minHiz: 1.6f, maxHiz: 3.8f,
            minBoyut: 0.08f, maxBoyut: 0.18f, yercekimi: -0.55f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Cone, yaricap: 0.35f,
            uzat: false, sonBoyut: 0f, olceksiz: true);

        kapiAcilisHavuzu = ParcacikHavuzuKur("KapiAcilis", 3, 18, toplamaliParcacikMat,
            minYasam: 0.32f, maxYasam: 0.62f, minHiz: 1.2f, maxHiz: 4.2f,
            minBoyut: 0.09f, maxBoyut: 0.22f, yercekimi: -0.25f,
            renkA: Color.white, renkB: AltinRenk, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.42f,
            uzat: true, sonBoyut: 0.05f);

        bossSokHavuzu = ParcacikHavuzuKur("BossSok", 2, 28, toplamaliParcacikMat,
            minYasam: 0.30f, maxYasam: 0.58f, minHiz: 6.5f, maxHiz: 13.5f,
            minBoyut: 0.14f, maxBoyut: 0.30f, yercekimi: 0.15f,
            renkA: Color.white, renkB: VarsayilanDiyarRengi, sekil: ParticleSystemShapeType.Circle, yaricap: 0.65f,
            uzat: true, sonBoyut: 0.05f, olceksiz: true);

        bossOlumHavuzu = ParcacikHavuzuKur("BossOlumPatlama", 2, 44, toplamaliParcacikMat,
            minYasam: 0.42f, maxYasam: 0.95f, minHiz: 5.0f, maxHiz: 16.0f,
            minBoyut: 0.18f, maxBoyut: 0.46f, yercekimi: 0.35f,
            renkA: Color.white, renkB: VarsayilanDiyarRengi, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.55f,
            uzat: true, sonBoyut: 0.05f, olceksiz: true);

        oyuncuOlumZarHavuzu = ParcacikHavuzuKur("OyuncuOlumZar", 4, 24, alfaParcacikMat,
            minYasam: 0.45f, maxYasam: 0.95f, minHiz: 2.6f, maxHiz: 7.4f,
            minBoyut: 0.10f, maxBoyut: 0.22f, yercekimi: 1.45f,
            renkA: AltinParlak, renkB: CatlakKizilParca, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.22f,
            uzat: false, sonBoyut: 0.20f);

        sunakPatlamaHavuzu = ParcacikHavuzuKur("SunakPatlama", 2, 36, toplamaliParcacikMat,
            minYasam: 0.55f, maxYasam: 1.15f, minHiz: 2.8f, maxHiz: 9.2f,
            minBoyut: 0.12f, maxBoyut: 0.28f, yercekimi: -0.35f,
            renkA: AltinParlak, renkB: AltinRenk, sekil: ParticleSystemShapeType.Sphere, yaricap: 0.38f,
            uzat: true, sonBoyut: 0.05f, olceksiz: true);

        EmilmeHavuzuKur(3);
        GirdapHavuzuKur(2);
        TumParcacikDizisiniTopla();
        IsikHavuzuKur(MaksAktifIsik);
        HalkaHavuzuKur(12);
        SutunHavuzuKur(4);
        // Elçi'nin 11 ayrı SkinnedMeshRenderer parçası 4-5 eşzamanlı kaçınma siluetinde çakışmasın diye 56 yuva ayrılır.
        SiluetHavuzuKur(56);

        kuruldu = true;
    }

    private ParcacikHavuzu ParcacikHavuzuKur(
        string ad,
        int yuvaSayisi,
        int maksParcacik,
        Material mat,
        float minYasam,
        float maxYasam,
        float minHiz,
        float maxHiz,
        float minBoyut,
        float maxBoyut,
        float yercekimi,
        Color renkA,
        Color renkB,
        ParticleSystemShapeType sekil,
        float yaricap,
        bool uzat,
        float sonBoyut,
        bool olceksiz = false)
    {
        GameObject grup = new GameObject("Havuz_" + ad);
        grup.transform.SetParent(havuzKoku, false);

        ParticleSystem[] dizi = new ParticleSystem[yuvaSayisi];
        for (int i = 0; i < yuvaSayisi; i++)
        {
            GameObject go = new GameObject(ad + "_" + i);
            go.transform.SetParent(grup.transform, false);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            // AddComponent anında sistem kendiliğinden oynar; ayar yapmadan önce durdur (duration uyarısını önler).
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule ana = ps.main;
            ana.loop = false;
            ana.playOnAwake = false;
            ana.duration = 1f;
            ana.simulationSpace = ParticleSystemSimulationSpace.World;
            ana.useUnscaledTime = olceksiz;
            ana.startLifetime = new ParticleSystem.MinMaxCurve(minYasam, maxYasam);
            ana.startSpeed = new ParticleSystem.MinMaxCurve(minHiz, maxHiz);
            ana.startSize = new ParticleSystem.MinMaxCurve(minBoyut, maxBoyut);
            ana.startColor = new ParticleSystem.MinMaxGradient(renkA, renkB);
            ana.gravityModifier = new ParticleSystem.MinMaxCurve(yercekimi);
            ana.maxParticles = maksParcacik;

            ParticleSystem.EmissionModule cikis = ps.emission;
            cikis.enabled = false;
            cikis.rateOverTime = 0f;

            ParticleSystem.ShapeModule sekilMod = ps.shape;
            sekilMod.enabled = true;
            sekilMod.shapeType = sekil;
            sekilMod.radius = yaricap;
            if (sekil == ParticleSystemShapeType.Cone)
            {
                sekilMod.angle = 28f;
                // Koni varsayılan olarak +Z bakar; yukarı fışkırması için X ekseninde -90° çevir.
                if (ad == "SandikAcilis")
                {
                    sekilMod.rotation = new Vector3(-90f, 0f, 0f);
                }
            }
            else if (sekil == ParticleSystemShapeType.Circle)
            {
                // Yatay şok dalgası düzlemi (XZ).
                sekilMod.rotation = new Vector3(90f, 0f, 0f);
            }

            ParticleSystem.ColorOverLifetimeModule solma = ps.colorOverLifetime;
            solma.enabled = true;
            solma.color = new ParticleSystem.MinMaxGradient(AlfaGradientUret(1f, 0f));

            ParticleSystem.SizeOverLifetimeModule boyutMod = ps.sizeOverLifetime;
            boyutMod.enabled = true;
            boyutMod.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, sonBoyut));

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = mat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.lightProbeUsage = LightProbeUsage.Off;
                psr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (uzat)
                {
                    psr.renderMode = ParticleSystemRenderMode.Stretch;
                    psr.lengthScale = 1.6f;
                    psr.velocityScale = 0.08f;
                }
                else
                {
                    psr.renderMode = ParticleSystemRenderMode.Billboard;
                }
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.SetActive(false);
            dizi[i] = ps;
        }

        return new ParcacikHavuzu { Sistemler = dizi, Imlec = 0 };
    }

    private void EmilmeHavuzuKur(int yuvaSayisi)
    {
        GameObject grup = new GameObject("Havuz_ZarEmilme");
        grup.transform.SetParent(havuzKoku, false);

        emilmeHavuzu = new EmilmeSlotu[yuvaSayisi];
        emilmeTampon = new ParticleSystem.Particle[EmilmeTamponBoyutu];

        for (int i = 0; i < yuvaSayisi; i++)
        {
            GameObject go = new GameObject("ZarEmilme_" + i);
            go.transform.SetParent(grup.transform, false);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            // AddComponent anında sistem kendiliğinden oynar; ayar yapmadan önce durdur (duration uyarısını önler).
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule ana = ps.main;
            ana.loop = false;
            ana.playOnAwake = false;
            ana.duration = 1f;
            ana.simulationSpace = ParticleSystemSimulationSpace.World;
            ana.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.55f);
            ana.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.4f);
            ana.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
            ana.startColor = new ParticleSystem.MinMaxGradient(AltinParlak, AltinRenk);
            ana.gravityModifier = 0f;
            ana.maxParticles = EmilmeTamponBoyutu;

            ParticleSystem.EmissionModule cikis = ps.emission;
            cikis.enabled = false;

            ParticleSystem.ShapeModule sekil = ps.shape;
            sekil.enabled = true;
            sekil.shapeType = ParticleSystemShapeType.Sphere;
            sekil.radius = 0.25f;

            ParticleSystem.ColorOverLifetimeModule solma = ps.colorOverLifetime;
            solma.enabled = true;
            solma.color = new ParticleSystem.MinMaxGradient(AlfaGradientUret(1f, 0.1f));

            ParticleSystem.SizeOverLifetimeModule boyut = ps.sizeOverLifetime;
            boyut.enabled = true;
            boyut.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f));

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = toplamaliParcacikMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.lightProbeUsage = LightProbeUsage.Off;
                psr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.SetActive(false);

            emilmeHavuzu[i] = new EmilmeSlotu { Sistem = ps };
        }
    }

    private void GirdapHavuzuKur(int yuvaSayisi)
    {
        GameObject grup = new GameObject("Havuz_SiginakGirdap");
        grup.transform.SetParent(havuzKoku, false);

        girdapHavuzu = new GirdapSlotu[yuvaSayisi];
        girdapTampon = new ParticleSystem.Particle[GirdapTamponBoyutu];

        for (int i = 0; i < yuvaSayisi; i++)
        {
            GameObject go = new GameObject("SiginakGirdap_" + i);
            go.transform.SetParent(grup.transform, false);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            // AddComponent anında sistem kendiliğinden oynar; ayar yapmadan önce durdur (duration uyarısını önler).
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule ana = ps.main;
            ana.loop = false;
            ana.playOnAwake = false;
            ana.duration = 2.5f;
            ana.simulationSpace = ParticleSystemSimulationSpace.World;
            ana.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
            ana.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            ana.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            ana.startColor = new ParticleSystem.MinMaxGradient(AltinParlak, AltinRenk);
            ana.gravityModifier = 0f;
            ana.maxParticles = GirdapTamponBoyutu;

            ParticleSystem.EmissionModule cikis = ps.emission;
            cikis.enabled = false;

            ParticleSystem.ShapeModule sekil = ps.shape;
            sekil.enabled = true;
            sekil.shapeType = ParticleSystemShapeType.Circle;
            sekil.radius = 1.45f;
            sekil.radiusThickness = 0.65f;
            sekil.rotation = new Vector3(90f, 0f, 0f);

            ParticleSystem.ColorOverLifetimeModule solma = ps.colorOverLifetime;
            solma.enabled = true;
            solma.color = new ParticleSystem.MinMaxGradient(AlfaGradientUret(0.95f, 0f));

            ParticleSystem.SizeOverLifetimeModule boyut = ps.sizeOverLifetime;
            boyut.enabled = true;
            boyut.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 0.1f));

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = toplamaliParcacikMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                psr.lightProbeUsage = LightProbeUsage.Off;
                psr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            go.SetActive(false);

            girdapHavuzu[i] = new GirdapSlotu { Sistem = ps };
        }
    }

    private void SutunHavuzuKur(int adet)
    {
        GameObject grup = new GameObject("Havuz_IsikSutunlari");
        grup.transform.SetParent(havuzKoku, false);

        sutunHavuzu = new SutunSlotu[adet];
        for (int i = 0; i < adet; i++)
        {
            GameObject go = new GameObject("IsikSutunu_" + i);
            go.transform.SetParent(grup.transform, false);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = caprazSutunMesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = sutunMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            go.SetActive(false);

            sutunHavuzu[i] = new SutunSlotu
            {
                Nesne = go,
                Transform = go.transform,
                Renderer = mr
            };
        }
    }

    private void TumParcacikDizisiniTopla()
    {
        int toplam =
            zarAtisHavuzu.Sistemler.Length +
            zarDonmeHavuzu.Sistemler.Length +
            zarSonucHavuzu.Sistemler.Length +
            kritikHavuzu.Sistemler.Length +
            catlakKirilmaHavuzu.Sistemler.Length +
            catlakSizmaHavuzu.Sistemler.Length +
            dusmanVurulmaHavuzu.Sistemler.Length +
            dusmanOlumHavuzu.Sistemler.Length +
            kirintiTozHavuzu.Sistemler.Length +
            kirintiPariltiHavuzu.Sistemler.Length +
            sandikAcilisHavuzu.Sistemler.Length +
            kapiAcilisHavuzu.Sistemler.Length +
            bossSokHavuzu.Sistemler.Length +
            bossOlumHavuzu.Sistemler.Length +
            oyuncuOlumZarHavuzu.Sistemler.Length +
            sunakPatlamaHavuzu.Sistemler.Length +
            emilmeHavuzu.Length +
            girdapHavuzu.Length;

        tumParcaciklar = new ParticleSystem[toplam];
        int k = 0;
        EkleDizi(zarAtisHavuzu.Sistemler, ref k);
        EkleDizi(zarDonmeHavuzu.Sistemler, ref k);
        EkleDizi(zarSonucHavuzu.Sistemler, ref k);
        EkleDizi(kritikHavuzu.Sistemler, ref k);
        EkleDizi(catlakKirilmaHavuzu.Sistemler, ref k);
        EkleDizi(catlakSizmaHavuzu.Sistemler, ref k);
        EkleDizi(dusmanVurulmaHavuzu.Sistemler, ref k);
        EkleDizi(dusmanOlumHavuzu.Sistemler, ref k);
        EkleDizi(kirintiTozHavuzu.Sistemler, ref k);
        EkleDizi(kirintiPariltiHavuzu.Sistemler, ref k);
        EkleDizi(sandikAcilisHavuzu.Sistemler, ref k);
        EkleDizi(kapiAcilisHavuzu.Sistemler, ref k);
        EkleDizi(bossSokHavuzu.Sistemler, ref k);
        EkleDizi(bossOlumHavuzu.Sistemler, ref k);
        EkleDizi(oyuncuOlumZarHavuzu.Sistemler, ref k);
        EkleDizi(sunakPatlamaHavuzu.Sistemler, ref k);

        for (int i = 0; i < emilmeHavuzu.Length; i++)
        {
            tumParcaciklar[k++] = emilmeHavuzu[i].Sistem;
        }

        for (int i = 0; i < girdapHavuzu.Length; i++)
        {
            tumParcaciklar[k++] = girdapHavuzu[i].Sistem;
        }
    }

    private void EkleDizi(ParticleSystem[] kaynak, ref int k)
    {
        for (int i = 0; i < kaynak.Length; i++)
        {
            tumParcaciklar[k++] = kaynak[i];
        }
    }

    private void IsikHavuzuKur(int adet)
    {
        GameObject grup = new GameObject("Havuz_NoktaIsiklar");
        grup.transform.SetParent(havuzKoku, false);

        isikHavuzu = new IsikSlotu[adet];
        for (int i = 0; i < adet; i++)
        {
            GameObject go = new GameObject("VfxIsik_" + i);
            go.transform.SetParent(grup.transform, false);

            Light isik = go.AddComponent<Light>();
            isik.type = LightType.Point;
            isik.shadows = LightShadows.None;
            isik.intensity = 0f;
            isik.range = 4f;
            go.SetActive(false);

            isikHavuzu[i] = new IsikSlotu
            {
                Nesne = go,
                Isik = isik
            };
        }
    }

    private void HalkaHavuzuKur(int adet)
    {
        GameObject grup = new GameObject("Havuz_KomboHalkalar");
        grup.transform.SetParent(havuzKoku, false);

        halkaHavuzu = new HalkaSlotu[adet];
        for (int i = 0; i < adet; i++)
        {
            GameObject go = new GameObject("KomboHalka_" + i);
            go.transform.SetParent(grup.transform, false);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = yatayKareMesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = halkaMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            go.SetActive(false);

            halkaHavuzu[i] = new HalkaSlotu
            {
                Nesne = go,
                Transform = go.transform,
                Renderer = mr
            };
        }
    }

    private void SiluetHavuzuKur(int adet)
    {
        GameObject grup = new GameObject("Havuz_DashSiluetler");
        grup.transform.SetParent(havuzKoku, false);

        siluetHavuzu = new SiluetSlotu[adet];
        for (int i = 0; i < adet; i++)
        {
            GameObject go = new GameObject("DashSiluet_" + i);
            go.transform.SetParent(grup.transform, false);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = siluetMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            Mesh pismis = new Mesh { name = "DashSiluetMesh_" + i };
            pismis.MarkDynamic();

            go.SetActive(false);

            siluetHavuzu[i] = new SiluetSlotu
            {
                Nesne = go,
                Transform = go.transform,
                MeshFilter = mf,
                MeshRenderer = mr,
                PismisMesh = pismis
            };
        }
    }

    // =====================================================================
    // Kare Başına Güncellemeler (sıfır tahsis)
    // =====================================================================

    private void GuncelleIsiklar(float udt, bool duraklatildi)
    {
        if (udt <= 0f || isikHavuzu == null) return;

        for (int i = 0; i < isikHavuzu.Length; i++)
        {
            if (!isikHavuzu[i].Aktif) continue;
            if (duraklatildi && !isikHavuzu[i].Olceksiz) continue;

            IsikSlotu slot = isikHavuzu[i];
            slot.KalanSure -= udt;
            if (slot.KalanSure <= 0f)
            {
                slot.Aktif = false;
                slot.Isik.intensity = 0f;
                slot.Nesne.SetActive(false);
            }
            else
            {
                float t = Mathf.Clamp01(slot.KalanSure / slot.ToplamSure);
                slot.Isik.intensity = slot.BaslangicSiddet * t * t;
            }

            isikHavuzu[i] = slot;
        }
    }

    private void GuncelleHalkalar(float dt, float udt, bool duraklatildi)
    {
        if (halkaHavuzu == null) return;

        for (int i = 0; i < halkaHavuzu.Length; i++)
        {
            if (!halkaHavuzu[i].Aktif) continue;

            HalkaSlotu slot = halkaHavuzu[i];
            if (duraklatildi && !slot.Olceksiz) continue;

            float adim = slot.Olceksiz ? udt : dt;
            if (adim <= 0f) continue;

            if (slot.Gecikme > 0f)
            {
                slot.Gecikme -= adim;
                if (slot.Gecikme <= 0f)
                {
                    slot.Renderer.enabled = true;
                }
                halkaHavuzu[i] = slot;
                continue;
            }

            slot.GecenSure += adim;
            if (slot.GecenSure >= slot.ToplamSure)
            {
                slot.Aktif = false;
                slot.Nesne.SetActive(false);
                halkaHavuzu[i] = slot;
                continue;
            }

            float t = Mathf.Clamp01(slot.GecenSure / slot.ToplamSure);
            float easeOut = 1f - (1f - t) * (1f - t);
            float cap = Mathf.Lerp(slot.BaslangicYaricap, slot.BitisYaricap, easeOut) * 2f;
            slot.Transform.localScale = new Vector3(cap, 1f, cap);

            Color renk = slot.Renk;
            renk.a = (1f - t) * (1f - t) * 0.92f;
            RenkBloguUygula(slot.Renderer, renk);

            halkaHavuzu[i] = slot;
        }
    }

    private void GuncelleSutunlar(float dt, float udt, bool duraklatildi)
    {
        if (sutunHavuzu == null) return;

        for (int i = 0; i < sutunHavuzu.Length; i++)
        {
            if (!sutunHavuzu[i].Aktif) continue;

            SutunSlotu slot = sutunHavuzu[i];
            if (duraklatildi && !slot.Olceksiz) continue;

            float adim = slot.Olceksiz ? udt : dt;
            if (adim <= 0f) continue;

            slot.GecenSure += adim;
            if (slot.GecenSure >= slot.ToplamSure)
            {
                slot.Aktif = false;
                slot.Nesne.SetActive(false);
                sutunHavuzu[i] = slot;
                continue;
            }

            float t = Mathf.Clamp01(slot.GecenSure / slot.ToplamSure);
            // İlk %18 sürede hızla yükselir, ardından yumuşakça daralıp solar.
            float yukselisT = Mathf.Clamp01(t / 0.18f);
            float yukselisEase = 1f - (1f - yukselisT) * (1f - yukselisT);
            float yukseklik = slot.Yukseklik * Mathf.Lerp(0.15f, 1f, yukselisEase);
            float genislikCarpan = t < 0.25f
                ? Mathf.Lerp(0.45f, 1.05f, t / 0.25f)
                : Mathf.Lerp(1.05f, 0.35f, (t - 0.25f) / 0.75f);
            float genislik = slot.Genislik * genislikCarpan;

            slot.Transform.localScale = new Vector3(genislik, yukseklik, genislik);
            slot.Transform.Rotate(Vector3.up, 26f * adim, Space.Self);

            float alfa = t < 0.14f
                ? (t / 0.14f)
                : Mathf.Pow(1f - Mathf.Clamp01((t - 0.14f) / 0.86f), 1.6f);
            Color renk = slot.Renk;
            renk.a = alfa * 0.72f;
            RenkBloguUygula(slot.Renderer, renk);

            sutunHavuzu[i] = slot;
        }
    }

    private void GuncelleGirdaplar(float dt)
    {
        if (dt <= 0f || girdapHavuzu == null) return;

        for (int i = 0; i < girdapHavuzu.Length; i++)
        {
            if (!girdapHavuzu[i].Aktif) continue;

            GirdapSlotu slot = girdapHavuzu[i];
            slot.GecenSure += dt;

            Vector3 merkez = slot.Hedef != null ? slot.Hedef.position : slot.SonKonum;
            slot.SonKonum = merkez;

            // İlk yarı boyunca yumuşak altın toz beslemesi sürer.
            if (slot.GecenSure < slot.YayinSuresi)
            {
                slot.YayinSayaci += dt;
                if (slot.YayinSayaci >= 0.08f)
                {
                    slot.YayinSayaci = 0f;
                    int eklenecek = ButceyeGoreAdet(2);
                    if (eklenecek > 0)
                    {
                        slot.Sistem.transform.position = merkez + Vector3.up * 0.15f;
                        slot.Sistem.Emit(eklenecek);
                    }
                }
            }

            int canli = slot.Sistem.GetParticles(girdapTampon);
            if ((canli <= 0 && slot.GecenSure >= slot.YayinSuresi) || slot.GecenSure >= slot.ToplamSure + 0.9f)
            {
                slot.Aktif = false;
                slot.Hedef = null;
                slot.Sistem.Clear(false);
                slot.Sistem.gameObject.SetActive(false);
                girdapHavuzu[i] = slot;
                continue;
            }

            // Her parçacığı oyuncunun çevresinde sarmal yörüngede yukarı taşır.
            const float acisalHiz = 4.2f; // rad/sn (~240 derece/sn)
            const float yukselmeHizi = 1.65f;
            float cosA = Mathf.Cos(acisalHiz * dt);
            float sinA = Mathf.Sin(acisalHiz * dt);
            float daralma = Mathf.Clamp01(1f - 0.35f * dt);

            for (int p = 0; p < canli; p++)
            {
                Vector3 pos = girdapTampon[p].position;
                float dx = pos.x - merkez.x;
                float dz = pos.z - merkez.z;

                float yeniDx = (dx * cosA - dz * sinA) * daralma;
                float yeniDz = (dx * sinA + dz * cosA) * daralma;

                pos.x = merkez.x + yeniDx;
                pos.z = merkez.z + yeniDz;
                pos.y += yukselmeHizi * dt;

                girdapTampon[p].position = pos;
                girdapTampon[p].velocity = Vector3.zero;
            }

            slot.Sistem.SetParticles(girdapTampon, canli);
            girdapHavuzu[i] = slot;
        }
    }

    private void GuncelleSiluetler(float dt)
    {
        if (dt <= 0f || siluetHavuzu == null) return;

        for (int i = 0; i < siluetHavuzu.Length; i++)
        {
            if (!siluetHavuzu[i].Aktif) continue;

            SiluetSlotu slot = siluetHavuzu[i];
            slot.GecenSure += dt;
            if (slot.GecenSure >= slot.ToplamSure)
            {
                slot.Aktif = false;
                slot.Nesne.SetActive(false);
                siluetHavuzu[i] = slot;
                continue;
            }

            float t = Mathf.Clamp01(slot.GecenSure / slot.ToplamSure);
            // Başlangıçta parlak altın-siyah, solarak koyu saydam siluete geçer.
            Color renk = Color.Lerp(SiluetAltin, SiluetSiyah, 0.38f + 0.52f * t);
            renk.a = siluetBaslangicAlfa * (1f - t) * (1f - t);
            RenkBloguUygula(slot.MeshRenderer, renk);

            siluetHavuzu[i] = slot;
        }
    }

    private void GuncelleEmilmeler(float dt)
    {
        if (dt <= 0f || emilmeHavuzu == null) return;

        for (int i = 0; i < emilmeHavuzu.Length; i++)
        {
            if (!emilmeHavuzu[i].Aktif) continue;

            EmilmeSlotu slot = emilmeHavuzu[i];
            slot.GecenSure += dt;

            int canli = slot.Sistem.GetParticles(emilmeTampon);
            if (canli <= 0 || slot.GecenSure >= slot.ToplamSure + 0.15f)
            {
                slot.Aktif = false;
                slot.Hedef = null;
                slot.Sistem.Clear(false);
                slot.Sistem.gameObject.SetActive(false);
                emilmeHavuzu[i] = slot;
                continue;
            }

            if (slot.Hedef != null)
            {
                Vector3 hedefKonum = slot.Hedef.position;
                float hizlanma = Mathf.Lerp(5f, 26f, Mathf.Clamp01(slot.GecenSure / 0.24f));
                float adim = hizlanma * dt;

                for (int p = 0; p < canli; p++)
                {
                    Vector3 fark = hedefKonum - emilmeTampon[p].position;
                    float kareMesafe = fark.sqrMagnitude;
                    if (kareMesafe <= 0.04f)
                    {
                        emilmeTampon[p].remainingLifetime = 0f;
                    }
                    else
                    {
                        float mesafe = Mathf.Sqrt(kareMesafe);
                        Vector3 yeniKonum = emilmeTampon[p].position + (fark / mesafe) * Mathf.Min(adim, mesafe);
                        emilmeTampon[p].position = yeniKonum;
                        emilmeTampon[p].velocity *= Mathf.Clamp01(1f - 6f * dt);
                    }
                }

                slot.Sistem.SetParticles(emilmeTampon, canli);
            }

            emilmeHavuzu[i] = slot;
        }
    }

    private void PasifParcaciklariKapat()
    {
        if (tumParcaciklar == null) return;

        for (int i = 0; i < tumParcaciklar.Length; i++)
        {
            ParticleSystem ps = tumParcaciklar[i];
            if (ps == null) continue;
            GameObject go = ps.gameObject;
            if (go.activeSelf && ps.particleCount == 0 && !EmilmeAktifMi(ps) && !GirdapAktifMi(ps))
            {
                go.SetActive(false);
            }
        }
    }

    private bool EmilmeAktifMi(ParticleSystem ps)
    {
        if (emilmeHavuzu == null) return false;
        for (int i = 0; i < emilmeHavuzu.Length; i++)
        {
            if (emilmeHavuzu[i].Aktif && emilmeHavuzu[i].Sistem == ps) return true;
        }
        return false;
    }

    private bool GirdapAktifMi(ParticleSystem ps)
    {
        if (girdapHavuzu == null) return false;
        for (int i = 0; i < girdapHavuzu.Length; i++)
        {
            if (girdapHavuzu[i].Aktif && girdapHavuzu[i].Sistem == ps) return true;
        }
        return false;
    }

    // =====================================================================
    // Havuz Yardımcıları ve Bütçe Koruyucu
    // =====================================================================

    private ParticleSystem HavuzdanAl(ref ParcacikHavuzu havuz)
    {
        if (havuz.Sistemler == null || havuz.Sistemler.Length == 0) return null;

        int adet = havuz.Sistemler.Length;
        for (int i = 0; i < adet; i++)
        {
            int idx = (havuz.Imlec + i) % adet;
            ParticleSystem aday = havuz.Sistemler[idx];
            if (aday != null && (!aday.gameObject.activeSelf || aday.particleCount == 0))
            {
                havuz.Imlec = (idx + 1) % adet;
                return aday;
            }
        }

        ParticleSystem secilen = havuz.Sistemler[havuz.Imlec];
        havuz.Imlec = (havuz.Imlec + 1) % adet;
        return secilen;
    }

    private void Atesle(ParticleSystem ps, Vector3 konum, Quaternion rotasyon, int istenenAdet)
    {
        int izinli = ButceyeGoreAdet(istenenAdet);
        if (izinli <= 0 || ps == null) return;

        GameObject go = ps.gameObject;
        if (!go.activeSelf) go.SetActive(true);
        ps.transform.SetPositionAndRotation(konum, rotasyon);
        if (!ps.isPlaying) ps.Play(false);
        ps.Emit(izinli);
    }

    private int ButceyeGoreAdet(int istenen)
    {
        if (istenen <= 0) return 0;

        int canli = 0;
        if (tumParcaciklar != null)
        {
            for (int i = 0; i < tumParcaciklar.Length; i++)
            {
                ParticleSystem ps = tumParcaciklar[i];
                if (ps != null && ps.gameObject.activeSelf)
                {
                    canli += ps.particleCount;
                }
            }
        }

        int kalan = Mathf.Max(0, toplamParcacikButcesi - canli);
        return Mathf.Min(istenen, kalan);
    }

    private void HalkaBaslat(Vector3 konum, float baslangicYaricap, float bitisYaricap, float sure, float gecikme, Color renk, bool olceksiz = false)
    {
        if (halkaHavuzu == null || halkaHavuzu.Length == 0) return;

        int indeks = halkaImlec;
        halkaImlec = (halkaImlec + 1) % halkaHavuzu.Length;

        HalkaSlotu slot = halkaHavuzu[indeks];
        slot.Transform.SetPositionAndRotation(konum, Quaternion.identity);
        float ilkCap = baslangicYaricap * 2f;
        slot.Transform.localScale = new Vector3(ilkCap, 1f, ilkCap);
        slot.BaslangicYaricap = baslangicYaricap;
        slot.BitisYaricap = bitisYaricap;
        slot.ToplamSure = Mathf.Max(0.05f, sure);
        slot.GecenSure = 0f;
        slot.Gecikme = Mathf.Max(0f, gecikme);
        slot.Renk = renk;
        slot.Olceksiz = olceksiz;
        slot.Aktif = true;

        Color ilkRenk = renk;
        ilkRenk.a = 0.92f;
        RenkBloguUygula(slot.Renderer, ilkRenk);

        slot.Nesne.SetActive(true);
        slot.Renderer.enabled = slot.Gecikme <= 0f;
        halkaHavuzu[indeks] = slot;
    }

    private void SutunBaslat(Vector3 konum, float genislik, float yukseklik, float sure, Color renk, bool olceksiz = false)
    {
        if (sutunHavuzu == null || sutunHavuzu.Length == 0) return;

        int indeks = sutunImlec;
        sutunImlec = (sutunImlec + 1) % sutunHavuzu.Length;

        SutunSlotu slot = sutunHavuzu[indeks];
        slot.Transform.SetPositionAndRotation(konum, Quaternion.Euler(0f, 45f, 0f));
        slot.Transform.localScale = new Vector3(genislik * 0.45f, yukseklik * 0.15f, genislik * 0.45f);
        slot.Genislik = Mathf.Max(0.2f, genislik);
        slot.Yukseklik = Mathf.Max(0.5f, yukseklik);
        slot.ToplamSure = Mathf.Max(0.1f, sure);
        slot.GecenSure = 0f;
        slot.Renk = renk;
        slot.Olceksiz = olceksiz;
        slot.Aktif = true;

        Color ilkRenk = renk;
        ilkRenk.a = 0.05f;
        RenkBloguUygula(slot.Renderer, ilkRenk);

        if (!slot.Nesne.activeSelf) slot.Nesne.SetActive(true);
        sutunHavuzu[indeks] = slot;
    }

    private void GirdapBaslat(Transform hedef, Vector3 baslangicKonum, float toplamSure)
    {
        if (girdapHavuzu == null || girdapHavuzu.Length == 0) return;

        int indeks = girdapImlec;
        girdapImlec = (girdapImlec + 1) % girdapHavuzu.Length;

        GirdapSlotu slot = girdapHavuzu[indeks];
        if (slot.Sistem == null) return;

        int ilkAdet = ButceyeGoreAdet(24);
        if (ilkAdet <= 0) return;

        slot.Sistem.gameObject.SetActive(true);
        slot.Sistem.transform.SetPositionAndRotation(baslangicKonum + Vector3.up * 0.15f, Quaternion.identity);
        slot.Sistem.Clear(false);
        slot.Sistem.Play(false);
        slot.Sistem.Emit(ilkAdet);

        slot.Hedef = hedef;
        slot.SonKonum = baslangicKonum;
        slot.GecenSure = 0f;
        slot.ToplamSure = Mathf.Max(0.5f, toplamSure);
        slot.YayinSuresi = slot.ToplamSure * 0.45f;
        slot.YayinSayaci = 0f;
        slot.Aktif = true;
        girdapHavuzu[indeks] = slot;
    }

    private void SiluetSlotuKur(Mesh mesh, Transform kaynak, bool pismisKullan, float sure)
    {
        int indeks = siluetImlec;
        siluetImlec = (siluetImlec + 1) % siluetHavuzu.Length;

        SiluetSlotu slot = siluetHavuzu[indeks];
        slot.MeshFilter.sharedMesh = pismisKullan ? slot.PismisMesh : mesh;
        slot.Transform.SetPositionAndRotation(kaynak.position, kaynak.rotation);
        slot.Transform.localScale = kaynak.lossyScale;
        slot.ToplamSure = sure;
        slot.GecenSure = 0f;
        slot.Aktif = true;

        Color ilk = Color.Lerp(SiluetAltin, SiluetSiyah, 0.38f);
        ilk.a = siluetBaslangicAlfa;
        RenkBloguUygula(slot.MeshRenderer, ilk);

        if (!slot.Nesne.activeSelf) slot.Nesne.SetActive(true);
        siluetHavuzu[indeks] = slot;
    }

    private void SiluetSlotuKurIskelet(SkinnedMeshRenderer smr, float sure)
    {
        int indeks = siluetImlec;
        siluetImlec = (siluetImlec + 1) % siluetHavuzu.Length;

        SiluetSlotu slot = siluetHavuzu[indeks];
        slot.PismisMesh.Clear();
        smr.BakeMesh(slot.PismisMesh);
        slot.MeshFilter.sharedMesh = slot.PismisMesh;

        Transform kaynak = smr.transform;
        slot.Transform.SetPositionAndRotation(kaynak.position, kaynak.rotation);
        slot.Transform.localScale = Vector3.one;
        slot.ToplamSure = sure;
        slot.GecenSure = 0f;
        slot.Aktif = true;

        Color ilk = Color.Lerp(SiluetAltin, SiluetSiyah, 0.38f);
        ilk.a = siluetBaslangicAlfa;
        RenkBloguUygula(slot.MeshRenderer, ilk);

        if (!slot.Nesne.activeSelf) slot.Nesne.SetActive(true);
        siluetHavuzu[indeks] = slot;
    }

    private void KameraSars(float siddet, float sure)
    {
        if (isoKamera != null)
        {
            isoKamera.Sars(siddet, sure);
        }
    }

    private void RenkBloguUygula(Renderer r, Color renk)
    {
        if (r == null) return;
        ortakBlok.Clear();
        ortakBlok.SetColor(BaseColorId, renk);
        ortakBlok.SetColor(LegacyColorId, renk);
        r.SetPropertyBlock(ortakBlok);
    }

    // =====================================================================
    // Prosedürel Doku, Materyal ve Kafes Üreticileri
    // =====================================================================

    private static Texture2D YumusakDaireDokusuUret(int boyut)
    {
        Texture2D doku = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            name = "T_Vfx_YumusakDaire",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float yarim = (boyut - 1) * 0.5f;
        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                float dx = (x - yarim) / yarim;
                float dy = (y - yarim) / yarim;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float t = Mathf.Clamp01(1f - r);
                float alfa = t * t * (3f - 2f * t);
                doku.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        doku.Apply(false, true);
        return doku;
    }

    private static Texture2D HalkaDokusuUret(int boyut)
    {
        Texture2D doku = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false)
        {
            name = "T_Vfx_KomboHalka",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        float yarim = (boyut - 1) * 0.5f;
        const float merkezYaricap = 0.80f;
        const float yariKalinlik = 0.085f;
        float yumusatma = 4f / boyut;

        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                float dx = (x - yarim) / yarim;
                float dy = (y - yarim) / yarim;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float uzaklik = Mathf.Abs(r - merkezYaricap);
                float t = Mathf.Clamp01((uzaklik - (yariKalinlik - yumusatma)) / (2f * yumusatma));
                float halkaAlfa = 1f - t * t * (3f - 2f * t);

                // İç tarafa doğru çok hafif yumuşak parıltı kuyruğu.
                float icHale = r < merkezYaricap ? Mathf.Clamp01(1f - (merkezYaricap - r) / 0.28f) * 0.28f : 0f;
                float alfa = Mathf.Clamp01(Mathf.Max(halkaAlfa, icHale));
                doku.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        doku.Apply(false, true);
        return doku;
    }

    private static Mesh YatayKareMeshUret()
    {
        Mesh mesh = new Mesh { name = "VfxYatayKare" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, 0f, -0.5f),
            new Vector3( 0.5f, 0f, -0.5f),
            new Vector3( 0.5f, 0f,  0.5f),
            new Vector3(-0.5f, 0f,  0.5f)
        };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Her kamera açısından hacimli okunan, birbirini dik kesen iki dikey dikdörtgenden oluşan
    /// ışık sütunu kafesi üretir (Y = 0..1 arası, X/Z = -0.5..0.5).
    /// </summary>
    private static Mesh CaprazSutunMeshUret()
    {
        Mesh mesh = new Mesh { name = "VfxCaprazSutun" };
        mesh.vertices = new[]
        {
            // Birinci dikey düzlem (XY)
            new Vector3(-0.5f, 0f, 0f),
            new Vector3( 0.5f, 0f, 0f),
            new Vector3( 0.5f, 1f, 0f),
            new Vector3(-0.5f, 1f, 0f),
            // İkinci dikey düzlem (ZY)
            new Vector3(0f, 0f, -0.5f),
            new Vector3(0f, 0f,  0.5f),
            new Vector3(0f, 1f,  0.5f),
            new Vector3(0f, 1f, -0.5f)
        };
        mesh.normals = new[]
        {
            Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
            Vector3.right,   Vector3.right,   Vector3.right,   Vector3.right
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
        };
        mesh.triangles = new[]
        {
            0, 2, 1, 0, 3, 2,
            4, 6, 5, 4, 7, 6
        };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Yatayda merkezde parlak ve kenarlara yumuşak eriyen, dikeyde altta hafif yumuşak
    /// ve üstte tamamen saydamlaşan ışık sütunu dokusu üretir.
    /// </summary>
    private static Texture2D IsikSutunuDokusuUret(int genislik, int yukseklik)
    {
        Texture2D doku = new Texture2D(genislik, yukseklik, TextureFormat.RGBA32, false)
        {
            name = "T_Vfx_IsikSutunu",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        for (int y = 0; y < yukseklik; y++)
        {
            float v = (float)y / (yukseklik - 1);
            float altGecis = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.10f));
            float ustSolma = Mathf.Pow(1f - v, 1.35f);
            float dikey = altGecis * ustSolma;

            for (int x = 0; x < genislik; x++)
            {
                float u = (float)x / (genislik - 1);
                float merkezUzaklik = Mathf.Abs(u * 2f - 1f);
                float yatay = Mathf.Clamp01(1f - merkezUzaklik);
                yatay = yatay * yatay;
                // Ortada ince parlak çekirdek çizgisi.
                float cekirdek = Mathf.Pow(Mathf.Clamp01(1f - merkezUzaklik * 2.2f), 2f) * 0.55f;
                float alfa = Mathf.Clamp01((yatay + cekirdek) * dikey);
                doku.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        doku.Apply(false, true);
        return doku;
    }

    private static Material ParcacikMateryaliUret(string ad, Texture2D doku, bool toplamali)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material mat = new Material(shader) { name = ad };
        if (doku != null)
        {
            if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, doku);
            if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, doku);
        }

        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
        if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, Color.white);
        if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);
        if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 0f);
        if (mat.HasProperty(AlphaClipId)) mat.SetFloat(AlphaClipId, 0f);

        if (toplamali)
        {
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 2f);
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.One);
        }
        else
        {
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 0f);
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(SrcBlendAlphaId)) mat.SetFloat(SrcBlendAlphaId, (float)BlendMode.One);
            if (mat.HasProperty(DstBlendAlphaId)) mat.SetFloat(DstBlendAlphaId, (float)BlendMode.OneMinusSrcAlpha);
        }

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    private static Material UnlitSaydamMateryalUret(string ad, Texture2D doku, bool toplamali, bool ciftYuzlu)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material mat = new Material(shader) { name = ad };
        if (doku != null)
        {
            if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, doku);
            if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, doku);
        }

        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
        if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, Color.white);
        if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);
        if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 0f);
        if (mat.HasProperty(AlphaClipId)) mat.SetFloat(AlphaClipId, 0f);
        if (mat.HasProperty(CullId)) mat.SetFloat(CullId, ciftYuzlu ? (float)CullMode.Off : (float)CullMode.Back);

        if (toplamali)
        {
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 2f);
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.One);
        }
        else
        {
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 0f);
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty(SrcBlendAlphaId)) mat.SetFloat(SrcBlendAlphaId, (float)BlendMode.One);
            if (mat.HasProperty(DstBlendAlphaId)) mat.SetFloat(DstBlendAlphaId, (float)BlendMode.OneMinusSrcAlpha);
        }

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    private static Gradient AlfaGradientUret(float basAlfa, float sonAlfa)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(basAlfa, 0f), new GradientAlphaKey(sonAlfa, 1f) });
        return g;
    }
}
