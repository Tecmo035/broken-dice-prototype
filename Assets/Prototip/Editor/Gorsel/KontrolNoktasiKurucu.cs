using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Görsel kontrol noktası sahnesini (Oda 1A Mahzen orijinde, Oda 4A Orman X=+120'de),
/// izometrik kamera konum geçiş menülerini ve gri tonlama değer/okunabilirlik testini kurar.
/// </summary>
public static class KontrolNoktasiKurucu
{
    private const string MenuKok = "Zar Prototip/Görsel/";
    private const string SahneYolu = "Assets/Prototip/Scenes/KontrolNoktasi.unity";
    private const string Oda1AYolu = "Assets/Prototip/Data/Odalar/Cizim/Oda_1A.asset";
    private const string Oda4AYolu = "Assets/Prototip/Data/Odalar/Cizim/Oda_4A.asset";

    private const string AyarMahzenYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Mahzen.asset";
    private const string AyarOrmanYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Orman.asset";
    private const string AyarSiginakYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Siginak.asset";

    private const string IskeletPrefabYolu = "Assets/Prototip/Prefabs/Dusman_IskeletGardiyan.prefab";
    private const string MantarPrefabYolu = "Assets/Prototip/Prefabs/Dusman_MantarKulu.prefab";
    private const string SandikPrefabYolu = "Assets/Prototip/Prefabs/Sandik.prefab";

    private const float Oda4AX = 120f;
    private const float KameraPitch = 50f;
    private const float KameraYaw = 45f;
    private const float KameraMesafe = 32f;
    private const float VarsayilanOrthoBoyut = 9f;
    private const float GenisDisHalkaPayi = 4.0f;
    private const float SinirColliderYuksekligi = 3f;
    private const float SinirColliderKalinligi = 0.4f;

    private const string GriTonlamaNesneAdi = "GriTonlamaTestVolume";

    // =========================================================================
    // Menüler
    // =========================================================================

    [MenuItem(MenuKok + "Kontrol Noktası Sahnesi Kur", false, 220)]
    public static void KontrolNoktasiSahnesiKur()
    {
        // Sahneler koddan kurulur; MCP/otomasyon akışını kilitlememek için soru sormadan kaydet
        EditorSceneManager.SaveOpenScenes();

        // Yeni sahne, varlıklar yüklenmeden ÖNCE açılır: Single mod kullanılmayan varlıkları boşaltır ve
        // önceden yüklenen referanslar null olur.
        Scene sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Çizim oda varlıkları (Oda_1A, Oda_4A) yoksa önce oluştur
        RoomLayoutData oda1A = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(Oda1AYolu);
        RoomLayoutData oda4A = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(Oda4AYolu);
        if (oda1A == null || oda4A == null)
        {
            CizimOdaKurucu.CizimOdaDuzenleriniOlustur();
            oda1A = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(Oda1AYolu);
            oda4A = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(Oda4AYolu);
        }

        if (oda1A == null || oda4A == null)
        {
            Debug.LogError("[Kontrol Noktası] Oda_1A veya Oda_4A bulunamadı.");
            return;
        }

        // Görsel malzemeler, AlanGorselAyari, efektler ve dekor kitlerini her kurulumda güncel tut
        GorselKurucu.VarliklariGuncelle();
        AlanGorselAyari ayarMahzen = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarMahzenYolu);
        AlanGorselAyari ayarOrman = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarOrmanYolu);
        AlanGorselAyari ayarSiginak = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarSiginakYolu);

        OrtamEfektKurucu.EfektleriGarantile(true);
        DekorKiti kitMahzen = DekorKitiTarayici.KitYukleVeyaTara("Mahzen", true);
        DekorKiti kitOrman = DekorKitiTarayici.KitYukleVeyaTara("Orman", true);


        // --- Oda 1A (Mahzen, orijinde) ---
        GameObject oda1AKok = new GameObject("Oda_1A_Mahzen");
        oda1AKok.transform.position = Vector3.zero;
        KontrolOdasiKur(oda1A, kitMahzen, ayarMahzen, oda1AKok.transform, IskeletPrefabYolu, true);

        // --- Oda 4A (Çürük Orman, X = +120) ---
        GameObject oda4AKok = new GameObject("Oda_4A_Orman");
        oda4AKok.transform.position = new Vector3(Oda4AX, 0f, 0f);
        KontrolOdasiKur(oda4A, kitOrman, ayarOrman, oda4AKok.transform, MantarPrefabYolu, false);

        // --- Yönlü Işık (YeraltiAtmosferi alana göre kısar) ---
        GameObject yonluGo = new GameObject("YonluIsik");
        yonluGo.transform.SetPositionAndRotation(new Vector3(0f, 16f, 0f), Quaternion.Euler(50f, -30f, 0f));
        Light yonluIsik = yonluGo.AddComponent<Light>();
        yonluIsik.type = LightType.Directional;
        yonluIsik.shadows = LightShadows.Soft;

        // --- Global Volume ve YeraltiAtmosferi ---
        GameObject volGo = new GameObject("YeraltiVolume");
        Volume globalVolume = volGo.AddComponent<Volume>();
        globalVolume.isGlobal = true;
        globalVolume.priority = 1f;

        GameObject atmosferGo = new GameObject("YeraltiAtmosferi");
        YeraltiAtmosferi atmosfer = atmosferGo.AddComponent<YeraltiAtmosferi>();

        // --- İzometrik Kamera (pitch 50, yaw 45, ortografik size 9) ---
        GameObject camGo = new GameObject("IzometrikKamera");
        camGo.tag = "MainCamera";

        Camera cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = VarsayilanOrthoBoyut;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.allowHDR = true;

        UniversalAdditionalCameraData urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
        urpCam.renderPostProcessing = true;
        urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        urpCam.renderShadows = true;

        // YeraltiAtmosferi alan referanslarını bağla
        SerializedObject so = new SerializedObject(atmosfer);
        so.FindProperty("siginakAyari").objectReferenceValue = ayarSiginak;
        so.FindProperty("mahzenAyari").objectReferenceValue = ayarMahzen;
        so.FindProperty("ormanAyari").objectReferenceValue = ayarOrman;
        so.FindProperty("baslangicAyari").objectReferenceValue = ayarMahzen;
        so.FindProperty("globalVolume").objectReferenceValue = globalVolume;
        so.FindProperty("hedefKamera").objectReferenceValue = cam;
        so.FindProperty("yonluIsik").objectReferenceValue = yonluIsik;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Başlangıçta kamerayı Oda 1A sınır kutusu merkezine odakla ve Mahzen atmosferini uygula
        Vector3 baslangicHedef = OdaHedefKonumuBul("Oda_1A_Mahzen", Vector3.zero);
        KamerayiOdayaOdakla(cam, baslangicHedef, ayarMahzen, atmosfer);

        KlasorGarantile(Path.GetDirectoryName(SahneYolu).Replace('\\', '/'));
        EditorSceneManager.MarkSceneDirty(sahne);
        EditorSceneManager.SaveScene(sahne, SahneYolu);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Kontrol Noktası] Sahne kuruldu: " + SahneYolu + " (1A Mahzen @ 0, 4A Orman @ X=+120)");
    }

    [MenuItem(MenuKok + "Kamera: 1A", false, 221)]
    public static void Kamera1AMenu()
    {
        Camera cam = KameraBul();
        if (cam == null) return;

        AlanGorselAyari ayarMahzen = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarMahzenYolu);
        YeraltiAtmosferi atmosfer = Object.FindFirstObjectByType<YeraltiAtmosferi>();
        Vector3 hedef = OdaHedefKonumuBul("Oda_1A_Mahzen", Vector3.zero);
        KamerayiOdayaOdakla(cam, hedef, ayarMahzen, atmosfer);
        Debug.Log("[Kontrol Noktası] Kamera Oda 1A (Mahzen) konumuna alındı.");
    }

    [MenuItem(MenuKok + "Kamera: 4A", false, 222)]
    public static void Kamera4AMenu()
    {
        Camera cam = KameraBul();
        if (cam == null) return;

        AlanGorselAyari ayarOrman = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarOrmanYolu);
        YeraltiAtmosferi atmosfer = Object.FindFirstObjectByType<YeraltiAtmosferi>();
        Vector3 hedef = OdaHedefKonumuBul("Oda_4A_Orman", new Vector3(Oda4AX, 0f, 0f));
        KamerayiOdayaOdakla(cam, hedef, ayarOrman, atmosfer);
        Debug.Log("[Kontrol Noktası] Kamera Oda 4A (Çürük Orman) konumuna alındı.");
    }

    [MenuItem(MenuKok + "Kamera: Geniş Çekim", false, 223)]
    public static void KameraGenisCekimDegistir()
    {
        Camera cam = KameraBul();
        if (cam == null) return;

        GameObject aktifOda = EnYakinOdayiBul(cam);
        Bounds odaSiniri = OdaSinirKutusunuBul(aktifOda, Vector3.zero);
        Vector3 hedefMerkez = new Vector3(odaSiniri.center.x, 0f, odaSiniri.center.z);
        float genisBoyut = OdaGenisOrthoBoyutuHesapla(cam, odaSiniri);

        cam.orthographic = true;
        bool suAnVarsayilan = Mathf.Abs(cam.orthographicSize - VarsayilanOrthoBoyut) < 1f;
        cam.orthographicSize = suAnVarsayilan ? genisBoyut : VarsayilanOrthoBoyut;

        // Odanın tamamı kadrajın merkezinde kalsın diye kamerayı sınır kutusu merkezine ortala
        Quaternion bakis = Quaternion.Euler(KameraPitch, KameraYaw, 0f);
        cam.transform.SetPositionAndRotation(hedefMerkez - bakis * Vector3.forward * KameraMesafe, bakis);

        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAt(hedefMerkez, bakis, cam.orthographicSize * 2f, true, true);
            sv.Repaint();
        }

        EditorUtility.SetDirty(cam);
        EditorUtility.SetDirty(cam.transform);
        SceneView.RepaintAll();
        Debug.Log("[Kontrol Noktası] Kamera orthographicSize = " + cam.orthographicSize.ToString("F1")
            + " (oda: " + (aktifOda != null ? aktifOda.name : "varsayılan") + ")");
    }

    [MenuItem(MenuKok + "Gri Tonlama Aç-Kapa", false, 224)]
    public static void GriTonlamaAcKapa()
    {
        GameObject mevcut = GameObject.Find(GriTonlamaNesneAdi);
        if (mevcut != null)
        {
            Object.DestroyImmediate(mevcut);
            Menu.SetChecked(MenuKok + "Gri Tonlama Aç-Kapa", false);
            SceneView.RepaintAll();
            Debug.Log("[Kontrol Noktası] Gri tonlama geçici override KAPATILDI.");
            return;
        }

        // Varlık dosyalarına (VP_Mahzen / VP_Orman) dokunmadan geçici yüksek öncelikli global Volume kur
        GameObject volGo = new GameObject(GriTonlamaNesneAdi);
        volGo.hideFlags = HideFlags.DontSaveInBuild;

        Volume vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 100f;

        VolumeProfile geciciProfil = ScriptableObject.CreateInstance<VolumeProfile>();
        geciciProfil.name = "GriTonlamaGeciciProfil";
        ColorAdjustments renk = geciciProfil.Add<ColorAdjustments>(true);
        renk.saturation.overrideState = true;
        renk.saturation.value = -100f;
        vol.profile = geciciProfil;

        Menu.SetChecked(MenuKok + "Gri Tonlama Aç-Kapa", true);
        SceneView.RepaintAll();
        Debug.Log("[Kontrol Noktası] Gri tonlama geçici override AÇILDI (saturation = -100).");
    }

    // =========================================================================
    // Kontrol Odası Kurulumu
    // =========================================================================

    private static void KontrolOdasiKur(
        RoomLayoutData duzen,
        DekorKiti kit,
        AlanGorselAyari alan,
        Transform odaKok,
        string dusmanPrefabYolu,
        bool mahzenMi)
    {
        string alanAdi = alan != null ? alan.AlanAdi : (mahzenMi ? "Mahzen" : "Orman");
        int seed = OdaGiydirici.KararliSeedHesapla(duzen.LayoutName, alanAdi);

        // 1) Görünmez sınır collider'ları
        GorunmezSinirColliderleriKur(duzen.Rows, duzen.Width, duzen.Height, odaKok);

        // 2) Tam giydirme + efektler + ışıklar (1A ve 4A'da tavan ışık hüzmesi zorunlu açık)
        OdaGiydirici.Giydir(duzen, kit, alan, odaKok, seed, true);

        // 3) Referans aktörler: Elçi ('E'), 2 düşman ('S'), Sandık ('C')
        GameObject aktorler = new GameObject("ReferansAktorler");
        aktorler.transform.SetParent(odaKok, false);

        string[] satirlar = duzen.Rows;
        int genislik = duzen.Width;
        int yukseklik = duzen.Height;

        Vector3? girisNoktasi = null;
        Vector3? sandikNoktasi = null;
        List<Vector3> dogmaNoktalari = new List<Vector3>();

        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                char c = OdaGiydirici.KaroOku(satirlar, x, s);
                Vector3 p = OdaGiydirici.KaroYerelKonumu(x, s, genislik, yukseklik);
                if (c == 'E' && !girisNoktasi.HasValue) girisNoktasi = p;
                else if (c == 'C' && !sandikNoktasi.HasValue) sandikNoktasi = p;
                else if (c == 'S') dogmaNoktalari.Add(p);
            }
        }

        // Elçi (oyuncu ölçek ve altın vurgu referansı)
        Vector3 elciKonum = girisNoktasi ?? Vector3.zero;
        ElciGorseliKur(aktorler.transform, elciKonum);

        // 2 adet düşman (AI/NavMesh kapalı, görsel siluet ve okunabilirlik kontrolü için)
        GameObject dusmanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(dusmanPrefabYolu);
        if (dusmanPrefab != null && dogmaNoktalari.Count > 0)
        {
            // Girişe en yakın iki farklı 'S' noktasını seç ki kamerada net görünsünler
            dogmaNoktalari.Sort((a, b) => (a - elciKonum).sqrMagnitude.CompareTo((b - elciKonum).sqrMagnitude));
            int adet = Mathf.Min(2, dogmaNoktalari.Count);
            for (int i = 0; i < adet; i++)
            {
                GameObject dusman = (GameObject)PrefabUtility.InstantiatePrefab(dusmanPrefab);
                if (dusman == null) dusman = Object.Instantiate(dusmanPrefab);
                dusman.name = dusmanPrefab.name + "_Ref_" + (i + 1);
                dusman.transform.SetParent(aktorler.transform, false);
                dusman.transform.localPosition = dogmaNoktalari[i];
                // Oyuncuya doğru çevir
                Vector3 bakis = elciKonum - dogmaNoktalari[i];
                bakis.y = 0f;
                if (bakis.sqrMagnitude > 0.01f) dusman.transform.localRotation = Quaternion.LookRotation(bakis);
                YapayZekayiDurdur(dusman);
            }
        }

        // Sandık ('C' noktasında)
        GameObject sandikPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SandikPrefabYolu);
        if (sandikPrefab != null && sandikNoktasi.HasValue)
        {
            GameObject sandik = (GameObject)PrefabUtility.InstantiatePrefab(sandikPrefab);
            if (sandik == null) sandik = Object.Instantiate(sandikPrefab);
            sandik.name = "Sandik_Ref";
            sandik.transform.SetParent(aktorler.transform, false);
            sandik.transform.localPosition = sandikNoktasi.Value;
            YapayZekayiDurdur(sandik);
        }
    }

    private static void ElciGorseliKur(Transform ebeveyn, Vector3 yerelKonum)
    {
        // Varsa Elci prefab/modeli kullan; yoksa 1,8 birimlik stilize Elçi referans figürü kur
        string[] olasiYollar =
        {
            "Assets/Prototip/Prefabs/Elci.prefab",
            "Assets/Prototip/Models/Oyuncu/Elci.fbx",
            "Assets/Prototip/Models/Elci.fbx"
        };

        for (int i = 0; i < olasiYollar.Length; i++)
        {
            GameObject varlik = AssetDatabase.LoadAssetAtPath<GameObject>(olasiYollar[i]);
            if (varlik != null)
            {
                GameObject ornek = (GameObject)PrefabUtility.InstantiatePrefab(varlik);
                if (ornek == null) ornek = Object.Instantiate(varlik);
                ornek.name = "Elci_Ref";
                ornek.transform.SetParent(ebeveyn, false);
                ornek.transform.localPosition = yerelKonum;
                YapayZekayiDurdur(ornek);
                return;
            }
        }

        GameObject kok = new GameObject("Elci_Ref");
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = yerelKonum;

        Material oyuncuMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prototip/Materials/M_Oyuncu.mat");
        Material altinMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prototip/Materials/M_Zar.mat");

        // 1,8 birim boy: pelerin gövde + baş + yön göstergesi + oyuncuya özel altın zar (#F2B84B)
        PrimitifEkle(PrimitiveType.Capsule, "Govde", kok.transform, new Vector3(0f, 0.90f, 0f), new Vector3(0.68f, 0.90f, 0.68f), oyuncuMat);
        PrimitifEkle(PrimitiveType.Cube, "Yon", kok.transform, new Vector3(0f, 1.25f, 0.36f), new Vector3(0.28f, 0.22f, 0.36f), altinMat);

        GameObject zar = PrimitifEkle(PrimitiveType.Cube, "OyuncuAltinZari", kok.transform,
            new Vector3(0.55f, 1.35f, 0.22f), Vector3.one * 0.34f, altinMat);
        zar.transform.localRotation = Quaternion.Euler(26f, 34f, 18f);

        // Oyuncunun sıcak altın yerel ışığı (ekrandaki en sıcak vurgu)
        GameObject isikGo = new GameObject("ElciAltinIsigi");
        isikGo.transform.SetParent(kok.transform, false);
        isikGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
        Light isik = isikGo.AddComponent<Light>();
        isik.type = LightType.Point;
        isik.color = new Color(0.949f, 0.722f, 0.294f, 1f); // #F2B84B
        isik.intensity = 3.2f;
        isik.range = 6.5f;
        isik.shadows = LightShadows.None;
    }

    private static void YapayZekayiDurdur(GameObject kok)
    {
        MonoBehaviour[] betikler = kok.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < betikler.Length; i++)
        {
            if (betikler[i] != null) betikler[i].enabled = false;
        }

        NavMeshAgent[] ajanlar = kok.GetComponentsInChildren<NavMeshAgent>(true);
        for (int i = 0; i < ajanlar.Length; i++)
        {
            if (ajanlar[i] != null) ajanlar[i].enabled = false;
        }

        Rigidbody[] rbList = kok.GetComponentsInChildren<Rigidbody>(true);
        for (int i = 0; i < rbList.Length; i++)
        {
            if (rbList[i] != null) rbList[i].isKinematic = true;
        }
    }

    // =========================================================================
    // Görünmez Sınır Collider'ları (ZindanKurucu sözleşmesiyle aynı)
    // =========================================================================

    private static void GorunmezSinirColliderleriKur(string[] satirlar, int genislik, int yukseklik, Transform odaKok)
    {
        GameObject sinirKok = new GameObject("SinirColliderleri");
        sinirKok.transform.SetParent(odaKok, false);

        float yarimY = SinirColliderYuksekligi * 0.5f;
        float ofset = 0.5f + SinirColliderKalinligi * 0.5f;
        int sayac = 0;

        for (int satir = 0; satir < yukseklik; satir++)
        {
            float yerelZ = (yukseklik - 1) * 0.5f - satir;

            // Kuzey ve Güney kenarları
            int[] dSatirlar = { -1, 1 };
            string[] onEkler = { "Sinir_K_", "Sinir_G_" };
            for (int y = 0; y < 2; y++)
            {
                int x = 0;
                while (x < genislik)
                {
                    if (!SinirKenariGerekliMi(satirlar, x, satir, 0, dSatirlar[y])) { x++; continue; }
                    int basX = x;
                    while (x < genislik && SinirKenariGerekliMi(satirlar, x, satir, 0, dSatirlar[y])) x++;
                    int bitX = x - 1;
                    float ortaX = (basX + bitX) * 0.5f - (genislik - 1) * 0.5f;
                    float zKonum = yerelZ + (dSatirlar[y] == -1 ? ofset : -ofset);
                    SinirKutuEkle(sinirKok.transform, onEkler[y] + (++sayac),
                        new Vector3(ortaX, yarimY, zKonum),
                        new Vector3(bitX - basX + 1, SinirColliderYuksekligi, SinirColliderKalinligi));
                }
            }
        }

        for (int x = 0; x < genislik; x++)
        {
            float yerelX = x - (genislik - 1) * 0.5f;
            int[] dXler = { -1, 1 };
            string[] onEkler = { "Sinir_B_", "Sinir_D_" };
            for (int y = 0; y < 2; y++)
            {
                int satir = 0;
                while (satir < yukseklik)
                {
                    if (!SinirKenariGerekliMi(satirlar, x, satir, dXler[y], 0)) { satir++; continue; }
                    int basS = satir;
                    while (satir < yukseklik && SinirKenariGerekliMi(satirlar, x, satir, dXler[y], 0)) satir++;
                    int bitS = satir - 1;
                    float ortaZ = (yukseklik - 1) * 0.5f - (basS + bitS) * 0.5f;
                    float xKonum = yerelX + (dXler[y] == -1 ? -ofset : ofset);
                    SinirKutuEkle(sinirKok.transform, onEkler[y] + (++sayac),
                        new Vector3(xKonum, yarimY, ortaZ),
                        new Vector3(SinirColliderKalinligi, SinirColliderYuksekligi, bitS - basS + 1));
                }
            }
        }
    }

    private static bool SinirKenariGerekliMi(string[] satirlar, int x, int satir, int dx, int dSatir)
    {
        char c = OdaGiydirici.KaroOku(satirlar, x, satir);
        if (!OdaGiydirici.ZeminKarosuMu(c)) return false;
        char komsu = OdaGiydirici.KaroOku(satirlar, x + dx, satir + dSatir);
        if (OdaGiydirici.ZeminKarosuMu(komsu)) return false;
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

    // =========================================================================
    // Kamera ve Yardımcılar
    // =========================================================================

    private static void KamerayiOdayaOdakla(
        Camera cam,
        Vector3 hedefMerkez,
        AlanGorselAyari alanAyari,
        YeraltiAtmosferi atmosfer)
    {
        Quaternion bakis = Quaternion.Euler(KameraPitch, KameraYaw, 0f);
        cam.orthographic = true;
        cam.transform.SetPositionAndRotation(hedefMerkez - bakis * Vector3.forward * KameraMesafe, bakis);

        if (atmosfer != null && alanAyari != null)
        {
            atmosfer.Uygula(alanAyari);
        }

        // SceneView de açıksa aynı izometrik kadraja hizala
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAt(hedefMerkez, bakis, cam.orthographicSize * 2f, true, true);
            sv.Repaint();
        }

        EditorUtility.SetDirty(cam.transform);
    }

    private static Vector3 OdaHedefKonumuBul(string odaAdi, Vector3 varsayilan)
    {
        GameObject oda = GameObject.Find(odaAdi);
        if (oda == null) return varsayilan;

        // Odanın oynanabilir zemin sınır kutusunun tam merkezine ortala
        Bounds sinir = OdaSinirKutusunuBul(oda, varsayilan);
        return new Vector3(sinir.center.x, 0f, sinir.center.z);
    }

    private static Bounds OdaSinirKutusunuBul(GameObject oda, Vector3 varsayilanMerkez)
    {
        if (oda == null)
        {
            return new Bounds(varsayilanMerkez, new Vector3(28f, 2f, 24f));
        }

        // Öncelik: oynanabilir zemin grubu (dış halka asimetrisi merkezi kaydırmasın)
        Transform zeminGrup = oda.transform.Find("Giydirme/Zemin");
        if (zeminGrup != null)
        {
            Renderer[] rendererlar = zeminGrup.GetComponentsInChildren<Renderer>(true);
            if (rendererlar.Length > 0)
            {
                Bounds toplam = rendererlar[0].bounds;
                for (int i = 1; i < rendererlar.Length; i++) toplam.Encapsulate(rendererlar[i].bounds);
                return toplam;
            }
        }

        // Yedek: sınır collider'ları
        Transform sinirGrup = oda.transform.Find("SinirColliderleri");
        if (sinirGrup != null)
        {
            Collider[] coller = sinirGrup.GetComponentsInChildren<Collider>(true);
            if (coller.Length > 0)
            {
                Bounds toplam = coller[0].bounds;
                for (int i = 1; i < coller.Length; i++) toplam.Encapsulate(coller[i].bounds);
                return toplam;
            }
        }

        return new Bounds(oda.transform.position, new Vector3(28f, 2f, 24f));
    }

    private static GameObject EnYakinOdayiBul(Camera cam)
    {
        GameObject oda1A = GameObject.Find("Oda_1A_Mahzen");
        GameObject oda4A = GameObject.Find("Oda_4A_Orman");
        if (oda1A == null) return oda4A;
        if (oda4A == null) return oda1A;

        // Kameranın baktığı zemin noktası (Y=0 düzlemi kesişimi) hangi odaya daha yakınsa onu seç
        Vector3 ileri = cam.transform.forward;
        Vector3 odak = cam.transform.position;
        if (Mathf.Abs(ileri.y) > 0.001f)
        {
            float t = -cam.transform.position.y / ileri.y;
            if (t > 0f) odak = cam.transform.position + ileri * t;
        }

        float d1 = (oda1A.transform.position - odak).sqrMagnitude;
        float d4 = (oda4A.transform.position - odak).sqrMagnitude;
        return d4 < d1 ? oda4A : oda1A;
    }

    private static float OdaGenisOrthoBoyutuHesapla(Camera cam, Bounds odaSiniri)
    {
        // İzometrik kamera (pitch 50, yaw 45) sağ ve yukarı eksenlerine oda + dış halka payını izdüşür
        Quaternion bakis = Quaternion.Euler(KameraPitch, KameraYaw, 0f);
        Vector3 sag = bakis * Vector3.right;
        Vector3 yukari = bakis * Vector3.up;

        float hx = odaSiniri.extents.x + GenisDisHalkaPayi;
        float hy = Mathf.Max(2.5f, odaSiniri.extents.y);
        float hz = odaSiniri.extents.z + GenisDisHalkaPayi;

        float yariGenislik = hx * Mathf.Abs(sag.x) + hy * Mathf.Abs(sag.y) + hz * Mathf.Abs(sag.z);
        float yariYukseklik = hx * Mathf.Abs(yukari.x) + hy * Mathf.Abs(yukari.y) + hz * Mathf.Abs(yukari.z);

        float enBoy = cam != null && cam.aspect > 0.5f ? cam.aspect : (16f / 9f);
        float gerekliBoyut = Mathf.Max(yariYukseklik, yariGenislik / enBoy);
        return Mathf.Clamp(Mathf.Ceil(gerekliBoyut * 2f) * 0.5f, 14f, 32f);
    }

    private static Camera KameraBul()
    {
        Camera cam = Camera.main;
        if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
        if (cam == null) Debug.LogWarning("[Kontrol Noktası] Sahnede kamera bulunamadı.");
        return cam;
    }

    private static GameObject PrimitifEkle(
        PrimitiveType tip, string ad, Transform ebeveyn, Vector3 konum, Vector3 olcek, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(tip);
        go.name = ad;
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;
        go.transform.localScale = olcek;
        if (go.TryGetComponent(out Collider c)) Object.DestroyImmediate(c);
        if (mat != null && go.TryGetComponent(out MeshRenderer r)) r.sharedMaterial = mat;
        return go;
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
