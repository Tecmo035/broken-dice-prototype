using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Son Sığınak (lobi): Data/OdaCizimleri/Siginak.txt kat planından gömülü, kırık bir tapınak kurar.
/// Zemin/kenar/dış halka OdaGiydirici.SiginakGiydir ile, iç duvarlar ve istasyonlar (Tanrısal Zar sunağı,
/// Kor, Eğitmen+kukla, Zar Ustası+örs, Tüccar+dükkân kapısı, Fısıltı Ruhu+kostüm odası, Maskeli Yabancı
/// nişi, Zindan girişi kemeri) plandaki harf konumlarına göre yerleştirilir.
/// </summary>
public static partial class PrototipSahneKurucu
{
    // --- Plan ve varlık yolları ---
    private const string SiginakPlanYolu = "Assets/Prototip/Data/OdaCizimleri/Siginak.txt";
    private const string SiginakModelKlasoru = "Assets/Prototip/Models/Siginak/";
    private const string SiginakAyarYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Siginak.asset";
    private const string SiginakHuzmeMalzemeYolu = "Assets/Prototip/Gorsel/Materials/M_IsikHuzmesi_Siginak.mat";
    private const string SiginakOnizlemeSahneYolu = SahneKlasor + "/SiginakOnizleme.unity";
    private const int SiginakSeed = 7311;

    // --- Sunak ---
    private const int SunakYuvaSayisi = 7;
    private const float SunakYuvaYaricap = 1.8f;
    private const float SunakYuvaYukseklik = 0.62f;
    private const float SunakEtkilesimYaricap = 3.8f;
    private const float SunakIpucuYuksekligi = 2.8f;
    private const string TanrisalZarModelYolu = "Assets/Prototip/Models/Siginak/TanrisalZar.fbx";
    private const string SiginakToonMalzemeYolu = "Assets/Prototip/Gorsel/Materials/M_Toon_Siginak.mat";

    // --- NPC ---
    private const float NpcColliderYaricap = 0.45f;
    private const float NpcColliderYukseklik = 2f;
    private const float NpcBalonYuksekligi = 2.5f;
    private const float NpcEtkilesimYaricap = 2.8f;
    private const float NpcIpucuYuksekligi = 2.2f;

    // Eski lobi genel ışık çarpanı (artık Sığınak'ta kullanılmıyor; dış başvurular için saklanıyor)
    private const float LobiGenelIsikCarpani = 1.4f;

    // --- Işık bütçesi (en fazla 8 nokta ışık: sunak 1 + şamdan 4 + meşale 2 + Kor kuyruğu 1) ---
    private const float SunakAltinIsikSiddeti = 3.2f;
    private const float SunakAltinIsikMenzili = 9f;
    private const float SunakYuvaIsikSiddeti = 2.6f;
    private const float SunakYuvaIsikMenzili = 3.2f;
    private const float SamdanIsikSiddeti = 2.8f;
    private const float SamdanIsikMenzili = 6.5f;
    private const float MesaleIsikSiddeti = 4.6f;
    private const float MesaleIsikMenzili = 7.0f;
    private const float HuzmeSpotSiddeti = 30f;

    private static readonly Color SunakAltinIsikRengi = new Color(0.95f, 0.75f, 0.30f);
    private static readonly Color SunakBosTasRengi = new Color(0.102f, 0.102f, 0.122f);
    private static readonly Color SunakCekirdekRengi = new Color(0.56f, 0.40f, 0.14f);
    private static readonly Color SunakCekirdekEmisyon = new Color(0.50f, 0.34f, 0.08f);
    private static readonly Color KorIsikRengi = new Color(0.788f, 0.463f, 0.235f);     // #C9763C
    private static readonly Color MahzenMesaleRengi = new Color(0.310f, 0.839f, 0.541f); // #4FD68A
    private static readonly Color HuzmeRengi = new Color(0.92f, 0.80f, 0.62f);

    /// <summary>Rastgele kenar/halka havuzlarına girmemesi gereken istasyon propları (elle yerleşir).</summary>
    private static readonly string[] SiginakIstasyonProplari =
    {
        "ZindanGirisi", "GirisKapisi", "MaskeliNis", "DukkanKapisi", "EgitimKuklasi", "TamirciTezgahi",
        "AletDuvari", "EsyaYigini", "Manken", "KostumAskisi", "KostumSandigi", "Ayna", "DuaHalisi",
        "IcDuvar", "Samdan"
    };

    /// <summary>Plandaki harflerden çözülen kök-yerel konumlar.</summary>
    private sealed class SiginakPlani
    {
        public string[] satirlar;
        public int genislik;
        public int yukseklik;
        public Vector3 dogma;        // E
        public Vector3 zar;          // Z
        public Vector3 kor;          // R
        public Vector3 egitmen;      // K
        public Vector3 zarUstasi;    // O
        public Vector3 fisilti;      // F
        public Vector3 dukkan;       // D merkezi
        public Vector3 nis;          // M merkezi
        public float nisGuneyKenar;  // M güney kenarı (z)
        public Vector3 zindanGirisi; // N merkezi
        public float zindanDoguKenar;
        public Vector3 batiGirisi;   // g merkezi
        public float batiKenar;
        public List<Vector3> icDuvarlar = new List<Vector3>();
    }

    // =====================================================================
    // Giriş noktası (TamPrototipiKur ve önizleme menüsü kullanır)
    // =====================================================================

    /// <summary>
    /// Son Sığınak'ı kat planından baştan kurar; dış imza eski kurucuyla aynıdır.
    /// </summary>
    private static void SiginagiKur(
        Materyaller m,
        Transform ortamKok,
        Transform isikKok,
        Transform etkilesimKok,
        Transform yoneticiler,
        DungeonManager zindan,
        out Transform lobiDogma,
        out FragmentAltar sunak)
    {
        SiginagiKur(m, ortamKok, isikKok, etkilesimKok, yoneticiler, zindan,
            out lobiDogma, out sunak, out _);
    }

    /// <summary>
    /// Son Sığınak'ı kat planından baştan kurar ve kamera kenetlenmesi için
    /// Sığınak alanının dünya uzayı sınır kutusunu döner.
    /// </summary>
    private static void SiginagiKur(
        Materyaller m,
        Transform ortamKok,
        Transform isikKok,
        Transform etkilesimKok,
        Transform yoneticiler,
        DungeonManager zindan,
        out Transform lobiDogma,
        out FragmentAltar sunak,
        out Bounds siginakSinir)
    {
        GameObject siginakIsikKok = new GameObject("SiginakIsiklari");
        siginakIsikKok.transform.SetParent(isikKok, false);

        SiginakPlani plan = SiginakPlaniniOku();

        GameObject kok = new GameObject("Siginak");
        kok.transform.SetParent(ortamKok, false);

        AlanGorselAyari alan = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(SiginakAyarYolu);
        Material alanMat = alan != null ? alan.Malzeme : m.zemin;
        DekorKiti tamKit = DekorKitiTarayici.KitYukleVeyaTara("Siginak", true);

        if (plan != null)
        {
            // 1) Zemin, kenar şeridi, dış halka, sarkanlar, havada toz
            DekorKiti havuzKiti = SiginakHavuzKitiOlustur(tamKit);
            OdaGiydirici.SiginakGiydir(SiginakGiydirmeIzgarasi(plan), plan.genislik, plan.yukseklik,
                havuzKiti, alan, kok.transform, SiginakSeed, SiginakHaricAlanlari(plan), SiginakEtekBosluklari(plan));
            if (havuzKiti != null) Object.DestroyImmediate(havuzKiti);

            // 2) Görünmez sınır çarpıştırıcıları ('#' iç duvarlar ve niş dahil)
            GorunmezSinirColliderleriKur(SiginakColliderIzgarasi(plan), plan.genislik, plan.yukseklik, kok.transform);

            // 3) Üst üste taş iç duvarlar ('#'), 'i' boşlukları açık kalır
            SiginakIcDuvarlariniKur(plan, tamKit, alanMat, kok.transform);

            // 4) İstasyon propları, oyun alanı dekoru, şamdanlar
            SiginakIstasyonlariniKur(plan, tamKit, alanMat, kok.transform, siginakIsikKok.transform);
        }
        else
        {
            plan = SiginakYedekPlan();
            Kutu("YedekZemin", kok.transform, new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f), m.zemin);
        }

