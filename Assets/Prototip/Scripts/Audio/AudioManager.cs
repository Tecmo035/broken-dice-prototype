using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>Oyun içi tüm ses efektlerinin kimlikleri (İmza klipleri + sentezlenenler).</summary>
public enum SesId
{
    // --- İmza klipleri (Assets/Prototip/Audio/Imza, atanmamışsa sentez yedeği çalar) ---
    ZarTikirti = 0,
    ZarCatlama = 1,
    Kritik = 2,
    Kombo = 3,
    KirintiToplama = 4,
    SiginagaDonus = 5,
    BossGiris = 6,

    // --- Arayüz ve paneller ---
    UiTiklama = 7,
    UiHover = 8,
    PanelAcilis = 9,
    PanelKapanis = 10,

    // --- Hareket ve savaş ---
    DashWhoosh = 11,
    DusmanVurusu = 12,
    DusmanOlumu = 13,
    DusmanSaldiriUyari = 14,
    ZarDonus = 15,
    ZarSonucTik = 16,
    ZarCatlakToplama = 17,
    OyuncuOlumu = 18,
    BossSaldiri = 19,

    // --- Ödül, çevre ve NPC ---
    SandikAcilis = 20,
    KapiAcilis = 21,
    LutufSecimi = 22,
    SatinAlma = 23,
    KaderIsaretiParilti = 24,
    NpcMirilti1 = 25,
    NpcMirilti2 = 26,
    NpcMirilti3 = 27,
    SunakParcaYerlesim = 28
}

/// <summary>Oyun alanlarının döngülü ambiyans türleri.</summary>
public enum AmbiyansTuru
{
    Yok = 0,
    Siginak = 1,
    Mahzen = 2,
    CurukOrman = 3
}

/// <summary>
/// Oyunun merkezi ses yöneticisi (Singleton, DontDestroyOnLoad, ilk erişimde kendini kurar).
/// SFX için 16 adet havuzlanmış AudioSource, ambiyans ve müzik için ayrı çapraz geçişli kaynaklar tutar.
/// AudioMixer varsa exposed parametreleri (SfxVol, MuzikVol, AmbVol) kullanır; yoksa veya parametre
/// erişilemezse AudioSource.volume çarpanlarıyla grup ses düzeylerini kesintisiz yönetir.
/// Update içinde GC tahsisi veya Find/GetComponent yapılmaz.
/// </summary>
public class AudioManager : MonoBehaviour
{
    /// <summary>Tanımlı <see cref="SesId"/> sayısı.</summary>
    public const int SesIdSayisi = 29;

    public const string SfxMikserParametresi = "SfxVol";
    public const string MuzikMikserParametresi = "MuzikVol";
    public const string AmbiyansMikserParametresi = "AmbVol";

    private static AudioManager instance;
    private static bool uygulamaKapaniyor;

    /// <summary>AudioManager örneği zaten sahnede/bellekte kurulu mu?</summary>
    public static bool MevcutMu => instance != null;

