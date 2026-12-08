using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Broken Dice toon malzemelerini, alan post-process Volume profillerini,
/// AlanGorselAyari varliklarini, sahne YeraltiAtmosferi kurulumunu ve
/// GorselTest sahnesini tek tikla olusturan/guncelleyen editor kurucusu.
/// </summary>
public static class GorselKurucu
{
    private const string MenuKok = "Zar Prototip/Görsel/";

    private const string GorselKlasoru = "Assets/Prototip/Gorsel";
    private const string ShaderKlasoru = GorselKlasoru + "/Shaders";
    private const string MalzemeKlasoru = GorselKlasoru + "/Materials";
    private const string VolumeKlasoru = GorselKlasoru + "/Volumes";
    private const string AyarKlasoru = GorselKlasoru + "/Ayarlar";
    private const string PaletKlasoru = "Assets/Prototip/Models/Paletler";
    private const string SahneKlasoru = "Assets/Prototip/Scenes";
    private const string TestSahneYolu = SahneKlasoru + "/GorselTest.unity";
    private const string RpAssetYolu = "Assets/Settings/PC_RPAsset.asset";

    private const string ToonShaderAdi = "BrokenDice/Toon";
    private const string ToonRuhShaderAdi = "BrokenDice/ToonRuh";

    private struct GorselVarliklar
    {
        public Material mMahzen;
        public Material mOrman;
        public Material mSiginak;
        public Material mOyuncu;
        public Material mOyuncuObjeleri;
        public Material mMahzenDusman;
        public Material mOrmanDusman;
        public Material mSiginakDusman;
        public Material mRuh;

        public VolumeProfile vpMahzen;
        public VolumeProfile vpOrman;
        public VolumeProfile vpSiginak;

        public AlanGorselAyari ayarMahzen;
        public AlanGorselAyari ayarOrman;
        public AlanGorselAyari ayarSiginak;
    }

    // =====================================================================
    // Menuler
    // =====================================================================

    [MenuItem(MenuKok + "Toon ve Yeraltı Kur", false, 100)]
    public static void ToonVeYeraltiKurMenu()
    {
        SahneyeKur(true);
    }

