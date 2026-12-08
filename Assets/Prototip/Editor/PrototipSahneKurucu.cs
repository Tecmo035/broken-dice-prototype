using System.IO;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Prototipin tüm sahne kurulumunu tek tıkla yapan editör menüsü.
/// Editöre elle hiçbir şey eklemek gerekmesin diye materyaller, prefablar,
/// lobi/oda/boss geometrisi, kapılar, sandık noktaları, sunaklar, Silahlık,
/// ışıklar, oyuncu, kamera, yöneticiler ve bütün referans bağlamaları
/// buradan üretilir.
///
/// Menüler her çalıştırmada "sil ve yeniden yap" mantığıyla çalışır;
/// tekrar tekrar basılabilir, bayat referans kalmaz.
/// </summary>
public static partial class PrototipSahneKurucu
{
    private const string Menu = "Zar Prototip/";

    private const string KokKlasor = "Assets/Prototip";
    private const string MateryalKlasor = KokKlasor + "/Materials";
    private const string PrefabKlasor = KokKlasor + "/Prefabs";
    private const string SahneKlasor = KokKlasor + "/Scenes";
    private const string SahneYolu = SahneKlasor + "/Prototip.unity";

    // Ölçüler (zemin üst yüzeyi her zaman y = 0).
    private const float DuvarYuksekligi = 3f;
    private const float DuvarKalinligi = 1f;
    private const float KapiGenisligi = 3f;

    // Lobi merkezde; odalar birbirinden 100 birim uzakta.
    private const float OdaAraligi = 100f;

    // =====================================================================
    // 1 - Klasörler
    // =====================================================================

