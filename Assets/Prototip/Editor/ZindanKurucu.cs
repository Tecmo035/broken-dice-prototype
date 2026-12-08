using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Izgara tabanlı <see cref="RoomLayoutData"/> varlıklarından zindan odalarının
/// geometrisini, görsel giydirmesini (<see cref="OdaGiydirici"/>), çıkış kapılarını,
/// tuzaklarını, doğma noktalarını, NavMesh ortam ayrımını ve Maskeli Yabancı görünümünü
/// kodla kuran sahne kurucu parçası.
/// </summary>
public static partial class PrototipSahneKurucu
{
    private const float ZindanOdaAraligi = 140f;
    private const int ZindanDiyarSutunSayisi = 7;

    private const float EsikDerinligi = 3f;
    private const float EsikGecisMesafesi = 1.5f;
    private const float TuzakPlakaGenislik = 0.96f;
    private const float TuzakPlakaYukseklik = 0.06f;
    private const float TehlikePlakaYukseklik = 0.05f;
    private const float SinirColliderYuksekligi = 3f;
    private const float SinirColliderKalinligi = 0.4f;
    private const float OdaIsikYuksekligi = 3.5f;
    private const float OdaIsikSiddeti = 8.5f;
    private const float OdaIsikMinMenzil = 14f;
    private const float OdaIsikMaxMenzil = 26f;
    private const float OdaIsikMinAralik = 4.5f;
    private const float KucukOdaIsikEsigi = 16f;

    private const string AyarMahzenYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Mahzen.asset";
    private const string AyarOrmanYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Orman.asset";

    private static readonly Color MesaleRengi = new Color(1f, 0.48f, 0.18f);
    private static readonly Color TuzakDikenRengi = new Color(0.76f, 0.76f, 0.82f, 1f);
    private static readonly Color TehlikeBolgeRengi = new Color(0.16f, 0.40f, 0.30f, 1f);
    private static readonly Color TehlikeBolgeEmisyon = new Color(0.10f, 0.38f, 0.22f, 1f);
    private static readonly Color GirisIsaretRengi = new Color(0.55f, 0.46f, 0.34f, 1f);
    private static readonly Color GirisIsaretEmisyon = new Color(0.28f, 0.22f, 0.12f, 1f);
    private static readonly Vector3 TuzakDikenOlcegi = new Vector3(0.11f, 0.56f, 0.11f);
    private static readonly Vector3[] TuzakDikenOfsetleri =
    {
        new Vector3(-0.24f, 0f, -0.24f),
        new Vector3(0.24f, 0f, -0.24f),
        new Vector3(-0.24f, 0f, 0.24f),
        new Vector3(0.24f, 0f, 0.24f)
    };

    private struct OdaTemaBaglami
    {
        public int diyarIndeks;
        public string alanAdi;
        public DekorKiti kit;
        public AlanGorselAyari alanAyari;
        public bool giydir;
        public bool huzmeZorla;
    }

