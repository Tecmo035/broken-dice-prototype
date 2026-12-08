using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Düşman ve mermi prefablarını okunurluk/ölçek/yön denetimi için yan yana dizen geçici
/// galeri sahnesini (Assets/Prototip/Scenes/DusmanGalerisi.unity) koddan kurar.
/// Açık sahneyi bozmamak için galeri EK (additive) sahne olarak, uzak bir noktada açılır.
/// Kamera oyunla aynı: ortografik, pitch 50°, yaw 45° (güneybatıdan).
/// </summary>
public static class DusmanGalerisiKurucu
{
    private const string SahneYolu = "Assets/Prototip/Scenes/DusmanGalerisi.unity";
    private static readonly Vector3 Merkez = new Vector3(1000f, 0f, 1000f);

    private static readonly string[] DusmanPrefablari =
    {
        "Assets/Prototip/Prefabs/Dusman_IskeletGardiyan.prefab",
        "Assets/Prototip/Prefabs/Dusman_ZincirliMahkum.prefab",
        "Assets/Prototip/Prefabs/Dusman_MantarKulu.prefab",
        "Assets/Prototip/Prefabs/Dusman_DikenKusu.prefab"
    };

    private static readonly string[] MermiPrefablari =
    {
        "Assets/Prototip/Prefabs/Mermi_Mahkum.prefab",
        "Assets/Prototip/Prefabs/Mermi_DikenKusu.prefab"
    };

    // Gerçek oyun zemin karoları (1x1 m), gri tonlama karşılaştırması oyundakiyle aynı olsun diye
    private static readonly string[] MahzenZeminKarolari =
    {
        "Assets/Prototip/Models/Mahzen/Mahzen_Zemin_Karo_v1.fbx",
        "Assets/Prototip/Models/Mahzen/Mahzen_Zemin_Karo_v2.fbx",
        "Assets/Prototip/Models/Mahzen/Mahzen_Zemin_Karo_v3.fbx"
    };

    private static readonly string[] OrmanZeminKarolari =
    {
        "Assets/Prototip/Models/Orman/Orman_Zemin_Karo_v1.fbx",
        "Assets/Prototip/Models/Orman/Orman_Zemin_Karo_v2.fbx",
        "Assets/Prototip/Models/Orman/Orman_Zemin_Karo_v3.fbx"
    };

    private const string EkranKlasoru = "Temp/Ekran";

    [MenuItem("Zar Prototip/Görsel/Düşman Galerisi Sahnesini Kur", false, 113)]
    public static void GaleriyiKur()
    {
        GaleriyiKapat();

        Scene galeri = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject kok = new GameObject("DusmanGalerisi");
        SceneManager.MoveGameObjectToScene(kok, galeri);
        kok.transform.position = Merkez;

        // Zemin: sol yarı Mahzen, sağ yarı Orman toon zemini (gri tonlama karşılaştırması için)
        ZeminEkle(kok.transform, "Zemin_Mahzen", new Vector3(-3f, 0f, 0f), MahzenZeminKarolari);
        ZeminEkle(kok.transform, "Zemin_Orman", new Vector3(3f, 0f, 0f), OrmanZeminKarolari);

        // Düşmanlar kamera ekran-sağ ekseninde (doğu-güney: +X,-Z) yan yana, hepsi +Z'ye bakar
        Vector3 ekranSag = new Vector3(1f, 0f, -1f).normalized;
        for (int i = 0; i < DusmanPrefablari.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DusmanPrefablari[i]);
            if (prefab == null) continue;
            GameObject ornek = (GameObject)PrefabUtility.InstantiatePrefab(prefab, kok.transform);
            ornek.transform.localPosition = ekranSag * ((i - 1.5f) * 2.2f);
            ornek.transform.localRotation = Quaternion.identity;
        }