    [MenuItem(Menu + "1 - Klasörleri Oluştur", false, 1)]
    public static void KlasorleriOlustur()
    {
        string[] klasorler =
        {
            KokKlasor,
            KokKlasor + "/Editor",
            KokKlasor + "/Scripts",
            KokKlasor + "/Scripts/Player",
            KokKlasor + "/Scripts/Camera",
            KokKlasor + "/Scripts/Dice",
            KokKlasor + "/Scripts/Enemies",
            KokKlasor + "/Scripts/Core",
            KokKlasor + "/Scripts/UI",
            KokKlasor + "/Scripts/Items",
            KokKlasor + "/Scripts/VFX",
            KokKlasor + "/Scripts/Audio",
            SahneKlasor,
            MateryalKlasor,
            PrefabKlasor,
            KokKlasor + "/Models",
            KokKlasor + "/VFX",
            KokKlasor + "/Audio"
        };

        foreach (string klasor in klasorler) KlasorGarantile(klasor);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Zar Prototip] Klasörler hazır.");
    }

    private static void KlasorGarantile(string yol)
    {
        if (string.IsNullOrEmpty(yol) || yol == "Assets") return;
        if (AssetDatabase.IsValidFolder(yol)) return;

        string ebeveyn = Path.GetDirectoryName(yol);
        if (string.IsNullOrEmpty(ebeveyn)) return;
        ebeveyn = ebeveyn.Replace('\\', '/');

        KlasorGarantile(ebeveyn);
        AssetDatabase.CreateFolder(ebeveyn, Path.GetFileName(yol));
    }

    /// <summary>
    /// Denge ScriptableObject varlığını yükler; yoksa oluşturur.
    /// Var olan dosyanın üzerine yazmaz, böylece Inspector'dan yapılan ayarlar korunur.
    /// </summary>
    private static GameBalance DengeAsset()
    {
        const string veriKlasoru = KokKlasor + "/Data";
        const string yol = veriKlasoru + "/GameBalance.asset";

        GameBalance mevcut = AssetDatabase.LoadAssetAtPath<GameBalance>(yol);
        if (mevcut != null) return mevcut;

        KlasorGarantile(veriKlasoru);
        GameBalance yeni = ScriptableObject.CreateInstance<GameBalance>();
        AssetDatabase.CreateAsset(yeni, yol);
        AssetDatabase.SaveAssets();
        return yeni;
    }

    // =====================================================================
    // 3 - Tam prototip
    // =====================================================================

    [MenuItem(Menu + "3 - Tam Prototipi Kur", false, 3)]
    public static void TamPrototipiKur()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        KlasorleriOlustur();

        // Prefablar ve geçici nesneler kullanıcının sahnesini kirletmesin, materyal
        // silme işi açık sahnedeki referansları bozmasın diye önce boş sahne açılıyor.
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        Materyaller m = MateryalleriOlustur();
        Prefablar p = PrefablariOlustur(m);
        DusmanPrefablariniKur(m, p.mermi,
            out p.iskeletGardiyan, out p.zincirliMahkum, out p.mantarKulu, out p.dikenKusu);
        BossPrefablariniKur(m, p.mermi, p.iskeletGardiyan, p.mantarKulu,
            out p.bossZarUstasi, out p.bossSahtePeygamber, out p.bossCurukCadi);
        OrtamIsigiAyarla();

        // --- Kökler ---
        GameObject ortamKok = new GameObject("Ortam");     // NavMesh pişirmesine giren tek kök
        GameObject kapiKok = new GameObject("Kapilar");    // pişirmeye girmez
        GameObject isikKok = new GameObject("Isiklar");
        GameObject etkilesimKok = new GameObject("Etkilesimler");
        GameObject odaKok = new GameObject("Odalar");
        GameObject yoneticiler = new GameObject("Yoneticiler");
        GameObject vfxKok = new GameObject("VfxHavuzu");
        // DontDestroyOnLoad için kök nesne olarak kurulur; Imza klipleri ve mikser bağlanır
        AudioManager sesYoneticisi = SesKurucu.AudioManagerKur();

        // --- Yöneticiler ---
        Fx fx = yoneticiler.AddComponent<Fx>();
        VfxHavuzu vfxHavuzu = vfxKok.AddComponent<VfxHavuzu>();
        PrototipHud hud = yoneticiler.AddComponent<PrototipHud>();
        ZarTepsisi zarTepsisi = yoneticiler.AddComponent<ZarTepsisi>();
        PlayerProgress ilerleme = yoneticiler.AddComponent<PlayerProgress>();
        PlayerLoadout donanim = yoneticiler.AddComponent<PlayerLoadout>();
        RunState kosuDurumu = yoneticiler.AddComponent<RunState>();
        CombatModifiers carpanlar = yoneticiler.AddComponent<CombatModifiers>();
        ChestPanel sandikPaneli = yoneticiler.AddComponent<ChestPanel>();
        DungeonSelectPanel secimPaneli = yoneticiler.AddComponent<DungeonSelectPanel>();
        DiceManager zarHavuzu = yoneticiler.AddComponent<DiceManager>();
        DungeonManager zindan = yoneticiler.AddComponent<DungeonManager>();
        BossIntroCard bossGirisKarti = yoneticiler.AddComponent<BossIntroCard>();
        EscapeSequence kacisAkisi = yoneticiler.AddComponent<EscapeSequence>();
        yoneticiler.AddComponent<DebugKeys>();
        DeathScreen olumEkrani = yoneticiler.AddComponent<DeathScreen>();
        DemoEndScreen demoSonu = yoneticiler.AddComponent<DemoEndScreen>();
        DuraklatmaMenusu duraklatma = yoneticiler.AddComponent<DuraklatmaMenusu>();
        HileMenusu hileMenusu = yoneticiler.AddComponent<HileMenusu>();

        // --- Son Sığınak (lobi, sunak, 5 NPC, Zindan Kapısı, NpcPanel) ---
        // Sığınak kendi ışık bütçesini (en fazla 8 nokta ışık) SiginagiKur içinde kurar.
        SiginagiKur(m, ortamKok.transform, isikKok.transform, etkilesimKok.transform, yoneticiler.transform, zindan,
            out Transform lobiDogma, out FragmentAltar sunak, out Bounds siginakSinir);

        // --- Zindan odaları (ızgara düzenlerinden) ---
        Object[] odalar = ZindanOdalariniKur(m, p,
            ortamKok.transform, kapiKok.transform, isikKok.transform, odaKok.transform);

        // --- Tek NavMeshSurface, sadece ortam geometrisini toplar ---
        NavMeshSurface yuzey = ortamKok.AddComponent<NavMeshSurface>();
        yuzey.collectObjects = CollectObjects.Children;
        yuzey.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        yuzey.defaultArea = 0;
        yuzey.layerMask = ~0;

        NavMeshBootstrap boot = ortamKok.AddComponent<NavMeshBootstrap>();
        new Baglayici(boot).Nesne("surface", yuzey).Uygula();

        // --- Yönlü ışık ve son işlem ---
        YonluIsik(isikKok.transform);
        SonIslemKur(isikKok.transform);

        // --- Oyuncu (Elçi FBX + Materyal + AvatarMask + AnimatorController + Köprü) ---
        ElciModelKurucu.ElciVarliklariniHazirla();
        Vector3 oyuncuKonum = lobiDogma.position;
        GameObject oyuncu = OyuncuKur(m, oyuncuKonum,
            out PlayerController kontrol, out PlayerHealth can, out PlayerInteractor etkilesim,
            out Transform gogus, out Transform elRZar, out Renderer[] oyuncuGorseller,
            out Animator elciAnimator, out ElciAnimasyonKoprusu elciKopru, out Transform oyuncuModelKok);

        // --- Kamera ---
        KameraKur(oyuncuKonum, out IsometricCamera isoKamera, out OnuKapatanSaydamlastirma onuKapatan);

        // --- Menzil göstergesi (zar sayısı kaç olursa olsun tek çizgi) ---
        AimIndicator gosterge = MenzilGostergesiKur(m);

        // --- Bütün referansları bağla ---
        new Baglayici(kontrol)
            .Nesne("aimCamera", isoKamera.Cam)
            .Nesne("isoCamera", isoKamera)
            .Nesne("chestPoint", gogus)
            .Uygula();

        new Baglayici(can)
            .Nesne("diceManager", zarHavuzu)
            .Nesne("playerController", kontrol)
            .Dizi("bodyRenderers", oyuncuGorseller)
            .Uygula();

        new Baglayici(elciKopru)
            .Nesne("animator", elciAnimator)
            .Nesne("modelKok", oyuncuModelKok)
            .Nesne("playerController", kontrol)
            .Nesne("playerHealth", can)
            .Nesne("playerInteractor", etkilesim)
            .Nesne("diceManager", zarHavuzu)
            .Nesne("dungeonManager", zindan)
            .Uygula();

        new Baglayici(isoKamera)
            .Nesne("target", oyuncu.transform)
            .Sinir("roomBounds", siginakSinir)
            .Uygula();

        new Baglayici(onuKapatan)
            .Nesne("isoCamera", isoKamera)
            .Nesne("target", oyuncu.transform)
            .Uygula();

        new Baglayici(fx)
            .Nesne("damageTextPrefab", p.hasarYazisi)
            .Nesne("hitBurstPrefab", p.vurusPatlama)
            .Nesne("critBurstPrefab", p.kritikPatlama)
            .Nesne("deathBurstPrefab", p.olumPatlama)
            .Nesne("burnFlamePrefab", p.alev)
            .Nesne("blastBurstPrefab", p.patlamaEfekti)
            .Nesne("bossDeathPrefab", p.bossOlum)
            .Nesne("chestAppearPrefab", p.sandikBelirme)
            .Nesne("shardDropPrefab", p.kirintiParca)
            .Nesne("targetCamera", isoKamera)
            .Nesne("playerTransform", oyuncu.transform)
            .Uygula();

        new Baglayici(zarHavuzu)
            .Nesne("dicePrefab", p.zar)
            .Nesne("player", kontrol)
            .Nesne("chestPoint", gogus)
            .Nesne("throwOrigin", elRZar)
            .Uygula();

        new Baglayici(gosterge)
            .Nesne("player", kontrol)
            .Nesne("diceManager", zarHavuzu)
            .Uygula();

        new Baglayici(zarTepsisi)
            .Nesne("diceManager", zarHavuzu)
            .Uygula();

        new Baglayici(hud)
            .Nesne("playerHealth", can)
            .Nesne("diceManager", zarHavuzu)
            .Nesne("zarTepsisi", zarTepsisi)
            .Nesne("dungeon", zindan)
            .Nesne("interactor", etkilesim)
            .Nesne("runState", kosuDurumu)
            .Nesne("loadout", donanim)
            .Nesne("isoCamera", isoKamera)
            .Uygula();

        new Baglayici(vfxHavuzu)
            .Nesne("havuzKoku", vfxKok.transform)
            .Nesne("isoKamera", isoKamera)
            .Nesne("dungeonManager", zindan)
            .Nesne("fxYoneticisi", fx)
            .Nesne("hud", hud)
            .Uygula();

        new Baglayici(zindan)
            .Dizi("rooms", odalar)
            .Dizi("realms", VeriKurucu.Diyarlar())
            .Nesne("lobbySpawn", lobiDogma)
            .Sinir("lobbyBounds", siginakSinir)
            .Nesne("player", kontrol)
            .Nesne("playerHealth", can)
            .Nesne("diceManager", zarHavuzu)
            .Nesne("runState", kosuDurumu)
            .Nesne("altar", sunak)
            .Nesne("isoCamera", isoKamera)
            .Nesne("onuKapatan", onuKapatan)
            .Uygula();

        new Baglayici(bossGirisKarti)
            .Nesne("isoCamera", isoKamera)
            .Uygula();

        new Baglayici(sandikPaneli)
            .Sayi("cardWidth", 460f)
            .Sayi("cardHeight", 550f)
            .Sayi("cardGap", 32f)
            .Sayi("cardBorderThickness", 4f)
            .Sayi("slotButtonWidth", 370f)
            .Sayi("slotButtonHeight", 168f)
            .Sayi("slotButtonGap", 18f)
            .Uygula();

        new Baglayici(secimPaneli)
            .Nesne("dungeon", zindan)
            .Sayi("windowHeight", 940f)
            .Sayi("columnWidth", 768f)
            .Sayi("columnGap", 36f)
            .Sayi("cellWidth", 236f)
            .Sayi("cellHeight", 114f)
            .Sayi("cellGap", 14f)
            .Sayi("lockedRealmAlpha", 0.72f)
            .Uygula();

        new Baglayici(kacisAkisi)
            .Nesne("dungeon", zindan)
            .Nesne("player", kontrol)
            .Nesne("diceManager", zarHavuzu)
            .Uygula();

        new Baglayici(ilerleme)
            .Nesne("balance", DengeAsset())
            .Uygula();

        new Baglayici(donanim)
            .Nesne("database", VeriKurucu.EsyaVeritabani())
            .Uygula();

        new Baglayici(kosuDurumu)
            .Nesne("database", VeriKurucu.LutufVeritabani())
            .Uygula();

        new Baglayici(olumEkrani)
            .Nesne("dungeon", zindan)
            .Nesne("runState", kosuDurumu)
            .Nesne("progress", ilerleme)
            .Uygula();

        new Baglayici(demoSonu)
            .Nesne("progress", ilerleme)
            .Uygula();

        new Baglayici(duraklatma)
            .Nesne("zindan", zindan)
            .Uygula();

        new Baglayici(hileMenusu)
            .Nesne("dungeon", zindan)
            .Nesne("player", kontrol)
            .Nesne("playerHealth", can)
            .Nesne("diceManager", zarHavuzu)
            .Nesne("runState", kosuDurumu)
            .Nesne("progress", ilerleme)
            .Nesne("loadout", donanim)
            .Nesne("combatModifiers", carpanlar)
            .Nesne("isoCamera", isoKamera)
            .Dizi("enemyPrefabs", new Object[]
            {
                p.iskeletGardiyan,
                p.zincirliMahkum,
                p.mantarKulu,
                p.dikenKusu,
                p.bossZarUstasi,
                p.bossSahtePeygamber,
                p.bossCurukCadi
            })
            .Uygula();

        isoKamera.ApplySettings();

        // Bu bileşenlerin varsayılanları spesifikasyondakiyle aynı; ek ayar gerekmiyor.
        EditorUtility.SetDirty(ilerleme);
        EditorUtility.SetDirty(zarTepsisi);
        EditorUtility.SetDirty(donanim);
        EditorUtility.SetDirty(carpanlar);
        EditorUtility.SetDirty(sandikPaneli);
        EditorUtility.SetDirty(secimPaneli);
        EditorUtility.SetDirty(bossGirisKarti);
        EditorUtility.SetDirty(kacisAkisi);
        EditorUtility.SetDirty(olumEkrani);
        EditorUtility.SetDirty(demoSonu);
        EditorUtility.SetDirty(duraklatma);
        EditorUtility.SetDirty(hileMenusu);
        EditorUtility.SetDirty(vfxHavuzu);
        if (elciKopru != null) EditorUtility.SetDirty(elciKopru);
        if (onuKapatan != null) EditorUtility.SetDirty(onuKapatan);
        if (sesYoneticisi != null) EditorUtility.SetDirty(sesYoneticisi);
        if (sunak != null) EditorUtility.SetDirty(sunak);

        // --- Toon malzemeler, yeralti atmosferi ve diyar volume'lari ---
        GorselKurucu.SahneyeKur(false);

        // --- Kostüm sistemi (FBX importer, materyaller, KostumUygulayici, KostumPaneli, Fısıltı Ruhu) ---
        KostumKurucu.KostumleriKur(false);

        // --- Sahneyi kaydet ---
        KlasorGarantile(SahneKlasor);
        UnityEngine.SceneManagement.Scene sahne = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(sahne);
        EditorSceneManager.SaveScene(sahne, SahneYolu);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Selection.activeGameObject = oyuncu;
        Debug.Log("[Zar Prototip] Tam prototip kuruldu ve kaydedildi: " + SahneYolu +
                  " — Son Sığınak'ta başlıyorsun. NPC'lerle konuş, sonra kuzeydeki zindan kapısına git.");
    }

    // =====================================================================
    // 4 - Derleme ayarları
    // =====================================================================

    [MenuItem(Menu + "4 - Derleme Ayarlarını Hazırla", false, 4)]
    public static void DerlemeAyarlariniHazirla()
    {
        SceneAsset sahne = AssetDatabase.LoadAssetAtPath<SceneAsset>(SahneYolu);
        if (sahne == null)
        {
            Debug.LogError("[Zar Prototip] Sahne bulunamadı: " + SahneYolu +
                           " — Önce \"3 - Tam Prototipi Kur\" menüsünü çalıştır.");
            return;
        }

        // Yalnızca oyun sahneleri derlemeye girsin; şablon SampleScene çıksın.
        // Ana menü varsa ilk sahne odur (oyun hep menüden açılır, oradan Sığınak'a geçer)
        AnaMenuKurucu.DerlemeSahneleriniAyarla();

        PlayerSettings.productName = "Zar Prototip";
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;

        AssetDatabase.SaveAssets();

        Debug.Log("[Zar Prototip] Derleme ayarları hazır:\n" +
                  "  • Sahne listesi: yalnızca " + SahneYolu + " (index 0)\n" +
                  "  • Pencere: 1600x900, Windowed, yeniden boyutlandırılabilir\n" +
                  "ELLE YAPILMASI GEREKENLER:\n" +
                  "  • Project Settings > Player > Color Space = Linear (bloom ve emisyon için)\n" +
                  "  • Project Settings > Quality > Render Pipeline Asset = PC_RPAsset\n" +
                  "  • PC_Renderer varlığında Post-processing açık olmalı\n" +
                  "  • Project Settings > Player > Splash Image > Show Splash Screen kapat (lisans izin veriyorsa)");
    }

    // =====================================================================
    // Lobi etkileşimleri
    // =====================================================================

    private static DungeonEntrance ZindanGirisiKur(Transform ebeveyn, Vector3 konum, Materyaller m)
    {
        GameObject kok = new GameObject("ZindanGirisi");
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = konum;

        // Kök çarpıştırıcısı: görsel mesh'ler tek "Model" çocuğu altında ve collider'sızdır.
        BoxCollider carpisma = kok.AddComponent<BoxCollider>();
        carpisma.center = new Vector3(0f, 2f, 0f);
        carpisma.size = new Vector3(4.8f, 4.2f, 1.4f);

        GameObject model = new GameObject("Model");
        model.transform.SetParent(kok.transform, false);

        Kutu("Taban", model.transform, new Vector3(0f, 0.15f, 0f), new Vector3(5f, 0.3f, 2.2f), m.sunak, false);
        Kutu("SutunSol", model.transform, new Vector3(-1.9f, 1.9f, 0f), new Vector3(0.8f, 3.8f, 0.8f), m.sunak, false);
        Kutu("SutunSag", model.transform, new Vector3(1.9f, 1.9f, 0f), new Vector3(0.8f, 3.8f, 0.8f), m.sunak, false);
        Kutu("Kiris", model.transform, new Vector3(0f, 3.9f, 0f), new Vector3(4.6f, 0.6f, 0.9f), m.sunak, false);

        // Parlayan geçit yüzeyi: lobinin en dikkat çeken şeyi olsun.
        Kutu("Gecit", model.transform, new Vector3(0f, 1.9f, 0f), new Vector3(3f, 3.4f, 0.18f), m.zindanGirisi, false);

        NoktaIsik(kok.transform, new Vector3(0f, 2f, -1.2f), new Color(0.65f, 0.35f, 1f), 7f, 12f);

        DungeonEntrance giris = kok.AddComponent<DungeonEntrance>();
        new Baglayici(giris)
            .Sayi("radius", 3f)
            .Sayi("promptHeight", 2.4f)
            .Uygula();

        return giris;
    }

    // =====================================================================
    // Işıklar ve son işlem
    // =====================================================================

    private static void YonluIsik(Transform kok)
    {
        // Loş, soğuk yönlü ışık: karanlık fantastik hava.
        GameObject go = new GameObject("YonluIsik");
        go.transform.SetParent(kok, false);
        go.transform.localPosition = new Vector3(0f, 14f, 0f);
        go.transform.localRotation = Quaternion.Euler(50f, -30f, 0f);

        Light isik = go.AddComponent<Light>();
        isik.type = LightType.Directional;
        isik.color = new Color(0.55f, 0.62f, 0.88f);
        isik.intensity = 0.38f;
        isik.shadows = LightShadows.Soft;
    }

    /// <summary>Bir alanın sıcak renkli nokta ışıkları ve soğuk dolgu ışığı.</summary>
    private static void IsiklariKur(Transform kok, Vector3 merkez, float ofset, float siddetCarpani = 1f)
    {
        GameObject grup = new GameObject("Isiklar_" + Mathf.RoundToInt(merkez.x));
        grup.transform.SetParent(kok, false);
        grup.transform.localPosition = merkez;

        Vector3[] noktalar =
        {
            new Vector3(-ofset, 2.6f, -ofset),
            new Vector3(ofset, 2.6f, ofset),
            new Vector3(ofset, 2.6f, -ofset),
            new Vector3(-ofset, 2.6f, ofset)
        };

        for (int i = 0; i < noktalar.Length; i++)
        {
            NoktaIsik(grup.transform, noktalar[i], new Color(1f, 0.48f, 0.18f), 7.5f * siddetCarpani, ofset * 2.2f);
        }

        // Merkeze soğuk, çok loş bir dolgu ışığı: köşeler tamamen kararmasın.
        NoktaIsik(grup.transform, new Vector3(0f, 6f, 0f), new Color(0.4f, 0.5f, 0.85f), 2.2f * siddetCarpani, ofset * 3.6f);
    }

    private static Light NoktaIsik(Transform ebeveyn, Vector3 konum, Color renk, float siddet, float menzil)
    {
        GameObject go = new GameObject("NoktaIsik");
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;

        Light isik = go.AddComponent<Light>();
        isik.type = LightType.Point;
        isik.color = renk;
        isik.intensity = siddet;
        isik.range = menzil;
        isik.shadows = LightShadows.None;

        return isik;
    }

    /// <summary>
    /// URP son işlem kurulumu: bloom, vignette, tonemapping ve renk ayarı.
    /// Emisyonlu malzemeler (zar, sonuç çerçevesi, sandık, geçit, efektler)
    /// 1'in üzerinde parladığı için bloom eşiğini aşar.
    ///
    /// Bu metot hata verirse gövdesini silmek yeterli: oyun post-processing
    /// olmadan da aynı oynanır, sadece daha sönük görünür.
    /// </summary>
    private static void SonIslemKur(Transform kok)
    {
        string yol = KokKlasor + "/VFX/PrototipVolume.asset";
        AssetDatabase.DeleteAsset(yol);

        UnityEngine.Rendering.VolumeProfile profil =
            ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
        AssetDatabase.CreateAsset(profil, yol);

        Tonemapping tone = VolumeBileseni<Tonemapping>(profil);
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.Neutral;

        Bloom bloom = VolumeBileseni<Bloom>(profil);
        bloom.intensity.overrideState = true;
        bloom.intensity.value = 1.15f;
        bloom.threshold.overrideState = true;
        bloom.threshold.value = 0.85f;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = 0.72f;
        bloom.tint.overrideState = true;
        bloom.tint.value = new Color(1f, 0.93f, 0.82f);

        Vignette vignette = VolumeBileseni<Vignette>(profil);
        vignette.intensity.overrideState = true;
        vignette.intensity.value = 0.38f;
        vignette.smoothness.overrideState = true;
        vignette.smoothness.value = 0.45f;

        ColorAdjustments renk = VolumeBileseni<ColorAdjustments>(profil);
        renk.contrast.overrideState = true;
        renk.contrast.value = 14f;
        renk.saturation.overrideState = true;
        renk.saturation.value = -6f;

        EditorUtility.SetDirty(profil);
        AssetDatabase.SaveAssets();

        GameObject go = new GameObject("SonIslemVolume");
        go.transform.SetParent(kok, false);

        UnityEngine.Rendering.Volume volume = go.AddComponent<UnityEngine.Rendering.Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.sharedProfile = profil;
    }

    /// <summary>
    /// Volume bileşenini profile ekler VE varlık dosyasına yazar.
    /// VolumeProfile.Add tek başına alt varlığı kaydetmez; AddObjectToAsset olmadan
    /// ayarlar Unity yeniden yüklenince kaybolur.
    /// </summary>
    private static T VolumeBileseni<T>(UnityEngine.Rendering.VolumeProfile profil)
        where T : UnityEngine.Rendering.VolumeComponent
    {
        T bilesen = profil.Add<T>(true);
        bilesen.name = typeof(T).Name;
        bilesen.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(bilesen, profil);
        return bilesen;
    }

    private static void OrtamIsigiAyarla()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.052f, 0.054f, 0.082f);
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
    }

    // =====================================================================
    // Oyuncu ve kamera
    // =====================================================================

    private static GameObject OyuncuKur(Materyaller m, Vector3 konum,
        out PlayerController kontrol, out PlayerHealth can, out PlayerInteractor etkilesim,
        out Transform gogus, out Transform elRZar, out Renderer[] gorseller,
        out Animator elciAnimator, out ElciAnimasyonKoprusu elciKopru, out Transform modelKok)
    {
        GameObject kok = new GameObject("Oyuncu");
        kok.transform.position = konum;

        // Pivot ayak hizasında (y = 0): Elçi modeline göre boy 1.84, yarıçap 0.35, merkez (0, 0.92, 0).
        CharacterController cc = kok.AddComponent<CharacterController>();
        cc.height = ElciModelKurucu.ElciBoy;
        cc.radius = ElciModelKurucu.ElciYaricap;
        cc.center = new Vector3(0f, ElciModelKurucu.ElciBoy * 0.5f, 0f);
        cc.slopeLimit = 50f;
        cc.stepOffset = 0.3f;
        cc.skinWidth = 0.04f;
        cc.minMoveDistance = 0f;

        // Tüm görsel parçalar collider'sız "Model" çocuğu altında; işlevsel bileşenler kökte kalır.
        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);
        modelKok = model.transform;

        /* Eski kapsül kurulumu (artık kullanılmıyor; Elci.fbx ile değiştirildi):
        Kapsul("Govde", model.transform, new Vector3(0f, 1f, 0f), Vector3.one, m.oyuncu, false);
        Kutu("Yon", model.transform, new Vector3(0f, 1.15f, 0.55f),
            new Vector3(0.34f, 0.26f, 0.5f), m.oyuncuYon, false);
        */

        bool elciKuruldu = ElciModelKurucu.ElciModeliniYerlestir(
            model.transform,
            out elciAnimator,
            out Transform gogusZar,
            out elRZar,
            out gorseller);

        if (elciKuruldu && gogusZar != null)
        {
            gogus = gogusZar;
        }
        else
        {
            gogus = Nokta("GogusNoktasi", kok.transform, new Vector3(0f, 1.2f, 0f));
        }

        // Oyuncuyu takip eden yumuşak, sıcak ve gölgesiz nokta ışık (karanlık köşelerde okunabilirlik).
        Light oyuncuIsik = NoktaIsik(kok.transform, new Vector3(0f, 1.85f, 0f),
            new Color(1f, 0.86f, 0.64f), 2.2f, 6.5f);
        oyuncuIsik.name = "OyuncuIsigi";
        oyuncuIsik.shadows = LightShadows.None;

        // Oyuncu ayak altı gölge diski ve altın (#F2B84B) halka göstergesi (0.35 yarıçapa uyumlu).
        AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Oyuncu);

        kontrol = kok.AddComponent<PlayerController>();
        can = kok.AddComponent<PlayerHealth>();
        etkilesim = kok.AddComponent<PlayerInteractor>();
        VurulmaParlamasiGarantile(kok);
        elciKopru = kok.AddComponent<ElciAnimasyonKoprusu>();

        if (gorseller == null || gorseller.Length == 0)
        {
            gorseller = model.GetComponentsInChildren<Renderer>(true);
        }

        return kok;
    }

    private static GameObject KameraKur(Vector3 hedefKonum, out IsometricCamera iso, out OnuKapatanSaydamlastirma onuKapatan)
    {
        GameObject go = new GameObject("IzometrikKamera");
        go.tag = "MainCamera";

        Camera cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.012f, 0.012f, 0.022f);
        cam.allowHDR = true;

        UniversalAdditionalCameraData urpVeri = go.AddComponent<UniversalAdditionalCameraData>();
        urpVeri.renderPostProcessing = true;
        urpVeri.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        urpVeri.renderShadows = true;

        iso = go.AddComponent<IsometricCamera>();
        iso.ApplySettings();
        onuKapatan = go.AddComponent<OnuKapatanSaydamlastirma>();
        go.AddComponent<AudioListener>();

        Quaternion rot = iso.ViewRotation;
        go.transform.SetPositionAndRotation(hedefKonum - rot * Vector3.forward * 30f, rot);

        return go;
    }

    private static AimIndicator MenzilGostergesiKur(Materyaller m)
    {
        GameObject kok = new GameObject("MenzilGostergesi");

        LineRenderer cizgi = kok.AddComponent<LineRenderer>();
        CizgiAyarla(cizgi, m.menzilCizgisi, 0.09f,
            new Color(1f, 0.85f, 0.45f), 0.75f, new Color(1f, 0.45f, 0.12f), 0f);
        cizgi.enabled = false;

        return kok.AddComponent<AimIndicator>();
    }

    private static void CizgiAyarla(LineRenderer cizgi, Material mat, float genislik,
        Color basRenk, float basAlfa, Color sonRenk, float sonAlfa)
    {
        cizgi.sharedMaterial = mat;
        cizgi.useWorldSpace = true;
        cizgi.positionCount = 2;
        cizgi.widthMultiplier = genislik;
        cizgi.numCapVertices = 2;
        cizgi.alignment = LineAlignment.View;
        cizgi.textureMode = LineTextureMode.Stretch;
        cizgi.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cizgi.receiveShadows = false;
        cizgi.colorGradient = Gradient2(basRenk, basAlfa, sonRenk, sonAlfa);
    }

    // =====================================================================
    // Prefablar
    // =====================================================================

    private class Prefablar
    {
        public GameObject zar;
        public GameObject sonucGostergesi;
        public GameObject kovalayan;
        public GameObject mermiAtan;
        public GameObject iskeletGardiyan;
        public GameObject zincirliMahkum;
        public GameObject mantarKulu;
        public GameObject dikenKusu;
        public GameObject boss;
        public GameObject bossZarUstasi;
        public GameObject bossSahtePeygamber;
        public GameObject bossCurukCadi;
        public GameObject mermi;
        public GameObject hasarYazisi;
        public GameObject vurusPatlama;
        public GameObject kritikPatlama;
        public GameObject olumPatlama;
        public GameObject patlamaEfekti;
        public GameObject bossOlum;
        public GameObject sandikBelirme;
        public GameObject alev;
        public GameObject sandik;
        public GameObject kirintiParca;
    }

    private static Prefablar PrefablariOlustur(Materyaller m)
    {
        // Oyuncu objeleri FBX malzemesi ve Animator Controller'ları prefab kurulumundan önce hazır olsun.
        GorselKurucu.OyuncuMalzemesiGarantile();
        OyuncuModelKurucu.TumAnimatorControllerlariKur();

        Prefablar p = new Prefablar();

        p.vurusPatlama = ParcacikPrefabi("VurusPatlama", m.vurusParcacik,
            new Color(1f, 0.95f, 0.75f), 36, 8.5f, 0.28f, 0.55f);
        p.kritikPatlama = ParcacikPrefabi("KritikPatlama", m.kritikParcacik,
            new Color(1f, 0.55f, 0.12f), 120, 17f, 0.46f, 0.9f);
        p.olumPatlama = ParcacikPrefabi("OlumPatlama", m.vurusParcacik,
            new Color(0.9f, 0.3f, 0.3f), 32, 6f, 0.32f, 0.7f);
        p.patlamaEfekti = ParcacikPrefabi("PatlamaEfekti", m.kritikParcacik,
            new Color(1f, 0.42f, 0.1f), 150, 19f, 0.55f, 0.85f);
        p.bossOlum = ParcacikPrefabi("BossOlum", m.kritikParcacik,
            new Color(1f, 0.4f, 0.15f), 320, 26f, 0.85f, 1.5f);
        p.sandikBelirme = ParcacikPrefabi("SandikBelirme", m.vurusParcacik,
            new Color(1f, 0.85f, 0.4f), 60, 5f, 0.3f, 0.8f);

        p.alev = AlevPrefabi(m.kritikParcacik);

        p.hasarYazisi = HasarYazisiPrefabi();
        p.sonucGostergesi = SonucGostergesiPrefabi(m);
        p.mermi = MermiPrefabi(m);
        p.zar = ZarPrefabi(m, p.sonucGostergesi);
        p.sandik = SandikPrefabi(m);
        p.kirintiParca = OyuncuModelKurucu.KirintiPrefabiKur();

        AssetDatabase.SaveAssets();
        return p;
    }

    /// <summary>
    /// Mevcut sahneyi yeniden kurmadan Zar.prefab, Sandik.prefab ve açık sahnedeki
    /// Fx/RoomDoor/TrapTile referanslarını yeni Oyuncu FBX modelleriyle günceller.
    /// </summary>
    public static void OyuncuPrefablariniGuncelle(GameObject kirintiPrefab)
    {
        // Prefablar yerinde güncellenir (silinip yeniden kurulmaz) ki kurulu sahnedeki
        // dicePrefab/chestPrefab referanslarının fileID'leri kopmasın.
        if (!OyuncuModelKurucu.ZarPrefabiniYerindeGuncelle(PrefabKlasor + "/Zar.prefab"))
        {
            Debug.LogWarning("[Zar Prototip] Zar.prefab yerinde güncellenemedi (prefab ya da FBX eksik).");
        }
        if (!OyuncuModelKurucu.SandikPrefabiniYerindeGuncelle(PrefabKlasor + "/Sandik.prefab"))
        {
            Debug.LogWarning("[Zar Prototip] Sandik.prefab yerinde güncellenemedi (prefab ya da FBX eksik).");
        }

        // Açık sahnedeki Fx bileşenine KirintiParca prefabını bağla.
        Fx sahneFx = Object.FindFirstObjectByType<Fx>();
        if (sahneFx != null && kirintiPrefab != null)
        {
            new Baglayici(sahneFx).Nesne("shardDropPrefab", kirintiPrefab).Uygula();
            EditorUtility.SetDirty(sahneFx);
        }
    }

    private static GameObject ZarPrefabi(Materyaller m, GameObject sonucGostergesi)
    {
        GameObject kok = new GameObject("Zar");

        // Görseller "Model" altında (collider'sız); iz, tip etiketi ve bileşenler kökte kalır.
        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);
        bool fbxKuruldu = OyuncuModelKurucu.ZarModelleriniKur(
            model.transform, out GameObject[] saglamModeller, out GameObject[] catlakModeller);
        if (!fbxKuruldu)
        {
            Kutu("Govde", model.transform, Vector3.zero, Vector3.one * 0.45f, m.zar, false);
            model.transform.localScale = Vector3.one * OyuncuModelKurucu.ZarDunyaOlcegi;
            OyuncuModelKurucu.ZarDisHatlariniKur(model.transform, m.zarDisHat, OyuncuModelKurucu.ZarDisHatOlcegi);
        }

        TextMeshPro tipEtiketi = OyuncuModelKurucu.ZarTipEtiketiKur(kok.transform);

        TrailRenderer iz = kok.AddComponent<TrailRenderer>();
        iz.sharedMaterial = m.zarIz;
        iz.time = 0.3f;
        iz.widthMultiplier = 0.42f;
        iz.minVertexDistance = 0.04f;
        iz.numCapVertices = 4;
        iz.alignment = LineAlignment.View;
        iz.textureMode = LineTextureMode.Stretch;
        iz.emitting = false;
        iz.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        iz.receiveShadows = false;
        iz.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        iz.colorGradient = Gradient2(
            new Color(1f, 0.90f, 0.62f), 0.95f,
            new Color(242f / 255f, 184f / 255f, 75f / 255f), 0f);

        Dice zar = kok.AddComponent<Dice>();
        Baglayici bag = new Baglayici(zar)
            .Nesne("trail", iz)
            .Nesne("resultDisplayPrefab", sonucGostergesi)
            .Nesne("modelRoot", model.transform)
            .Sayi("modelScale", OyuncuModelKurucu.ZarDunyaOlcegi)
            .Sayi("outlineScale", OyuncuModelKurucu.ZarDisHatOlcegi)
            .Nesne("goldOutlineMaterial", m.zarDisHat)
            .Nesne("typeLabel", tipEtiketi);
        if (fbxKuruldu)
        {
            bag.Dizi("faceModels", saglamModeller)
               .Dizi("crackedFaceModels", catlakModeller);
        }
        bag.Uygula();

        return PrefabKaydet(kok, "Zar");
    }

    /// <summary>
    /// Sonuç göstergesi: zarın üstünde büyük 3B TMP sayı, "d8 → 7" etiketi ve kritikte
    /// büyük altın (#F2B84B) "KRİTİK" başlığı. Dönerken slot makinesi gibi karışır,
    /// sonuç belirince pop ile büyür ve düşmana iner.
    /// </summary>
    private static GameObject SonucGostergesiPrefabi(Materyaller m)
    {
        GameObject kok = new GameObject("SonucGostergesi");

        GameObject gorsel = new GameObject("Gorsel");
        gorsel.transform.SetParent(kok.transform, false);

        // Büyük sonuç sayısı (çerçevenin önünde).
        TextMeshPro sayiYazi = DunyaTmpOlustur(
            gorsel.transform, "Sayi", new Vector3(0f, 0f, -0.02f),
            "6", 6f, Color.white, new Vector2(4f, 1.8f));

        // Sonuç biçim etiketi ("d8 → 7").
        TextMeshPro sonucEtiketi = DunyaTmpOlustur(
            gorsel.transform, "SonucEtiketi", new Vector3(0f, 0.62f, -0.02f),
            "d6 → 6", 3.1f, Color.white, new Vector2(5.5f, 1.2f));
        sonucEtiketi.gameObject.SetActive(false);

        // Kritik (en yüksek yüz) geldiğinde açılan altın "KRİTİK" etiketi.
        TextMeshPro kritikEtiketi = DunyaTmpOlustur(
            gorsel.transform, "KritikEtiketi", new Vector3(0f, 1.12f, -0.02f),
            "KRİTİK", 4.2f, UiKit.Gold, new Vector2(5.5f, 1.2f));
        kritikEtiketi.gameObject.SetActive(false);

        GameObject cerceve = Kutu("Cerceve", gorsel.transform, new Vector3(0f, 0f, 0.08f),
            new Vector3(0.85f, 0.85f, 0.06f), m.sonucCerceve, false);

        DiceResultDisplay gostergeBilesen = kok.AddComponent<DiceResultDisplay>();
        new Baglayici(gostergeBilesen)
            .Nesne("numberText", sayiYazi)
            .Nesne("resultLabel", sonucEtiketi)
            .Nesne("critLabel", kritikEtiketi)
            .Nesne("frameRenderer", cerceve.GetComponent<MeshRenderer>())
            .Nesne("visual", gorsel.transform)
            .Uygula();

        return PrefabKaydet(kok, "SonucGostergesi");
    }

    private static TextMeshPro DunyaTmpOlustur(
        Transform ebeveyn,
        string ad,
        Vector3 yerelKonum,
        string metin,
        float boyut,
        Color renk,
        Vector2 kutuBoyutu)
    {
        GameObject go = new GameObject(ad);
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = yerelKonum;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
        tmp.text = metin;
        tmp.fontSize = boyut;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.color = renk;
        tmp.rectTransform.sizeDelta = kutuBoyutu;

        if (tmp.TryGetComponent(out MeshRenderer mr))
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        return tmp;
    }

    /// <summary>
    /// Düşmanın üstüne can çubuğu ekler. Dolgu, sol kenarda duran pivotun
    /// x ölçeğiyle büyütülüp küçültülür; birim genişlik 1'dir.
    /// </summary>
    private static EnemyHealthBar CanCubuguEkle(Transform ebeveyn, float yukseklik, float genislik, Materyaller m)
    {
        GameObject kok = new GameObject("CanCubugu");
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = new Vector3(0f, yukseklik, 0f);

        GameObject gorsel = new GameObject("Gorsel");
        gorsel.transform.SetParent(kok.transform, false);
        gorsel.transform.localScale = new Vector3(genislik, 1f, 1f);

        Kutu("Arka", gorsel.transform, new Vector3(0f, 0f, 0.02f),
            new Vector3(1.06f, 0.17f, 0.03f), m.canArka, false);

        GameObject kayipPivot = new GameObject("KayipPivot");
        kayipPivot.transform.SetParent(gorsel.transform, false);
        kayipPivot.transform.localPosition = new Vector3(-0.5f, 0f, 0.01f);
        Kutu("Kayip", kayipPivot.transform, new Vector3(0.5f, 0f, 0f),
            new Vector3(1f, 0.12f, 0.03f), m.canKayip, false);

        GameObject dolguPivot = new GameObject("DolguPivot");
        dolguPivot.transform.SetParent(gorsel.transform, false);
        dolguPivot.transform.localPosition = new Vector3(-0.5f, 0f, 0f);
        Kutu("Dolgu", dolguPivot.transform, new Vector3(0.5f, 0f, 0f),
            new Vector3(1f, 0.12f, 0.03f), m.canDolgu, false);

        EnemyHealthBar cubuk = kok.AddComponent<EnemyHealthBar>();
        new Baglayici(cubuk)
            .Nesne("fillPivot", dolguPivot.transform)
            .Nesne("ghostPivot", kayipPivot.transform)
            .Nesne("visual", gorsel.transform)
            .Uygula();

        return cubuk;
    }

    private static void AjanAyarla(NavMeshAgent ajan, float yaricap, float yukseklik, float hiz, float durmaMesafesi)
    {
        ajan.radius = yaricap;
        ajan.height = yukseklik;
        ajan.baseOffset = 0f;
        ajan.speed = hiz;
        ajan.acceleration = 20f;
        ajan.angularSpeed = 720f;
        ajan.stoppingDistance = durmaMesafesi;
        ajan.autoBraking = true;
        ajan.autoRepath = true;
        ajan.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
    }

    private static GameObject MermiPrefabi(Materyaller m)
    {
        GameObject kok = new GameObject("Mermi");

        // Tetikleyici collider kökte: mermi kendi küresel taramasını yapar, zarın hedefi olmaz.
        SphereCollider carpisma = kok.AddComponent<SphereCollider>();
        carpisma.radius = 0.2f;
        carpisma.isTrigger = true;

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);
        Kure("Govde", model.transform, Vector3.zero, Vector3.one * 0.38f, m.mermi, false);

        TrailRenderer iz = kok.AddComponent<TrailRenderer>();
        iz.sharedMaterial = m.mermiIz;
        iz.time = 0.18f;
        iz.widthMultiplier = 0.26f;
        iz.minVertexDistance = 0.04f;
        iz.numCapVertices = 3;
        iz.alignment = LineAlignment.View;
        iz.textureMode = LineTextureMode.Stretch;
        iz.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        iz.receiveShadows = false;
        iz.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        iz.colorGradient = Gradient2(
            new Color(1f, 0.35f, 0.9f), 0.9f,
            new Color(0.5f, 0.1f, 0.6f), 0f);

        kok.AddComponent<EnemyProjectile>();

        return PrefabKaydet(kok, "Mermi");
    }

    private static GameObject SandikPrefabi(Materyaller m)
    {
        GameObject kok = new GameObject("Sandik");

        // Kök çarpıştırıcısı sandık boyutunda; görseller collider'sız "Model" altında.
        BoxCollider carpisma = kok.AddComponent<BoxCollider>();
        carpisma.center = new Vector3(0f, 0.5f, 0f);
        carpisma.size = new Vector3(1.2f, 1f, 1f);

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);

        GameObject govde = new GameObject("Govde");
        govde.transform.SetParent(model.transform, false);

        bool fbxKuruldu = OyuncuModelKurucu.SandikModelleriniKur(
            govde.transform, out GameObject[] turModelleri, out Animator[] turAnimatorleri);

        if (fbxKuruldu)
        {
            // FBX sandıkların pivotu tabandadır (y = 0); hafifçe havada süzülmesi için küçük taban ofseti.
            govde.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        }
        else
        {
            Kutu("Taban", model.transform, new Vector3(0f, 0.04f, 0f), new Vector3(1.6f, 0.08f, 1.6f), m.sunak, false);
            govde.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            Kutu("Kasa", govde.transform, Vector3.zero, new Vector3(1.05f, 0.7f, 0.8f), m.sunak, false);
            Kutu("Kapak", govde.transform, new Vector3(0f, 0.42f, 0f), new Vector3(1.12f, 0.16f, 0.88f), m.sandik, false);
        }

        NoktaIsik(kok.transform, new Vector3(0f, 1.15f, 0f), new Color(1f, 0.82f, 0.35f), 2.6f, 6f); // Altın sandık albedosunu patlatmasın diye kısık

        TreasureChest sandik = kok.AddComponent<TreasureChest>();
        Baglayici bag = new Baglayici(sandik)
            .Nesne("body", govde.transform)
            .Sayi("radius", 2.5f)
            .Sayi("promptHeight", 1.6f);
        if (fbxKuruldu)
        {
            bag.Dizi("kindModels", turModelleri)
               .Dizi("kindAnimators", turAnimatorleri);
        }
        bag.Uygula();

        return PrefabKaydet(kok, "Sandik");
    }

    private static Font YaziFontu()
    {
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return font;
    }

    private static GameObject HasarYazisiPrefabi()
    {
        GameObject kok = new GameObject("HasarYazisi");

        TextMeshPro yazi = kok.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) yazi.font = TMP_Settings.defaultFontAsset;
        yazi.text = "0";
        yazi.fontSize = 6.2f;
        yazi.fontStyle = FontStyles.Bold;
        yazi.alignment = TextAlignmentOptions.Center;
        yazi.textWrappingMode = TextWrappingModes.NoWrap;
        yazi.color = Color.white;
        yazi.rectTransform.sizeDelta = new Vector2(6f, 2f);

        if (yazi.TryGetComponent(out MeshRenderer mr))
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        DamageText bilesen = kok.AddComponent<DamageText>();
        new Baglayici(bilesen)
            .Nesne("label", yazi)
            .Uygula();

        return PrefabKaydet(kok, "HasarYazisi");
    }

    private static GameObject AlevPrefabi(Material mat)
    {
        GameObject kok = new GameObject("AlevEfekti");

        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 1f;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
        ana.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.52f, 0.12f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(-0.4f);   // alev yukarı çıksın
        ana.simulationSpace = ParticleSystemSimulationSpace.Local;
        ana.maxParticles = 150;

        ParticleSystem.EmissionModule cikis = ps.emission;
        cikis.enabled = true;
        cikis.rateOverTime = 45f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.enabled = true;
        sekil.shapeType = ParticleSystemShapeType.Sphere;
        sekil.radius = 0.38f;

        ParticleSystem.ColorOverLifetimeModule solma = ps.colorOverLifetime;
        solma.enabled = true;
        solma.color = new ParticleSystem.MinMaxGradient(Gradient2(
            new Color(1f, 0.85f, 0.4f), 1f,
            new Color(0.9f, 0.15f, 0.05f), 0f));

        ParticleSystem.SizeOverLifetimeModule kucul = ps.sizeOverLifetime;
        kucul.enabled = true;
        kucul.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.15f));

        ParcacikRenderer(kok, mat);

        return PrefabKaydet(kok, "AlevEfekti");
    }

    private static GameObject ParcacikPrefabi(string ad, Material mat, Color renk,
        int adet, float hiz, float boyut, float yasam)
    {
        GameObject kok = new GameObject(ad);

        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule ana = ps.main;
        ana.loop = false;
        ana.duration = 0.6f;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(yasam * 0.55f, yasam);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(hiz * 0.35f, hiz);
        ana.startSize = new ParticleSystem.MinMaxCurve(boyut * 0.5f, boyut);
        ana.startColor = new ParticleSystem.MinMaxGradient(renk);
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(0.45f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = Mathf.Max(400, adet * 2);

        ParticleSystem.EmissionModule cikis = ps.emission;
        cikis.enabled = true;
        cikis.rateOverTime = 0f;
        cikis.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(adet, 1, 1000)) });

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.enabled = true;
        sekil.shapeType = ParticleSystemShapeType.Sphere;
        sekil.radius = 0.15f;

        ParticleSystem.ColorOverLifetimeModule solma = ps.colorOverLifetime;
        solma.enabled = true;
        solma.color = new ParticleSystem.MinMaxGradient(Gradient2(Color.white, 1f, Color.white, 0f));

        ParticleSystem.SizeOverLifetimeModule kucul = ps.sizeOverLifetime;
        kucul.enabled = true;
        kucul.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));

        ParcacikRenderer(kok, mat);

        OneShotParticle tek = kok.AddComponent<OneShotParticle>();
        new Baglayici(tek)
            .Sayi("lifetime", yasam + 0.6f)
            .Dizi("systems", new Object[] { ps })
            .Uygula();

        return PrefabKaydet(kok, ad);
    }

    private static void ParcacikRenderer(GameObject go, Material mat)
    {
        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.alignment = ParticleSystemRenderSpace.View;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }

    private static GameObject PrefabKaydet(GameObject gecici, string ad)
    {
        string yol = PrefabKlasor + "/" + ad + ".prefab";
        AssetDatabase.DeleteAsset(yol);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(gecici, yol);
        Object.DestroyImmediate(gecici);

        if (prefab == null) Debug.LogError("[Zar Prototip] Prefab kaydedilemedi: " + yol);
        return prefab;
    }

    // =====================================================================
    // Materyaller
    // =====================================================================

    private class Materyaller
    {
        public Material zemin;
        public Material duvar;
        public Material sutun;
        public Material kapiBlok;
        public Material kapiCerceve;
        public Material sunak;
        public Material zindanGirisi;
        public Material silahlik;
        public Material sandik;
        public Material kristalGuc;
        public Material kristalCeviklik;
        public Material kristalZeka;
        public Material kristalDayaniklilik;
        public Material oyuncu;
        public Material oyuncuYon;
        public Material zar;
        public Material zarDisHat;
        public Material zarIz;
        public Material sonucCerceve;
        public Material menzilCizgisi;
        public Material hucumCizgisi;
        public Material kovalayan;
        public Material mermiAtan;
        public Material boss;
        public Material mermi;
        public Material mermiIz;
        public Material canArka;
        public Material canDolgu;
        public Material canKayip;
        public Material vurusParcacik;
        public Material kritikParcacik;
        public Material kritikParcacikKati;
    }

    private static Materyaller MateryalleriOlustur()
    {
        Materyaller m = new Materyaller();

        m.zemin = Lit("M_Zemin", new Color(0.085f, 0.085f, 0.105f), 0.22f, Color.black);
        m.duvar = Lit("M_Duvar", new Color(0.048f, 0.048f, 0.064f), 0.1f, Color.black);
        m.sutun = Lit("M_Sutun", new Color(0.125f, 0.112f, 0.13f), 0.28f, Color.black);

        m.kapiBlok = Lit("M_KapiBlok", new Color(0.05f, 0.045f, 0.06f), 0.35f, new Color(0.06f, 0.015f, 0.02f));
        m.kapiCerceve = Lit("M_KapiCerceve", new Color(0.32f, 0.05f, 0.06f), 0.4f, new Color(0.22f, 0.02f, 0.03f));

        m.sunak = Lit("M_Sunak", new Color(0.16f, 0.15f, 0.17f), 0.25f, Color.black);
        m.zindanGirisi = Lit("M_ZindanGirisi", new Color(0.4f, 0.2f, 0.8f), 0.6f, new Color(1.2f, 0.45f, 2.6f));
        m.silahlik = Lit("M_Silahlik", new Color(0.35f, 0.5f, 0.75f), 0.6f, new Color(0.5f, 0.9f, 1.8f));

        // Sandık kapağı: odanın dikkat çeken altın parıltısı.
        m.sandik = Lit("M_Sandik", new Color(1f, 0.82f, 0.4f), 0.7f, new Color(2.2f, 1.5f, 0.5f));

        m.kristalGuc = Lit("M_KristalGuc", new Color(1f, 0.32f, 0.26f), 0.7f, new Color(1.4f, 0.35f, 0.25f));
        m.kristalCeviklik = Lit("M_KristalCeviklik", new Color(0.4f, 1f, 0.5f), 0.7f, new Color(0.35f, 1.4f, 0.5f));
        m.kristalZeka = Lit("M_KristalZeka", new Color(0.42f, 0.6f, 1f), 0.7f, new Color(0.4f, 0.6f, 1.5f));
        m.kristalDayaniklilik = Lit("M_KristalDayaniklilik", new Color(1f, 0.85f, 0.35f), 0.7f, new Color(1.5f, 1.15f, 0.4f));

        m.oyuncu = Lit("M_Oyuncu", new Color(0.42f, 0.52f, 0.68f), 0.35f, Color.black);
        m.oyuncuYon = Lit("M_OyuncuYon", new Color(0.85f, 0.92f, 1f), 0.5f, new Color(0.25f, 0.3f, 0.4f));

        // Zar ve sonuç çerçevesi sahnenin en parlak şeyleri olsun.
        m.zar = Lit("M_Zar", new Color(1f, 0.94f, 0.65f), 0.75f, new Color(3.2f, 2.3f, 0.8f));
        m.zarDisHat = OyuncuModelKurucu.ZarDisHatMalzemesiGarantile();
        m.sonucCerceve = Lit("M_SonucCerceve", Color.white, 0.8f, new Color(2.4f, 2.4f, 2.4f));

        m.kovalayan = Lit("M_Kovalayan", new Color(0.62f, 0.12f, 0.12f), 0.25f, new Color(0.1f, 0.02f, 0.02f));
        m.mermiAtan = Lit("M_MermiAtan", new Color(0.36f, 0.16f, 0.52f), 0.25f, new Color(0.06f, 0.02f, 0.1f));
        m.boss = Lit("M_Boss", new Color(0.3f, 0.12f, 0.42f), 0.4f, new Color(0.3f, 0.08f, 0.45f));
        m.mermi = Lit("M_Mermi", new Color(1f, 0.4f, 0.9f), 0.6f, new Color(2.4f, 0.5f, 2f));

        m.canArka = Lit("M_CanArka", new Color(0.04f, 0.04f, 0.05f), 0.1f, Color.black);
        m.canDolgu = Lit("M_CanDolgu", new Color(0.9f, 0.2f, 0.22f), 0.5f, new Color(1.1f, 0.2f, 0.22f));
        m.canKayip = Lit("M_CanKayip", new Color(1f, 0.78f, 0.78f), 0.5f, new Color(1.3f, 0.9f, 0.9f));

        m.kritikParcacikKati = Lit("M_KritikKati", new Color(1f, 0.6f, 0.2f), 0.7f, new Color(2.4f, 1.2f, 0.4f));

        m.zarIz = Parcacik("M_ZarIz", new Color(1f, 0.8f, 0.35f));
        m.mermiIz = Parcacik("M_MermiIz", new Color(1f, 0.35f, 0.9f));
        m.menzilCizgisi = Parcacik("M_MenzilCizgisi", new Color(1f, 0.7f, 0.3f));
        m.hucumCizgisi = Parcacik("M_HucumCizgisi", new Color(1f, 0.3f, 0.15f));
        m.vurusParcacik = Parcacik("M_VurusParcacik", Color.white);
        m.kritikParcacik = Parcacik("M_KritikParcacik", new Color(1f, 0.6f, 0.2f));

        AyakAltiMateryalleriniGarantile();

        AssetDatabase.SaveAssets();
        return m;
    }

    // =====================================================================
    // Ayak Altı Göstergesi ve Vurulma Parlaması Kurucu Yardımcıları
    // =====================================================================

    private const string AyakAltiDokuKlasoru = KokKlasor + "/Gorsel/Efektler";
    private const string AyakAltiGolgeDokuYolu = AyakAltiDokuKlasoru + "/Doku_AyakAlti_Golge.png";
    private const string AyakAltiHalkaInceDokuYolu = AyakAltiDokuKlasoru + "/Doku_AyakAlti_HalkaInce.png";
    private const string AyakAltiHalkaKalinDokuYolu = AyakAltiDokuKlasoru + "/Doku_AyakAlti_HalkaKalin.png";

    private static readonly Color AyakAltiGolgeRenk = new Color(0.02f, 0.02f, 0.03f, 0.62f);
    private static readonly Color AyakAltiOyuncuRenk = new Color(242f / 255f, 184f / 255f, 75f / 255f, 0.90f); // #F2B84B
    private static readonly Color AyakAltiDusmanRenk = new Color(200f / 255f, 72f / 255f, 74f / 255f, 0.86f);  // #C8484A
    private static readonly Color AyakAltiBossRenk = new Color(200f / 255f, 72f / 255f, 74f / 255f, 0.94f);    // #C8484A
    private static readonly Color AyakAltiNpcRenk = new Color(154f / 255f, 150f / 255f, 140f / 255f, 0.34f);   // #9A968C

    private struct AyakAltiMateryalSeti
    {
        public Material golge;
        public Material oyuncu;
        public Material dusman;
        public Material boss;
        public Material npc;
    }

    /// <summary>
    /// Ayak altı göstergesinin prosedürel radyal gölge ve ince/kalın halka dokuları ile
    /// URP uyumlu şeffaf malzemelerini GUID'leri koruyarak oluşturur veya günceller.
    /// </summary>
    private static AyakAltiMateryalSeti AyakAltiMateryalleriniGarantile()
    {
        KlasorGarantile(AyakAltiDokuKlasoru);
        KlasorGarantile(MateryalKlasor);

        Texture2D golgeDoku = AyakAltiGolgeDokusuGarantile();
        Texture2D inceHalkaDoku = AyakAltiHalkaDokusuGarantile(AyakAltiHalkaInceDokuYolu, 0.052f, 0.86f);
        // Boss halkası normal halkadan 1.6x daha kalın.
        Texture2D kalinHalkaDoku = AyakAltiHalkaDokusuGarantile(AyakAltiHalkaKalinDokuYolu, 0.052f * 1.6f, 0.84f);

        int golgeSira = (int)RenderQueue.Transparent - 2;
        int halkaSira = (int)RenderQueue.Transparent - 1;

        return new AyakAltiMateryalSeti
        {
            golge = AyakAltiMalzemesiGarantile("M_AyakAlti_Golge", golgeDoku, AyakAltiGolgeRenk, golgeSira),
            oyuncu = AyakAltiMalzemesiGarantile("M_AyakAlti_Halka_Oyuncu", inceHalkaDoku, AyakAltiOyuncuRenk, halkaSira),
            dusman = AyakAltiMalzemesiGarantile("M_AyakAlti_Halka_Dusman", inceHalkaDoku, AyakAltiDusmanRenk, halkaSira),
            boss = AyakAltiMalzemesiGarantile("M_AyakAlti_Halka_Boss", kalinHalkaDoku, AyakAltiBossRenk, halkaSira),
            npc = AyakAltiMalzemesiGarantile("M_AyakAlti_Halka_Npc", inceHalkaDoku, AyakAltiNpcRenk, halkaSira)
        };
    }

    /// <summary>
    /// Verilen canlı köküne (Model dışına) AyakAltiGostergesi çocuk nesnesini, gölge diski
    /// ve halka quad'larını ekler ya da mevcutsa günceller.
    /// </summary>
    private static AyakAltiGostergesi AyakAltiGostergesiEkle(Transform canliKok, AyakAltiGostergesi.CanliTipi tur)
    {
        if (canliKok == null) return null;

        AyakAltiMateryalSeti matlar = AyakAltiMateryalleriniGarantile();
        Material halkaMat;
        switch (tur)
        {
            case AyakAltiGostergesi.CanliTipi.Oyuncu: halkaMat = matlar.oyuncu; break;
            case AyakAltiGostergesi.CanliTipi.Boss: halkaMat = matlar.boss; break;
            case AyakAltiGostergesi.CanliTipi.Npc: halkaMat = matlar.npc; break;
            default: halkaMat = matlar.dusman; break;
        }

        Transform mevcut = canliKok.Find("AyakAltiGostergesi");
        GameObject gostergeKok;
        if (mevcut != null)
        {
            gostergeKok = mevcut.gameObject;
        }
        else
        {
            gostergeKok = new GameObject("AyakAltiGostergesi");
            gostergeKok.transform.SetParent(canliKok, false);
        }
        gostergeKok.transform.localPosition = Vector3.zero;
        gostergeKok.transform.localRotation = Quaternion.identity;
        gostergeKok.transform.localScale = Vector3.one;

        MeshRenderer golgeRenderer = AyakAltiQuadGarantile(gostergeKok.transform, "GolgeDiski", matlar.golge, out Transform golgeT);
        MeshRenderer halkaRenderer = AyakAltiQuadGarantile(gostergeKok.transform, "Halka", halkaMat, out Transform halkaT);

        AyakAltiGostergesi bilesen = gostergeKok.GetComponent<AyakAltiGostergesi>();
        if (bilesen == null) bilesen = gostergeKok.AddComponent<AyakAltiGostergesi>();

        new Baglayici(bilesen)
            .Numaralandirma("canliTipi", (int)tur)
            .Nesne("golgeMalzemesi", matlar.golge)
            .Nesne("halkaMalzemesi", halkaMat)
            .Nesne("golgeTransform", golgeT)
            .Nesne("golgeRenderer", golgeRenderer)
            .Nesne("halkaTransform", halkaT)
            .Nesne("halkaRenderer", halkaRenderer)
            .Uygula();

        bilesen.OlcegiGuncelle();
        return bilesen;
    }

    /// <summary>Verilen düşman/boss köküne VurulmaParlamasi bileşenini ekler (varsa korur).</summary>
    private static VurulmaParlamasi VurulmaParlamasiGarantile(GameObject kok)
    {
        if (kok == null) return null;
        VurulmaParlamasi parlama = kok.GetComponent<VurulmaParlamasi>();
        if (parlama == null) parlama = kok.AddComponent<VurulmaParlamasi>();
        return parlama;
    }

    private static MeshRenderer AyakAltiQuadGarantile(Transform ebeveyn, string ad, Material mat, out Transform quadTransform)
    {
        Transform mevcut = ebeveyn.Find(ad);
        GameObject go;
        if (mevcut != null)
        {
            go = mevcut.gameObject;
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = ad;
            go.transform.SetParent(ebeveyn, false);
            if (go.TryGetComponent(out Collider c)) Object.DestroyImmediate(c);
        }

        quadTransform = go.transform;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        return mr;
    }

    private static Material AyakAltiMalzemesiGarantile(string ad, Texture2D doku, Color renk, int renderQueue)
    {
        string yol = MateryalKlasor + "/" + ad + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(yol);

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        bool yeni = mat == null;
        if (yeni)
        {
            mat = new Material(shader) { name = ad };
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (doku != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", doku);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", doku);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", renk);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", renk);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = renderQueue;

        if (yeni) AssetDatabase.CreateAsset(mat, yol);
        else EditorUtility.SetDirty(mat);

        return AssetDatabase.LoadAssetAtPath<Material>(yol);
    }

    private static Texture2D AyakAltiGolgeDokusuGarantile()
    {
        Texture2D mevcut = AssetDatabase.LoadAssetAtPath<Texture2D>(AyakAltiGolgeDokuYolu);
        if (mevcut != null) return mevcut;

        const int boyut = 128;
        Texture2D tex = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false);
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
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        tex.Apply();
        return AyakAltiPngKaydet(tex, AyakAltiGolgeDokuYolu);
    }

    private static Texture2D AyakAltiHalkaDokusuGarantile(string assetYolu, float yariKalinlik, float merkezYaricap)
    {
        Texture2D mevcut = AssetDatabase.LoadAssetAtPath<Texture2D>(assetYolu);
        if (mevcut != null) return mevcut;

        const int boyut = 128;
        Texture2D tex = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false);
        float yarim = (boyut - 1) * 0.5f;
        float yumusatma = 2.5f / boyut;

        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                float dx = (x - yarim) / yarim;
                float dy = (y - yarim) / yarim;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float uzaklik = Mathf.Abs(r - merkezYaricap);
                // GLSL tarzı smoothstep: Mathf.SmoothStep bir enterpolasyondur, eşik fonksiyonu değildir.
                float t = Mathf.Clamp01((uzaklik - (yariKalinlik - yumusatma)) / (2f * yumusatma));
                float alfa = 1f - t * t * (3f - 2f * t);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alfa)));
            }
        }

        tex.Apply();
        return AyakAltiPngKaydet(tex, assetYolu);
    }

    private static Texture2D AyakAltiPngKaydet(Texture2D geciciDoku, string assetYolu)
    {
        byte[] png = geciciDoku.EncodeToPNG();
        Object.DestroyImmediate(geciciDoku);

        string projeKoku = Path.GetDirectoryName(Application.dataPath);
        string tamYol = Path.Combine(projeKoku, assetYolu);
        Directory.CreateDirectory(Path.GetDirectoryName(tamYol));
        File.WriteAllBytes(tamYol, png);

        AssetDatabase.ImportAsset(assetYolu, ImportAssetOptions.ForceUpdate);
        if (AssetImporter.GetAtPath(assetYolu) is TextureImporter ti)
        {
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetYolu);
    }

    private static Material Lit(string ad, Color renk, float parlaklik, Color emisyon)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");

        Material m = new Material(s) { name = ad };

        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", renk);
        if (m.HasProperty("_Color")) m.SetColor("_Color", renk);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", parlaklik);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", parlaklik);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);

        if (emisyon.maxColorComponent > 0.001f)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emisyon);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        return Kaydet(m, ad);
    }

    private static Material Parcacik(string ad, Color renk)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");

        Material m = new Material(s) { name = ad };

        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", renk);
        if (m.HasProperty("_Color")) m.SetColor("_Color", renk);

        // Toplamalı (additive) saydam kurulum: efektler karanlıkta parlasın.
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);

        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        return Kaydet(m, ad);
    }

    private static Material Kaydet(Material m, string ad)
    {
        string yol = MateryalKlasor + "/" + ad + ".mat";
        AssetDatabase.DeleteAsset(yol);
        AssetDatabase.CreateAsset(m, yol);
        return AssetDatabase.LoadAssetAtPath<Material>(yol);
    }

    // =====================================================================
    // Küçük yardımcılar
    // =====================================================================

    private static GameObject Kutu(string ad, Transform ebeveyn, Vector3 konum, Vector3 olcek,
        Material mat, bool colliderKalsin = true)
    {
        return Primitif(PrimitiveType.Cube, ad, ebeveyn, konum, olcek, mat, colliderKalsin);
    }

    private static GameObject Kapsul(string ad, Transform ebeveyn, Vector3 konum, Vector3 olcek,
        Material mat, bool colliderKalsin = true)
    {
        return Primitif(PrimitiveType.Capsule, ad, ebeveyn, konum, olcek, mat, colliderKalsin);
    }

    private static GameObject Kure(string ad, Transform ebeveyn, Vector3 konum, Vector3 olcek,
        Material mat, bool colliderKalsin = true)
    {
        return Primitif(PrimitiveType.Sphere, ad, ebeveyn, konum, olcek, mat, colliderKalsin);
    }

    private static GameObject Primitif(PrimitiveType tip, string ad, Transform ebeveyn,
        Vector3 konum, Vector3 olcek, Material mat, bool colliderKalsin)
    {
        GameObject go = GameObject.CreatePrimitive(tip);
        go.name = ad;

        if (ebeveyn != null) go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;
        go.transform.localScale = olcek;

        if (!colliderKalsin && go.TryGetComponent(out Collider c)) Object.DestroyImmediate(c);
        if (mat != null && go.TryGetComponent(out MeshRenderer r)) r.sharedMaterial = mat;

        return go;
    }

    private static Transform Nokta(string ad, Transform ebeveyn, Vector3 konum)
    {
        GameObject go = new GameObject(ad);
        if (ebeveyn != null) go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;
        return go.transform;
    }

    private static Gradient Gradient2(Color basRenk, float basAlfa, Color sonRenk, float sonAlfa)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(basRenk, 0f), new GradientColorKey(sonRenk, 1f) },
            new[] { new GradientAlphaKey(basAlfa, 0f), new GradientAlphaKey(sonAlfa, 1f) });
        return g;
    }

    /// <summary>
    /// [SerializeField] ile gizlenmiş özel alanları editörden bağlamak için küçük yardımcı.
    /// Alan adı bulunamazsa sessiz kalmaz, Console'a uyarı basar.
    /// </summary>
    private class Baglayici
    {
        private readonly SerializedObject so;
        private readonly string hedefAdi;

        public Baglayici(Object hedef)
        {
            so = new SerializedObject(hedef);
            hedefAdi = hedef != null ? hedef.GetType().Name : "(bos)";
        }

        public Baglayici Nesne(string alan, Object deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.objectReferenceValue = deger;
            return this;
        }

        public Baglayici Sayi(string alan, float deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.floatValue = deger;
            return this;
        }

        public Baglayici TamSayi(string alan, int deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.intValue = deger;
            return this;
        }

        public Baglayici Dogru(string alan, bool deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.boolValue = deger;
            return this;
        }

        public Baglayici Metin(string alan, string deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.stringValue = deger;
            return this;
        }

        public Baglayici Numaralandirma(string alan, int deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.enumValueIndex = deger;
            return this;
        }

        public Baglayici NumaralandirmaDizisi(string alan, int[] degerler)
        {
            SerializedProperty p = Bul(alan);
            if (p == null) return this;

            int adet = degerler != null ? degerler.Length : 0;
            p.arraySize = adet;
            for (int i = 0; i < adet; i++)
            {
                p.GetArrayElementAtIndex(i).enumValueIndex = degerler[i];
            }
            return this;
        }

        public Baglayici Renk(string alan, Color deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.colorValue = deger;
            return this;
        }

        public Baglayici Vektor3(string alan, Vector3 deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.vector3Value = deger;
            return this;
        }

        public Baglayici Sinir(string alan, Bounds deger)
        {
            SerializedProperty p = Bul(alan);
            if (p != null) p.boundsValue = deger;
            return this;
        }

        public Baglayici Dizi(string alan, Object[] degerler)
        {
            SerializedProperty p = Bul(alan);
            if (p == null) return this;

            int adet = degerler != null ? degerler.Length : 0;
            p.arraySize = adet;
            for (int i = 0; i < adet; i++)
            {
                p.GetArrayElementAtIndex(i).objectReferenceValue = degerler[i];
            }
            return this;
        }

        public void Uygula()
        {
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private SerializedProperty Bul(string alan)
        {
            SerializedProperty p = so.FindProperty(alan);
            if (p == null) Debug.LogWarning("[Zar Prototip] Alan bulunamadı: " + hedefAdi + "." + alan);
            return p;
        }
    }
}