    /// <summary>
    /// <see cref="VeriKurucu.CizimOdaDuzenleri"/> içindeki bütün çizim oda düzenlerini
    /// uygun oldukları diyarlara göre (Mahzen → 1, Orman → 1, Ortak → Mahzen + Orman)
    /// giydirilmiş biçimde sahneye kurar ve oluşan <see cref="DungeonRoom"/> bileşenlerini döner.
    /// </summary>
    private static UnityEngine.Object[] ZindanOdalariniKur(
        Materyaller m,
        Prefablar p,
        Transform ortamKok,
        Transform kapiKok,
        Transform isikKok,
        Transform odaKok)
    {
        RoomLayoutData[] duzenler = VeriKurucu.CizimOdaDuzenleri();
        if (duzenler == null || duzenler.Length == 0) return Array.Empty<UnityEngine.Object>();

        // Giydirme için alan ayarları ve dekor kitlerini hazırla.
        GorselKurucu.VarliklariGuncelle();
        OrtamEfektKurucu.EfektleriGarantile(false);

        AlanGorselAyari ayarMahzen = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarMahzenYolu);
        AlanGorselAyari ayarOrman = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarOrmanYolu);
        DekorKiti kitMahzen = DekorKitiTarayici.KitYukleVeyaTara("Mahzen", false);
        DekorKiti kitOrman = DekorKitiTarayici.KitYukleVeyaTara("Orman", false);

        // Kenar şeridi, dış halka, uçurum, sarkanlar, ışıklar ve parçacıklar NavMesh pişirmesine
        // girmemesi için Ortam kökünün dışında ayrı bir kökte tutulur.
        GameObject dekorKok = new GameObject("OdaDekorlari");

        Material tuzakDikenMat = Lit("M_TuzakDiken", TuzakDikenRengi, 0.55f, Color.black);
        Material tehlikeMat = Lit("M_TehlikeBolgesi", TehlikeBolgeRengi, 0.35f, TehlikeBolgeEmisyon);
        Material girisMat = Lit("M_GirisIsareti", GirisIsaretRengi, 0.45f, GirisIsaretEmisyon);

        List<UnityEngine.Object> odalar = new List<UnityEngine.Object>(duzenler.Length * 2);
        int mahzenSayac = 0;
        int ormanSayac = 0;

        for (int i = 0; i < duzenler.Length; i++)
        {
            RoomLayoutData duzen = duzenler[i];
            if (duzen == null) continue;

            RealmFit uygunluk = duzen.DiyarUygunlugu;

            if (uygunluk == RealmFit.Mahzen || uygunluk == RealmFit.Ortak)
            {
                Vector3 merkez = DiyarIzgaraKonumu(0, mahzenSayac++);
                OdaTemaBaglami tema = new OdaTemaBaglami
                {
                    diyarIndeks = 0,
                    alanAdi = "Mahzen",
                    kit = kitMahzen,
                    alanAyari = ayarMahzen,
                    giydir = ayarMahzen != null,
                    huzmeZorla = false
                };

                DungeonRoom oda = IzgaraOdaKur(duzen, merkez, tema, m, p,
                    tuzakDikenMat, tehlikeMat, girisMat,
                    ortamKok, dekorKok.transform, kapiKok, isikKok, odaKok);
                if (oda != null) odalar.Add(oda);
            }

            if (uygunluk == RealmFit.Orman || uygunluk == RealmFit.Ortak)
            {
                Vector3 merkez = DiyarIzgaraKonumu(1, ormanSayac++);
                OdaTemaBaglami tema = new OdaTemaBaglami
                {
                    diyarIndeks = 1,
                    alanAdi = "Orman",
                    kit = kitOrman,
                    alanAyari = ayarOrman,
                    giydir = ayarOrman != null,
                    huzmeZorla = false
                };

                DungeonRoom oda = IzgaraOdaKur(duzen, merkez, tema, m, p,
                    tuzakDikenMat, tehlikeMat, girisMat,
                    ortamKok, dekorKok.transform, kapiKok, isikKok, odaKok);
                if (oda != null) odalar.Add(oda);
            }
        }

        Debug.Log("[Zindan Kurucu] " + odalar.Count + " oda örneği kuruldu (Mahzen: "
            + mahzenSayac + ", Çürük Orman: " + ormanSayac + ").");

        return odalar.ToArray();
    }

    /// <summary>
    /// Oda Galerisi gibi test sahneleri için tek bir çizim odasını tam giydirilmiş,
    /// kapılı, tehlikeli ve NavMesh uyumlu biçimde kurar.
    /// </summary>
    public static DungeonRoom TekCizimOdasiKur(
        RoomLayoutData duzen,
        int diyarIndeks,
        Vector3 merkez,
        DekorKiti kit,
        AlanGorselAyari alanAyari,
        Transform ortamKok,
        Transform dekorKok,
        Transform kapiKok,
        Transform isikKok,
        Transform odaKok,
        bool huzmeZorla = false)
    {
        if (duzen == null) return null;

        Materyaller m = GaleriYedekMateryalleri();
        Prefablar p = new Prefablar
        {
            sandik = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabKlasor + "/Sandik.prefab")
        };

        Material tuzakDikenMat = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/M_TuzakDiken.mat");
        Material tehlikeMat = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/M_TehlikeBolgesi.mat");
        Material girisMat = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/M_GirisIsareti.mat");

        OdaTemaBaglami tema = new OdaTemaBaglami
        {
            diyarIndeks = diyarIndeks,
            alanAdi = diyarIndeks == 1 ? "Orman" : "Mahzen",
            kit = kit,
            alanAyari = alanAyari,
            giydir = alanAyari != null,
            huzmeZorla = huzmeZorla
        };

        return IzgaraOdaKur(duzen, merkez, tema, m, p,
            tuzakDikenMat, tehlikeMat, girisMat,
            ortamKok, dekorKok, kapiKok, isikKok, odaKok);
    }

    private static Materyaller GaleriYedekMateryalleri()
    {
        return new Materyaller
        {
            zemin = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/M_Zemin.mat"),
            duvar = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/M_Duvar.mat"),
            sutun = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/M_Sutun.mat"),
            kapiBlok = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/M_KapiBlok.mat"),
            kapiCerceve = AssetDatabase.LoadAssetAtPath<Material>(MateryalKlasor + "/M_KapiCerceve.mat")
        };
    }

    /// <summary>
    /// Sığınak (0, 0, 0) ile ve odaların kendi dış çevre halkalarıyla (≤95 birim çap)
    /// çakışmayacak şekilde diyar bazlı ızgara konumu üretir (Mahzen +Z, Orman -Z).
    /// </summary>
    private static Vector3 DiyarIzgaraKonumu(int diyarIndeks, int sira)
    {
        int sutun = sira % ZindanDiyarSutunSayisi;
        int satir = sira / ZindanDiyarSutunSayisi;
        float x = sutun * ZindanOdaAraligi;
        float z = (satir + 1) * ZindanOdaAraligi * (diyarIndeks == 0 ? 1f : -1f);
        return new Vector3(x, 0f, z);
    }

    private static DungeonRoom IzgaraOdaKur(
        RoomLayoutData duzen,
        Vector3 merkez,
        OdaTemaBaglami tema,
        Materyaller m,
        Prefablar p,
        Material tuzakDikenMat,
        Material tehlikeMat,
        Material girisMat,
        Transform ortamKok,
        Transform dekorKok,
        Transform kapiKok,
        Transform isikKok,
        Transform odaKok)
    {
        string[] satirlar = duzen.Rows;
        int genislik = duzen.Width;
        int yukseklik = duzen.Height;
        if (satirlar == null || genislik <= 0 || yukseklik <= 0) return null;

        string odaAdi = string.IsNullOrEmpty(duzen.LayoutName) ? duzen.name : duzen.LayoutName;
        string kisaKimlik = string.IsNullOrEmpty(duzen.name) ? odaAdi : duzen.name;
        if (kisaKimlik.StartsWith("Oda_", StringComparison.OrdinalIgnoreCase))
        {
            kisaKimlik = kisaKimlik.Substring(4);
        }

        string diyarEk = string.IsNullOrEmpty(tema.alanAdi) ? string.Empty : "_" + tema.alanAdi;
        string kokAdi = "Oda_" + kisaKimlik + diyarEk;

        // NavMesh pişirmesine giren ortam geometrisi kökü (yalnızca Zemin + OyunAlaniDekor + eşik zemini)
        GameObject ortamOdaKok = new GameObject(kokAdi);
        ortamOdaKok.transform.SetParent(ortamKok, false);
        ortamOdaKok.transform.localPosition = merkez;

        // NavMesh pişirmesine GİRMEYEN dekor/ışık/efekt kökü
        GameObject dekorOdaKok = null;
        if (tema.giydir && dekorKok != null)
        {
            dekorOdaKok = new GameObject(kokAdi);
            dekorOdaKok.transform.SetParent(dekorKok, false);
            dekorOdaKok.transform.localPosition = merkez;
        }

        // DungeonRoom bileşeni, noktalar, tuzaklar ve görünmez sınırlar (NavMesh pişirmesine girmez)
        GameObject odaGo = new GameObject(kokAdi);
        odaGo.transform.SetParent(odaKok, false);
        odaGo.transform.localPosition = merkez;

        List<UnityEngine.Object> zeminGorseller = new List<UnityEngine.Object>();
        List<UnityEngine.Object> duvarGorseller = new List<UnityEngine.Object>();
        List<UnityEngine.Object> dusmanDogmalar = new List<UnityEngine.Object>();
        List<UnityEngine.Object> tuzaklar = new List<UnityEngine.Object>();
        List<Vector3> tumZeminler = new List<Vector3>();
        List<Vector3> icZeminler = new List<Vector3>();
        List<Vector2Int> kapi1Karolari = new List<Vector2Int>();
        List<Vector2Int> kapi2Karolari = new List<Vector2Int>();
        List<Vector2Int> girisKarolari = new List<Vector2Int>();
        bool[,] tehlikeMaskesi = new bool[genislik, yukseklik];
        bool duvarVar = false;

        Transform oyuncuGiris = null;
        Transform sandikNoktasi = null;
        Transform bossDogma = null;

        Material sutunMat = m.sutun != null ? m.sutun : m.duvar;
        float duvarY = DuvarYuksekligi * 0.5f;

        // 1) Satır bazında nokta, tuzak, kapı ve (yalnızca giydirmesiz yedek modda) zemin/duvar kurulumu
        for (int satir = 0; satir < yukseklik; satir++)
        {
            float yerelZ = (yukseklik - 1) * 0.5f - satir;

            if (!tema.giydir)
            {
                // Eski yedek yol: ardışık zemin karolarını tek kutuda birleştir
                int x = 0;
                while (x < genislik)
                {
                    if (!ZeminKarosuMu(KaroOku(satirlar, x, satir))) { x++; continue; }
                    int basX = x;
                    while (x < genislik && ZeminKarosuMu(KaroOku(satirlar, x, satir))) x++;
                    int bitX = x - 1;
                    int uzunluk = bitX - basX + 1;
                    float ortaX = (basX + bitX) * 0.5f - (genislik - 1) * 0.5f;

                    GameObject zemin = Kutu(
                        "Zemin_" + satir + "_" + basX,
                        ortamOdaKok.transform,
                        new Vector3(ortaX, -0.5f, yerelZ),
                        new Vector3(uzunluk, 1f, 1f),
                        m.zemin);
                    RendererEkle(zeminGorseller, zemin);
                }
            }

            // Ardışık '#' duvar karoları (yeni çizim odalarında yok; eski uyumluluk için korunur)
            int dx = 0;
            while (dx < genislik)
            {
                if (KaroOku(satirlar, dx, satir) != '#') { dx++; continue; }
                int basX = dx;
                while (dx < genislik && KaroOku(satirlar, dx, satir) == '#') dx++;
                int bitX = dx - 1;
                int uzunluk = bitX - basX + 1;
                float ortaX = (basX + bitX) * 0.5f - (genislik - 1) * 0.5f;

                GameObject duvar = Kutu(
                    "Duvar_" + satir + "_" + basX,
                    ortamOdaKok.transform,
                    new Vector3(ortaX, duvarY, yerelZ),
                    new Vector3(uzunluk, DuvarYuksekligi, 1f),
                    m.duvar);
                RendererEkle(duvarGorseller, duvar);
            }

            // Sütunlar, noktalar, tuzaklar ve kapı karoları
            for (int sutun = 0; sutun < genislik; sutun++)
            {
                char c = KaroOku(satirlar, sutun, satir);
                Vector3 karoYerel = KaroYerelKonumu(sutun, satir, genislik, yukseklik);

                if (ZeminKarosuMu(c))
                {
                    tumZeminler.Add(karoYerel);
                    if (c != '1' && c != '2' && c != 'G' && c != 'H') icZeminler.Add(karoYerel);
                }

                switch (c)
                {
                    case '#':
                        duvarVar = true;
                        break;

                    case 'H':
                        tehlikeMaskesi[sutun, satir] = true;
                        break;

                    case 'G':
                        girisKarolari.Add(new Vector2Int(sutun, satir));
                        break;

                    case 'P':
                    {
                        GameObject sutunGo = Kutu(
                            "Sutun_" + satir + "_" + sutun,
                            ortamOdaKok.transform,
                            new Vector3(karoYerel.x, duvarY, karoYerel.z),
                            new Vector3(1f, DuvarYuksekligi, 1f),
                            sutunMat);
                        RendererEkle(duvarGorseller, sutunGo);
                        break;
                    }

                    case 'E':
                        if (oyuncuGiris == null)
                        {
                            oyuncuGiris = Nokta("OyuncuGiris", odaGo.transform,
                                new Vector3(karoYerel.x, 0.1f, karoYerel.z));
                        }
                        break;

                    case 'S':
                        dusmanDogmalar.Add(Nokta("DusmanDogma" + (dusmanDogmalar.Count + 1),
                            odaGo.transform, karoYerel));
                        break;

                    case 'C':
                        if (sandikNoktasi == null)
                        {
                            sandikNoktasi = Nokta("SandikNoktasi", odaGo.transform,
                                new Vector3(karoYerel.x, 0.02f, karoYerel.z));
                        }
                        break;

                    case 'B':
                        if (bossDogma == null)
                        {
                            bossDogma = Nokta("BossDogma", odaGo.transform, karoYerel);
                        }
                        break;

                    case 'T':
                    {
                        // D ajanının FBX diken/spor tuzağı kurulumu korunur.
                        GameObject tuzakKok = new GameObject("Tuzak_" + (tuzaklar.Count + 1));
                        tuzakKok.transform.SetParent(odaGo.transform, false);
                        tuzakKok.transform.localPosition = new Vector3(karoYerel.x, 0f, karoYerel.z);

                        GameObject model = ModelKokuOlustur(tuzakKok.transform, Vector3.zero);
                        bool fbxKuruldu = OyuncuModelKurucu.TuzakModelleriniKur(
                            model.transform,
                            out GameObject mahzenTuzak,
                            out GameObject ormanTuzak,
                            out Animator mahzenAnim,
                            out Animator ormanAnim,
                            out Renderer[] mahzenRendererlar,
                            out Renderer[] ormanRendererlar);

                        TrapTile tuzak = tuzakKok.AddComponent<TrapTile>();
                        if (fbxKuruldu)
                        {
                            // Editör/galeri görünümünde odanın kendi diyarına ait modeli etkinleştir.
                            bool ormanSecili = tema.diyarIndeks == 1 && ormanTuzak != null;
                            if (mahzenTuzak != null) mahzenTuzak.SetActive(!ormanSecili);
                            if (ormanTuzak != null) ormanTuzak.SetActive(ormanSecili);

                            new Baglayici(tuzak)
                                .Nesne("mahzenModel", mahzenTuzak)
                                .Nesne("ormanModel", ormanTuzak)
                                .Nesne("mahzenAnimator", mahzenAnim)
                                .Nesne("ormanAnimator", ormanAnim)
                                .Dizi("mahzenRenderers", mahzenRendererlar)
                                .Dizi("ormanRenderers", ormanRendererlar)
                                .Uygula();
                        }
                        else
                        {
                            GameObject plaka = Kutu(
                                "Plaka",
                                model.transform,
                                new Vector3(0f, TuzakPlakaYukseklik * 0.5f, 0f),
                                new Vector3(TuzakPlakaGenislik, TuzakPlakaYukseklik, TuzakPlakaGenislik),
                                m.duvar,
                                false);

                            GameObject dikenler = new GameObject("Dikenler");
                            dikenler.transform.SetParent(model.transform, false);
                            dikenler.transform.localPosition = Vector3.zero;
                            for (int d = 0; d < TuzakDikenOfsetleri.Length; d++)
                            {
                                Kutu(
                                    "Diken_" + (d + 1),
                                    dikenler.transform,
                                    TuzakDikenOfsetleri[d],
                                    TuzakDikenOlcegi,
                                    tuzakDikenMat,
                                    false);
                            }
                            dikenler.SetActive(false);

                            MeshRenderer plakaRenderer = plaka.GetComponent<MeshRenderer>();
                            new Baglayici(tuzak)
                                .Nesne("plateRenderer", plakaRenderer)
                                .Nesne("spikesRoot", dikenler.transform)
                                .Uygula();
                        }

                        tuzaklar.Add(tuzak);
                        break;
                    }

                    case '1':
                        kapi1Karolari.Add(new Vector2Int(sutun, satir));
                        break;

                    case '2':
                        kapi2Karolari.Add(new Vector2Int(sutun, satir));
                        break;
                }
            }
        }

        // Eksik noktalar için oda merkezine en yakın zemin karosuna düş
        List<Vector3> yedekHavuz = icZeminler.Count > 0 ? icZeminler : tumZeminler;
        Vector3 merkezeYakinZemin = MerkezeEnYakinNokta(yedekHavuz);

        if (oyuncuGiris == null)
        {
            oyuncuGiris = Nokta("OyuncuGiris", odaGo.transform,
                new Vector3(merkezeYakinZemin.x, 0.1f, merkezeYakinZemin.z));
        }

        if (sandikNoktasi == null)
        {
            sandikNoktasi = Nokta("SandikNoktasi", odaGo.transform,
                new Vector3(merkezeYakinZemin.x, 0.02f, merkezeYakinZemin.z));
        }

        if (bossDogma == null)
        {
            bossDogma = Nokta("BossDogma", odaGo.transform, merkezeYakinZemin);
        }

        // 1a) OdaGiydirici ile tam görsel giydirme (seed: oda kimliği + diyar)
        // NavMesh kuralı: yalnızca Zemin (MeshCollider) ve OyunAlaniDekor (BoxCollider ≤ 1.25) Ortam'a taşınır;
        // KenarSeridi, DisCevreHalkasi, Ucurum, Sarkanlar, Tehlike, Isiklar ve OrtamEfektleri dekorOdaKok'ta kalır.
        Transform oyunAlaniDekorGrup = null;
        if (tema.giydir && dekorOdaKok != null)
        {
            int seed = OdaGiydirici.KararliSeedHesapla(kisaKimlik, tema.alanAdi);
            OdaGiydirici.Giydir(duzen, tema.kit, tema.alanAyari, dekorOdaKok.transform, seed, tema.huzmeZorla);

            Transform giydirme = dekorOdaKok.transform.Find("Giydirme");
            if (giydirme != null)
            {
                Transform zeminGrup = giydirme.Find("Zemin");
                if (zeminGrup != null)
                {
                    zeminGrup.SetParent(ortamOdaKok.transform, false);
                }

                oyunAlaniDekorGrup = giydirme.Find("OyunAlaniDekor");
                if (oyunAlaniDekorGrup != null)
                {
                    oyunAlaniDekorGrup.SetParent(ortamOdaKok.transform, false);
                }
            }
        }

        // 1b) Sürekli tehlike bölgeleri ('H'), güney giriş işareti ve duvarsız oda sınır collider'ları
        TehlikeBolgeleriniKur(tehlikeMaskesi, genislik, yukseklik, odaGo.transform, tehlikeMat, tema.giydir, tuzaklar);

        if (!tema.giydir && girisKarolari.Count > 0)
        {
            GirisIsaretiKur(girisKarolari, genislik, yukseklik, odaGo.transform, girisMat);
        }

        GameObject sinirKok = null;
        if (!duvarVar)
        {
            sinirKok = GorunmezSinirColliderleriKur(satirlar, genislik, yukseklik, odaGo.transform);
        }

        // 2) Çıkış kapıları ve dış eşik geometrisi ('1' indeks 0, '2' indeks 1)
        List<UnityEngine.Object> kapilar = new List<UnityEngine.Object>(2);
        Material alanMat = tema.alanAyari != null ? tema.alanAyari.Malzeme : null;

        if (kapi1Karolari.Count > 0)
        {
            RoomDoor kapi1 = IzgaraKapiKur(1, kokAdi, merkez, kapi1Karolari, satirlar, genislik, yukseklik,
                m, tema.giydir, tema.diyarIndeks, alanMat, ortamOdaKok.transform, kapiKok, zeminGorseller, duvarGorseller);
            if (kapi1 != null) kapilar.Add(kapi1);
        }

        if (kapi2Karolari.Count > 0)
        {
            RoomDoor kapi2 = IzgaraKapiKur(2, kokAdi, merkez, kapi2Karolari, satirlar, genislik, yukseklik,
                m, tema.giydir, tema.diyarIndeks, alanMat, ortamOdaKok.transform, kapiKok, zeminGorseller, duvarGorseller);
            if (kapi2 != null) kapilar.Add(kapi2);
        }

        // 3) Işıklar: giydirilmiş odalar OdaGiydirici'nin ≤8 nokta ışığını kullanır; yedek modda eski ışıklar kurulur
        UnityEngine.Object[] odaIsiklari = tema.giydir
            ? Array.Empty<UnityEngine.Object>()
            : OdaIsiklariniKur(isikKok, kokAdi, merkez, yedekHavuz);

        // 4) Uygun oda türleri (normal çizim odaları Combat/Empty/Trap/Reward destekler)
        RoomKind[] uygunTurler = OdaTurleriniCozumle(duzen);
        int[] turDegerleri = new int[uygunTurler.Length];
        bool bosVeyaOdulUygun = uygunTurler.Length == 0;
        for (int i = 0; i < turDegerleri.Length; i++)
        {
            turDegerleri[i] = (int)uygunTurler[i];
            if (uygunTurler[i] == RoomKind.Empty || uygunTurler[i] == RoomKind.Reward)
            {
                bosVeyaOdulUygun = true;
            }
        }

        // 5) Maskeli Yabancı (boş/ödül odalarında %12 olasılıkla oda kenarında hareketsiz belirir)
        MaskeliYabanciGorunumu maskeliYabanci = null;
        if (bosVeyaOdulUygun)
        {
            maskeliYabanci = MaskeliYabanciOdaKur(
                satirlar, genislik, yukseklik, odaGo.transform,
                oyuncuGiris.localPosition, sandikNoktasi.localPosition,
                oyunAlaniDekorGrup);
        }

        // 6) Aktif değilken kapatılacak oda kökleri (ışıklar, parçacıklar, ortam ve sınırlar)
        List<UnityEngine.Object> odaKokListesi = new List<UnityEngine.Object>(4) { ortamOdaKok };
        if (dekorOdaKok != null) odaKokListesi.Add(dekorOdaKok);
        if (sinirKok != null) odaKokListesi.Add(sinirKok);

        // 7) Oda kamera sınır kutusu (dünya uzayı; tüm yürünebilir zemin karolarını kapsar)
        Bounds odaSinir = OdaKameraSiniriHesapla(merkez, tumZeminler, genislik, yukseklik);

        // 8) DungeonRoom bileşeni ve tüm referans bağlamaları
        // Giydirilmiş odalarda floorRenderers/wallRenderers/roomLights boş bırakılır ki
        // ApplyPalette toon palet malzemelerini veya tema ışık renklerini ezmesin.
        DungeonRoom oda = odaGo.AddComponent<DungeonRoom>();
        new Baglayici(oda)
            .Metin("roomName", odaAdi)
            .NumaralandirmaDizisi("suitableKinds", turDegerleri)
            .TamSayi("diyar", tema.diyarIndeks)
            .Dizi("roomRoots", odaKokListesi.ToArray())
            .Nesne("maskeliYabanci", maskeliYabanci)
            .Nesne("playerEntry", oyuncuGiris)
            .Nesne("chestSpawn", sandikNoktasi)
            .Dizi("enemySpawns", dusmanDogmalar.ToArray())
            .Nesne("bossSpawn", bossDogma)
            .Dizi("doors", kapilar.ToArray())
            .Dizi("traps", tuzaklar.ToArray())
            .Dizi("floorRenderers", tema.giydir ? Array.Empty<UnityEngine.Object>() : zeminGorseller.ToArray())
            .Dizi("wallRenderers", tema.giydir ? Array.Empty<UnityEngine.Object>() : duvarGorseller.ToArray())
            .Dizi("roomLights", odaIsiklari)
            .Nesne("chestPrefab", p.sandik)
            .Sinir("roomBounds", odaSinir)
            .Dogru("hasRoomBounds", true)
            .Uygula();

        return oda;
    }

    private static Bounds OdaKameraSiniriHesapla(Vector3 merkez, List<Vector3> tumZeminler, int genislik, int yukseklik)
    {
        if (tumZeminler == null || tumZeminler.Count == 0)
        {
            return new Bounds(merkez, new Vector3(Mathf.Max(8f, genislik), 4f, Mathf.Max(8f, yukseklik)));
        }

        Vector3 ilk = merkez + tumZeminler[0];
        Bounds b = new Bounds(ilk, new Vector3(1f, 4f, 1f));
        for (int i = 1; i < tumZeminler.Count; i++)
        {
            Vector3 p = merkez + tumZeminler[i];
            b.Encapsulate(p + new Vector3(0.5f, 2f, 0.5f));
            b.Encapsulate(p + new Vector3(-0.5f, -2f, -0.5f));
        }

        return b;
    }

    private static RoomKind[] OdaTurleriniCozumle(RoomLayoutData duzen)
    {
        RoomKind[] mevcut = duzen.SuitableKinds;
        if (mevcut == null || mevcut.Length == 0)
        {
            return new[] { RoomKind.Combat, RoomKind.Empty, RoomKind.Trap, RoomKind.Reward };
        }

        // Tek başına Combat işaretli normal çizim odalarını tüm normal türlere genişlet.
        if (mevcut.Length == 1 && mevcut[0] == RoomKind.Combat)
        {
            return new[] { RoomKind.Combat, RoomKind.Empty, RoomKind.Trap, RoomKind.Reward };
        }

        return mevcut;
    }

    private static RoomDoor IzgaraKapiKur(
        int kapiNumarasi,
        string odaKokAdi,
        Vector3 odaMerkez,
        List<Vector2Int> karolar,
        string[] satirlar,
        int genislik,
        int yukseklik,
        Materyaller m,
        bool giydirilmis,
        int diyarIndeks,
        Material alanMat,
        Transform ortamOdaKok,
        Transform kapiKok,
        List<UnityEngine.Object> zeminGorseller,
        List<UnityEngine.Object> duvarGorseller)
    {
        if (karolar == null || karolar.Count == 0) return null;

        int minX = karolar[0].x;
        int maxX = karolar[0].x;
        int minS = karolar[0].y;
        int maxS = karolar[0].y;
        Vector3 toplamYerel = Vector3.zero;

        for (int i = 0; i < karolar.Count; i++)
        {
            Vector2Int k = karolar[i];
            if (k.x < minX) minX = k.x;
            if (k.x > maxX) maxX = k.x;
            if (k.y < minS) minS = k.y;
            if (k.y > maxS) maxS = k.y;
            toplamYerel += KaroYerelKonumu(k.x, k.y, genislik, yukseklik);
        }

        Vector3 kapiYerelMerkez = toplamYerel / karolar.Count;
        bool yatay = (maxX - minX) >= (maxS - minS);
        Vector3 disYon = KapiDisYonuBul(karolar, satirlar, yatay);
        Quaternion yonRot = Quaternion.LookRotation(disYon, Vector3.up);

        float kapiEni = Mathf.Max(KapiGenisligi, karolar.Count);
        float duvarY = DuvarYuksekligi * 0.5f;

        // Kapının dışına 3 karoluk eşik zemini + yan/uç sınırlar (NavMesh'e girer)
        GameObject esikKok = new GameObject("KapiEsigi_" + kapiNumarasi);
        esikKok.transform.SetParent(ortamOdaKok, false);
        esikKok.transform.localPosition = kapiYerelMerkez;
        esikKok.transform.localRotation = yonRot;

        float esikMerkezZ = 0.5f + EsikDerinligi * 0.5f;
        float yanDuvarX = kapiEni * 0.5f + DuvarKalinligi * 0.5f;

        Material esikZeminMat = giydirilmis && alanMat != null ? alanMat : m.zemin;
        GameObject esikZemin = Kutu(
            "EsikZemin",
            esikKok.transform,
            new Vector3(0f, -0.5f, esikMerkezZ),
            new Vector3(kapiEni, 1f, EsikDerinligi),
            esikZeminMat);

        if (giydirilmis)
        {
            // Toon palet dokusunun koyu zemin hücresine (1, 0) eşle ve statik batching'e sok.
            PaletUvUygula(esikZemin, 1, 0);
            if (esikZemin.TryGetComponent(out MeshRenderer mr))
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            GameObjectUtility.SetStaticEditorFlags(esikZemin, StaticEditorFlags.BatchingStatic);

            // Giydirilmiş odalarda eşik yan/uç duvarları görünmez çarpıştırıcıdır (FBX kapının arkasında gri küp görünmez).
            SinirKutuEkle(esikKok.transform, "EsikYanSol",
                new Vector3(-yanDuvarX, duvarY, esikMerkezZ),
                new Vector3(DuvarKalinligi, DuvarYuksekligi, EsikDerinligi));
            SinirKutuEkle(esikKok.transform, "EsikYanSag",
                new Vector3(yanDuvarX, duvarY, esikMerkezZ),
                new Vector3(DuvarKalinligi, DuvarYuksekligi, EsikDerinligi));
            SinirKutuEkle(esikKok.transform, "EsikUcDuvar",
                new Vector3(0f, duvarY, 0.5f + EsikDerinligi + DuvarKalinligi * 0.5f),
                new Vector3(kapiEni + DuvarKalinligi * 2f, DuvarYuksekligi, DuvarKalinligi));
        }
        else
        {
            RendererEkle(zeminGorseller, esikZemin);

            GameObject yanSol = Kutu(
                "EsikYanSol",
                esikKok.transform,
                new Vector3(-yanDuvarX, duvarY, esikMerkezZ),
                new Vector3(DuvarKalinligi, DuvarYuksekligi, EsikDerinligi),
                m.duvar);
            RendererEkle(duvarGorseller, yanSol);

            GameObject yanSag = Kutu(
                "EsikYanSag",
                esikKok.transform,
                new Vector3(yanDuvarX, duvarY, esikMerkezZ),
                new Vector3(DuvarKalinligi, DuvarYuksekligi, EsikDerinligi),
                m.duvar);
            RendererEkle(duvarGorseller, yanSag);

            GameObject ucDuvar = Kutu(
                "EsikUcDuvar",
                esikKok.transform,
                new Vector3(0f, duvarY, 0.5f + EsikDerinligi + DuvarKalinligi * 0.5f),
                new Vector3(kapiEni + DuvarKalinligi * 2f, DuvarYuksekligi, DuvarKalinligi),
                m.duvar);
            RendererEkle(duvarGorseller, ucDuvar);
        }

        // Kapı nesnesi: kapiKok altında (NavMesh pişirmesine girmez)
        GameObject kok = new GameObject("Kapi_" + odaKokAdi + "_" + kapiNumarasi);
        kok.transform.SetParent(kapiKok, false);
        kok.transform.localPosition = odaMerkez + kapiYerelMerkez;
        kok.transform.localRotation = yonRot;

        // D ajanının FBX kapı + işaret kurulumu korunur: görseller collider'sız "Model" altında.
        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);
        bool fbxKuruldu = OyuncuModelKurucu.KapiModelleriniKur(
            model.transform,
            kapiEni,
            out GameObject mahzenKapi,
            out GameObject ormanKapi,
            out Animator mahzenAnim,
            out Animator ormanAnim,
            out GameObject[] isaretPrefablari);

        GameObject blok;
        if (fbxKuruldu)
        {
            // Editör ve galeri görünümünde odanın diyarına ait kapı modeli görünsün.
            bool ormanSecili = diyarIndeks == 1 && ormanKapi != null;
            if (mahzenKapi != null) mahzenKapi.SetActive(!ormanSecili);
            if (ormanKapi != null) ormanKapi.SetActive(ormanSecili);

            // FBX kapı kanatları kapalıyken görünür olduğu için Blok yalnızca görünmez BoxCollider taşır.
            blok = new GameObject("Blok");
            blok.transform.SetParent(kok.transform, false);
            blok.transform.localPosition = new Vector3(0f, duvarY, 0f);
            BoxCollider bc = blok.AddComponent<BoxCollider>();
            bc.size = new Vector3(kapiEni, DuvarYuksekligi, DuvarKalinligi);
        }
        else
        {
            blok = Kutu(
                "Blok",
                kok.transform,
                new Vector3(0f, duvarY, 0f),
                new Vector3(kapiEni, DuvarYuksekligi, DuvarKalinligi),
                m.kapiBlok);
        }

        Transform esik = Nokta("EsikNoktasi", kok.transform, new Vector3(0f, 0f, EsikGecisMesafesi));

        RoomDoor kapi = kok.AddComponent<RoomDoor>();
        if (fbxKuruldu)
        {
            new Baglayici(kapi)
                .Nesne("blocker", blok)
                .Nesne("passPoint", esik)
                .Nesne("mahzenModel", mahzenKapi)
                .Nesne("ormanModel", ormanKapi)
                .Nesne("mahzenAnimator", mahzenAnim)
                .Nesne("ormanAnimator", ormanAnim)
                .Dizi("signIconPrefabs", isaretPrefablari)
                .Sayi("signHeight", 4.15f)
                .Uygula();
        }
        else
        {
            float cerceveX = kapiEni * 0.5f + 0.7f;
            GameObject sol = Kutu(
                "CerceveSol",
                model.transform,
                new Vector3(-cerceveX, 1.7f, 0f),
                new Vector3(1.4f, 3.4f, 1.2f),
                m.kapiCerceve,
                false);
            GameObject sag = Kutu(
                "CerceveSag",
                model.transform,
                new Vector3(cerceveX, 1.7f, 0f),
                new Vector3(1.4f, 3.4f, 1.2f),
                m.kapiCerceve,
                false);
            GameObject kiris = Kutu(
                "CerceveKiris",
                model.transform,
                new Vector3(0f, 3.6f, 0f),
                new Vector3(kapiEni + 2.8f, 0.5f, 1.2f),
                m.kapiCerceve,
                false);

            new Baglayici(kapi)
                .Nesne("blocker", blok)
                .Dizi("frameRenderers", new UnityEngine.Object[]
                {
                    sol.GetComponent<MeshRenderer>(),
                    sag.GetComponent<MeshRenderer>(),
                    kiris.GetComponent<MeshRenderer>()
                })
                .Nesne("passPoint", esik)
                .Dizi("signIconPrefabs", isaretPrefablari)
                .Uygula();
        }

        return kapi;
    }

    private static Vector3 KapiDisYonuBul(List<Vector2Int> karolar, string[] satirlar, bool yatay)
    {
        if (yatay)
        {
            int kuzeyBos = 0;
            int guneyBos = 0;
            int guneyZemin = 0;

            for (int i = 0; i < karolar.Count; i++)
            {
                Vector2Int k = karolar[i];
                char kuzey = KaroOku(satirlar, k.x, k.y - 1);
                char guney = KaroOku(satirlar, k.x, k.y + 1);
                if (kuzey == ' ') kuzeyBos++;
                if (guney == ' ') guneyBos++;
                if (ZeminKarosuMu(guney)) guneyZemin++;
            }

            if (kuzeyBos != guneyBos) return kuzeyBos > guneyBos ? Vector3.forward : Vector3.back;
            return guneyZemin > 0 ? Vector3.forward : Vector3.back;
        }
        else
        {
            int doguBos = 0;
            int batiBos = 0;
            int batiZemin = 0;

            for (int i = 0; i < karolar.Count; i++)
            {
                Vector2Int k = karolar[i];
                char dogu = KaroOku(satirlar, k.x + 1, k.y);
                char bati = KaroOku(satirlar, k.x - 1, k.y);
                if (dogu == ' ') doguBos++;
                if (bati == ' ') batiBos++;
                if (ZeminKarosuMu(bati)) batiZemin++;
            }

            if (doguBos != batiBos) return doguBos > batiBos ? Vector3.right : Vector3.left;
            return batiZemin > 0 ? Vector3.right : Vector3.left;
        }
    }

    /// <summary>
    /// Giydirmesiz yedek mod için zemin alanına yayılmış 2-4 sıcak meşale nokta ışığı kurar.
    /// </summary>
    private static UnityEngine.Object[] OdaIsiklariniKur(
        Transform isikKok,
        string odaAdi,
        Vector3 merkez,
        List<Vector3> zeminler)
    {
        GameObject grup = new GameObject("Isiklar_" + odaAdi);
        grup.transform.SetParent(isikKok, false);
        grup.transform.localPosition = merkez;

        if (zeminler == null || zeminler.Count == 0)
        {
            Light tek = NoktaIsik(grup.transform, new Vector3(0f, OdaIsikYuksekligi, 0f),
                MesaleRengi, OdaIsikSiddeti, OdaIsikMinMenzil);
            return new UnityEngine.Object[] { tek };
        }

        float minX = zeminler[0].x;
        float maxX = zeminler[0].x;
        float minZ = zeminler[0].z;
        float maxZ = zeminler[0].z;

        for (int i = 1; i < zeminler.Count; i++)
        {
            Vector3 z = zeminler[i];
            if (z.x < minX) minX = z.x;
            if (z.x > maxX) maxX = z.x;
            if (z.z < minZ) minZ = z.z;
            if (z.z > maxZ) maxZ = z.z;
        }

        float en = maxX - minX;
        float boy = maxZ - minZ;
        float ortaX = (minX + maxX) * 0.5f;
        float ortaZ = (minZ + maxZ) * 0.5f;
        float alanCap = Mathf.Max(en, boy);
        float menzil = Mathf.Clamp(alanCap * 0.85f, OdaIsikMinMenzil, OdaIsikMaxMenzil);

        Vector3[] hedefler;
        if (alanCap <= KucukOdaIsikEsigi)
        {
            if (en >= boy)
            {
                float ofset = Mathf.Max(2f, en * 0.25f);
                hedefler = new[]
                {
                    new Vector3(ortaX - ofset, 0f, ortaZ),
                    new Vector3(ortaX + ofset, 0f, ortaZ)
                };
            }
            else
            {
                float ofset = Mathf.Max(2f, boy * 0.25f);
                hedefler = new[]
                {
                    new Vector3(ortaX, 0f, ortaZ - ofset),
                    new Vector3(ortaX, 0f, ortaZ + ofset)
                };
            }
        }
        else
        {
            float ofsetX = Mathf.Max(2.5f, en * 0.26f);
            float ofsetZ = Mathf.Max(2.5f, boy * 0.26f);
            hedefler = new[]
            {
                new Vector3(ortaX - ofsetX, 0f, ortaZ - ofsetZ),
                new Vector3(ortaX + ofsetX, 0f, ortaZ - ofsetZ),
                new Vector3(ortaX - ofsetX, 0f, ortaZ + ofsetZ),
                new Vector3(ortaX + ofsetX, 0f, ortaZ + ofsetZ)
            };
        }

        List<Vector3> secilenKonumlar = new List<Vector3>(hedefler.Length);
        float minAralikKare = OdaIsikMinAralik * OdaIsikMinAralik;

        for (int i = 0; i < hedefler.Length; i++)
        {
            Vector3 enYakin = HedefeEnYakinNokta(zeminler, hedefler[i]);

            bool cokYakin = false;
            for (int j = 0; j < secilenKonumlar.Count; j++)
            {
                if ((secilenKonumlar[j] - enYakin).sqrMagnitude < minAralikKare)
                {
                    cokYakin = true;
                    break;
                }
            }

            if (!cokYakin) secilenKonumlar.Add(enYakin);
        }

        if (secilenKonumlar.Count == 0)
        {
            secilenKonumlar.Add(MerkezeEnYakinNokta(zeminler));
        }

        UnityEngine.Object[] isiklar = new UnityEngine.Object[secilenKonumlar.Count];
        for (int i = 0; i < secilenKonumlar.Count; i++)
        {
            Vector3 konum = new Vector3(secilenKonumlar[i].x, OdaIsikYuksekligi, secilenKonumlar[i].z);
            isiklar[i] = NoktaIsik(grup.transform, konum, MesaleRengi, OdaIsikSiddeti, menzil);
        }

        return isiklar;
    }

    /// <summary>
    /// Bitişik 'H' (tehlike) karolarını en büyük dikdörtgen bloklarda birleştirip
    /// her bloğa sürekli hasar veren <see cref="TrapTile"/> bileşeni kurar.
    /// Giydirilmiş odalarda görsel OdaGiydirici'den gelir (çukur / zehirli su);
    /// oyuncunun çukura düşüp sıkışmaması için y=0 düzleminde görünmez zemin çarpıştırıcısı eklenir.
    /// </summary>
    private static void TehlikeBolgeleriniKur(
        bool[,] maske,
        int genislik,
        int yukseklik,
        Transform odaKok,
        Material tehlikeMat,
        bool giydirilmis,
        List<UnityEngine.Object> tuzaklar)
    {
        bool[,] islendi = new bool[genislik, yukseklik];
        int sayac = 0;

        for (int satir = 0; satir < yukseklik; satir++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (!maske[x, satir] || islendi[x, satir]) continue;

                // Yatayda olabildiğince genişlet
                int rectW = 0;
                while (x + rectW < genislik && maske[x + rectW, satir] && !islendi[x + rectW, satir])
                {
                    rectW++;
                }

                // Dikeyde tüm satır boyunca uyduğu sürece uzat
                int rectH = 1;
                while (satir + rectH < yukseklik)
                {
                    bool tamSatir = true;
                    for (int dx = 0; dx < rectW; dx++)
                    {
                        if (!maske[x + dx, satir + rectH] || islendi[x + dx, satir + rectH])
                        {
                            tamSatir = false;
                            break;
                        }
                    }
                    if (!tamSatir) break;
                    rectH++;
                }

                for (int dy = 0; dy < rectH; dy++)
                {
                    for (int dx = 0; dx < rectW; dx++)
                    {
                        islendi[x + dx, satir + dy] = true;
                    }
                }

                sayac++;
                float ortaX = (x + (x + rectW - 1)) * 0.5f - (genislik - 1) * 0.5f;
                float ortaZ = (yukseklik - 1) * 0.5f - (satir + (satir + rectH - 1)) * 0.5f;

                GameObject tehlikeKok = new GameObject("Tehlike_" + sayac);
                tehlikeKok.transform.SetParent(odaKok, false);
                tehlikeKok.transform.localPosition = new Vector3(ortaX, 0f, ortaZ);

                // ModelKontrol uyumu: her TrapTile altında collider'sız "Model" çocuğu bulunur.
                GameObject model = ModelKokuOlustur(tehlikeKok.transform, Vector3.zero);
                TrapTile tehlike = tehlikeKok.AddComponent<TrapTile>();

                if (giydirilmis)
                {
                    // Oyuncu çukur/su görselinin üstünde yürüyüp hasar alabilsin ama içine düşüp sıkışmasın.
                    // Kök üzerinde durduğu için ModelKontrol kuralına uygundur; odaGo altında olduğu için NavMesh'e girmez.
                    BoxCollider yurumeYuzeyi = tehlikeKok.AddComponent<BoxCollider>();
                    yurumeYuzeyi.center = new Vector3(0f, -0.5f, 0f);
                    yurumeYuzeyi.size = new Vector3(rectW, 1f, rectH);

                    new Baglayici(tehlike)
                        .Dogru("continuousHazard", true)
                        .Dogru("externalVisual", true)
                        .Vektor3("hitBoxCenter", new Vector3(0f, 0.55f, 0f))
                        .Vektor3("hitBoxHalfExtents", new Vector3(
                            Mathf.Max(0.15f, rectW * 0.5f - 0.08f),
                            0.5f,
                            Mathf.Max(0.15f, rectH * 0.5f - 0.08f)))
                        .Uygula();
                }
                else
                {
                    GameObject plaka = Kutu(
                        "Plaka",
                        model.transform,
                        new Vector3(0f, TehlikePlakaYukseklik * 0.5f, 0f),
                        new Vector3(Mathf.Max(0.2f, rectW - 0.04f), TehlikePlakaYukseklik, Mathf.Max(0.2f, rectH - 0.04f)),
                        tehlikeMat,
                        false);

                    new Baglayici(tehlike)
                        .Dogru("continuousHazard", true)
                        .Nesne("plateRenderer", plaka.GetComponent<MeshRenderer>())
                        .Vektor3("hitBoxCenter", new Vector3(0f, 0.5f, 0f))
                        .Vektor3("hitBoxHalfExtents", new Vector3(
                            Mathf.Max(0.15f, rectW * 0.5f - 0.08f),
                            0.5f,
                            Mathf.Max(0.15f, rectH * 0.5f - 0.08f)))
                        .Renk("idleColor", new Color(0.11f, 0.25f, 0.20f, 1f))
                        .Renk("activeColor", TehlikeBolgeRengi)
                        .Renk("activeEmission", TehlikeBolgeEmisyon)
                        .Uygula();
                }

                tuzaklar.Add(tehlike);
            }
        }
    }

    /// <summary>
    /// Boş ve ödül odalarında %12 olasılıkla oda kenarında hareketsiz belirecek
    /// Maskeli Yabancı görünümünü kurar. Etkileşim veya çarpıştırıcı eklenmez.
    /// </summary>
    private static MaskeliYabanciGorunumu MaskeliYabanciOdaKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        Transform odaKok,
        Vector3 oyuncuGirisYerel,
        Vector3 sandikYerel,
        Transform oyunAlaniDekorGrup)
    {
        if (!MaskeliYabanciKonumBul(satirlar, genislik, yukseklik, oyuncuGirisYerel, sandikYerel,
                oyunAlaniDekorGrup, out Vector3 konum))
        {
            return null;
        }

        GameObject kok = new GameObject("MaskeliYabanciGorunumu");
        kok.transform.SetParent(odaKok, false);
        kok.transform.localPosition = konum;

        // Odanın ortasına / girişine doğru baksın.
        Vector3 bakisYonu = new Vector3(oyuncuGirisYerel.x - konum.x, 0f, oyuncuGirisYerel.z - konum.z);
        if (bakisYonu.sqrMagnitude < 0.01f) bakisYonu = Vector3.back;
        kok.transform.localRotation = Quaternion.LookRotation(bakisYonu.normalized, Vector3.up);

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);
        bool modelTakildi = false;

        // MaskeliYabanci enum değerini adla sabit bağlamadan güvenli biçimde ara.
        if (Enum.TryParse("MaskeliYabanci", out NpcRole maskeliRol))
        {
            modelTakildi = NpcModelKurucu.ModelTak(maskeliRol, model.transform);
            if (modelTakildi)
            {
                // Zindan görünümü hareketsiz durur: baş bakışı/animasyonu kapatılır.
                NpcAnimasyon[] animasyonlar = model.GetComponentsInChildren<NpcAnimasyon>(true);
                for (int i = 0; i < animasyonlar.Length; i++) animasyonlar[i].enabled = false;

                Animator[] animatorler = model.GetComponentsInChildren<Animator>(true);
                for (int i = 0; i < animatorler.Length; i++) animatorler[i].enabled = false;
            }
        }

        if (!modelTakildi)
        {
            // Model yoksa koyu pelerinli + soluk maskeli yer tutucu siluet kur (çarpıştırıcısız).
            Material pelerin = MalzemeYukleVeyaOlustur("M_MaskeliYabanci_Pelerin",
                new Color(0.05f, 0.045f, 0.05f), 0.08f, Color.black);
            Material maske = MalzemeYukleVeyaOlustur("M_MaskeliYabanci_Maske",
                new Color(0.52f, 0.48f, 0.42f), 0.3f, new Color(0.05f, 0.045f, 0.035f));

            Kapsul("Pelerin", model.transform, new Vector3(0f, 0.95f, 0f), new Vector3(0.9f, 0.95f, 0.75f), pelerin, false);
            Kure("Baslik", model.transform, new Vector3(0f, 1.82f, -0.04f), new Vector3(0.62f, 0.66f, 0.62f), pelerin, false);
            Kutu("Maske", model.transform, new Vector3(0f, 1.80f, 0.24f), new Vector3(0.34f, 0.42f, 0.08f), maske, false);
        }

        Renderer[] rendererlar = model.GetComponentsInChildren<Renderer>(true);
        MaskeliYabanciGorunumu bilesen = kok.AddComponent<MaskeliYabanciGorunumu>();
        new Baglayici(bilesen)
            .Sayi("gorunmeOlasiligi", 0.12f)
            .Sayi("kaybolmaMesafesi", 6f)
            .Nesne("gorselKok", model.transform)
            .Dizi("gorselRendererlar", rendererlar)
            .Uygula();

        // Başlangıçta gizli; yalnızca boş/ödül odası açılınca %12 olasılıkla görünür.
        kok.SetActive(false);
        return bilesen;
    }

    /// <summary>
    /// İzometrik kameranın iyi gördüğü kuzey/doğu iç kenarında, kapılardan, girişten,
    /// sandıktan ve oyun alanı proplarından uzak, sakin bir zemin karosu seçer.
    /// </summary>
    private static bool MaskeliYabanciKonumBul(
        string[] satirlar,
        int genislik,
        int yukseklik,
        Vector3 girisYerel,
        Vector3 sandikYerel,
        Transform oyunAlaniDekorGrup,
        out Vector3 secilen)
    {
        List<Vector3> kapiKonumlari = new List<Vector3>();
        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                char c = KaroOku(satirlar, x, s);
                if (c == '1' || c == '2' || c == 'G')
                {
                    kapiKonumlari.Add(KaroYerelKonumu(x, s, genislik, yukseklik));
                }
            }
        }

        List<Vector3> dekorKonumlari = new List<Vector3>();
        if (oyunAlaniDekorGrup != null)
        {
            for (int i = 0; i < oyunAlaniDekorGrup.childCount; i++)
            {
                dekorKonumlari.Add(oyunAlaniDekorGrup.GetChild(i).localPosition);
            }
        }

        bool bulundu = false;
        Vector3 enIyi = Vector3.zero;
        float enIyiPuan = float.NegativeInfinity;

        for (int s = 1; s < yukseklik - 1; s++)
        {
            for (int x = 1; x < genislik - 1; x++)
            {
                if (KaroOku(satirlar, x, s) != '.') continue;

                // Kuzey veya doğu dış kenarından 1-2 karo içerideki kenar adaylarını tercih et.
                bool kuzeyKenarYakin = !ZeminKarosuMu(KaroOku(satirlar, x, s - 1))
                    || !ZeminKarosuMu(KaroOku(satirlar, x, s - 2));
                bool doguKenarYakin = !ZeminKarosuMu(KaroOku(satirlar, x + 1, s))
                    || !ZeminKarosuMu(KaroOku(satirlar, x + 2, s));
                if (!kuzeyKenarYakin && !doguKenarYakin) continue;

                // Tehlike karosuna bitişik olmasın.
                if (KaroOku(satirlar, x, s - 1) == 'H' || KaroOku(satirlar, x, s + 1) == 'H'
                    || KaroOku(satirlar, x - 1, s) == 'H' || KaroOku(satirlar, x + 1, s) == 'H')
                {
                    continue;
                }

                Vector3 p = KaroYerelKonumu(x, s, genislik, yukseklik);

                // Oyuncu girişinden en az 8 birim uzakta dursun ki odaya girer girmez kaybolmasın.
                if ((p - girisYerel).sqrMagnitude < 64f) continue;
                if ((p - sandikYerel).sqrMagnitude < 9f) continue;

                bool kapiyaYakin = false;
                for (int k = 0; k < kapiKonumlari.Count; k++)
                {
                    if ((p - kapiKonumlari[k]).sqrMagnitude < 16f)
                    {
                        kapiyaYakin = true;
                        break;
                    }
                }
                if (kapiyaYakin) continue;

                bool dekoraYakin = false;
                for (int d = 0; d < dekorKonumlari.Count; d++)
                {
                    if ((p - dekorKonumlari[d]).sqrMagnitude < 2.5f)
                    {
                        dekoraYakin = true;
                        break;
                    }
                }
                if (dekoraYakin) continue;

                // Kuzeydoğu köşesine yakın ama aşırı sıkışık olmayan bir kenar noktasını seç.
                float puan = p.x * 0.45f + p.z * 0.65f + (kuzeyKenarYakin && doguKenarYakin ? 3f : 0f);
                if (puan > enIyiPuan)
                {
                    enIyiPuan = puan;
                    enIyi = p;
                    bulundu = true;
                }
            }
        }

        secilen = enIyi;
        return bulundu;
    }

    /// <summary>
    /// 'G' güney giriş karoları üzerine basit, collider'sız görsel giriş işareti (giydirmesiz yedek mod).
    /// </summary>
    private static void GirisIsaretiKur(
        List<Vector2Int> karolar,
        int genislik,
        int yukseklik,
        Transform odaKok,
        Material girisMat)
    {
        if (karolar == null || karolar.Count == 0) return;

        int minX = karolar[0].x;
        int maxX = karolar[0].x;
        Vector3 toplam = Vector3.zero;
        for (int i = 0; i < karolar.Count; i++)
        {
            Vector2Int k = karolar[i];
            if (k.x < minX) minX = k.x;
            if (k.x > maxX) maxX = k.x;
            toplam += KaroYerelKonumu(k.x, k.y, genislik, yukseklik);
        }

        Vector3 merkez = toplam / karolar.Count;
        float eni = Mathf.Max(1f, maxX - minX + 1);

        GameObject isaretKok = new GameObject("GirisIsareti");
        isaretKok.transform.SetParent(odaKok, false);
        isaretKok.transform.localPosition = merkez;

        GameObject model = ModelKokuOlustur(isaretKok.transform, Vector3.zero);
        Kutu("EsikSeridi", model.transform,
            new Vector3(0f, 0.03f, -0.32f),
            new Vector3(eni, 0.06f, 0.32f),
            girisMat, false);

        float yanX = eni * 0.5f + 0.22f;
        Kutu("YanTasSol", model.transform,
            new Vector3(-yanX, 0.45f, -0.32f),
            new Vector3(0.36f, 0.9f, 0.36f),
            girisMat, false);
        Kutu("YanTasSag", model.transform,
            new Vector3(yanX, 0.45f, -0.32f),
            new Vector3(0.36f, 0.9f, 0.36f),
            girisMat, false);
    }

    /// <summary>
    /// Duvarsız ('#' olmayan) odalarda her yürünebilir karonun yürünemez komşusuna
    /// bakan kenarlarına ardışık kenarları birleştirerek 3 birim yüksekliğinde
    /// görünmez BoxCollider'lar yerleştirir. NavMesh pişirmesine girmemesi için odaGo altında durur.
    /// Çıkış kapılarının ('1', '2') dışa açılan kenarları boş bırakılır.
    /// </summary>
    private static GameObject GorunmezSinirColliderleriKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        Transform odaKok)
    {
        GameObject sinirKok = new GameObject("SinirColliderleri");
        sinirKok.transform.SetParent(odaKok, false);
        sinirKok.transform.localPosition = Vector3.zero;

        float yarimY = SinirColliderYuksekligi * 0.5f;
        float ofset = 0.5f + SinirColliderKalinligi * 0.5f;
        int sayac = 0;

        // 1) Yatay kenarlar: her satır için Kuzey (+Z, satir-1) ve Güney (-Z, satir+1)
        for (int satir = 0; satir < yukseklik; satir++)
        {
            float yerelZ = (yukseklik - 1) * 0.5f - satir;

            // Kuzey kenarları
            int x = 0;
            while (x < genislik)
            {
                if (!SinirKenariGerekliMi(satirlar, x, satir, 0, -1)) { x++; continue; }
                int basX = x;
                while (x < genislik && SinirKenariGerekliMi(satirlar, x, satir, 0, -1)) x++;
                int bitX = x - 1;
                int uzunluk = bitX - basX + 1;
                float ortaX = (basX + bitX) * 0.5f - (genislik - 1) * 0.5f;

                SinirKutuEkle(sinirKok.transform, "Sinir_K_" + (++sayac),
                    new Vector3(ortaX, yarimY, yerelZ + ofset),
                    new Vector3(uzunluk, SinirColliderYuksekligi, SinirColliderKalinligi));
            }

            // Güney kenarları
            x = 0;
            while (x < genislik)
            {
                if (!SinirKenariGerekliMi(satirlar, x, satir, 0, 1)) { x++; continue; }
                int basX = x;
                while (x < genislik && SinirKenariGerekliMi(satirlar, x, satir, 0, 1)) x++;
                int bitX = x - 1;
                int uzunluk = bitX - basX + 1;
                float ortaX = (basX + bitX) * 0.5f - (genislik - 1) * 0.5f;

                SinirKutuEkle(sinirKok.transform, "Sinir_G_" + (++sayac),
                    new Vector3(ortaX, yarimY, yerelZ - ofset),
                    new Vector3(uzunluk, SinirColliderYuksekligi, SinirColliderKalinligi));
            }
        }

        // 2) Dikey kenarlar: her sütun için Batı (-X, x-1) ve Doğu (+X, x+1)
        for (int x = 0; x < genislik; x++)
        {
            float yerelX = x - (genislik - 1) * 0.5f;

            // Batı kenarları
            int satir = 0;
            while (satir < yukseklik)
            {
                if (!SinirKenariGerekliMi(satirlar, x, satir, -1, 0)) { satir++; continue; }
                int basS = satir;
                while (satir < yukseklik && SinirKenariGerekliMi(satirlar, x, satir, -1, 0)) satir++;
                int bitS = satir - 1;
                int uzunluk = bitS - basS + 1;
                float ortaZ = (yukseklik - 1) * 0.5f - (basS + bitS) * 0.5f;

                SinirKutuEkle(sinirKok.transform, "Sinir_B_" + (++sayac),
                    new Vector3(yerelX - ofset, yarimY, ortaZ),
                    new Vector3(SinirColliderKalinligi, SinirColliderYuksekligi, uzunluk));
            }

            // Doğu kenarları
            satir = 0;
            while (satir < yukseklik)
            {
                if (!SinirKenariGerekliMi(satirlar, x, satir, 1, 0)) { satir++; continue; }
                int basS = satir;
                while (satir < yukseklik && SinirKenariGerekliMi(satirlar, x, satir, 1, 0)) satir++;
                int bitS = satir - 1;
                int uzunluk = bitS - basS + 1;
                float ortaZ = (yukseklik - 1) * 0.5f - (basS + bitS) * 0.5f;

                SinirKutuEkle(sinirKok.transform, "Sinir_D_" + (++sayac),
                    new Vector3(yerelX + ofset, yarimY, ortaZ),
                    new Vector3(SinirColliderKalinligi, SinirColliderYuksekligi, uzunluk));
            }
        }

        return sinirKok;
    }

    private static bool SinirKenariGerekliMi(string[] satirlar, int x, int satir, int dx, int dSatir)
    {
        char c = KaroOku(satirlar, x, satir);
        if (!ZeminKarosuMu(c)) return false;

        char komsu = KaroOku(satirlar, x + dx, satir + dSatir);
        if (ZeminKarosuMu(komsu)) return false;

        // Çıkış kapılarının ('1', '2') oda dışına (' ') açılan kenarına görünmez duvar koyma;
        // geçişi RoomDoor.blocker ve KapiEsigi yönetir.
        if ((c == '1' || c == '2') && komsu == ' ') return false;

        return true;
    }

    private static void SinirKutuEkle(Transform ebeveyn, string ad, Vector3 konum, Vector3 boyut)
    {
        GameObject go = new GameObject(ad);
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;
        BoxCollider col = go.AddComponent<BoxCollider>();
        col.size = boyut;
    }

    private static void PaletUvUygula(GameObject go, int sutun, int satir)
    {
        if (go == null || !go.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) return;

        Mesh kopya = UnityEngine.Object.Instantiate(mf.sharedMesh);
        kopya.name = go.name + "_Mesh";
        Vector2 uv = new Vector2((sutun + 0.5f) / 4f, 1f - (satir + 0.5f) / 4f);
        Vector2[] uvler = new Vector2[kopya.vertexCount];
        for (int i = 0; i < uvler.Length; i++) uvler[i] = uv;
        kopya.uv = uvler;
        mf.sharedMesh = kopya;
    }

    private static char KaroOku(string[] satirlar, int x, int satir)
    {
        if (satirlar == null || satir < 0 || satir >= satirlar.Length) return ' ';
        string s = satirlar[satir];
        if (s == null || x < 0 || x >= s.Length) return ' ';
        return s[x];
    }

    private static bool ZeminKarosuMu(char c)
    {
        return c != '#' && c != ' ' && c != 'P' && c != 'V';
    }

    private static Vector3 KaroYerelKonumu(int x, int satir, int genislik, int yukseklik)
    {
        return new Vector3(x - (genislik - 1) * 0.5f, 0f, (yukseklik - 1) * 0.5f - satir);
    }

    private static Vector3 MerkezeEnYakinNokta(List<Vector3> noktalar)
    {
        return HedefeEnYakinNokta(noktalar, Vector3.zero);
    }

    private static Vector3 HedefeEnYakinNokta(List<Vector3> noktalar, Vector3 hedef)
    {
        if (noktalar == null || noktalar.Count == 0) return Vector3.zero;

        Vector3 enIyi = noktalar[0];
        float enKucuk = (enIyi - hedef).sqrMagnitude;

        for (int i = 1; i < noktalar.Count; i++)
        {
            float mesafeKare = (noktalar[i] - hedef).sqrMagnitude;
            if (mesafeKare < enKucuk)
            {
                enKucuk = mesafeKare;
                enIyi = noktalar[i];
            }
        }

        return enIyi;
    }

    private static void RendererEkle(List<UnityEngine.Object> hedef, GameObject go)
    {
        if (go == null) return;
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        if (r != null) hedef.Add(r);
    }
}