        // 5) Tanrısal Zar sunağı + tavan çatlağı hüzmesi
        sunak = TanrisalZarSunagiKur(etkilesimKok, siginakIsikKok.transform, kok.transform, plan.zar, m);

        // 6) Zindan girişi (kemer + yeşil meşaleler + DungeonEntrance)
        DungeonEntrance giris = SiginakZindanGirisiKur(plan, tamKit, alanMat, kok.transform, etkilesimKok,
            siginakIsikKok.transform);
        new Baglayici(giris)
            .Nesne("dungeon", zindan)
            .Uygula();

        // 7) NPC'ler istasyonlarında + Maskeli Yabancı yer tutucusu
        SiginakNpcleriniKur(plan, etkilesimKok, kok.transform, m);

        // 8) Doğma noktası, kamera sınırı ve NPC paneli
        siginakSinir = SiginakSiniriHesapla(plan);
        lobiDogma = Nokta("LobiDogma", yoneticiler, plan.dogma + new Vector3(0f, 0.1f, 0f));

        NpcPanel npcPaneli = yoneticiler.gameObject.AddComponent<NpcPanel>();
        new Baglayici(npcPaneli)
            .Sayi("windowWidth", 1560f)
            .Sayi("windowHeight", 920f)
            .Sayi("headerHeight", 128f)
            .Sayi("footerHeight", 144f)
            .Sayi("statRowHeight", 132f)
            .Sayi("statRowGap", 18f)
            .Sayi("itemCardWidth", 356f)
            .Sayi("itemCardHeight", 276f)
            .Sayi("itemCardGap", 18f)
            .Sayi("tierBadgeWidth", 156f)
            .Sayi("tierBadgeHeight", 84f)
            .Sayi("tierBadgeGap", 18f)
            .Sayi("confirmDisplayDuration", 2.2f)
            .Uygula();
        EditorUtility.SetDirty(npcPaneli);
    }

    /// <summary>Sığınak kat planındaki yürünebilir karolardan dünya uzayı kamera sınır kutusunu hesaplar.</summary>
    private static Bounds SiginakSiniriHesapla(SiginakPlani plan)
    {
        if (plan == null) return new Bounds(Vector3.zero, new Vector3(47f, 4f, 24f));

        if (plan.satirlar == null || plan.satirlar.Length == 0)
        {
            return new Bounds(Vector3.zero, new Vector3(Mathf.Max(10f, plan.genislik), 4f, Mathf.Max(10f, plan.yukseklik)));
        }

        bool ilk = true;
        Bounds b = default;
        for (int s = 0; s < plan.yukseklik; s++)
        {
            for (int x = 0; x < plan.genislik; x++)
            {
                char c = plan.satirlar[s][x];
                // Yalnızca yürünebilir karoları kapsa (boşluk, iç duvar ve kilitli niş hariç).
                if (c == ' ' || c == '#' || c == 'M') continue;
                Vector3 p = OdaGiydirici.KaroYerelKonumu(x, s, plan.genislik, plan.yukseklik);
                if (ilk)
                {
                    b = new Bounds(p, new Vector3(1f, 4f, 1f));
                    ilk = false;
                }
                else
                {
                    b.Encapsulate(p + new Vector3(0.5f, 2f, 0.5f));
                    b.Encapsulate(p + new Vector3(-0.5f, -2f, -0.5f));
                }
            }
        }

        return ilk ? new Bounds(Vector3.zero, new Vector3(47f, 4f, 24f)) : b;
    }

    // =====================================================================
    // Plan okuma ve ızgaralar
    // =====================================================================

    private static SiginakPlani SiginakPlaniniOku()
    {
        if (!File.Exists(SiginakPlanYolu))
        {
            Debug.LogError("[Sığınak] Kat planı bulunamadı: " + SiginakPlanYolu);
            return null;
        }

        string[] hamSatirlar = File.ReadAllLines(SiginakPlanYolu);
        List<string> liste = new List<string>(hamSatirlar.Length);
        int genislik = 0;
        for (int i = 0; i < hamSatirlar.Length; i++)
        {
            string s = hamSatirlar[i].TrimEnd('\r', '\n');
            if (s.Trim().Length == 0 && i == hamSatirlar.Length - 1) continue;
            liste.Add(s);
            genislik = Mathf.Max(genislik, s.Length);
        }

        SiginakPlani plan = new SiginakPlani { genislik = genislik, yukseklik = liste.Count };
        plan.satirlar = new string[liste.Count];
        for (int i = 0; i < liste.Count; i++) plan.satirlar[i] = liste[i].PadRight(genislik);

        Vector3 dToplam = Vector3.zero, mToplam = Vector3.zero, nToplam = Vector3.zero, gToplam = Vector3.zero;
        int dSay = 0, mSay = 0, nSay = 0, gSay = 0;
        float mMinZ = float.MaxValue;

        for (int s = 0; s < plan.yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                char c = plan.satirlar[s][x];
                Vector3 p = OdaGiydirici.KaroYerelKonumu(x, s, genislik, plan.yukseklik);
                switch (c)
                {
                    case 'E': plan.dogma = p; break;
                    case 'Z': plan.zar = p; break;
                    case 'R': plan.kor = p; break;
                    case 'K': plan.egitmen = p; break;
                    case 'O': plan.zarUstasi = p; break;
                    case 'F': plan.fisilti = p; break;
                    case 'D': dToplam += p; dSay++; break;
                    case 'M': mToplam += p; mSay++; mMinZ = Mathf.Min(mMinZ, p.z); break;
                    case 'N': nToplam += p; nSay++; break;
                    case 'g': gToplam += p; gSay++; break;
                    case '#': plan.icDuvarlar.Add(p); break;
                }
            }
        }

        plan.dukkan = dSay > 0 ? dToplam / dSay : new Vector3(0f, 0f, -11.5f);
        plan.nis = mSay > 0 ? mToplam / mSay : new Vector3(-16.5f, 0f, 5.5f);
        plan.nisGuneyKenar = mSay > 0 ? mMinZ - 0.5f : 4f;
        plan.zindanGirisi = nSay > 0 ? nToplam / nSay : new Vector3(23f, 0f, -1f);
        plan.zindanDoguKenar = plan.zindanGirisi.x + 0.5f;
        plan.batiGirisi = gSay > 0 ? gToplam / gSay : new Vector3(-23f, 0f, 2f);
        plan.batiKenar = plan.batiGirisi.x - 0.5f;
        return plan;
    }

    private static SiginakPlani SiginakYedekPlan()
    {
        return new SiginakPlani
        {
            genislik = 30, yukseklik = 30,
            dogma = new Vector3(0f, 0f, -9f), zar = Vector3.zero, kor = new Vector3(4f, 0f, -4f),
            egitmen = new Vector3(-9f, 0f, 3f), zarUstasi = new Vector3(9f, 0f, 3f), fisilti = new Vector3(7f, 0f, 9f),
            dukkan = new Vector3(-9f, 0f, -12f), nis = new Vector3(-10f, 0f, 10f), nisGuneyKenar = 8f,
            zindanGirisi = new Vector3(14f, 0f, 0f), zindanDoguKenar = 14.5f,
            batiGirisi = new Vector3(-14f, 0f, 0f), batiKenar = -14.5f
        };
    }

    /// <summary>OdaGiydirici için: yürünebilir '.', batı/güney kapıları 'G', zindan girişi '1', duvar/niş '#'.</summary>
    private static string[] SiginakGiydirmeIzgarasi(SiginakPlani plan)
    {
        string[] sonuc = new string[plan.yukseklik];
        for (int s = 0; s < plan.yukseklik; s++)
        {
            char[] satir = plan.satirlar[s].ToCharArray();
            for (int x = 0; x < satir.Length; x++)
            {
                char c = satir[x];
                if (c == ' ') continue;
                if (c == '#' || c == 'M') satir[x] = '#';
                else if (c == 'g' || c == 'D') satir[x] = 'G';
                else if (c == 'N') satir[x] = '1';
                else satir[x] = '.';
            }
            sonuc[s] = new string(satir);
        }
        return sonuc;
    }

    /// <summary>Sınır çarpıştırıcıları için: tüm yürünebilirler '.', duvar ve niş '#'.</summary>
    private static string[] SiginakColliderIzgarasi(SiginakPlani plan)
    {
        string[] sonuc = new string[plan.yukseklik];
        for (int s = 0; s < plan.yukseklik; s++)
        {
            char[] satir = plan.satirlar[s].ToCharArray();
            for (int x = 0; x < satir.Length; x++)
            {
                char c = satir[x];
                if (c == ' ') continue;
                satir[x] = (c == '#' || c == 'M') ? '#' : '.';
            }
            sonuc[s] = new string(satir);
        }
        return sonuc;
    }

    /// <summary>Kenar/halka propları girmemesi gereken alanlar: kapılar, zindan kemeri ve merdiveni, niş.</summary>
    private static List<Bounds> SiginakHaricAlanlari(SiginakPlani plan)
    {
        List<Bounds> liste = new List<Bounds>();
        // Zindan girişi kemeri, payandaları ve arkasında aşağı inen merdiven
        liste.Add(SinirKutusu(plan.zindanDoguKenar - 1.4f, plan.zindanDoguKenar + 11f,
            plan.zindanGirisi.z - 4.6f, plan.zindanGirisi.z + 4.6f));
        // Batı giriş kapısı
        liste.Add(SinirKutusu(plan.batiKenar - 6f, plan.batiKenar + 1f,
            plan.batiGirisi.z - 3.4f, plan.batiGirisi.z + 3.4f));
        // Dükkân kapısı
        liste.Add(SinirKutusu(plan.dukkan.x - 3.1f, plan.dukkan.x + 3.1f, plan.dukkan.z - 6f, plan.dukkan.z + 0.2f));
        // Maskeli Yabancı nişi
        liste.Add(SinirKutusu(plan.nis.x - 4.4f, plan.nis.x + 4.4f, plan.nisGuneyKenar - 0.2f, plan.nis.z + 3.2f));
        return liste;
    }

    /// <summary>Dış zemin eteğinin açık bırakılacağı yer: zindan kemerinin arkasında karanlığa inen merdiven.</summary>
    private static List<Bounds> SiginakEtekBosluklari(SiginakPlani plan)
    {
        return new List<Bounds>
        {
            SinirKutusu(plan.zindanDoguKenar + 0.2f, plan.zindanDoguKenar + 6f,
                plan.zindanGirisi.z - 2.2f, plan.zindanGirisi.z + 2.2f)
        };
    }

    private static Bounds SinirKutusu(float minX, float maxX, float minZ, float maxZ)
    {
        Bounds b = new Bounds();
        b.SetMinMax(new Vector3(minX, -10f, minZ), new Vector3(maxX, 10f, maxZ));
        return b;
    }

    /// <summary>İstasyon proplarını dışarıda bırakan geçici (kaydedilmeyen) havuz kiti.</summary>
    private static DekorKiti SiginakHavuzKitiOlustur(DekorKiti tamKit)
    {
        if (tamKit == null) return null;
        List<DekorGirdisi> filtreli = new List<DekorGirdisi>();
        IReadOnlyList<DekorGirdisi> girdiler = tamKit.Girdiler;
        for (int i = 0; i < girdiler.Count; i++)
        {
            DekorGirdisi g = girdiler[i];
            if (g == null || string.IsNullOrEmpty(g.Ad)) continue;
            bool istasyon = false;
            for (int k = 0; k < SiginakIstasyonProplari.Length; k++)
            {
                if (g.Ad.IndexOf(SiginakIstasyonProplari[k], System.StringComparison.Ordinal) >= 0)
                {
                    istasyon = true;
                    break;
                }
            }
            if (!istasyon && g.Kategori != DekorKategorisi.Isik && g.Kategori != DekorKategorisi.Zemin) filtreli.Add(g);
        }

        DekorKiti kit = ScriptableObject.CreateInstance<DekorKiti>();
        kit.hideFlags = HideFlags.DontSave;
        kit.EditorGirdileriAyarla("Siginak", filtreli);
        return kit;
    }

    // =====================================================================
    // Prop yerleştirme yardımcıları
    // =====================================================================

    private static DekorGirdisi SiginakGirdiBul(DekorKiti kit, string ad)
    {
        if (kit == null) return null;
        IReadOnlyList<DekorGirdisi> girdiler = kit.Girdiler;
        for (int i = 0; i < girdiler.Count; i++)
        {
            if (girdiler[i] != null && girdiler[i].Ad == ad) return girdiler[i];
        }
        return null;
    }

    /// <summary>
    /// Sığınak propunu yön kabı içinde örnekler (FBX kök dönüşü korunur). colliderEkle true ise
    /// ayak izi boyutunda kutu çarpıştırıcı kaba eklenir (NavMesh'te oyulur).
    /// </summary>
    private static GameObject SiginakPropKoy(DekorKiti kit, string ad, Transform ebeveyn, Vector3 konum, float yaw,
        Material yedekMat, bool colliderEkle, float olcek = 1f)
    {
        DekorGirdisi girdi = SiginakGirdiBul(kit, ad);
        GameObject kaynak = girdi != null ? girdi.AktifModel : null;
        if (kaynak == null) kaynak = AssetDatabase.LoadAssetAtPath<GameObject>(SiginakModelKlasoru + ad + ".fbx");
        if (kaynak == null)
        {
            Debug.LogWarning("[Sığınak] Prop bulunamadı: " + ad);
            return null;
        }

        GameObject kap = new GameObject(ad);
        kap.transform.SetParent(ebeveyn, false);
        kap.transform.localPosition = konum;
        kap.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        kap.transform.localScale = Vector3.one * olcek;

        GameObject ornek = PrefabUtility.InstantiatePrefab(kaynak, kap.transform) as GameObject;
        if (ornek == null) ornek = Object.Instantiate(kaynak, kap.transform);
        ornek.transform.localPosition = Vector3.zero;
        // FBX kökü eksen dönüşü taşır; yön kap nesnesinde, kök dönüşü korunur
        ornek.transform.localRotation = kaynak.transform.localRotation;
        ornek.transform.localScale = kaynak.transform.localScale;

        Collider[] coller = ornek.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < coller.Length; i++) Object.DestroyImmediate(coller[i]);

        if (yedekMat != null)
        {
            MeshRenderer[] rendererlar = ornek.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rendererlar.Length; i++)
            {
                if (rendererlar[i].sharedMaterial == null) rendererlar[i].sharedMaterial = yedekMat;
            }
        }

        Transform sallanan = AltNesneBul(ornek.transform, "Sallanan");
        if (sallanan != null && sallanan.GetComponent<SallanmaAnimasyonu>() == null)
        {
            sallanan.gameObject.AddComponent<SallanmaAnimasyonu>();
        }

        if (colliderEkle)
        {
            Vector2 ayak = girdi != null ? girdi.AyakIzi : Vector2.one;
            float boy = girdi != null && girdi.Yukseklik > 0f ? girdi.Yukseklik : 1f;
            BoxCollider kutu = kap.AddComponent<BoxCollider>();
            kutu.size = new Vector3(Mathf.Max(0.3f, ayak.x), Mathf.Max(0.5f, boy), Mathf.Max(0.3f, ayak.y));
            kutu.center = new Vector3(0f, kutu.size.y * 0.5f, 0f);
        }
        else
        {
            // Yüksek görsel kütleler (iç duvar, kemer, niş) kamera saydamlaştırma SphereCast'ine yakalansın
            // ancak NavMesh ve oyuncu/zar çarpışmasını etkilemesin diye tetikleyici kutu eklenir.
            OdaGiydirici.TriggerEngelColliderEkle(kap);
        }

        return kap;
    }

    private static void SiginakIcDuvarlariniKur(SiginakPlani plan, DekorKiti kit, Material alanMat, Transform kok)
    {
        Transform grup = new GameObject("IcDuvarlar").transform;
        grup.SetParent(kok, false);

        for (int i = 0; i < plan.icDuvarlar.Count; i++)
        {
            Vector3 p = plan.icDuvarlar[i];
            int tohum = Mathf.Abs(Mathf.RoundToInt(p.x * 31f + p.z * 17f));
            string ad = (tohum % 3 == 0) ? "Siginak_KenarYuksek_IcDuvar_v2" : "Siginak_KenarYuksek_IcDuvar_v1";
            GameObject duvar = SiginakPropKoy(kit, ad, grup, p, (tohum % 4) * 90f, alanMat, false);
            if (duvar == null)
            {
                // Model yoksa düz taş blok yedeği
                Kutu("IcDuvar_Yedek", grup, p + new Vector3(0f, 1.5f, 0f), new Vector3(1f, 3f, 1f), alanMat, false);
            }
        }

        OdaGiydirici.StatikBayraklariUygulaGenel(grup);
    }

    private static void SiginakIstasyonlariniKur(SiginakPlani plan, DekorKiti kit, Material alanMat, Transform kok,
        Transform isikKok)
    {
        Transform istasyon = new GameObject("Istasyonlar").transform;
        istasyon.SetParent(kok, false);
        Transform dekor = new GameObject("OyunAlaniDekoru").transform;
        dekor.SetParent(kok, false);
        Transform samdanGrup = new GameObject("Samdanlar").transform;
        samdanGrup.SetParent(kok, false);

        // --- Batı giriş kapısı (g): ön yüz odaya (+X) bakar ---
        SiginakPropKoy(kit, "Siginak_Derinlik_GirisKapisi", istasyon,
            new Vector3(plan.batiKenar - 0.75f, 0f, plan.batiGirisi.z), 90f, alanMat, false);

        // --- Maskeli Yabancı nişi (M): parmaklıklar güneye (koridora) bakar ---
        SiginakPropKoy(kit, "Siginak_Derinlik_MaskeliNis", istasyon,
            new Vector3(plan.nis.x, 0f, plan.nisGuneyKenar + 1.5f), 180f, alanMat, false);

        // --- Eğitmen köşesi (K): kukla güneye dönük ---
        SiginakPropKoy(kit, "Siginak_OyunAlani_EgitimKuklasi", istasyon,
            plan.egitmen + new Vector3(0f, 0f, 0.4f), 180f, alanMat, true);

        // --- Zar Ustası (O): tezgâh ve alet duvarı kuzey kenarda, odaya (güney) bakar ---
        SiginakPropKoy(kit, "Siginak_OyunAlani_TamirciTezgahi", istasyon,
            plan.zarUstasi + new Vector3(0.3f, 0f, 1.1f), 180f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_KenarYuksek_AletDuvari", istasyon,
            plan.zarUstasi + new Vector3(0.3f, 0f, 2.55f), 180f, alanMat, true);

        // --- Tüccar (D): dükkân kapısı güney kenarda, eşya yığını yanında ---
        SiginakPropKoy(kit, "Siginak_Derinlik_DukkanKapisi", istasyon,
            new Vector3(plan.dukkan.x, 0f, plan.dukkan.z - 0.8f), 0f, alanMat, false);
        SiginakPropKoy(kit, "Siginak_OyunAlani_EsyaYigini", istasyon,
            plan.dukkan + new Vector3(2.4f, 0f, 0.7f), -15f, alanMat, true);

        // --- Kostüm odası (F) ---
        Vector3 f = plan.fisilti;
        SiginakPropKoy(kit, "Siginak_OyunAlani_KostumAskisi", istasyon, f + new Vector3(2.0f, 0f, 3.75f), 0f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_Manken", istasyon, f + new Vector3(2.9f, 0f, -1.6f), -30f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_Ayna", istasyon, f + new Vector3(-3.5f, 0f, 1.0f), 90f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_KostumSandigi", istasyon, f + new Vector3(-3.3f, 0f, -1.5f), 80f, alanMat, true);

        // --- Dua halıları: sunağın kuzey, batı ve doğusunda ---
        Vector3 z = plan.zar;
        SiginakPropKoy(kit, "Siginak_Zemin_DuaHalisi", dekor, z + new Vector3(0f, 0.01f, 3.0f), 90f, alanMat, false);
        SiginakPropKoy(kit, "Siginak_Zemin_DuaHalisi", dekor, z + new Vector3(-3.3f, 0.01f, 0.2f), 4f, alanMat, false);
        SiginakPropKoy(kit, "Siginak_Zemin_DuaHalisi", dekor, z + new Vector3(3.3f, 0.01f, 0.1f), -5f, alanMat, false);

        // --- Mum kümeleri: sunak çevresi ve niş önü ---
        SiginakPropKoy(kit, "Siginak_OyunAlani_MumKumesi", dekor, z + new Vector3(-2.7f, 0f, 2.6f), 20f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_MumKumesi", dekor, z + new Vector3(2.8f, 0f, -2.6f), 140f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_MumKumesi", dekor,
            new Vector3(plan.nis.x - 3.0f, 0f, plan.nisGuneyKenar - 0.55f), 60f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_MumKumesi", dekor,
            new Vector3(plan.nis.x + 3.0f, 0f, plan.nisGuneyKenar - 0.55f), -40f, alanMat, true);

        // --- Gömülü tapınak kalıntıları (oyun alanında, yolları kapatmadan) ---
        SiginakPropKoy(kit, "Siginak_OyunAlani_DevrikSutun", dekor, z + new Vector3(5.0f, 0f, -8.0f), 20f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_KirikHeykel", dekor, plan.egitmen + new Vector3(-4.0f, 0f, 0.8f), 150f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_KirikHeykel", dekor, z + new Vector3(13.5f, 0f, -8.6f), -130f, alanMat, true);
        SiginakPropKoy(kit, "Siginak_OyunAlani_GomuluBlok", dekor, plan.dukkan + new Vector3(-2.5f, 0f, 3.2f), 35f, alanMat, true);

        OdaGiydirici.StatikBayraklariUygulaGenel(istasyon);
        OdaGiydirici.StatikBayraklariUygulaGenel(dekor);

        // --- Şamdanlar (4 sıcak #C9763C nokta ışık) ---
        Vector3[] samdanlar =
        {
            plan.egitmen + new Vector3(-2.2f, 0f, 1.3f),
            plan.zarUstasi + new Vector3(-2.6f, 0f, 1.5f),
            plan.dukkan + new Vector3(-2.8f, 0f, 0.3f),
            f + new Vector3(-3.4f, 0f, 3.6f)
        };
        for (int i = 0; i < samdanlar.Length; i++)
        {
            GameObject samdan = SiginakPropKoy(kit, "Siginak_Isik_Samdan", samdanGrup, samdanlar[i], i * 37f, alanMat, true);
            if (samdan == null) continue;
            samdan.name = "Samdan_" + (i + 1);
            Light[] isiklar = samdan.GetComponentsInChildren<Light>(true);
            if (isiklar.Length == 0)
            {
                // Işık prefabı yoksa (FBX'e geri düşüldüyse) ışığı elle ekle
                Light yeni = NoktaIsik(samdan.transform, new Vector3(0f, 1.95f, 0f), KorIsikRengi, SamdanIsikSiddeti, SamdanIsikMenzili);
                yeni.name = "IsikNoktasi";
                isiklar = new[] { yeni };
            }
            for (int k = 0; k < isiklar.Length; k++)
            {
                isiklar[k].color = KorIsikRengi;
                isiklar[k].intensity = SamdanIsikSiddeti;
                isiklar[k].range = SamdanIsikMenzili;
                IsikTitremesi titreme = isiklar[k].GetComponent<IsikTitremesi>();
                if (titreme != null) titreme.TemelDegerleriAyarla(isiklar[k], SamdanIsikSiddeti, SamdanIsikMenzili);
            }
        }
    }

    // =====================================================================
    // Zindan girişi kemeri
    // =====================================================================

    private static DungeonEntrance SiginakZindanGirisiKur(SiginakPlani plan, DekorKiti kit, Material alanMat,
        Transform kok, Transform etkilesimKok, Transform isikKok)
    {
        // Kemer: ön yüzü (Blender -Y, ön yüz 0.9 önde) N karolarının doğu kenarına oturur, odaya (-X) bakar
        Vector3 kemerKonum = new Vector3(plan.zindanDoguKenar + 0.9f, 0f, plan.zindanGirisi.z);
        GameObject kemer = SiginakPropKoy(kit, "Siginak_Derinlik_ZindanGirisi", kok, kemerKonum, -90f, alanMat, false);
        if (kemer != null)
        {
            kemer.name = "ZindanGirisiKemeri";
            OdaGiydirici.StatikBayraklariUygulaGenel(kemer.transform);

            // Yeşil Mahzen meşaleleri kemer ayaklarındaki demir konsollarda
            OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);
            for (int i = 0; i < 2; i++)
            {
                float yan = i == 0 ? -2.45f : 2.45f;
                Transform mesale = new GameObject("YesilMesale_" + (i + 1)).transform;
                mesale.SetParent(kemer.transform, false);
                mesale.localPosition = new Vector3(yan, 2.12f, 1.05f);

                if (efektler.mahzenMesaleAlevi != null)
                {
                    GameObject alev = (GameObject)PrefabUtility.InstantiatePrefab(efektler.mahzenMesaleAlevi);
                    if (alev != null)
                    {
                        alev.name = "AlevEfekti";
                        alev.transform.SetParent(mesale, false);
                        alev.transform.localPosition = Vector3.zero;
                    }
                }

                Light isik = NoktaIsik(mesale, new Vector3(0f, 0.35f, 0.35f), MahzenMesaleRengi, MesaleIsikSiddeti, MesaleIsikMenzili);
                isik.name = "MesaleIsigi";
                IsikTitremesi titreme = isik.gameObject.AddComponent<IsikTitremesi>();
                titreme.TemelDegerleriAyarla(isik, MesaleIsikSiddeti, MesaleIsikMenzili);
            }
        }

        // Etkileşim kökü: N karolarının ortası; yarıçap kemer açıklığını ve önündeki karoları kapsar
        GameObject girisKok = new GameObject("ZindanGirisi");
        girisKok.transform.SetParent(etkilesimKok, false);
        girisKok.transform.localPosition = new Vector3(plan.zindanGirisi.x, 0f, plan.zindanGirisi.z);

        DungeonEntrance giris = girisKok.AddComponent<DungeonEntrance>();
        new Baglayici(giris)
            .Sayi("radius", 3.2f)
            .Sayi("promptHeight", 3.4f)
            .Uygula();
        return giris;
    }

    // =====================================================================
    // Tanrısal Zar Sunağı (Z) — 7 yuva, ZarPivot, tavan çatlağı hüzmesi
    // =====================================================================

    private static FragmentAltar TanrisalZarSunagiKur(Transform etkilesimKok, Transform siginakIsikKok,
        Transform ortamSiginakKok, Vector3 konum, Materyaller m)
    {
        GameObject kok = new GameObject("TanrisalZarSunagi");
        kok.transform.SetParent(etkilesimKok, false);
        kok.transform.localPosition = konum;

        // Kök çarpıştırıcısı: tüm görsel mesh'ler Model altında ve collider'sızdır.
        BoxCollider carpisma = kok.AddComponent<BoxCollider>();
        carpisma.center = new Vector3(0f, 1.1f, 0f);
        carpisma.size = new Vector3(4.4f, 2.2f, 4.4f);

        // Sunak NavMesh'te oyulsun diye Ortam altında görünmez engel kutusu
        GameObject engel = new GameObject("SunakEngeli");
        engel.transform.SetParent(ortamSiginakKok, false);
        engel.transform.localPosition = konum + new Vector3(0f, 0.9f, 0f);
        engel.AddComponent<BoxCollider>().size = new Vector3(4.0f, 2.6f, 4.0f);

        GameObject model = new GameObject("Model");
        model.transform.SetParent(kok.transform, false);

        GameObject yuvaIsikKok = new GameObject("YuvaIsiklari");
        yuvaIsikKok.transform.SetParent(kok.transform, false);

        GameObject sunakIsikGrup = new GameObject("SunakIsiklari");
        sunakIsikGrup.transform.SetParent(siginakIsikKok, false);
        sunakIsikGrup.transform.localPosition = konum;

        Object[] yuvaIsiklari = new Object[SunakYuvaSayisi];

        // Sunağın üstünde tek altın nokta ışık (ışık bütçesi: sunak 1)
        Light ustAltinIsik = NoktaIsik(sunakIsikGrup.transform, new Vector3(0f, 3.6f, 0f),
            SunakAltinIsikRengi, SunakAltinIsikSiddeti, SunakAltinIsikMenzili);
        ustAltinIsik.name = "SunakAltinIsik";

        FragmentAltar sunak = kok.AddComponent<FragmentAltar>();

        // Tavan çatlağı hüzmesi: hafif kuzeydoğudan eğik iner (kameraya bakan yüz aydınlansın)
        Quaternion egim = Quaternion.Euler(11f, 40f, 0f);
        SiginakHuzmesiKur(ortamSiginakKok, siginakIsikKok, konum, egim);

        GameObject zarFbx = AssetDatabase.LoadAssetAtPath<GameObject>(TanrisalZarModelYolu);
        if (zarFbx != null)
        {
            GameObject zarOrnek = PrefabUtility.InstantiatePrefab(zarFbx, model.transform) as GameObject;
            if (zarOrnek == null) zarOrnek = Object.Instantiate(zarFbx, model.transform);

            zarOrnek.name = "TanrisalZar";
            zarOrnek.transform.localPosition = Vector3.zero;
            // FBX kök düğümü eksen dönüşü taşır (bake_space=False); sıfırlanırsa model yan yatar
            zarOrnek.transform.localRotation = zarFbx.transform.localRotation;
            zarOrnek.transform.localScale = Vector3.one;

            // ModelKontrol kuralı: Model altında hiçbir collider bulunmamalıdır.
            Collider[] modelColliderlari = zarOrnek.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < modelColliderlari.Length; c++)
            {
                if (modelColliderlari[c] != null) Object.DestroyImmediate(modelColliderlari[c]);
            }

            // Boş Animator varsa kapat ki ZarPivot prosedürel dönüş/süzülme engellenmesin.
            Animator animator = zarOrnek.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController == null) animator.enabled = false;

            // Malzeme eşlemesi eksik kaldıysa M_Toon_Siginak ata.
            Material toonSiginak = AssetDatabase.LoadAssetAtPath<Material>(SiginakToonMalzemeYolu);
            if (toonSiginak != null)
            {
                Renderer[] modelRendererlari = zarOrnek.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < modelRendererlari.Length; r++)
                {
                    if (modelRendererlari[r] != null && modelRendererlari[r].sharedMaterial == null)
                        modelRendererlari[r].sharedMaterial = toonSiginak;
                }
            }

            Transform zarPivot = AltNesneBul(zarOrnek.transform, "ZarPivot");
            Object[] parcaNesneleri = new Object[SunakYuvaSayisi];
            Object[] yeniYuvaRendererlari = new Object[SunakYuvaSayisi];

            Vector3 zarMerkez = zarPivot != null ? zarPivot.position : kok.transform.position + new Vector3(0f, 2.92f, 0f);
            float adimDerece = 360f / SunakYuvaSayisi;

            // Hüzmenin spot ışığı (anahtar ışık; nokta ışık bütçesine dahil değil)
            HuzmeSpotKur(siginakIsikKok, zarMerkez, egim);

            for (int i = 0; i < SunakYuvaSayisi; i++)
            {
                int no = i + 1;
                Transform parcaT = AltNesneBul(zarOrnek.transform, "Parca_" + no);
                Transform yuvaT = AltNesneBul(zarOrnek.transform, "Yuva_" + no);

                if (parcaT != null) parcaNesneleri[i] = parcaT.gameObject;
                if (yuvaT != null) yeniYuvaRendererlari[i] = yuvaT.GetComponent<Renderer>();

                // Yuva ışığı ilgili kırık yuvanın hemen dışında (başlangıçta kapalı; dolunca parlar)
                Vector3 isikKonum;
                if (yuvaT != null)
                {
                    Vector3 yon = yuvaT.position - zarMerkez;
                    yon = yon.sqrMagnitude > 0.001f ? yon.normalized : Vector3.up;
                    isikKonum = zarMerkez + yon * 1.65f;
                }
                else
                {
                    float radyan = (i * adimDerece) * Mathf.Deg2Rad;
                    isikKonum = zarMerkez + new Vector3(Mathf.Sin(radyan) * 1.65f, 0.1f, Mathf.Cos(radyan) * 1.65f);
                }

                Transform isikEbeveyn = zarPivot != null ? zarPivot : yuvaIsikKok.transform;
                Light yuvaIsik = NoktaIsik(isikEbeveyn, Vector3.zero, SunakAltinIsikRengi,
                    SunakYuvaIsikSiddeti, SunakYuvaIsikMenzili);
                yuvaIsik.transform.position = isikKonum;
                yuvaIsik.name = "YuvaIsik_" + no;
                yuvaIsik.enabled = false;
                yuvaIsiklari[i] = yuvaIsik;
            }

            new Baglayici(sunak)
                .Dizi("slotRenderers", System.Array.Empty<Object>())
                .Dizi("slotLights", yuvaIsiklari)
                .Nesne("zarPivot", zarPivot)
                .Dizi("parcaNesneleri", parcaNesneleri)
                .Dizi("yuvaRendererlari", yeniYuvaRendererlari)
                .Sayi("radius", SunakEtkilesimYaricap)
                .Sayi("promptHeight", SunakIpucuYuksekligi)
                .Uygula();

            return sunak;
        }

        // --- Yedek (TanrisalZar.fbx yoksa ilkel sunak görseli) ---
        HuzmeSpotKur(siginakIsikKok, kok.transform.position + new Vector3(0f, 1.75f, 0f), egim);

        Kutu("KaideAlt", model.transform, new Vector3(0f, 0.175f, 0f), new Vector3(4.4f, 0.35f, 4.4f), m.sunak, false);
        Kutu("KaideUst", model.transform, new Vector3(0f, 0.575f, 0f), new Vector3(2.6f, 0.45f, 2.6f), m.sunak, false);

        Material cekirdekMat = MalzemeYukleVeyaOlustur("M_SunakCekirdek", SunakCekirdekRengi, 0.65f, SunakCekirdekEmisyon);
        GameObject cekirdek = Kutu("Core", model.transform, new Vector3(0f, 1.75f, 0f), Vector3.one * 0.75f, cekirdekMat, false);
        cekirdek.transform.localRotation = Quaternion.Euler(35f, 45f, 20f);

        // Yuva materyali: _EMISSION açık ama başlangıçta karanlık; FragmentAltar MPB ile parlatır
        Material yuvaMat = MalzemeYukleVeyaOlustur("M_SunakYuva", SunakBosTasRengi, 0.55f, new Color(0.01f, 0.01f, 0.01f));
        if (yuvaMat != null && yuvaMat.HasProperty("_EmissionColor"))
        {
            yuvaMat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(yuvaMat);
        }

        Object[] yuvaRendererlari = new Object[SunakYuvaSayisi];
        float yedekAdimDerece = 360f / SunakYuvaSayisi;
        for (int i = 0; i < SunakYuvaSayisi; i++)
        {
            float derece = i * yedekAdimDerece;
            float radyan = derece * Mathf.Deg2Rad;
            float x = Mathf.Sin(radyan) * SunakYuvaYaricap;
            float zz = Mathf.Cos(radyan) * SunakYuvaYaricap;

            GameObject yuva = Kutu("Yuva_" + (i + 1), model.transform, new Vector3(x, SunakYuvaYukseklik, zz),
                Vector3.one * 0.32f, yuvaMat, false);
            yuva.transform.localRotation = Quaternion.Euler(45f, derece, 45f);
            yuvaRendererlari[i] = yuva.GetComponent<MeshRenderer>();

            Light yuvaIsik = NoktaIsik(yuvaIsikKok.transform, new Vector3(x, SunakYuvaYukseklik + 0.38f, zz),
                SunakAltinIsikRengi, SunakYuvaIsikSiddeti, SunakYuvaIsikMenzili);
            yuvaIsik.name = "YuvaIsik_" + (i + 1);
            yuvaIsik.enabled = false;
            yuvaIsiklari[i] = yuvaIsik;
        }

        new Baglayici(sunak)
            .Dizi("slotRenderers", yuvaRendererlari)
            .Dizi("slotLights", yuvaIsiklari)
            .Sayi("radius", SunakEtkilesimYaricap)
            .Sayi("promptHeight", SunakIpucuYuksekligi)
            .Uygula();

        return sunak;
    }

    /// <summary>Tavan çatlağından Zar'a inen görünür koni (sıcak soluk malzeme) ve içindeki toz.</summary>
    private static void SiginakHuzmesiKur(Transform ortamSiginakKok, Transform isikKok, Vector3 hedef, Quaternion egim)
    {
        Material huzmeMat = SiginakHuzmeMalzemesiGarantile();
        GameObject huzme = OdaGiydirici.HedefliHuzmeKur(ortamSiginakKok, hedef, egim, huzmeMat, 0.55f, 2.1f, 11f);
        if (huzme != null) huzme.name = "TavanCatlagiHuzmesi";
    }

    private static void HuzmeSpotKur(Transform isikKok, Vector3 zarMerkez, Quaternion egim)
    {
        GameObject huzmeGo = new GameObject("TavanCatlagiSpotu");
        huzmeGo.transform.SetParent(isikKok, false);
        huzmeGo.transform.position = zarMerkez + egim * Vector3.up * 10f;
        huzmeGo.transform.rotation = Quaternion.LookRotation(zarMerkez - huzmeGo.transform.position);
        Light huzme = huzmeGo.AddComponent<Light>();
        huzme.type = LightType.Spot;
        huzme.color = HuzmeRengi;
        huzme.intensity = HuzmeSpotSiddeti;
        huzme.range = 16f;
        huzme.spotAngle = 30f;
        huzme.innerSpotAngle = 12f;
        huzme.shadows = LightShadows.Soft;
    }

    private static Material SiginakHuzmeMalzemesiGarantile()
    {
        Material mevcut = AssetDatabase.LoadAssetAtPath<Material>(SiginakHuzmeMalzemeYolu);
        if (mevcut != null)
        {
            // Varlık korunur (GUID), yalnızca renk ve yoğunluk güncellenir
            HuzmeMalzemesiAyarla(mevcut);
            return mevcut;
        }

        OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);
        if (efektler.huzmeMahzenMalzeme == null) return null;

        // Mahzen hüzme malzemesinin sıcak, soluk kopyası
        Material yeni = new Material(efektler.huzmeMahzenMalzeme) { name = "M_IsikHuzmesi_Siginak" };
        HuzmeMalzemesiAyarla(yeni);
        AssetDatabase.CreateAsset(yeni, SiginakHuzmeMalzemeYolu);
        return AssetDatabase.LoadAssetAtPath<Material>(SiginakHuzmeMalzemeYolu);
    }

    private static void HuzmeMalzemesiAyarla(Material mat)
    {
        // Sıcak soluk hüzme; karanlık salonda zarın üstünde okunacak kadar yoğun
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(HuzmeRengi.r, HuzmeRengi.g, HuzmeRengi.b, 0.16f));
        if (mat.HasProperty("_AltSolma")) mat.SetFloat("_AltSolma", 0.25f);
        EditorUtility.SetDirty(mat);
    }

    private static Transform AltNesneBul(Transform kok, string arananAd)
    {
        if (kok == null || string.IsNullOrEmpty(arananAd)) return null;
        if (string.Equals(kok.name, arananAd, System.StringComparison.Ordinal)) return kok;

        for (int i = 0; i < kok.childCount; i++)
        {
            Transform bulunan = AltNesneBul(kok.GetChild(i), arananAd);
            if (bulunan != null) return bulunan;
        }
        return null;
    }

    // =====================================================================
    // NPC'ler
    // =====================================================================

    private static void SiginakNpcleriniKur(SiginakPlani plan, Transform etkilesimKok, Transform ortamSiginakKok, Materyaller m)
    {
        NpcData[] veriler = VeriKurucu.NpcVerileri();

        // Konum: plan harfi; bakış: oyuncunun yaklaşacağı yön (kamera güneybatıda)
        SiginakNpcKur(etkilesimKok, NpcRole.Egitmen, plan.egitmen + new Vector3(1.7f, 0f, -0.6f),
            plan.egitmen + new Vector3(0.5f, 0f, -6f), new Color(0.55f, 0.75f, 0.95f, 1f), veriler, m);
        SiginakNpcKur(etkilesimKok, NpcRole.ZarUstasi, plan.zarUstasi + new Vector3(-1.2f, 0f, -0.5f),
            plan.zarUstasi + new Vector3(-4f, 0f, -5f), new Color(0.88f, 0.85f, 0.78f, 1f), veriler, m);
        SiginakNpcKur(etkilesimKok, NpcRole.Tuccar, plan.dukkan + new Vector3(-2.4f, 0f, 1.8f), // dükkân kütlesi kamerayı kapatmasın diye batıya alındı
            plan.dukkan + new Vector3(-7f, 0f, 5f), new Color(0.92f, 0.52f, 0.20f, 1f), veriler, m);
        SiginakNpcKur(etkilesimKok, NpcRole.FisiltiRuhu, plan.fisilti,
            plan.fisilti + new Vector3(6f, 0f, 0f), new Color(0.72f, 0.56f, 0.92f, 1f), veriler, m);
        SiginakNpcKur(etkilesimKok, NpcRole.Tilki, plan.kor,
            plan.kor + new Vector3(-5f, 0f, -1f), new Color(0.84f, 0.28f, 0.20f, 1f), veriler, m);

        MaskeliYabanciYerTutucuKur(plan, ortamSiginakKok);
    }

    private static NpcData NpcVerisiBul(NpcData[] liste, NpcRole rol)
    {
        if (liste == null) return null;
        for (int i = 0; i < liste.Length; i++)
        {
            if (liste[i] != null && liste[i].Role == rol) return liste[i];
        }
        return null;
    }

    private static void SiginakNpcKur(Transform etkilesimKok, NpcRole rol, Vector3 konum, Vector3 bakisHedefi,
        Color yedekRenk, NpcData[] veriler, Materyaller m)
    {
        NpcData veri = NpcVerisiBul(veriler, rol);
        if (veri == null) Debug.LogWarning("[Sığınak] NPC verisi bulunamadı: " + rol);

        GameObject kok = new GameObject("Npc_" + rol);
        kok.transform.SetParent(etkilesimKok, false);
        kok.transform.localPosition = konum;

        Vector3 yon = bakisHedefi - konum;
        yon.y = 0f;
        if (yon.sqrMagnitude > 0.001f) kok.transform.localRotation = Quaternion.LookRotation(yon.normalized, Vector3.up);

        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = NpcColliderYaricap;
        carpisma.height = NpcColliderYukseklik;
        carpisma.center = new Vector3(0f, NpcColliderYukseklik * 0.5f, 0f);

        Transform balonNoktasi = Nokta("BalonNoktasi", kok.transform, new Vector3(0f, NpcBalonYuksekligi, 0f));

        GameObject model = new GameObject("Model");
        model.transform.SetParent(kok.transform, false);

        Color npcRengi = veri != null ? veri.Color : yedekRenk;
        Material npcMat = NpcMateryaliGetir(rol, npcRengi);
        NpcModeliKur(rol, model.transform, npcMat, m);

        SiginakNpc bilesen = kok.AddComponent<SiginakNpc>();
        new Baglayici(bilesen)
            .Nesne("data", veri)
            .Nesne("bubbleAnchor", balonNoktasi)
            .Sayi("radius", NpcEtkilesimYaricap)
            .Sayi("promptHeight", NpcIpucuYuksekligi)
            .Uygula();

        // NPC ayak altı gölge diski ve soluk halka göstergesi.
        AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Npc);
    }

    /// <summary>
    /// Maskeli Yabancı: niş içinde etkileşimsiz figür. Blender modeli (NpcRole.MaskeliYabanci) varsa
    /// ModelTak ile FBX + Animator + NpcAnimasyon takılır; yoksa ilkel pelerin/maske yer tutucusu kurulur.
    /// </summary>
    private static void MaskeliYabanciYerTutucuKur(SiginakPlani plan, Transform ortamSiginakKok)
    {
        GameObject kok = new GameObject("Npc_MaskeliYabanci");
        kok.transform.SetParent(ortamSiginakKok, false);
        // Parmaklığın hemen arkası: daha derinde niş çatısı izometrik kameradan maskeyi kapatır
        // x kayması: maske dikey parmaklığın arkasına değil iki parmaklık arasına düşsün
        kok.transform.localPosition = new Vector3(plan.nis.x + 0.15f, 0.05f, plan.nisGuneyKenar + 0.6f);
        kok.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // koridora (güney) bakar

        GameObject model = new GameObject("Model");
        model.transform.SetParent(kok.transform, false);
        if (NpcModelKurucu.ModelTak(NpcRole.MaskeliYabanci, model.transform))
        {
            // Niş lentosu ve yatay kiriş maskeyi kapatmasın diye figür nişe göre hafifçe küçültülür
            model.transform.localScale = Vector3.one * 0.88f;
            AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Npc);
            return;
        }

        kok.name = "MaskeliYabanci_YerTutucu";
        Material pelerin = MalzemeYukleVeyaOlustur("M_MaskeliYabanci_Pelerin", new Color(0.05f, 0.045f, 0.05f), 0.08f, Color.black);
        Material maske = MalzemeYukleVeyaOlustur("M_MaskeliYabanci_Maske", new Color(0.52f, 0.48f, 0.42f), 0.3f,
            new Color(0.05f, 0.045f, 0.035f));

        Kapsul("Pelerin", kok.transform, new Vector3(0f, 0.95f, 0f), new Vector3(0.9f, 0.95f, 0.75f), pelerin, false);
        Kure("Baslik", kok.transform, new Vector3(0f, 1.82f, -0.04f), new Vector3(0.62f, 0.66f, 0.62f), pelerin, false);
        Kutu("Maske", kok.transform, new Vector3(0f, 1.80f, 0.24f), new Vector3(0.34f, 0.42f, 0.08f), maske, false);
        AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Npc);
    }

    /// <summary>NPC malzemesi: varsa mevcut varlığı yükler (GUID korunur), yoksa oluşturur.</summary>
    private static Material NpcMateryaliGetir(NpcRole rol, Color renk)
    {
        string ad = "M_Npc_" + rol;
        Material mevcut = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/" + ad + ".mat");
        if (mevcut != null) return mevcut;

        switch (rol)
        {
            case NpcRole.Egitmen:
            {
                Material mat = Lit(ad, renk, 0.5f, renk * 0.35f);
                YariSaydamYap(mat, renk, 0.70f);
                return mat;
            }
            case NpcRole.FisiltiRuhu:
                return Lit(ad, renk, 0.65f, renk * 0.90f);
            default:
                return Lit(ad, renk, 0.35f, renk * 0.08f);
        }
    }

    /// <summary>Malzeme varlığı varsa yükler, yoksa Lit ile oluşturur (mevcut GUID'ler bozulmaz).</summary>
    private static Material MalzemeYukleVeyaOlustur(string ad, Color renk, float parlaklik, Color emisyon)
    {
        Material mevcut = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/" + ad + ".mat");
        return mevcut != null ? mevcut : Lit(ad, renk, parlaklik, emisyon);
    }

    private static void YariSaydamYap(Material mat, Color renk, float alfa)
    {
        if (mat == null) return;

        Color c = new Color(renk.r, renk.g, renk.b, alfa);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
    }

    private static void NpcModeliKur(NpcRole rol, Transform model, Material npcMat, Materyaller m)
    {
        // Blender modeli varsa onu tak (Animator + NpcAnimasyon dahil); yoksa ilkel yer tutucu
        if (NpcModelKurucu.ModelTak(rol, model)) return;

        Material aksesuarKoyu = m.sunak != null ? m.sunak : m.duvar;
        Material aksesuarTas = m.sutun != null ? m.sutun : m.sunak;

        switch (rol)
        {
            case NpcRole.Egitmen:
                Kapsul("Govde", model, new Vector3(0f, 1.0f, 0f), new Vector3(0.90f, 1.0f, 0.90f), npcMat, false);
                Kutu("Kask", model, new Vector3(0f, 1.88f, 0.02f), new Vector3(0.58f, 0.50f, 0.62f), npcMat, false);
                Kutu("KaskSiperi", model, new Vector3(0f, 1.86f, 0.34f), new Vector3(0.42f, 0.12f, 0.08f), aksesuarKoyu, false);
                break;

            case NpcRole.Tuccar:
                // Tezgâh artık dükkân kapısı ve eşya yığını propları; NPC yalnızca gövde + çanta
                Kapsul("Govde", model, new Vector3(0f, 1.0f, 0f), new Vector3(0.95f, 1.0f, 0.95f), npcMat, false);
                Kutu("Canta", model, new Vector3(0f, 1.15f, -0.52f), new Vector3(0.60f, 0.72f, 0.36f), aksesuarTas, false);
                break;

            case NpcRole.ZarUstasi:
            {
                // Örs tamirci tezgâhında; NPC kambur gövde
                GameObject govde = Kapsul("Govde", model, new Vector3(0f, 0.88f, 0.08f),
                    new Vector3(0.88f, 0.88f, 0.88f), npcMat, false);
                govde.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
                break;
            }

            case NpcRole.FisiltiRuhu:
                Kure("Kure", model, new Vector3(0f, 1.55f, 0f), Vector3.one * 0.62f, npcMat, false);
                Kure("Iz_1", model, new Vector3(0f, 1.12f, -0.14f), Vector3.one * 0.34f, npcMat, false);
                Kure("Iz_2", model, new Vector3(0.06f, 0.78f, -0.26f), Vector3.one * 0.22f, npcMat, false);
                Kure("Iz_3", model, new Vector3(-0.05f, 0.52f, -0.34f), Vector3.one * 0.13f, npcMat, false);
                break;

            case NpcRole.Tilki:
            {
                Kutu("Govde", model, new Vector3(0f, 0.38f, 0f), new Vector3(0.54f, 0.44f, 0.92f), npcMat, false);
                Kutu("Bas", model, new Vector3(0f, 0.58f, 0.46f), new Vector3(0.42f, 0.36f, 0.44f), npcMat, false);
                GameObject kulakSol = Kutu("KulakSol", model, new Vector3(-0.14f, 0.82f, 0.42f),
                    new Vector3(0.14f, 0.22f, 0.10f), npcMat, false);
                kulakSol.transform.localRotation = Quaternion.Euler(10f, 0f, 35f);
                GameObject kulakSag = Kutu("KulakSag", model, new Vector3(0.14f, 0.82f, 0.42f),
                    new Vector3(0.14f, 0.22f, 0.10f), npcMat, false);
                kulakSag.transform.localRotation = Quaternion.Euler(10f, 0f, -35f);
                GameObject kuyruk = Kutu("Kuyruk", model, new Vector3(0f, 0.44f, -0.68f),
                    new Vector3(0.22f, 0.22f, 0.62f), npcMat, false);
                kuyruk.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
                break;
            }
        }
    }

    // =====================================================================
    // Önizleme sahnesi (yalnızca Sığınak; Prototip.unity'ye dokunmaz)
    // =====================================================================

    [MenuItem(Menu + "Görsel/Sığınak Önizleme Sahnesi Kur", false, 230)]
    public static void SiginakOnizlemeSahnesiKur()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        KlasorGarantile(SahneKlasor);
        UnityEngine.SceneManagement.Scene sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Malzemeler silinip yeniden oluşturulmaz (GUID'ler korunur); mevcut varlıklar yüklenir
        Materyaller m = new Materyaller
        {
            zemin = MalzemeYukleVeyaOlustur("M_Zemin", new Color(0.085f, 0.085f, 0.105f), 0.22f, Color.black),
            duvar = MalzemeYukleVeyaOlustur("M_Duvar", new Color(0.048f, 0.048f, 0.064f), 0.1f, Color.black),
            sutun = MalzemeYukleVeyaOlustur("M_Sutun", new Color(0.125f, 0.112f, 0.13f), 0.28f, Color.black),
            sunak = MalzemeYukleVeyaOlustur("M_Sunak", new Color(0.16f, 0.15f, 0.17f), 0.25f, Color.black),
            zindanGirisi = MalzemeYukleVeyaOlustur("M_ZindanGirisi", new Color(0.4f, 0.2f, 0.8f), 0.6f, new Color(1.2f, 0.45f, 2.6f))
        };

        OrtamIsigiAyarla();

        GameObject ortamKok = new GameObject("Ortam");
        GameObject isikKok = new GameObject("Isiklar");
        GameObject etkilesimKok = new GameObject("Etkilesimler");
        GameObject yoneticiler = new GameObject("Yoneticiler");
        DungeonManager zindan = yoneticiler.AddComponent<DungeonManager>();

        SiginagiKur(m, ortamKok.transform, isikKok.transform, etkilesimKok.transform, yoneticiler.transform, zindan,
            out Transform lobiDogma, out FragmentAltar sunak);

        // NavMesh: tam sahnedeki akışla aynı yüzey; önizlemede pişirilip yollar sınanır
        NavMeshSurface yuzey = ortamKok.AddComponent<NavMeshSurface>();
        yuzey.collectObjects = CollectObjects.Children;
        yuzey.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        yuzey.defaultArea = 0;
        yuzey.layerMask = ~0;
        NavMeshBootstrap boot = ortamKok.AddComponent<NavMeshBootstrap>();
        new Baglayici(boot).Nesne("surface", yuzey).Uygula();
        SiginakNavMeshSina(yuzey, lobiDogma, etkilesimKok.transform);

        YonluIsik(isikKok.transform);

        // İzometrik önizleme kamerası (oyundakiyle aynı açı, tüm salonu gösterecek ölçek)
        GameObject kameraGo = new GameObject("OnizlemeKamera");
        kameraGo.tag = "MainCamera";
        Camera cam = kameraGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 15f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.012f, 0.012f, 0.022f);
        cam.allowHDR = true;
        UniversalAdditionalCameraData urpVeri = kameraGo.AddComponent<UniversalAdditionalCameraData>();
        urpVeri.renderPostProcessing = true;
        urpVeri.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        urpVeri.renderShadows = true;
        Quaternion rot = Quaternion.Euler(50f, 45f, 0f);
        Vector3 odak = new Vector3(1f, 0f, 0f);
        kameraGo.transform.SetPositionAndRotation(odak - rot * Vector3.forward * 40f, rot);

        // Toon malzemeleri ve Sığınak atmosferi (YeraltiAtmosferi → Ayar_Siginak)
        GorselKurucu.SahneyeKur(false);

        if (sunak != null) EditorUtility.SetDirty(sunak);
        EditorSceneManager.MarkSceneDirty(sahne);
        EditorSceneManager.SaveScene(sahne, SiginakOnizlemeSahneYolu);
        AssetDatabase.SaveAssets();
        Debug.Log("[Sığınak] Önizleme sahnesi kuruldu: " + SiginakOnizlemeSahneYolu);
    }

    /// <summary>NavMesh'i pişirir, doğma noktasından her etkileşime yol olduğunu sınar ve veriyi bırakır.</summary>
    private static void SiginakNavMeshSina(NavMeshSurface yuzey, Transform dogma, Transform etkilesimKok)
    {
        yuzey.BuildNavMesh();
        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        int basarili = 0, toplam = 0;
        System.Text.StringBuilder rapor = new System.Text.StringBuilder();

        if (NavMesh.SamplePosition(dogma.position, out NavMeshHit dogmaHit, 2f, NavMesh.AllAreas))
        {
            NavMeshPath yol = new NavMeshPath();
            for (int i = 0; i < etkilesimKok.childCount; i++)
            {
                Transform hedef = etkilesimKok.GetChild(i);
                toplam++;
                // Oyun ölçütü: etkileşim yarıçapı içindeki herhangi bir noktaya tam yol var mı
                Interactable etk = hedef.GetComponent<Interactable>();
                float yaricap = etk != null ? etk.Radius * 0.85f : 2f;
                bool ok = false;
                for (int a = 0; a < 12 && !ok; a++)
                {
                    float aci = a * Mathf.PI / 6f;
                    Vector3 aday = hedef.position + new Vector3(Mathf.Cos(aci), 0f, Mathf.Sin(aci)) * yaricap;
                    ok = NavMesh.SamplePosition(aday, out NavMeshHit hedefHit, 0.6f, NavMesh.AllAreas)
                         && NavMesh.CalculatePath(dogmaHit.position, hedefHit.position, NavMesh.AllAreas, yol)
                         && yol.status == NavMeshPathStatus.PathComplete;
                }
                if (ok) basarili++;
                else rapor.Append(hedef.name).Append(' ');
            }
        }
        else
        {
            rapor.Append("doğma noktası NavMesh dışında");
        }

        Debug.Log("[Sığınak] NavMesh: " + tri.indices.Length / 3 + " üçgen, yol " + basarili + "/" + toplam
                  + (rapor.Length > 0 ? " — ulaşılamayan: " + rapor : ""));
        yuzey.RemoveData();
        yuzey.navMeshData = null;
    }
}