    /// <summary>Tekil AudioManager örneği. İlk erişimde sahnede yoksa kendini kurar.</summary>
    public static AudioManager Instance
    {
        get
        {
            if (uygulamaKapaniyor) return null;
            if (instance != null) return instance;

            AudioManager mevcut = FindFirstObjectByType<AudioManager>();
            if (mevcut != null)
            {
                instance = mevcut;
                return instance;
            }

            GameObject kok = new GameObject("AudioManager");
            instance = kok.AddComponent<AudioManager>();
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        instance = null;
        uygulamaKapaniyor = false;
    }

    [Header("Ses Mikseri (İsteğe Bağlı — Yoksa Yazılımsal Yedek Çalışır)")]
    [SerializeField, Tooltip("Ana AudioMixer varlığı.")]
    private AudioMixer sesMikseri;
    [SerializeField, Tooltip("SFX çıkış grubu.")]
    private AudioMixerGroup sfxGrubu;
    [SerializeField, Tooltip("Müzik çıkış grubu.")]
    private AudioMixerGroup muzikGrubu;
    [SerializeField, Tooltip("Ambiyans çıkış grubu.")]
    private AudioMixerGroup ambiyansGrubu;

    [Header("İmza Klipleri (Editör Kurucusu Atar; Boşsa Sentez Yedeği Çalar)")]
    [SerializeField, Tooltip("Zar fırlatma tıkırtısı (SFX_ZarTikirti).")]
    private AudioClip imzaZarTikirti;
    [SerializeField, Tooltip("Zar fırlatma ek varyasyonları (ZarAtis_v2..v4); imzaZarTikirti ile birlikte rastgele seçilir.")]
    private AudioClip[] zarAtisVaryasyonlari;
    [SerializeField, Tooltip("Zar çatlama sesi (SFX_ZarCatlama).")]
    private AudioClip imzaZarCatlama;
    [SerializeField, Tooltip("Kritik vuruş sesi (SFX_Kritik).")]
    private AudioClip imzaKritik;
    [SerializeField, Tooltip("Kombo sesi (SFX_Kombo).")]
    private AudioClip imzaKombo;
    [SerializeField, Tooltip("Kader Kırıntısı toplama sesi (SFX_KirintiToplama).")]
    private AudioClip imzaKirintiToplama;
    [SerializeField, Tooltip("Sığınak'a dönüş sesi (SFX_SiginagaDonus).")]
    private AudioClip imzaSiginagaDonus;
    [SerializeField, Tooltip("Boss giriş kartı sesi (SFX_BossGiris).")]
    private AudioClip imzaBossGiris;
    [SerializeField, Tooltip("Çürük Orman döngülü ambiyansı (AMB_Orman).")]
    private AudioClip imzaAmbiyansOrman;

    [Header("Havuz ve 3B Ayarları")]
    [SerializeField, Min(4), Tooltip("SFX için havuzda oluşturulacak AudioSource sayısı.")]
    private int sfxHavuzBoyutu = 16;
    [SerializeField, Range(0f, 1f), Tooltip("Konumlu (3B) SFX çağrılarında uzamsal karışım oranı (izometrik kamera için ~0.55 idealdir).")]
    private float sfx3DKarisim = 0.55f;
    [SerializeField, Min(1f), Tooltip("3B seslerin tam şiddette duyulduğu en yakın mesafe.")]
    private float sfx3DMinMesafe = 26f;
    [SerializeField, Min(5f), Tooltip("3B seslerin tamamen sönümlendiği en uzak mesafe.")]
    private float sfx3DMaksMesafe = 78f;

    [Header("Çeşitlilik ve Geçiş")]
    [SerializeField, Range(0f, 0.25f), Tooltip("Tekrarlanan seslerde rastgele perde sapması (±%6).")]
    private float perdeSapmasi = 0.06f;
    [SerializeField, Range(0f, 0.25f), Tooltip("Tekrarlanan seslerde rastgele ses düzeyi sapması (±%10).")]
    private float hacimSapmasi = 0.10f;
    [SerializeField, Range(0f, 1f), Tooltip("Ambiyans temel ses düzeyi.")]
    private float ambiyansTemelHacim = 0.42f;
    [SerializeField, Min(0.05f), Tooltip("Ambiyanslar arası çapraz geçiş süresi (saniye).")]
    private float ambiyansGecisSuresi = 0.85f;

    private struct SfxYuvasi
    {
        public AudioSource Kaynak;
        public float TemelHacim;
        public float BaslamaZamani;
    }

    // Kenney (CC0) klipleri: Resources/Ses/<SesId>/ klasöründen tembel yüklenir, yoksa sentez yedeği çalar.
    private AudioClip[][] kenneyKlipleri;
    private bool[] kenneyArandi;
    private int[] kenneySonSecim;
    private int zarAtisSonSecim = -1;

    // Klip başına hesaplanan seviye dengeleme çarpanı (aktif RMS'e göre yalnızca kısma yapılır).
    private readonly System.Collections.Generic.Dictionary<AudioClip, float> seviyeCarpanlari =
        new System.Collections.Generic.Dictionary<AudioClip, float>(48);

    private SfxYuvasi[] sfxHavuzu;
    private float[] sonCalmaZamani;
    private float[] beklemeSureleri;

    private AudioSource ambiyansA;
    private AudioSource ambiyansB;
    private bool ambiyansAAktif = true;
    private AmbiyansTuru aktifAmbiyans = AmbiyansTuru.Yok;
    private float ambiyansGecisOrani = 1f;
    private float ambiyansGecisHizi = 1f;

    private AudioSource muzikA;
    private AudioSource muzikB;
    private bool muzikAAktif = true;
    private float muzikHedefHacim = 0.65f;
    private float muzikGecisOrani = 1f;
    private float muzikGecisHizi = 1f;

    private bool sfxMikserEtkin;
    private bool muzikMikserEtkin;
    private bool ambiyansMikserEtkin;
    private float sfxGrupCarpani = 1f;
    private float muzikGrupCarpani = 1f;
    private float ambiyansGrupCarpani = 1f;
    private bool kuruldu;

    // =====================================================================
    // Genel Statik API
    // =====================================================================

    /// <summary>Belirtilen sesi 2B (konum null) ya da 3B (konum dolu) olarak havuzdan çalar.</summary>
    public static void Cal(SesId id, Vector3? konum = null, float hacim = 1f)
    {
        AudioManager yonetici = Instance;
        if (yonetici == null) return;
        yonetici.Oynat(id, konum, hacim, 1f);
    }

    /// <summary>Belirtilen sesi özel temel perde çarpanıyla çalar.</summary>
    public static void Cal(SesId id, Vector3? konum, float hacim, float temelPerde)
    {
        AudioManager yonetici = Instance;
        if (yonetici == null) return;
        yonetici.Oynat(id, konum, hacim, temelPerde);
    }

    /// <summary>NPC rolüne göre farklı temel perdede üç mırıltı varyasyonundan birini çalar.</summary>
    public static void NpcMiriltiCal(NpcRole rol, Vector3? konum = null, float hacim = 0.85f)
    {
        AudioManager yonetici = Instance;
        if (yonetici == null) return;

        int secim = UnityEngine.Random.Range(0, 3);
        SesId id = secim == 0 ? SesId.NpcMirilti1 : (secim == 1 ? SesId.NpcMirilti2 : SesId.NpcMirilti3);
        float perde = NpcTemelPerdesi(rol);
        yonetici.Oynat(id, konum, hacim, perde);
    }

    /// <summary>Ambiyansı diyar verisine göre değiştirir (null = Sığınak, 0 = Mahzen, 1 = Çürük Orman).</summary>
    public static void AmbiyansDegistir(RealmData diyar)
    {
        if (diyar == null)
        {
            AmbiyansDegistir(AmbiyansTuru.Siginak);
            return;
        }

        AmbiyansDegistir(diyar.RealmIndex == 1 ? AmbiyansTuru.CurukOrman : AmbiyansTuru.Mahzen);
    }

    /// <summary>Ambiyansı diyar indeksine göre değiştirir (-1 = Sığınak, 0 = Mahzen, 1 = Çürük Orman).</summary>
    public static void AmbiyansDegistir(int diyarIndeksi)
    {
        if (diyarIndeksi < 0) AmbiyansDegistir(AmbiyansTuru.Siginak);
        else if (diyarIndeksi == 1) AmbiyansDegistir(AmbiyansTuru.CurukOrman);
        else AmbiyansDegistir(AmbiyansTuru.Mahzen);
    }

    /// <summary>Ambiyansı doğrudan <see cref="AmbiyansTuru"/> ile yumuşak geçişli olarak değiştirir.</summary>
    public static void AmbiyansDegistir(AmbiyansTuru tur)
    {
        AudioManager yonetici = Instance;
        if (yonetici == null) return;
        yonetici.AmbiyansUygula(tur);
    }

    /// <summary>Müzik klibini yumuşak çapraz geçişle başlatır (şimdilik müzik kullanılmıyor; API hazır).</summary>
    public static void MuzikCal(AudioClip klip, float hacim = 0.65f, float gecisSuresi = 0.8f)
    {
        AudioManager yonetici = Instance;
        if (yonetici == null) return;
        yonetici.MuzikOynat(klip, hacim, gecisSuresi);
    }

    /// <summary>Çalan müziği yumuşakça susturur.</summary>
    public static void MuzikDurdur(float gecisSuresi = 0.6f)
    {
        if (instance == null) return;
        instance.MuzikOynat(null, 0f, gecisSuresi);
    }

    /// <summary>AudioManager kuruluysa <see cref="OyunAyarlari"/> ses düzeylerini anında uygular.</summary>
    public static void AyarlariUygulaEgerVarsa()
    {
        if (instance != null) instance.GrupHacimleriniUygula();
    }

    // =====================================================================
    // Yaşam Döngüsü
    // =====================================================================

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            // Önceki örnek çalışma zamanında klipler olmadan oluştuysa bu sahnedeki atamaları aktar
            instance.EksikAtamalariAktar(this);
            Destroy(gameObject);
            return;
        }