    [MenuItem(MenuKok + "Shader Test Sahnesi", false, 101)]
    public static void ShaderTestSahnesiKur()
    {
        // Sahneler koddan kurulur; MCP/otomasyon akışını kilitlememek için soru sormadan kaydet
        EditorSceneManager.SaveOpenScenes();

        GorselVarliklar v = VarliklariOlusturVeGuncelle();

        Scene sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // --- Zemin (Mahzen ana yuzey hucresi: s=1, r=1) ---
        GameObject ortam = new GameObject("Ortam");
        PaletliPrimitif(PrimitiveType.Cube, "Zemin", ortam.transform,
            new Vector3(0f, -0.5f, 0f), new Vector3(22f, 1f, 22f), v.mMahzen, 1, 1);

        // --- Kuzey ve Dogu Yuksek Kayalar (_YeraltiUstSolma testi: Y=0..11) ---
        PaletliPrimitif(PrimitiveType.Cube, "YuksekKaya_Kuzey", ortam.transform,
            new Vector3(-1f, 5.5f, 9.5f), new Vector3(5.5f, 11f, 2.8f), v.mMahzen, 0, 1);
        PaletliPrimitif(PrimitiveType.Cube, "YuksekKaya_KuzeyDogu", ortam.transform,
            new Vector3(5.2f, 6.2f, 8.8f), new Vector3(4.2f, 12.4f, 3.2f), v.mMahzen, 1, 0);
        PaletliPrimitif(PrimitiveType.Cube, "YuksekKaya_Dogu", ortam.transform,
            new Vector3(9.5f, 5.0f, 1.5f), new Vector3(2.8f, 10f, 5.5f), v.mMahzen, 0, 1);

        // --- Zemin Altina Inen Ucurum Duvari (_YeraltiAltSolma testi: Y=0..-6) ---
        PaletliPrimitif(PrimitiveType.Cube, "UcurumDuvar_Guney", ortam.transform,
            new Vector3(-7.5f, -3.2f, -7.5f), new Vector3(4.5f, 6.4f, 0.8f), v.mMahzen, 1, 0);

        // --- Malzeme ve Toon Basamak Test Nesneleri ---
        GameObject testNesneleri = new GameObject("TestNesneleri");

        // 1.8 birimlik olcek referans cubugu (karakter boyu kontrolu)
        PaletliPrimitif(PrimitiveType.Cube, "OlcekReferans_180cm", testNesneleri.transform,
            new Vector3(-5.5f, 0.9f, -2.0f), new Vector3(0.35f, 1.8f, 0.35f), v.mMahzen, 2, 2);

        // Mahzen ana kup ve kure
        PaletliPrimitif(PrimitiveType.Cube, "Kup_Mahzen", testNesneleri.transform,
            new Vector3(-2.6f, 0.8f, 1.2f), new Vector3(1.6f, 1.6f, 1.6f), v.mMahzen, 2, 1);
        PaletliPrimitif(PrimitiveType.Sphere, "Kure_Mahzen", testNesneleri.transform,
            new Vector3(-0.2f, 0.9f, 2.0f), Vector3.one * 1.8f, v.mMahzen, 1, 2);

        // Dusman materyali testi (guclu rim + kalin dis hat)
        PaletliPrimitif(PrimitiveType.Sphere, "Dusman_Mahzen", testNesneleri.transform,
            new Vector3(2.4f, 0.9f, 1.8f), Vector3.one * 1.7f, v.mMahzenDusman, 2, 1);

        // Orman ve Siginak karsilastirma nesneleri
        PaletliPrimitif(PrimitiveType.Cube, "Kup_Orman", testNesneleri.transform,
            new Vector3(4.5f, 0.75f, -0.8f), new Vector3(1.5f, 1.5f, 1.5f), v.mOrman, 2, 1);
        PaletliPrimitif(PrimitiveType.Sphere, "Kure_Siginak", testNesneleri.transform,
            new Vector3(3.8f, 0.8f, -3.4f), Vector3.one * 1.6f, v.mSiginak, 2, 1);

        // Ruh saydam hayalet testi (M_Toon_Ruh)
        PaletliPrimitif(PrimitiveType.Capsule, "Ruh_Test", testNesneleri.transform,
            new Vector3(-2.6f, 1.0f, -2.5f), new Vector3(0.95f, 1.0f, 0.95f), v.mRuh, 1, 2);

        // HDR Emisyon + Bloom testi: vurgu parlak (3,3) ve altin parlak (2,3)
        PaletliPrimitif(PrimitiveType.Cube, "VurguKristal_HDR", testNesneleri.transform,
            new Vector3(0.4f, 0.95f, -0.6f), new Vector3(0.65f, 1.9f, 0.65f), v.mMahzen, 3, 3);
        GameObject altinZar = PaletliPrimitif(PrimitiveType.Cube, "AltinZar_HDR", testNesneleri.transform,
            new Vector3(-1.1f, 0.55f, -1.6f), Vector3.one * 0.65f, v.mMahzen, 2, 3);
        altinZar.transform.localRotation = Quaternion.Euler(28f, 36f, 18f);

        // --- Isiklar (dusuk yonlu isik + yesil mesale/kristal nokta isiklari) ---
        GameObject isikKok = new GameObject("Isiklar");

        GameObject yonluGo = new GameObject("YonluIsik");
        yonluGo.transform.SetParent(isikKok.transform, false);
        yonluGo.transform.SetPositionAndRotation(new Vector3(0f, 14f, 0f), Quaternion.Euler(50f, -30f, 0f));
        Light yonluIsik = yonluGo.AddComponent<Light>();
        yonluIsik.type = LightType.Directional;
        yonluIsik.shadows = LightShadows.Soft;

        // Ana yesil nokta isik (Mahzen #4FD68A)
        NoktaIsikEkle(isikKok.transform, "YesilNoktaIsik_Ana",
            new Vector3(0.4f, 2.6f, -0.6f), HexRenk("#4FD68A"), 12f, 15f, true);

        // Ikincil yesil mesale isigi (Forward+ coklu nokta isigi testi)
        NoktaIsikEkle(isikKok.transform, "YesilNoktaIsik_Kuzey",
            new Vector3(-3.2f, 2.4f, 4.2f), HexRenk("#4FD68A"), 7.5f, 12f, false);

        // --- Izometrik Ortografik Kamera (pitch 50, yaw 45, size 9) ---
        GameObject kameraGo = new GameObject("IzometrikKamera");
        kameraGo.tag = "MainCamera";

        Camera cam = kameraGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 9f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = true;

        UniversalAdditionalCameraData urpCam = kameraGo.AddComponent<UniversalAdditionalCameraData>();
        urpCam.renderPostProcessing = true;
        urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        urpCam.renderShadows = true;

        Quaternion bakis = Quaternion.Euler(50f, 45f, 0f);
        kameraGo.transform.SetPositionAndRotation(Vector3.zero - bakis * Vector3.forward * 30f, bakis);

        // --- YeraltiAtmosferi (Mahzen) + Global Volume ---
        SahneAtmosferiniBagla(v, v.ayarMahzen, cam, yonluIsik, isikKok.transform);

        KlasorGarantile(SahneKlasoru);
        EditorSceneManager.MarkSceneDirty(sahne);
        EditorSceneManager.SaveScene(sahne, TestSahneYolu);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Görsel Kurucu] Shader test sahnesi oluşturuldu: " + TestSahneYolu);
    }

    [MenuItem(MenuKok + "Test Ekran Görüntüsü Al", false, 102)]
    public static void TestEkranGoruntusuAl()
    {
        Camera cam = Camera.main;
        if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            Debug.LogWarning("[Görsel Kurucu] Sahnede kamera bulunamadı.");
            return;
        }

        const int genislik = 1600;
        const int yukseklik = 900;

        RenderTexture rt = new RenderTexture(genislik, yukseklik, 24, RenderTextureFormat.ARGB32);
        RenderTexture eskiHedef = cam.targetTexture;
        RenderTexture eskiAktif = RenderTexture.active;

        try
        {
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(genislik, yukseklik, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, genislik, yukseklik), 0, 0);
            tex.Apply();

            string klasor = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Temp");
            Directory.CreateDirectory(klasor);
            string ciktiYolu = Path.Combine(klasor, "GorselTest_Onizleme.png");
            File.WriteAllBytes(ciktiYolu, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            Debug.Log("[Görsel Kurucu] Ekran görüntüsü kaydedildi: " + ciktiYolu);
        }
        finally
        {
            cam.targetTexture = eskiHedef;
            RenderTexture.active = eskiAktif;
            Object.DestroyImmediate(rt);
        }
    }

    /// <summary>
    /// Tum gorsel varliklari (malzemeler, volume profilleri, alan ayarlari) olusturur/gunceller
    /// ve aktif sahneye YeraltiAtmosferi + global Volume ekler/baglar.
    /// PrototipSahneKurucu ("3 - Tam Prototipi Kur") tarafindan da cagirilir.
    /// </summary>
    public static void SahneyeKur(bool logla = true)
    {
        GorselVarliklar v = VarliklariOlusturVeGuncelle();

        Camera kamera = Camera.main;
        if (kamera == null) kamera = Object.FindFirstObjectByType<Camera>();

        Light yonluIsik = null;
        Light[] isiklar = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < isiklar.Length; i++)
        {
            if (isiklar[i] != null && isiklar[i].type == LightType.Directional)
            {
                yonluIsik = isiklar[i];
                break;
            }
        }

        GameObject isikKok = GameObject.Find("Isiklar");
        SahneAtmosferiniBagla(v, v.ayarSiginak, kamera, yonluIsik, isikKok != null ? isikKok.transform : null);

        Scene aktifSahne = SceneManager.GetActiveScene();
        if (aktifSahne.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(aktifSahne);
        }

        AssetDatabase.SaveAssets();
        if (logla)
        {
            Debug.Log("[Görsel Kurucu] Toon malzemeleri, 3 Volume profili, 3 AlanGorselAyari ve YeraltiAtmosferi kuruldu.");
        }
    }

    /// <summary>
    /// Malzemeleri, post-process Volume profillerini ve AlanGorselAyari varliklarini
    /// aktif sahneyi degistirmeden olusturur veya gunceller.
    /// </summary>
    public static void VarliklariGuncelle()
    {
        VarliklariOlusturVeGuncelle();
    }

    /// <summary>
    /// Elçi karakteri için Palet_Oyuncu.png kullanan M_Toon_Oyuncu malzemesini ve
    /// zar/sandık/işaret/kırıntı için M_Toon_OyuncuObjeleri malzemesini garantiler;
    /// M_Toon_Oyuncu varlığını döndürür.
    /// </summary>
    public static Material OyuncuMalzemesiGarantile()
    {
        PaletDokulariniYenidenIceAktar();

        string yol = MalzemeKlasoru + "/M_Toon_Oyuncu.mat";
        string objeYol = MalzemeKlasoru + "/M_Toon_OyuncuObjeleri.mat";
        Texture2D paletOyuncu = PaletYukle("Palet_Oyuncu.png");

        Material mevcut = AssetDatabase.LoadAssetAtPath<Material>(yol);
        Material mevcutObje = AssetDatabase.LoadAssetAtPath<Material>(objeYol);

        // M_Toon_Oyuncu eksikse, Palet_Oyuncu.png bağlanmamışsa veya M_Toon_OyuncuObjeleri eksikse tümünü güncelle.
        bool guncelleGerekli = mevcut == null
            || mevcutObje == null
            || (paletOyuncu != null && mevcut.GetTexture("_BaseMap") != paletOyuncu);

        if (!guncelleGerekli) return mevcut;

        GorselVarliklar v = VarliklariOlusturVeGuncelle();
        return v.mOyuncu;
    }

    // =====================================================================
    // Varlik Uretimi (Malzemeler, Volume Profilleri, Alan Ayarlari)
    // =====================================================================

    private static GorselVarliklar VarliklariOlusturVeGuncelle()
    {
        KlasorGarantile(GorselKlasoru);
        KlasorGarantile(ShaderKlasoru);
        KlasorGarantile(MalzemeKlasoru);
        KlasorGarantile(VolumeKlasoru);
        KlasorGarantile(AyarKlasoru);

        RpAssetHdrGarantile();
        PaletDokulariniYenidenIceAktar();

        Shader toonShader = Shader.Find(ToonShaderAdi);
        Shader ruhShader = Shader.Find(ToonRuhShaderAdi);

        if (toonShader == null) Debug.LogError("[Görsel Kurucu] Shader bulunamadı: " + ToonShaderAdi);
        if (ruhShader == null) Debug.LogError("[Görsel Kurucu] Shader bulunamadı: " + ToonRuhShaderAdi);

        GorselVarliklar v = new GorselVarliklar();

        // --- Palet Dokulari ---
        Texture2D paletMahzen = PaletYukle("Palet_Mahzen.png");
        Texture2D emisyonMahzen = PaletYukle("Palet_Mahzen_Emisyon.png");
        Texture2D paletOrman = PaletYukle("Palet_Orman.png");
        Texture2D emisyonOrman = PaletYukle("Palet_Orman_Emisyon.png");
        Texture2D paletSiginak = PaletYukle("Palet_Siginak.png");
        Texture2D emisyonSiginak = PaletYukle("Palet_Siginak_Emisyon.png");
        Texture2D paletOyuncu = PaletYukle("Palet_Oyuncu.png");
        Texture2D emisyonOyuncu = AssetDatabase.LoadAssetAtPath<Texture2D>(PaletKlasoru + "/Palet_Oyuncu_Emisyon.png");

        // --- 7 Toon Malzemesi ---
        // Cevre malzemeleri: rim kapali (0), ince koyu dis hat (palet golge rengi, 1.0)
        v.mMahzen = ToonMalzemeKur("M_Toon_Mahzen", toonShader, paletMahzen, emisyonMahzen,
            golge: HexRenk("#26303D"),
            rimRenk: HexRenk("#6CE0A5"), rimSiddet: 0f, rimGuc: 3.2f,
            disHatKalinlik: 1.0f, disHatRenk: HexRenk("#12151A"),
            parlaklik: 1.0f, maksParlaklik: 1.08f);

        v.mOrman = ToonMalzemeKur("M_Toon_Orman", toonShader, paletOrman, emisyonOrman,
            golge: HexRenk("#2B213B"),
            rimRenk: HexRenk("#C4BC6E"), rimSiddet: 0f, rimGuc: 3.2f,
            disHatKalinlik: 1.0f, disHatRenk: HexRenk("#15111D"),
            parlaklik: 1.0f, maksParlaklik: 1.08f);

        v.mSiginak = ToonMalzemeKur("M_Toon_Siginak", toonShader, paletSiginak, emisyonSiginak,
            golge: HexRenk("#332920"),
            rimRenk: HexRenk("#D48F58"), rimSiddet: 0f, rimGuc: 3.2f,
            disHatKalinlik: 1.0f, disHatRenk: HexRenk("#17130F"),
            parlaklik: 1.0f, maksParlaklik: 1.08f);

        // Elçi oyuncu karakteri: Palet_Oyuncu.png (point filtre) + altın kenar ışığı ve net dış hat
        v.mOyuncu = ToonMalzemeKur("M_Toon_Oyuncu", toonShader, paletOyuncu != null ? paletOyuncu : paletSiginak, emisyonOyuncu,
            golge: HexRenk("#382C22"),
            rimRenk: HexRenk("#F2B84B"), rimSiddet: 0.35f, rimGuc: 2.8f,
            disHatKalinlik: 1.6f, disHatRenk: HexRenk("#17130F"),
            parlaklik: 1.18f, maksParlaklik: 1.12f);

        // Oyuncu objeleri (zar, sandık, işaret, kırıntı): 4x4 Sığınak paleti + altın emisyon
        v.mOyuncuObjeleri = ToonMalzemeKur("M_Toon_OyuncuObjeleri", toonShader, paletSiginak, emisyonSiginak,
            golge: HexRenk("#382C22"),
            rimRenk: HexRenk("#F2B84B"), rimSiddet: 0.35f, rimGuc: 2.8f,
            disHatKalinlik: 1.4f, disHatRenk: HexRenk("#17130F"),
            parlaklik: 1.18f, maksParlaklik: 1.12f);
        if (v.mOyuncuObjeleri != null)
        {
            v.mOyuncuObjeleri.SetFloat("_EmissionStrength", 1.65f);
            EditorUtility.SetDirty(v.mOyuncuObjeleri);
        }

        // Dusman malzemeleri: soluk soguk beyaz rim (#D6E2DC, %30 guclendirilmis 1.04), neredeyse siyah kalin dis hat (#05060A, 2.2), _Parlaklik 1.25
        v.mMahzenDusman = ToonMalzemeKur("M_Toon_Mahzen_Dusman", toonShader, paletMahzen, emisyonMahzen,
            golge: HexRenk("#1F2833"),
            rimRenk: HexRenk("#D6E2DC"), rimSiddet: 1.04f, rimGuc: 2.5f,
            disHatKalinlik: 2.2f, disHatRenk: HexRenk("#05060A"),
            parlaklik: 1.25f, maksParlaklik: 1.12f);

        v.mOrmanDusman = ToonMalzemeKur("M_Toon_Orman_Dusman", toonShader, paletOrman, emisyonOrman,
            golge: HexRenk("#241B33"),
            rimRenk: HexRenk("#D6E2DC"), rimSiddet: 1.04f, rimGuc: 2.5f,
            disHatKalinlik: 2.2f, disHatRenk: HexRenk("#05060A"),
            parlaklik: 1.25f, maksParlaklik: 1.12f);

        v.mSiginakDusman = ToonMalzemeKur("M_Toon_Siginak_Dusman", toonShader, paletSiginak, emisyonSiginak,
            golge: HexRenk("#2B211A"),
            rimRenk: HexRenk("#D6E2DC"), rimSiddet: 1.04f, rimGuc: 2.5f,
            disHatKalinlik: 2.2f, disHatRenk: HexRenk("#05060A"),
            parlaklik: 1.25f, maksParlaklik: 1.12f);

        v.mRuh = RuhMalzemeKur("M_Toon_Ruh", ruhShader, paletSiginak, emisyonSiginak);

        // --- 3 Post-Process Volume Profili ---
        v.vpMahzen = VolumeProfiliKur("VP_Mahzen",
            kontrast: 10f, doygunluk: 4f, renkFiltre: new Color(0.96f, 1.0f, 1.02f, 1f),
            sicaklik: -10f, tonSapma: -4f,
            splitGolge: HexRenk("#707E88"), splitParlak: HexRenk("#88A090"), splitDenge: -15f,
            vinyetSiddet: 0.40f,
            bloomEsik: 1.15f, bloomSiddet: 0.45f, bloomDagilim: 0.62f, bloomTon: new Color(0.93f, 1.0f, 0.96f, 1f));

        v.vpOrman = VolumeProfiliKur("VP_Orman",
            kontrast: 10f, doygunluk: 5f, renkFiltre: new Color(0.99f, 0.98f, 1.02f, 1f),
            sicaklik: -6f, tonSapma: 10f,
            splitGolge: HexRenk("#7C6E8E"), splitParlak: HexRenk("#8E9670"), splitDenge: -10f,
            vinyetSiddet: 0.42f,
            bloomEsik: 1.15f, bloomSiddet: 0.48f, bloomDagilim: 0.65f, bloomTon: new Color(1.0f, 0.98f, 0.85f, 1f));

        v.vpSiginak = VolumeProfiliKur("VP_Siginak",
            kontrast: 8f, doygunluk: 2f, renkFiltre: new Color(1.02f, 0.99f, 0.96f, 1f),
            sicaklik: 10f, tonSapma: 2f,
            splitGolge: HexRenk("#857A70"), splitParlak: HexRenk("#9A8670"), splitDenge: -10f,
            vinyetSiddet: 0.36f,
            bloomEsik: 1.15f, bloomSiddet: 0.45f, bloomDagilim: 0.60f, bloomTon: new Color(1.0f, 0.93f, 0.84f, 1f));

        // --- 3 AlanGorselAyari ScriptableObject ---
        v.ayarMahzen = AlanAyariKur("Ayar_Mahzen", "Mahzen", v.mMahzen, v.mMahzenDusman, v.vpMahzen,
            ortamIsigi: HexRenk("#262C33"),
            sisRengi: HexRenk("#080B0F"), sisYogunluk: 0.0085f,
            ustBas: 4.5f, ustBit: 10.5f, ustRenk: HexRenk("#06080B"),
            altBas: -0.3f, altBit: -5.5f, altRenk: HexRenk("#05070A"),
            yonluAcik: true, yonluSiddet: 0.42f, yonluRenk: HexRenk("#B4CFE0"));

        v.ayarOrman = AlanAyariKur("Ayar_Orman", "Orman", v.mOrman, v.mOrmanDusman, v.vpOrman,
            ortamIsigi: HexRenk("#2A2233"),
            sisRengi: HexRenk("#0A0710"), sisYogunluk: 0.0090f,
            ustBas: 4.5f, ustBit: 10.5f, ustRenk: HexRenk("#08050D"),
            altBas: -0.3f, altBit: -5.5f, altRenk: HexRenk("#07060C"),
            yonluAcik: true, yonluSiddet: 0.45f, yonluRenk: HexRenk("#C8BCE0"));

        v.ayarSiginak = AlanAyariKur("Ayar_Siginak", "Siginak", v.mSiginak, v.mSiginakDusman, v.vpSiginak,
            ortamIsigi: HexRenk("#2E261F"),
            sisRengi: HexRenk("#0B0806"), sisYogunluk: 0.0075f,
            ustBas: 5.0f, ustBit: 11.5f, ustRenk: HexRenk("#080605"),
            altBas: -0.3f, altBit: -5.5f, altRenk: HexRenk("#070504"),
            yonluAcik: true, yonluSiddet: 0.42f, yonluRenk: HexRenk("#D8C5B2"));

        AssetDatabase.SaveAssets();
        return v;
    }

    private static Material ToonMalzemeKur(
        string ad,
        Shader shader,
        Texture2D palet,
        Texture2D emisyon,
        Color golge,
        Color rimRenk,
        float rimSiddet,
        float rimGuc,
        float disHatKalinlik,
        Color disHatRenk,
        float parlaklik = 1.0f,
        float maksParlaklik = 1.08f)
    {
        string yol = MalzemeKlasoru + "/" + ad + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mat == null)
        {
            mat = new Material(shader) { name = ad };
            AssetDatabase.CreateAsset(mat, yol);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.SetTexture("_BaseMap", palet);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_EmissionMap", emisyon);
        mat.SetColor("_EmissionColor", Color.white);
        // 2,4 HDR tasmasi yapip tonemapping ile turuncu/yesil vurguyu sari-beyaza kaydiriyordu; renk tonu korunsun diye dusuk
        mat.SetFloat("_EmissionStrength", 1.0f);

        mat.SetFloat("_RampSteps", 3f);
        mat.SetFloat("_RampSmoothness", 0.04f);
        mat.SetFloat("_ShadowThreshold", 0f);
        mat.SetColor("_ShadowColor", golge);
        mat.SetFloat("_MaxDiffuseBrightness", maksParlaklik);
        mat.SetFloat("_Parlaklik", parlaklik);

        mat.SetColor("_RimColor", rimRenk);
        mat.SetFloat("_RimStrength", rimSiddet);
        mat.SetFloat("_RimPower", rimGuc);
        mat.SetFloat("_RimThreshold", 0.42f);

        mat.SetFloat("_OutlineWidth", disHatKalinlik);
        mat.SetColor("_OutlineColor", disHatRenk);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material RuhMalzemeKur(string ad, Shader shader, Texture2D palet, Texture2D emisyon)
    {
        string yol = MalzemeKlasoru + "/" + ad + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mat == null)
        {
            mat = new Material(shader) { name = ad };
            AssetDatabase.CreateAsset(mat, yol);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        mat.SetTexture("_BaseMap", palet);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_EmissionMap", emisyon);
        mat.SetColor("_EmissionColor", new Color(0.55f, 0.90f, 0.96f, 1f));
        mat.SetFloat("_EmissionStrength", 1.5f);

        mat.SetColor("_RuhRenk", new Color(0.45f, 0.80f, 0.88f, 1f));
        mat.SetFloat("_RuhTonKarisim", 0.58f);
        mat.SetFloat("_Alpha", 0.55f);

        mat.SetColor("_FresnelColor", new Color(0.60f, 0.96f, 1.0f, 1f));
        mat.SetFloat("_FresnelPower", 2.4f);
        mat.SetFloat("_FresnelStrength", 1.25f);

        mat.SetFloat("_RampSteps", 2f);
        mat.SetColor("_ShadowColor", new Color(0.14f, 0.24f, 0.30f, 1f));

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static VolumeProfile VolumeProfiliKur(
        string ad,
        float kontrast,
        float doygunluk,
        Color renkFiltre,
        float sicaklik,
        float tonSapma,
        Color splitGolge,
        Color splitParlak,
        float splitDenge,
        float vinyetSiddet,
        float bloomEsik,
        float bloomSiddet,
        float bloomDagilim,
        Color bloomTon)
    {
        string yol = VolumeKlasoru + "/" + ad + ".asset";
        VolumeProfile profil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(yol);
        if (profil == null)
        {
            profil = ScriptableObject.CreateInstance<VolumeProfile>();
            profil.name = ad;
            AssetDatabase.CreateAsset(profil, yol);
        }
        else
        {
            // Mevcut alt bilesenleri temizle (GUID korunur, yetim alt varlik kalmaz).
            for (int i = profil.components.Count - 1; i >= 0; i--)
            {
                VolumeComponent eski = profil.components[i];
                if (eski != null) Object.DestroyImmediate(eski, true);
            }
            profil.components.Clear();
        }

        Tonemapping tone = VolumeBileseniEkle<Tonemapping>(profil);
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.Neutral;

        ColorAdjustments renk = VolumeBileseniEkle<ColorAdjustments>(profil);
        renk.contrast.overrideState = true;
        renk.contrast.value = kontrast;
        renk.saturation.overrideState = true;
        renk.saturation.value = doygunluk;
        renk.colorFilter.overrideState = true;
        renk.colorFilter.value = renkFiltre;

        WhiteBalance beyaz = VolumeBileseniEkle<WhiteBalance>(profil);
        beyaz.temperature.overrideState = true;
        beyaz.temperature.value = sicaklik;
        beyaz.tint.overrideState = true;
        beyaz.tint.value = tonSapma;

        // URP Split Toning: gri (0,5) nötrdür; renkler griye yakın, hafif tonlu verilmeli (koyu renk görüntüyü karartır)
        SplitToning split = VolumeBileseniEkle<SplitToning>(profil);
        split.shadows.overrideState = true;
        split.shadows.value = splitGolge;
        split.highlights.overrideState = true;
        split.highlights.value = splitParlak;
        split.balance.overrideState = true;
        split.balance.value = splitDenge;

        Vignette vinyet = VolumeBileseniEkle<Vignette>(profil);
        vinyet.color.overrideState = true;
        vinyet.color.value = Color.black;
        vinyet.intensity.overrideState = true;
        vinyet.intensity.value = vinyetSiddet;
        vinyet.smoothness.overrideState = true;
        vinyet.smoothness.value = 0.45f;

        Bloom bloom = VolumeBileseniEkle<Bloom>(profil);
        bloom.threshold.overrideState = true;
        bloom.threshold.value = bloomEsik;
        bloom.intensity.overrideState = true;
        bloom.intensity.value = bloomSiddet;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = bloomDagilim;
        bloom.tint.overrideState = true;
        bloom.tint.value = bloomTon;

        EditorUtility.SetDirty(profil);
        return profil;
    }

    private static T VolumeBileseniEkle<T>(VolumeProfile profil) where T : VolumeComponent
    {
        T bilesen = profil.Add<T>(true);
        bilesen.name = typeof(T).Name;
        bilesen.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(bilesen, profil);
        return bilesen;
    }

    private static AlanGorselAyari AlanAyariKur(
        string dosyaAdi,
        string alanAdi,
        Material malzeme,
        Material dusmanMalzemesi,
        VolumeProfile volumeProfili,
        Color ortamIsigi,
        Color sisRengi,
        float sisYogunluk,
        float ustBas,
        float ustBit,
        Color ustRenk,
        float altBas,
        float altBit,
        Color altRenk,
        bool yonluAcik,
        float yonluSiddet,
        Color yonluRenk)
    {
        string yol = AyarKlasoru + "/" + dosyaAdi + ".asset";
        AlanGorselAyari ayar = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(yol);
        if (ayar == null)
        {
            ayar = ScriptableObject.CreateInstance<AlanGorselAyari>();
            ayar.name = dosyaAdi;
            AssetDatabase.CreateAsset(ayar, yol);
        }

        SerializedObject so = new SerializedObject(ayar);
        so.FindProperty("alanAdi").stringValue = alanAdi;
        so.FindProperty("malzeme").objectReferenceValue = malzeme;
        so.FindProperty("dusmanMalzemesi").objectReferenceValue = dusmanMalzemesi;
        so.FindProperty("volumeProfili").objectReferenceValue = volumeProfili;
        so.FindProperty("ortamIsigiRengi").colorValue = ortamIsigi;
        so.FindProperty("sisAcik").boolValue = true;
        so.FindProperty("sisRengi").colorValue = sisRengi;
        so.FindProperty("sisYogunlugu").floatValue = sisYogunluk;
        so.FindProperty("ustSolmaBaslangic").floatValue = ustBas;
        so.FindProperty("ustSolmaBitis").floatValue = ustBit;
        so.FindProperty("ustSolmaRengi").colorValue = ustRenk;
        so.FindProperty("altSolmaBaslangic").floatValue = altBas;
        so.FindProperty("altSolmaBitis").floatValue = altBit;
        so.FindProperty("altSolmaRengi").colorValue = altRenk;
        so.FindProperty("yonluIsikAcik").boolValue = yonluAcik;
        so.FindProperty("yonluIsikSiddeti").floatValue = yonluSiddet;
        so.FindProperty("yonluIsikRengi").colorValue = yonluRenk;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(ayar);
        return ayar;
    }

    // =====================================================================
    // Sahne Baglama ve Test Sahnesi Yardimcilari
    // =====================================================================

    private static void SahneAtmosferiniBagla(
        GorselVarliklar v,
        AlanGorselAyari baslangic,
        Camera kamera,
        Light yonluIsik,
        Transform volumeEbeveyn)
    {
        // Mevcut global Volume varsa yeniden kullan, yoksa olustur.
        Volume globalVolume = null;
        Volume[] volumelar = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < volumelar.Length; i++)
        {
            if (volumelar[i] != null && volumelar[i].isGlobal)
            {
                globalVolume = volumelar[i];
                break;
            }
        }

        if (globalVolume == null)
        {
            GameObject volGo = new GameObject("YeraltiVolume");
            if (volumeEbeveyn != null) volGo.transform.SetParent(volumeEbeveyn, false);
            globalVolume = volGo.AddComponent<Volume>();
            globalVolume.isGlobal = true;
            globalVolume.priority = 1f;
        }

        YeraltiAtmosferi atmosfer = Object.FindFirstObjectByType<YeraltiAtmosferi>();
        if (atmosfer == null)
        {
            GameObject yoneticiler = GameObject.Find("Yoneticiler");
            GameObject hedefGo = yoneticiler != null ? yoneticiler : new GameObject("YeraltiAtmosferi");
            atmosfer = hedefGo.AddComponent<YeraltiAtmosferi>();
        }

        SerializedObject so = new SerializedObject(atmosfer);
        so.FindProperty("siginakAyari").objectReferenceValue = v.ayarSiginak;
        so.FindProperty("mahzenAyari").objectReferenceValue = v.ayarMahzen;
        so.FindProperty("ormanAyari").objectReferenceValue = v.ayarOrman;
        so.FindProperty("baslangicAyari").objectReferenceValue = baslangic;
        so.FindProperty("globalVolume").objectReferenceValue = globalVolume;
        so.FindProperty("hedefKamera").objectReferenceValue = kamera;
        so.FindProperty("yonluIsik").objectReferenceValue = yonluIsik;
        so.ApplyModifiedPropertiesWithoutUndo();

        atmosfer.Uygula(baslangic);
        EditorUtility.SetDirty(atmosfer);
        EditorUtility.SetDirty(globalVolume);
    }

    private static GameObject PaletliPrimitif(
        PrimitiveType tip,
        string ad,
        Transform ebeveyn,
        Vector3 konum,
        Vector3 olcek,
        Material mat,
        int sutun,
        int satir)
    {
        GameObject go = GameObject.CreatePrimitive(tip);
        go.name = ad;
        if (ebeveyn != null) go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;
        go.transform.localScale = olcek;

        if (go.TryGetComponent(out MeshRenderer mr) && mat != null)
        {
            mr.sharedMaterial = mat;
        }

        // Palet dokusu sozlesmesine uygun UV hucre merkezine cokertme: u=(s+0.5)/4, v=1-(r+0.5)/4
        if (go.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
        {
            Mesh kopya = Object.Instantiate(mf.sharedMesh);
            kopya.name = ad + "_Mesh";
            Vector2 hucreUv = new Vector2((sutun + 0.5f) / 4f, 1f - (satir + 0.5f) / 4f);
            Vector2[] uvler = new Vector2[kopya.vertexCount];
            for (int i = 0; i < uvler.Length; i++) uvler[i] = hucreUv;
            kopya.uv = uvler;
            mf.sharedMesh = kopya;
        }

        return go;
    }

    private static Light NoktaIsikEkle(
        Transform ebeveyn,
        string ad,
        Vector3 konum,
        Color renk,
        float siddet,
        float menzil,
        bool golge)
    {
        GameObject go = new GameObject(ad);
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;

        Light isik = go.AddComponent<Light>();
        isik.type = LightType.Point;
        isik.color = renk;
        isik.intensity = siddet;
        isik.range = menzil;
        isik.shadows = golge ? LightShadows.Soft : LightShadows.None;
        return isik;
    }

    private static void RpAssetHdrGarantile()
    {
        UniversalRenderPipelineAsset rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RpAssetYolu);
        if (rpAsset == null) return;

        if (!rpAsset.supportsHDR)
        {
            rpAsset.supportsHDR = true;
            EditorUtility.SetDirty(rpAsset);
        }
    }

    private static void PaletDokulariniYenidenIceAktar()
    {
        if (!AssetDatabase.IsValidFolder(PaletKlasoru)) return;

        string[] guidler = AssetDatabase.FindAssets("t:Texture2D", new[] { PaletKlasoru });
        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]);
            if (AssetImporter.GetAtPath(yol) is TextureImporter ti)
            {
                bool guncelle = ti.filterMode != FilterMode.Point
                    || ti.mipmapEnabled
                    || ti.textureCompression != TextureImporterCompression.Uncompressed
                    || ti.wrapMode != TextureWrapMode.Clamp
                    || !ti.sRGBTexture;

                if (guncelle)
                {
                    AssetDatabase.ImportAsset(yol, ImportAssetOptions.ForceUpdate);
                }
            }
        }
    }

    private static Texture2D PaletYukle(string dosyaAdi)
    {
        string yol = PaletKlasoru + "/" + dosyaAdi;
        Texture2D doku = AssetDatabase.LoadAssetAtPath<Texture2D>(yol);
        if (doku == null) Debug.LogWarning("[Görsel Kurucu] Palet dokusu bulunamadı: " + yol);
        return doku;
    }

    private static Color HexRenk(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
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
}
