// Eski prototip (Zindan Bekçisi, Silahlık, stat sunakları, sabit odalar) kurulum kodu.
// Artık TamPrototipiKur tarafından kullanılmıyor; başvuru için saklanıyor.

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static partial class PrototipSahneKurucu
{
    // Eski sabit oda ölçüleri (zemin üst yüzeyi her zaman y = 0).
    private const float OdaBoyut = 24f;
    private const float BossOdaBoyut = 30f;
    private const float LobiBoyut = 20f;

    private const string GeometriKokAdi = "SavasOdasi";

    /// <summary>Eski elle tasarlanmış oda düzenleri.</summary>
    private enum OdaTipi
    {
        Sutunlu,
        Koridorlu,
        Arena,
        Boss
    }

    // =====================================================================
    // 2 - Sadece savaş odası geometrisi (hızlı göz kontrolü)
    // =====================================================================

    [MenuItem(Menu + "2 - Savaş Odasını Kur", false, 2)]
    public static void SavasOdasiniKur()
    {
        KlasorleriOlustur();
        Materyaller m = MateryalleriOlustur();

        GameObject eski = GameObject.Find(GeometriKokAdi);
        if (eski != null) Object.DestroyImmediate(eski);

        GameObject kok = new GameObject(GeometriKokAdi);
        GameObject oda = OdaGeometrisi(kok.transform, "Oda_Sutunlu", Vector3.zero, OdaTipi.Sutunlu, m);
        YonluIsik(kok.transform);
        IsiklariKur(kok.transform, Vector3.zero, 7f);
        OrtamIsigiAyarla();

        Selection.activeGameObject = oda;
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());

        Debug.Log("[Zar Prototip] Sütunlu oda geometrisi kuruldu (oyuncu/yönetici yok). " +
                  "Oynanabilir kurulum için \"3 - Tam Prototipi Kur\" menüsünü kullan.");
    }

    // =====================================================================
    // Eski oda kurulumu
    // =====================================================================

    private static DungeonRoom OdaKur(OdaTipi tip, Vector3 merkez, Materyaller m, Prefablar p,
        Transform ortamKok, Transform kapiKok, Transform isikKok, Transform odaKok)
    {
        bool boss = tip == OdaTipi.Boss;
        float boyut = boss ? BossOdaBoyut : OdaBoyut;

        OdaGeometrisi(ortamKok, "Oda_" + tip, merkez, tip, m);
        IsiklariKur(isikKok, merkez, boss ? 10f : 7f);

        RoomDoor kapi = KapiKur(kapiKok, merkez, m, tip, boyut);

        GameObject kokGo = new GameObject("Oda_" + tip);
        kokGo.transform.SetParent(odaKok, false);
        kokGo.transform.localPosition = merkez;

        float yari = boyut * 0.5f;
        Transform giris = Nokta("OyuncuGiris", kokGo.transform, new Vector3(0f, 0.1f, -(yari - 3f)));
        Transform sandik = Nokta("SandikNoktasi", kokGo.transform, SandikKonumu(tip));

        Vector3[] dogmaKonumlari = DogmaKonumlari(tip);
        Object[] dogmalar = new Object[dogmaKonumlari.Length];
        for (int i = 0; i < dogmaKonumlari.Length; i++)
        {
            dogmalar[i] = Nokta("DusmanDogma" + (i + 1), kokGo.transform, dogmaKonumlari[i]);
        }

        DungeonRoom oda = kokGo.AddComponent<DungeonRoom>();

        HavuzAyari(tip, out float kovalayanAgirlik, out int enAz, out int enCok);

        new Baglayici(oda)
            .Metin("roomName", OdaAdi(tip))
            .Dogru("bossRoom", boss)
            .Nesne("playerEntry", giris)
            .Dizi("enemySpawns", dogmalar)
            .Nesne("chestSpawn", sandik)
            .Nesne("chaserPrefab", p.kovalayan)
            .Nesne("shooterPrefab", p.mermiAtan)
            .Nesne("bossPrefab", boss ? p.boss : null)
            .Sayi("chaserWeight", kovalayanAgirlik)
            .TamSayi("minEnemies", enAz)
            .TamSayi("maxEnemies", enCok)
            .Nesne("chestPrefab", p.sandik)
            .Nesne("door", kapi)
            .Uygula();

        return oda;
    }

    private static string OdaAdi(OdaTipi tip)
    {
        switch (tip)
        {
            case OdaTipi.Sutunlu: return "Sütunlu Oda";
            case OdaTipi.Koridorlu: return "Koridorlu Oda";
            case OdaTipi.Arena: return "Arena";
            default: return "Zindan Bekçisi";
        }
    }

    /// <summary>Oda havuzu: hangi düşman ağırlıklı ve kaç tane.</summary>
    private static void HavuzAyari(OdaTipi tip, out float kovalayanAgirlik, out int enAz, out int enCok)
    {
        switch (tip)
        {
            case OdaTipi.Sutunlu:
                kovalayanAgirlik = 0.8f;    // ağırlıklı Kovalayan
                enAz = 3;
                enCok = 4;
                break;

            case OdaTipi.Koridorlu:
                kovalayanAgirlik = 0.25f;   // ağırlıklı Mermi atan
                enAz = 3;
                enCok = 4;
                break;

            case OdaTipi.Arena:
                kovalayanAgirlik = 0.5f;    // karışık, daha kalabalık
                enAz = 4;
                enCok = 6;
                break;

            default:
                kovalayanAgirlik = 0f;      // boss odasında havuz kullanılmaz
                enAz = 1;
                enCok = 1;
                break;
        }
    }

    private static Vector3 SandikKonumu(OdaTipi tip)
    {
        // Sandığın taban pedi yerde dursun diye y neredeyse sıfır.
        switch (tip)
        {
            case OdaTipi.Sutunlu: return new Vector3(0f, 0.02f, 0f);
            case OdaTipi.Koridorlu: return new Vector3(0f, 0.02f, -2f);
            case OdaTipi.Arena: return new Vector3(-6f, 0.02f, 0f);
            default: return new Vector3(0f, 0.02f, -2f);
        }
    }

    private static Vector3[] DogmaKonumlari(OdaTipi tip)
    {
        switch (tip)
        {
            case OdaTipi.Sutunlu:
                return new[]
                {
                    new Vector3(-8f, 0f, 8f), new Vector3(8f, 0f, 8f),
                    new Vector3(-8f, 0f, 1f), new Vector3(8f, 0f, 1f),
                    new Vector3(0f, 0f, 9f), new Vector3(0f, 0f, 3f)
                };

            case OdaTipi.Koridorlu:
                // Üç şeridin her birine düşman düşsün.
                return new[]
                {
                    new Vector3(-8f, 0f, 0f), new Vector3(-8f, 0f, 4f),
                    new Vector3(0f, 0f, 3f), new Vector3(0f, 0f, 9f),
                    new Vector3(8f, 0f, 0f), new Vector3(8f, 0f, 4f)
                };

            case OdaTipi.Arena:
                return new[]
                {
                    new Vector3(-9f, 0f, -5f), new Vector3(9f, 0f, -5f),
                    new Vector3(-9f, 0f, 5f), new Vector3(9f, 0f, 5f),
                    new Vector3(-9f, 0f, 0f), new Vector3(9f, 0f, 0f),
                    new Vector3(0f, 0f, 9f)
                };

            default:
                // Boss odasında ilk nokta boss'un doğma yeri.
                return new[] { new Vector3(0f, 0f, 7f) };
        }
    }

    private static GameObject OdaGeometrisi(Transform ebeveyn, string ad, Vector3 merkez, OdaTipi tip, Materyaller m)
    {
        GameObject kok = new GameObject(ad);
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = merkez;

        float boyut = tip == OdaTipi.Boss ? BossOdaBoyut : OdaBoyut;
        ZeminVeDuvarlar(kok.transform, m, boyut, true);

        switch (tip)
        {
            case OdaTipi.Sutunlu:
                // Dört sütun: hem siper hem zar atışını zorlaştıran engel.
                Kutu("Sutun1", kok.transform, new Vector3(-5f, 1.5f, -5f), new Vector3(2f, DuvarYuksekligi, 2f), m.sutun);
                Kutu("Sutun2", kok.transform, new Vector3(5f, 1.5f, -5f), new Vector3(2f, DuvarYuksekligi, 2f), m.sutun);
                Kutu("Sutun3", kok.transform, new Vector3(-5f, 1.5f, 5f), new Vector3(2f, DuvarYuksekligi, 2f), m.sutun);
                Kutu("Sutun4", kok.transform, new Vector3(5f, 1.5f, 5f), new Vector3(2f, DuvarYuksekligi, 2f), m.sutun);
                break;

            case OdaTipi.Koridorlu:
                // Uzun duvarlar odayı üç şeride böler; iki uçtan birbirine bağlı.
                Kutu("Koridor1", kok.transform, new Vector3(-4.5f, 1.5f, -2f), new Vector3(1f, DuvarYuksekligi, 14f), m.duvar);
                Kutu("Koridor2", kok.transform, new Vector3(4.5f, 1.5f, -2f), new Vector3(1f, DuvarYuksekligi, 14f), m.duvar);
                break;

            case OdaTipi.Arena:
                // Arena: ortada tek blok, geniş açık alan.
                Kutu("MerkezBlok", kok.transform, new Vector3(0f, 1.5f, 0f), new Vector3(4f, DuvarYuksekligi, 4f), m.sutun);
                break;

            default:
                // Boss odası: geniş açık alan, köşelerde birkaç siper.
                Kutu("Siper1", kok.transform, new Vector3(-10f, 1.5f, -10f), new Vector3(3f, DuvarYuksekligi, 3f), m.sutun);
                Kutu("Siper2", kok.transform, new Vector3(10f, 1.5f, -10f), new Vector3(3f, DuvarYuksekligi, 3f), m.sutun);
                Kutu("Siper3", kok.transform, new Vector3(-10f, 1.5f, 10f), new Vector3(3f, DuvarYuksekligi, 3f), m.sutun);
                Kutu("Siper4", kok.transform, new Vector3(10f, 1.5f, 10f), new Vector3(3f, DuvarYuksekligi, 3f), m.sutun);
                break;
        }

        return kok;
    }

    private static void ZeminVeDuvarlar(Transform kok, Materyaller m, float boyut, bool kapiBoslugu)
    {
        float yari = boyut * 0.5f;
        float duvarOfset = yari + DuvarKalinligi * 0.5f;
        float uzunluk = boyut + DuvarKalinligi * 2f;
        float duvarY = DuvarYuksekligi * 0.5f;

        // Zemin: üst yüzeyi tam y = 0 olacak şekilde aşağı kaydırılmış 1 birim kalınlık.
        Kutu("Zemin", kok, new Vector3(0f, -0.5f, 0f), new Vector3(boyut, 1f, boyut), m.zemin);

        Kutu("DuvarGuney", kok, new Vector3(0f, duvarY, -duvarOfset),
            new Vector3(uzunluk, DuvarYuksekligi, DuvarKalinligi), m.duvar);
        Kutu("DuvarBati", kok, new Vector3(-duvarOfset, duvarY, 0f),
            new Vector3(DuvarKalinligi, DuvarYuksekligi, uzunluk), m.duvar);
        Kutu("DuvarDogu", kok, new Vector3(duvarOfset, duvarY, 0f),
            new Vector3(DuvarKalinligi, DuvarYuksekligi, uzunluk), m.duvar);

        if (!kapiBoslugu)
        {
            Kutu("DuvarKuzey", kok, new Vector3(0f, duvarY, duvarOfset),
                new Vector3(uzunluk, DuvarYuksekligi, DuvarKalinligi), m.duvar);
            return;
        }

        // Kuzey duvarı ortada 3 birimlik kapı boşluğu bırakacak şekilde iki parça.
        float parca = (uzunluk - KapiGenisligi) * 0.5f;
        float parcaMerkez = (KapiGenisligi + parca) * 0.5f;

        Kutu("DuvarKuzeySol", kok, new Vector3(-parcaMerkez, duvarY, duvarOfset),
            new Vector3(parca, DuvarYuksekligi, DuvarKalinligi), m.duvar);
        Kutu("DuvarKuzeySag", kok, new Vector3(parcaMerkez, duvarY, duvarOfset),
            new Vector3(parca, DuvarYuksekligi, DuvarKalinligi), m.duvar);

        // Kapı eşiği zemini: oyuncu boşluktan geçerken aşağı düşmesin.
        Kutu("KapiEsigi", kok, new Vector3(0f, -0.5f, duvarOfset + 1f),
            new Vector3(KapiGenisligi, 1f, 4f), m.zemin);
    }

    /// <summary>
    /// Çıkış kapısı: boşluğu dolduran blok + durum rengini gösteren çerçeve +
    /// geçiş eşiği noktası. Ayrı kökte olduğu için NavMesh pişirmesine girmez.
    /// </summary>
    private static RoomDoor KapiKur(Transform ebeveyn, Vector3 merkez, Materyaller m, OdaTipi tip, float boyut)
    {
        float duvarOfset = boyut * 0.5f + DuvarKalinligi * 0.5f;

        GameObject kok = new GameObject("Kapi_" + tip);
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = merkez;

        GameObject blok = Kutu("Blok", kok.transform, new Vector3(0f, DuvarYuksekligi * 0.5f, duvarOfset),
            new Vector3(KapiGenisligi, DuvarYuksekligi, DuvarKalinligi), m.kapiBlok);

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);
        GameObject sol = Kutu("CerceveSol", model.transform, new Vector3(-2.2f, 1.7f, duvarOfset),
            new Vector3(1.4f, 3.4f, 1.2f), m.kapiCerceve, false);
        GameObject sag = Kutu("CerceveSag", model.transform, new Vector3(2.2f, 1.7f, duvarOfset),
            new Vector3(1.4f, 3.4f, 1.2f), m.kapiCerceve, false);
        GameObject kiris = Kutu("CerceveKiris", model.transform, new Vector3(0f, 3.6f, duvarOfset),
            new Vector3(5.8f, 0.5f, 1.2f), m.kapiCerceve, false);

        Transform esik = Nokta("EsikNoktasi", kok.transform, new Vector3(0f, 0f, duvarOfset + 1f));

        RoomDoor kapi = kok.AddComponent<RoomDoor>();
        new Baglayici(kapi)
            .Nesne("blocker", blok)
            .Dizi("frameRenderers", new Object[]
            {
                sol.GetComponent<MeshRenderer>(),
                sag.GetComponent<MeshRenderer>(),
                kiris.GetComponent<MeshRenderer>()
            })
            .Nesne("passPoint", esik)
            .Uygula();

        return kapi;
    }

    // =====================================================================
    // Eski lobi etkileşimleri (Silahlık, stat sunakları)
    // =====================================================================

    private static Armory SilahlikKur(Transform ebeveyn, Vector3 konum, Materyaller m)
    {
        GameObject kok = new GameObject("Silahlik");
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = konum;

        // Duvara dayalı bir silah rafı görünümü.
        Kutu("Taban", kok.transform, new Vector3(0f, 0.08f, 0f), new Vector3(3.2f, 0.16f, 1.4f), m.sunak, false);
        Kutu("Arkalik", kok.transform, new Vector3(0f, 1.5f, 0.55f), new Vector3(3.2f, 3f, 0.3f), m.sunak);
        Kutu("Raf1", kok.transform, new Vector3(0f, 1f, 0f), new Vector3(3f, 0.14f, 1f), m.sunak, false);
        Kutu("Raf2", kok.transform, new Vector3(0f, 2f, 0f), new Vector3(3f, 0.14f, 1f), m.sunak, false);
        Kutu("Parilti", kok.transform, new Vector3(0f, 1.5f, 0.35f), new Vector3(2.6f, 2.6f, 0.12f), m.silahlik, false);

        NoktaIsik(kok.transform, new Vector3(0f, 1.8f, -0.8f), new Color(0.6f, 0.8f, 1f), 5.5f, 9f);

        Armory silahlik = kok.AddComponent<Armory>();
        new Baglayici(silahlik)
            .Sayi("radius", 2.8f)
            .Sayi("promptHeight", 2.4f)
            .Uygula();

        return silahlik;
    }

    private static StatAltar SunakKur(Transform ebeveyn, Vector3 konum, StatType stat, Material kristalMat, Materyaller m)
    {
        GameObject kok = new GameObject("Sunak_" + stat);
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = konum;

        Kutu("Kaide", kok.transform, new Vector3(0f, 0.7f, 0f), new Vector3(1.3f, 1.4f, 1.3f), m.sunak);
        Kure("Kristal", kok.transform, new Vector3(0f, 1.85f, 0f), Vector3.one * 0.75f, kristalMat, false);

        NoktaIsik(kok.transform, new Vector3(0f, 1.9f, 0f), StatRengi(stat), 4.5f, 8f);

        StatAltar sunak = kok.AddComponent<StatAltar>();
        new Baglayici(sunak)
            .Numaralandirma("stat", (int)stat)
            .Sayi("radius", 2.3f)
            .Sayi("promptHeight", 2.2f)
            .Uygula();

        return sunak;
    }

    private static Color StatRengi(StatType stat)
    {
        switch (stat)
        {
            case StatType.Strength: return new Color(1f, 0.32f, 0.26f);
            case StatType.Agility: return new Color(0.4f, 1f, 0.5f);
            case StatType.Intellect: return new Color(0.42f, 0.6f, 1f);
            default: return new Color(1f, 0.85f, 0.35f);
        }
    }

    // =====================================================================
    // Eski düşman ve Zindan Bekçisi prefabları
    // =====================================================================

    private static GameObject KovalayanPrefabi(Materyaller m)
    {
        GameObject kok = new GameObject("Kovalayan");

        GameObject govde = Kapsul("Govde", kok.transform, new Vector3(0f, 1f, 0f), Vector3.one, m.kovalayan, true);
        Kutu("Goz", kok.transform, new Vector3(0f, 1.6f, 0.45f), new Vector3(0.52f, 0.14f, 0.1f), m.zar, false);

        NavMeshAgent ajan = kok.AddComponent<NavMeshAgent>();
        AjanAyarla(ajan, 0.5f, 2f, 3.4f, 1.2f);

        EnemyHealth can = kok.AddComponent<EnemyHealth>();
        new Baglayici(can)
            .TamSayi("maxHealth", 80)
            .Sayi("headHeight", 2.3f)
            .Dizi("bodyRenderers", new Object[] { govde.GetComponent<MeshRenderer>() })
            .Renk("baseColor", new Color(0.62f, 0.12f, 0.12f))
            .Renk("telegraphColor", new Color(1f, 0.78f, 0.12f))
            .Uygula();

        kok.AddComponent<ChaserEnemy>();
        CanCubuguEkle(kok.transform, 2.75f, 1.3f, m);

        return PrefabKaydet(kok, "Kovalayan");
    }

    private static GameObject MermiAtanPrefabi(Materyaller m, GameObject mermiPrefabi)
    {
        GameObject kok = new GameObject("MermiAtan");

        GameObject govde = Kapsul("Govde", kok.transform, new Vector3(0f, 1f, 0f), Vector3.one, m.mermiAtan, true);
        Kutu("Goz", kok.transform, new Vector3(0f, 1.6f, 0.45f), new Vector3(0.52f, 0.14f, 0.1f), m.mermi, false);

        NavMeshAgent ajan = kok.AddComponent<NavMeshAgent>();
        AjanAyarla(ajan, 0.5f, 2f, 3f, 0.1f);

        EnemyHealth can = kok.AddComponent<EnemyHealth>();
        new Baglayici(can)
            .TamSayi("maxHealth", 50)
            .Sayi("headHeight", 2.3f)
            .Dizi("bodyRenderers", new Object[] { govde.GetComponent<MeshRenderer>() })
            .Renk("baseColor", new Color(0.36f, 0.16f, 0.52f))
            .Renk("telegraphColor", new Color(1f, 0.3f, 0.75f))
            .Uygula();

        ShooterEnemy atici = kok.AddComponent<ShooterEnemy>();
        new Baglayici(atici)
            .Nesne("projectilePrefab", mermiPrefabi)
            .Uygula();

        CanCubuguEkle(kok.transform, 2.75f, 1.3f, m);

        return PrefabKaydet(kok, "MermiAtan");
    }

    /// <summary>Zindan Bekçisi: diğer düşmanların yaklaşık 2,5 katı, farklı renk.</summary>
    private static GameObject BossPrefabi(Materyaller m, GameObject mermiPrefabi, GameObject kovalayanPrefabi)
    {
        GameObject kok = new GameObject("Boss");

        const float olcek = 2.5f;

        GameObject govde = Kapsul("Govde", kok.transform, new Vector3(0f, olcek, 0f),
            Vector3.one * olcek, m.boss, true);
        Kutu("Goz", kok.transform, new Vector3(0f, olcek * 1.55f, olcek * 0.45f),
            new Vector3(1.3f, 0.28f, 0.25f), m.kritikParcacikKati, false);

        NavMeshAgent ajan = kok.AddComponent<NavMeshAgent>();
        AjanAyarla(ajan, 0.9f, olcek * 2f, 2.6f, 1.5f);

        EnemyHealth can = kok.AddComponent<EnemyHealth>();
        new Baglayici(can)
            .TamSayi("maxHealth", 600)
            .Sayi("headHeight", olcek * 2.1f)
            .Dizi("bodyRenderers", new Object[] { govde.GetComponent<MeshRenderer>() })
            .Renk("baseColor", new Color(0.3f, 0.12f, 0.42f))
            .Renk("telegraphColor", new Color(1f, 0.85f, 0.2f))
            .Renk("enragedColor", new Color(1f, 0.18f, 0.1f))
            .Renk("stunnedColor", new Color(0.45f, 0.55f, 0.85f))
            .Dogru("isBoss", true)
            .Sayi("flameHeight", olcek)
            .Uygula();

        // Hücum yönünü gösteren yer çizgisi.
        GameObject cizgiGo = new GameObject("HucumCizgisi");
        cizgiGo.transform.SetParent(kok.transform, false);
        LineRenderer cizgi = cizgiGo.AddComponent<LineRenderer>();
        CizgiAyarla(cizgi, m.hucumCizgisi, 1.1f,
            new Color(1f, 0.25f, 0.15f), 0.85f, new Color(1f, 0.6f, 0.1f), 0.1f);
        cizgi.enabled = false;

        BossEnemy boss = kok.AddComponent<BossEnemy>();
        new Baglayici(boss)
            .Metin("bossName", "Zindan Bekçisi")
            .Nesne("chargeLine", cizgi)
            .Nesne("projectilePrefab", mermiPrefabi)
            .Nesne("summonPrefab", kovalayanPrefabi)
            .Sayi("muzzleHeight", olcek * 0.9f)
            .Uygula();

        CanCubuguEkle(kok.transform, olcek * 2.4f, 3.2f, m);

        return PrefabKaydet(kok, "Boss");
    }
}