        instance = this;
        if (transform.parent != null) transform.SetParent(null, false);
        DontDestroyOnLoad(gameObject);

        SistemiKur();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += SahneYuklendi;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= SahneYuklendi;
    }

    private void OnApplicationQuit()
    {
        uygulamaKapaniyor = true;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (!kuruldu) return;

        float udt = Time.unscaledDeltaTime;
        if (udt <= 0f) return;

        GuncelleAmbiyansGecisi(udt);
        GuncelleMuzikGecisi(udt);
    }

    // =====================================================================
    // Kurulum ve Yedekleme
    // =====================================================================

    private void SistemiKur()
    {
        if (kuruldu) return;
        kuruldu = true;

        kenneyKlipleri = new AudioClip[SesIdSayisi][];
        kenneyArandi = new bool[SesIdSayisi];
        kenneySonSecim = new int[SesIdSayisi];
        sonCalmaZamani = new float[SesIdSayisi];
        beklemeSureleri = new float[SesIdSayisi];
        for (int i = 0; i < SesIdSayisi; i++)
        {
            sonCalmaZamani[i] = -100f;
            beklemeSureleri[i] = VarsayilanBeklemeSuresi((SesId)i);
        }

        // SFX havuzu (sabit dizi, çalışma zamanında sıfır tahsis)
        int havuzAdet = Mathf.Max(4, sfxHavuzBoyutu);
        sfxHavuzu = new SfxYuvasi[havuzAdet];
        GameObject sfxKok = new GameObject("SfxHavuzu");
        sfxKok.transform.SetParent(transform, false);

        for (int i = 0; i < havuzAdet; i++)
        {
            GameObject go = new GameObject("Sfx_" + i);
            go.transform.SetParent(sfxKok.transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = sfx3DMinMesafe;
            src.maxDistance = sfx3DMaksMesafe;
            if (sfxGrubu != null) src.outputAudioMixerGroup = sfxGrubu;

            sfxHavuzu[i] = new SfxYuvasi
            {
                Kaynak = src,
                TemelHacim = 1f,
                BaslamaZamani = -100f
            };
        }

        // Ambiyans kaynakları (çapraz geçiş için çift kaynak)
        ambiyansA = DonguKaynagiOlustur("Ambiyans_A", ambiyansGrubu);
        ambiyansB = DonguKaynagiOlustur("Ambiyans_B", ambiyansGrubu);

        // Müzik kaynakları (çapraz geçiş için çift kaynak)
        muzikA = DonguKaynagiOlustur("Muzik_A", muzikGrubu);
        muzikB = DonguKaynagiOlustur("Muzik_B", muzikGrubu);

        DinleyiciGarantile();
        GrupHacimleriniUygula();
    }

    private AudioSource DonguKaynagiOlustur(string ad, AudioMixerGroup grup)
    {
        GameObject go = new GameObject(ad);
        go.transform.SetParent(transform, false);
        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = 0f;
        if (grup != null) src.outputAudioMixerGroup = grup;
        return src;
    }

    private void EksikAtamalariAktar(AudioManager kaynak)
    {
        if (kaynak == null) return;

        bool mikserGuncellendi = false;
        if (sesMikseri == null && kaynak.sesMikseri != null)
        {
            sesMikseri = kaynak.sesMikseri;
            mikserGuncellendi = true;
        }
        if (sfxGrubu == null && kaynak.sfxGrubu != null)
        {
            sfxGrubu = kaynak.sfxGrubu;
            mikserGuncellendi = true;
        }
        if (muzikGrubu == null && kaynak.muzikGrubu != null)
        {
            muzikGrubu = kaynak.muzikGrubu;
            mikserGuncellendi = true;
        }
        if (ambiyansGrubu == null && kaynak.ambiyansGrubu != null)
        {
            ambiyansGrubu = kaynak.ambiyansGrubu;
            mikserGuncellendi = true;
        }

        if (imzaZarTikirti == null) imzaZarTikirti = kaynak.imzaZarTikirti;
        if ((zarAtisVaryasyonlari == null || zarAtisVaryasyonlari.Length == 0) && kaynak.zarAtisVaryasyonlari != null)
            zarAtisVaryasyonlari = kaynak.zarAtisVaryasyonlari;
        if (imzaZarCatlama == null) imzaZarCatlama = kaynak.imzaZarCatlama;
        if (imzaKritik == null) imzaKritik = kaynak.imzaKritik;
        if (imzaKombo == null) imzaKombo = kaynak.imzaKombo;
        if (imzaKirintiToplama == null) imzaKirintiToplama = kaynak.imzaKirintiToplama;
        if (imzaSiginagaDonus == null) imzaSiginagaDonus = kaynak.imzaSiginagaDonus;
        if (imzaBossGiris == null) imzaBossGiris = kaynak.imzaBossGiris;
        if (imzaAmbiyansOrman == null) imzaAmbiyansOrman = kaynak.imzaAmbiyansOrman;

        if (mikserGuncellendi && kuruldu)
        {
            MikserGruplariniBagla();
            GrupHacimleriniUygula();
        }
    }

    private void MikserGruplariniBagla()
    {
        if (sfxHavuzu != null && sfxGrubu != null)
        {
            for (int i = 0; i < sfxHavuzu.Length; i++)
            {
                if (sfxHavuzu[i].Kaynak != null) sfxHavuzu[i].Kaynak.outputAudioMixerGroup = sfxGrubu;
            }
        }

        if (ambiyansGrubu != null)
        {
            if (ambiyansA != null) ambiyansA.outputAudioMixerGroup = ambiyansGrubu;
            if (ambiyansB != null) ambiyansB.outputAudioMixerGroup = ambiyansGrubu;
        }

        if (muzikGrubu != null)
        {
            if (muzikA != null) muzikA.outputAudioMixerGroup = muzikGrubu;
            if (muzikB != null) muzikB.outputAudioMixerGroup = muzikGrubu;
        }
    }

    private void SahneYuklendi(Scene sahne, LoadSceneMode mod)
    {
        DinleyiciGarantile();
        GrupHacimleriniUygula();
    }

    /// <summary>Sahnede hiç AudioListener yoksa ana kameraya ekleyerek seslerin duyulmasını garanti eder.</summary>
    private void DinleyiciGarantile()
    {
        AudioListener mevcut = FindFirstObjectByType<AudioListener>();
        if (mevcut != null) return;

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.gameObject.AddComponent<AudioListener>();
        }
        else
        {
            gameObject.AddComponent<AudioListener>();
        }
    }

    // =====================================================================
    // Ses Çalma (SFX)
    // =====================================================================

    private void Oynat(SesId id, Vector3? konum, float hacim, float temelPerde)
    {
        if (!kuruldu) SistemiKur();
        if (sfxHavuzu == null || sfxHavuzu.Length == 0) return;

        int indeks = (int)id;
        if (indeks < 0 || indeks >= SesIdSayisi) return;

        // Aynı sesin art arda çalma sıklığını ölçeklenmemiş zamanla sınırla
        float simdi = Time.unscaledTime;
        if (simdi - sonCalmaZamani[indeks] < beklemeSureleri[indeks]) return;

        AudioClip klip = KlipCoz(id);
        if (klip == null) return;

        int yuvaIndeks = SfxYuvasiSec();
        AudioSource src = sfxHavuzu[yuvaIndeks].Kaynak;
        if (src == null) return;

        sonCalmaZamani[indeks] = simdi;

        float sapmaPerde = 1f + UnityEngine.Random.Range(-perdeSapmasi, perdeSapmasi);
        float sapmaHacim = 1f + UnityEngine.Random.Range(-hacimSapmasi, hacimSapmasi);
        float nihaiTemelHacim = Mathf.Clamp01(hacim * VarsayilanSesCarpani(id) * SeviyeCarpaniAl(id, klip) * sapmaHacim);

        if (konum.HasValue)
        {
            src.transform.position = konum.Value;
            src.spatialBlend = sfx3DKarisim;
            src.minDistance = sfx3DMinMesafe;
            src.maxDistance = sfx3DMaksMesafe;
        }
        else
        {
            src.transform.localPosition = Vector3.zero;
            src.spatialBlend = 0f;
        }

        src.clip = klip;
        src.pitch = Mathf.Clamp(temelPerde * sapmaPerde, 0.45f, 2.2f);
        src.volume = nihaiTemelHacim * sfxGrupCarpani;
        src.Play();
        if (id == SesId.ZarTikirti) Debug.Log("[GECICI-SES] ZarTikirti klip=" + klip.name + " volume=" + src.volume.ToString("F3") + " temel=" + nihaiTemelHacim.ToString("F3") + " grup=" + sfxGrupCarpani.ToString("F2") + " blend=" + src.spatialBlend.ToString("F2") + " AnaSes=" + AudioListener.volume.ToString("F2"));

        sfxHavuzu[yuvaIndeks].TemelHacim = nihaiTemelHacim;
        sfxHavuzu[yuvaIndeks].BaslamaZamani = simdi;
    }

    private int SfxYuvasiSec()
    {
        int enEskiIndeks = 0;
        float enEskiZaman = float.MaxValue;

        for (int i = 0; i < sfxHavuzu.Length; i++)
        {
            AudioSource src = sfxHavuzu[i].Kaynak;
            if (src != null && !src.isPlaying) return i;

            if (sfxHavuzu[i].BaslamaZamani < enEskiZaman)
            {
                enEskiZaman = sfxHavuzu[i].BaslamaZamani;
                enEskiIndeks = i;
            }
        }

        return enEskiIndeks;
    }

    private AudioClip KlipCoz(SesId id)
    {
        switch (id)
        {
            case SesId.ZarTikirti:
            {
                AudioClip atis = ZarAtisKlibiSec();
                return atis != null ? atis : SesSentezleyici.SfxAl(id);
            }
            case SesId.ZarCatlama: return imzaZarCatlama != null ? imzaZarCatlama : SesSentezleyici.SfxAl(id);
            case SesId.Kritik: return imzaKritik != null ? imzaKritik : SesSentezleyici.SfxAl(id);
            case SesId.Kombo: return imzaKombo != null ? imzaKombo : SesSentezleyici.SfxAl(id);
            case SesId.KirintiToplama: return imzaKirintiToplama != null ? imzaKirintiToplama : SesSentezleyici.SfxAl(id);
            case SesId.SiginagaDonus: return imzaSiginagaDonus != null ? imzaSiginagaDonus : SesSentezleyici.SfxAl(id);
            case SesId.BossGiris: return imzaBossGiris != null ? imzaBossGiris : SesSentezleyici.SfxAl(id);
            default:
            {
                AudioClip kenney = KenneyKlibiSec(id);
                return kenney != null ? kenney : SesSentezleyici.SfxAl(id);
            }
        }
    }

    /// <summary>
    /// Zar fırlatma sesi: imzaZarTikirti + zarAtisVaryasyonlari arasından, bir önceki seçim
    /// arka arkaya gelmeyecek şekilde rastgele birini döner (hepsi boşsa null → sentez yedeği).
    /// </summary>
    private AudioClip ZarAtisKlibiSec()
    {
        int ekAdet = zarAtisVaryasyonlari != null ? zarAtisVaryasyonlari.Length : 0;
        int toplam = 1 + ekAdet;

        // Boş yuvaları atlayarak en fazla birkaç denemede geçerli, tekrarsız bir klip bul
        for (int deneme = 0; deneme < toplam * 2; deneme++)
        {
            int secim = UnityEngine.Random.Range(0, toplam);
            if (toplam > 1 && secim == zarAtisSonSecim) continue;
            AudioClip aday = secim == 0 ? imzaZarTikirti : zarAtisVaryasyonlari[secim - 1];
            if (aday == null) continue;
            zarAtisSonSecim = secim;
            return aday;
        }

        return imzaZarTikirti;
    }

    /// <summary>Resources/Ses/&lt;SesId&gt; klasöründeki Kenney kliplerinden (aynısı arka arkaya gelmeden) birini seçer.</summary>
    private AudioClip KenneyKlibiSec(SesId id)
    {
        int indeks = (int)id;
        if (kenneyKlipleri == null || indeks < 0 || indeks >= kenneyKlipleri.Length) return null;

        if (!kenneyArandi[indeks])
        {
            kenneyArandi[indeks] = true;
            AudioClip[] bulunan = Resources.LoadAll<AudioClip>("Ses/" + id.ToString());
            if (bulunan != null && bulunan.Length > 0)
            {
                Array.Sort(bulunan, (a, b) => string.CompareOrdinal(a.name, b.name));
                kenneyKlipleri[indeks] = bulunan;
            }
        }

        AudioClip[] liste = kenneyKlipleri[indeks];
        if (liste == null || liste.Length == 0) return null;
        if (liste.Length == 1) return liste[0];

        int secim = UnityEngine.Random.Range(0, liste.Length - 1);
        if (secim >= kenneySonSecim[indeks]) secim++;
        kenneySonSecim[indeks] = secim;
        return liste[secim];
    }

    /// <summary>
    /// Klibin aktif (sessizlik hariç) RMS düzeyini kategori hedefine göre kısan çarpanı döner.
    /// Yalnızca kısma yapılır (AudioSource.volume 1'i aşamaz); böylece hiçbir ses diğerlerini ezmez,
    /// imza sesler (zar tıkırtısı, çatlama, kritik) en yüksek hedefe sahip olduğu için en belirgin kalır.
    /// </summary>
    private float SeviyeCarpaniAl(SesId id, AudioClip klip)
    {
        if (klip == null) return 1f;
        // Zar fırlatma sesi oyunun en net duyulan sesi olmalı: dengelemenin dışında, tam seviyede çalar
        if (id == SesId.ZarTikirti) return 1f;
        if (seviyeCarpanlari.TryGetValue(klip, out float kayitli)) return kayitli;

        float carpan = 0.6f; // Veri okunamazsa güvenli ortalama kısma
        try
        {
            int adet = klip.samples * klip.channels;
            if (adet > 0)
            {
                float[] veri = new float[adet];
                if (klip.GetData(veri, 0))
                {
                    float tepe = 0f;
                    for (int i = 0; i < adet; i++)
                    {
                        float a = Mathf.Abs(veri[i]);
                        if (a > tepe) tepe = a;
                    }

                    if (tepe > 0.0001f)
                    {
                        float esik = tepe * 0.05f;
                        double toplam = 0.0;
                        int sayac = 0;
                        for (int i = 0; i < adet; i++)
                        {
                            float a = Mathf.Abs(veri[i]);
                            if (a < esik) continue;
                            toplam += (double)a * a;
                            sayac++;
                        }

                        float rms = sayac > 0 ? (float)Math.Sqrt(toplam / sayac) : tepe;
                        carpan = rms > 0.0001f ? Mathf.Min(1f, HedefRms(id) / rms) : 1f;
                    }
                }
            }
        }
        catch (Exception)
        {
            carpan = 0.6f;
        }

        seviyeCarpanlari[klip] = carpan;
        return carpan;
    }

    /// <summary>Kategori başına hedef aktif RMS düzeyi (imza sesler en yüksek, arayüz en düşük).</summary>
    private static float HedefRms(SesId id)
    {
        float ham = HedefRmsHam(id);
        bool imza = id == SesId.ZarTikirti || id == SesId.ZarCatlama || id == SesId.Kritik;
        // İmza olmayan sesler %20 kısılır; imza sesler (en yüksek hedef) açık farkla en belirgin kalır.
        return imza ? ham : ham * 0.8f;
    }

    private static float HedefRmsHam(SesId id)
    {
        switch (id)
        {
            case SesId.ZarTikirti:
            case SesId.ZarCatlama:
            case SesId.Kritik: return 0.24f;

            case SesId.Kombo:
            case SesId.BossGiris:
            case SesId.SiginagaDonus:
            case SesId.KirintiToplama: return 0.17f;

            case SesId.DusmanVurusu:
            case SesId.DusmanOlumu:
            case SesId.DashWhoosh:
            case SesId.BossSaldiri:
            case SesId.OyuncuOlumu:
            case SesId.ZarDonus:
            case SesId.ZarSonucTik:
            case SesId.ZarCatlakToplama: return 0.15f;

            case SesId.DusmanSaldiriUyari: return 0.12f;

            case SesId.SandikAcilis:
            case SesId.KapiAcilis:
            case SesId.LutufSecimi:
            case SesId.SatinAlma:
            case SesId.KaderIsaretiParilti:
            case SesId.SunakParcaYerlesim: return 0.13f;

            case SesId.PanelAcilis:
            case SesId.PanelKapanis: return 0.085f;

            case SesId.UiTiklama: return 0.085f;
            case SesId.UiHover: return 0.05f;

            case SesId.NpcMirilti1:
            case SesId.NpcMirilti2:
            case SesId.NpcMirilti3: return 0.10f;

            default: return 0.12f;
        }
    }

    // =====================================================================
    // Ambiyans ve Müzik
    // =====================================================================

    private void AmbiyansUygula(AmbiyansTuru tur)
    {
        if (!kuruldu) SistemiKur();
        if (aktifAmbiyans == tur && ambiyansGecisOrani >= 0.99f)
        {
            AudioSource aktif = ambiyansAAktif ? ambiyansA : ambiyansB;
            if (tur == AmbiyansTuru.Yok || (aktif != null && aktif.isPlaying)) return;
        }

        aktifAmbiyans = tur;
        AudioClip yeniKlip = AmbiyansKlibiCoz(tur);

        ambiyansAAktif = !ambiyansAAktif;
        AudioSource giren = ambiyansAAktif ? ambiyansA : ambiyansB;
        AudioSource cikan = ambiyansAAktif ? ambiyansB : ambiyansA;

        if (giren != null)
        {
            giren.clip = yeniKlip;
            giren.volume = 0f;
            if (yeniKlip != null) giren.Play();
            else giren.Stop();
        }

        float sure = Mathf.Max(0.05f, ambiyansGecisSuresi);
        ambiyansGecisOrani = (cikan == null || !cikan.isPlaying) ? 1f : 0f;
        ambiyansGecisHizi = 1f / sure;

        if (ambiyansGecisOrani >= 1f)
        {
            AmbiyansHacimleriniYaz();
        }
    }

    private AudioClip AmbiyansKlibiCoz(AmbiyansTuru tur)
    {
        switch (tur)
        {
            case AmbiyansTuru.CurukOrman:
                return imzaAmbiyansOrman != null ? imzaAmbiyansOrman : SesSentezleyici.AmbiyansAl(tur);
            case AmbiyansTuru.Siginak:
            case AmbiyansTuru.Mahzen:
                return SesSentezleyici.AmbiyansAl(tur);
            default:
                return null;
        }
    }

    private void MuzikOynat(AudioClip klip, float hacim, float gecisSuresi)
    {
        if (!kuruldu) SistemiKur();

        muzikHedefHacim = Mathf.Clamp01(hacim);
        muzikAAktif = !muzikAAktif;
        AudioSource giren = muzikAAktif ? muzikA : muzikB;
        AudioSource cikan = muzikAAktif ? muzikB : muzikA;

        if (giren != null)
        {
            giren.clip = klip;
            giren.volume = 0f;
            if (klip != null) giren.Play();
            else giren.Stop();
        }

        float sure = Mathf.Max(0.05f, gecisSuresi);
        muzikGecisOrani = (cikan == null || !cikan.isPlaying) ? 1f : 0f;
        muzikGecisHizi = 1f / sure;

        if (muzikGecisOrani >= 1f)
        {
            MuzikHacimleriniYaz();
        }
    }

    private void GuncelleAmbiyansGecisi(float udt)
    {
        if (ambiyansGecisOrani >= 1f) return;

        ambiyansGecisOrani = Mathf.MoveTowards(ambiyansGecisOrani, 1f, udt * ambiyansGecisHizi);
        AmbiyansHacimleriniYaz();

        if (ambiyansGecisOrani >= 1f)
        {
            AudioSource cikan = ambiyansAAktif ? ambiyansB : ambiyansA;
            if (cikan != null && cikan.isPlaying) cikan.Stop();
        }
    }

    private void GuncelleMuzikGecisi(float udt)
    {
        if (muzikGecisOrani >= 1f) return;

        muzikGecisOrani = Mathf.MoveTowards(muzikGecisOrani, 1f, udt * muzikGecisHizi);
        MuzikHacimleriniYaz();

        if (muzikGecisOrani >= 1f)
        {
            AudioSource cikan = muzikAAktif ? muzikB : muzikA;
            if (cikan != null && cikan.isPlaying) cikan.Stop();
        }
    }

    // =====================================================================
    // Mikser + Yazılımsal Grup Hacmi Yönetimi
    // =====================================================================

    /// <summary>
    /// <see cref="OyunAyarlari"/> değerlerini AudioMixer parametrelerine uygular;
    /// mikser ya da exposed parametre yoksa yazılımsal AudioSource.volume çarpanlarını devreye alır.
    /// </summary>
    public void GrupHacimleriniUygula()
    {
        AudioListener.volume = OyunAyarlari.AnaSes;

        float sfxDeger = OyunAyarlari.SfxSes;
        float muzikDeger = OyunAyarlari.MuzikSes;
        float ambDeger = OyunAyarlari.AmbiyansSes;

        sfxMikserEtkin = sesMikseri != null && sfxGrubu != null
                         && sesMikseri.SetFloat(SfxMikserParametresi, LineerToDesibel(sfxDeger));
        muzikMikserEtkin = sesMikseri != null && muzikGrubu != null
                           && sesMikseri.SetFloat(MuzikMikserParametresi, LineerToDesibel(muzikDeger));
        ambiyansMikserEtkin = sesMikseri != null && ambiyansGrubu != null
                              && sesMikseri.SetFloat(AmbiyansMikserParametresi, LineerToDesibel(ambDeger));

        // Çift zayıflatma olmaması için mikser devredeyse yazılımsal çarpan 1 kalır; yoksa ayar değeri kullanılır
        sfxGrupCarpani = sfxMikserEtkin ? 1f : sfxDeger;
        muzikGrupCarpani = muzikMikserEtkin ? 1f : muzikDeger;
        ambiyansGrupCarpani = ambiyansMikserEtkin ? 1f : ambDeger;

        if (sfxHavuzu != null)
        {
            for (int i = 0; i < sfxHavuzu.Length; i++)
            {
                AudioSource src = sfxHavuzu[i].Kaynak;
                if (src != null && src.isPlaying)
                {
                    src.volume = sfxHavuzu[i].TemelHacim * sfxGrupCarpani;
                }
            }
        }

        AmbiyansHacimleriniYaz();
        MuzikHacimleriniYaz();
    }

    private void AmbiyansHacimleriniYaz()
    {
        float t = ambiyansGecisOrani;
        float hedef = ambiyansTemelHacim * ambiyansGrupCarpani;
        AudioSource giren = ambiyansAAktif ? ambiyansA : ambiyansB;
        AudioSource cikan = ambiyansAAktif ? ambiyansB : ambiyansA;

        if (giren != null) giren.volume = giren.clip != null ? hedef * t : 0f;
        if (cikan != null) cikan.volume = cikan.clip != null ? hedef * (1f - t) : 0f;
    }

    private void MuzikHacimleriniYaz()
    {
        float t = muzikGecisOrani;
        float hedef = muzikHedefHacim * muzikGrupCarpani;
        AudioSource giren = muzikAAktif ? muzikA : muzikB;
        AudioSource cikan = muzikAAktif ? muzikB : muzikA;

        if (giren != null) giren.volume = giren.clip != null ? hedef * t : 0f;
        if (cikan != null) cikan.volume = cikan.clip != null ? hedef * (1f - t) : 0f;
    }

    private static float LineerToDesibel(float deger)
    {
        if (deger <= 0.0001f) return -80f;
        return Mathf.Clamp(Mathf.Log10(deger) * 20f, -80f, 0f);
    }

    // =====================================================================
    // Ses Başına Varsayılan Denge ve Bekleme Süreleri
    // =====================================================================

    private static float NpcTemelPerdesi(NpcRole rol)
    {
        switch (rol)
        {
            case NpcRole.Egitmen: return 0.78f;
            case NpcRole.Tuccar: return 0.98f;
            case NpcRole.ZarUstasi: return 0.70f;
            case NpcRole.FisiltiRuhu: return 1.38f;
            case NpcRole.Tilki: return 1.28f;
            case NpcRole.MaskeliYabanci: return 0.64f;
            default: return 1f;
        }
    }

    private static float VarsayilanBeklemeSuresi(SesId id)
    {
        switch (id)
        {
            case SesId.UiHover: return 0.055f;
            case SesId.UiTiklama: return 0.045f;
            case SesId.ZarTikirti: return 0.055f;
            case SesId.ZarDonus: return 0.22f;
            case SesId.ZarSonucTik: return 0.05f;
            case SesId.ZarCatlama: return 0.08f;
            case SesId.DusmanVurusu: return 0.055f;
            case SesId.DusmanOlumu: return 0.07f;
            case SesId.DusmanSaldiriUyari: return 0.18f;
            case SesId.KirintiToplama: return 0.065f;
            case SesId.KapiAcilis: return 0.14f;
            case SesId.KaderIsaretiParilti: return 0.16f;
            case SesId.BossSaldiri: return 0.12f;
            case SesId.NpcMirilti1:
            case SesId.NpcMirilti2:
            case SesId.NpcMirilti3: return 0.12f;
            default: return 0.05f;
        }
    }

    // Seviye dengesi HedefRms/SeviyeCarpaniAl ile sağlanır; burada yalnızca ortak son kazanç uygulanır.
    private static float VarsayilanSesCarpani(SesId id)
    {
        return 1f;
    }
}