        for (int i = 0; i < MermiPrefablari.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MermiPrefablari[i]);
            if (prefab == null) continue;
            GameObject ornek = (GameObject)PrefabUtility.InstantiatePrefab(prefab, kok.transform);
            ornek.transform.localPosition = ekranSag * ((i - 0.5f) * 2.0f) + new Vector3(-1.2f, 1.2f, 1.2f);
            ornek.transform.localRotation = Quaternion.identity;
        }

        // Oyun kamerası açısı
        GameObject kameraGo = new GameObject("GaleriKamera");
        kameraGo.transform.SetParent(kok.transform, false);
        Quaternion donus = Quaternion.Euler(50f, 45f, 0f);
        kameraGo.transform.rotation = donus;
        kameraGo.transform.position = Merkez + new Vector3(0f, 0.9f, 0f) - donus * Vector3.forward * 30f;
        Camera kamera = kameraGo.AddComponent<Camera>();
        kamera.orthographic = true;
        kamera.orthographicSize = 4.2f;
        kamera.clearFlags = CameraClearFlags.SolidColor;
        kamera.backgroundColor = Color.black;
        kamera.nearClipPlane = 0.1f;
        kamera.farClipPlane = 80f;
        kamera.enabled = false; // yalnızca ekran görüntüsü için doğrudan render edilir

        // Kısık ortam benzeri yönlü ışık + oyuncu meşalesi yerine nötr dolgu
        GameObject isikGo = new GameObject("GaleriIsik");
        isikGo.transform.SetParent(kok.transform, false);
        isikGo.transform.rotation = Quaternion.Euler(55f, 20f, 0f);
        Light isik = isikGo.AddComponent<Light>();
        isik.type = LightType.Directional;
        isik.intensity = 0.55f;
        isik.color = new Color(0.92f, 0.94f, 1f);

        EditorSceneManager.SaveScene(galeri, SahneYolu);
        Debug.Log("[Düşman Galerisi] Galeri ek sahne olarak kuruldu: " + SahneYolu + " (kamera: GaleriKamera)");
    }

    [MenuItem("Zar Prototip/Görsel/Düşman Galerisi Sahnesini Kapat", false, 114)]
    public static void GaleriyiKapat()
    {
        Scene galeri = SceneManager.GetSceneByPath(SahneYolu);
        if (galeri.IsValid() && galeri.isLoaded && SceneManager.sceneCount > 1)
        {
            EditorSceneManager.CloseScene(galeri, true);
        }
    }

    private static void ZeminEkle(Transform ebeveyn, string ad, Vector3 konum, string[] karoYollari)
    {
        GameObject zemin = new GameObject(ad);
        zemin.transform.SetParent(ebeveyn, false);
        zemin.transform.localPosition = konum;

        // 6 x 14 karo; karo seçimi sabit desenle (rastgelelik yok, her kurulumda aynı görüntü)
        for (int x = 0; x < 6; x++)
        {
            for (int z = 0; z < 14; z++)
            {
                string yol = karoYollari[(x * 7 + z * 3) % karoYollari.Length];
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
                if (fbx == null) continue;
                GameObject karo = (GameObject)PrefabUtility.InstantiatePrefab(fbx, zemin.transform);
                // FBX kök dönüşü (-90° X) korunur
                karo.transform.localRotation = fbx.transform.localRotation;
                karo.transform.localPosition = new Vector3(x - 2.5f, 0f, z - 6.5f);
            }
        }

        // Karoların üst yüzeyini y = 0'a hizala
        Renderer[] rendererlar = zemin.GetComponentsInChildren<Renderer>();
        if (rendererlar.Length == 0) return;
        Bounds sinir = rendererlar[0].bounds;
        foreach (Renderer r in rendererlar) sinir.Encapsulate(r.bounds);
        zemin.transform.position += new Vector3(0f, ebeveyn.position.y - sinir.max.y, 0f);
    }

    /// <summary>
    /// Galeri kamerasını açık sahnenin ışıklarından, hacimlerinden ve yeraltı solma
    /// globallerinden yalıtarak render eder ve PNG'yi Temp/Ekran'a yazar.
    /// (Ek sahne olarak açıldığı için doğrudan ekran görüntüsünde aktif sahnenin
    /// karanlık atmosferi galeriyi karartıyordu.)
    /// </summary>
    [MenuItem("Zar Prototip/Görsel/Düşman Galerisi Ekran Görüntüsü Al", false, 115)]
    public static void EkranGoruntusuAl()
    {
        Scene galeri = SceneManager.GetSceneByPath(SahneYolu);
        if (!galeri.IsValid() || !galeri.isLoaded)
        {
            GaleriyiKur();
            galeri = SceneManager.GetSceneByPath(SahneYolu);
        }

        Camera kamera = null;
        Light isik = null;
        foreach (GameObject g in galeri.GetRootGameObjects())
        {
            if (kamera == null) kamera = g.GetComponentInChildren<Camera>(true);
            if (isik == null) isik = g.GetComponentInChildren<Light>(true);
        }
        if (kamera == null || isik == null) return;

        // Galeri dışındaki ışık ve hacimleri geçici kapat
        var kapatilanIsiklar = new System.Collections.Generic.List<Light>();
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l != isik && l.enabled) { l.enabled = false; kapatilanIsiklar.Add(l); }
        }
        var kapatilanHacimler = new System.Collections.Generic.List<Behaviour>();
        foreach (UnityEngine.Rendering.Volume v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
        {
            if (v.gameObject.scene != galeri && v.enabled) { v.enabled = false; kapatilanHacimler.Add(v); }
        }
        Light eskiGunes = RenderSettings.sun;
        RenderSettings.sun = isik;
        int ustId = Shader.PropertyToID("_YeraltiUstSolma");
        int altId = Shader.PropertyToID("_YeraltiAltSolma");
        Vector4 eskiUst = Shader.GetGlobalVector(ustId);
        Vector4 eskiAlt = Shader.GetGlobalVector(altId);
        Shader.SetGlobalVector(ustId, Vector4.zero);
        Shader.SetGlobalVector(altId, Vector4.zero);

        const int genislik = 1600, yukseklik = 900;
        RenderTexture rt = new RenderTexture(genislik, yukseklik, 24);
        string yol = null;
        try
        {
            kamera.enabled = true;
            kamera.targetTexture = rt;
            kamera.Render();
            RenderTexture.active = rt;
            Texture2D doku = new Texture2D(genislik, yukseklik, TextureFormat.RGB24, false);
            doku.ReadPixels(new Rect(0, 0, genislik, yukseklik), 0, 0);
            doku.Apply();
            System.IO.Directory.CreateDirectory(EkranKlasoru);
            yol = EkranKlasoru + "/DusmanGalerisi_" + System.DateTime.Now.ToString("HHmmss") + ".png";
            System.IO.File.WriteAllBytes(yol, doku.EncodeToPNG());
            Object.DestroyImmediate(doku);
        }
        finally
        {
            RenderTexture.active = null;
            kamera.targetTexture = null;
            kamera.enabled = false;
            Object.DestroyImmediate(rt);
            foreach (Light l in kapatilanIsiklar) l.enabled = true;
            foreach (Behaviour v in kapatilanHacimler) v.enabled = true;
            RenderSettings.sun = eskiGunes;
            Shader.SetGlobalVector(ustId, eskiUst);
            Shader.SetGlobalVector(altId, eskiAlt);
        }
        Debug.Log("[Düşman Galerisi] Ekran görüntüsü: " + yol);
    }
}
