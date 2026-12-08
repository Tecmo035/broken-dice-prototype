using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Oyuncu objelerini (sağlam/çatlak zarlar, 3 Kader Sandığı, 2 kapı, 4 kader işareti,
/// 2 tuzak kapalı/açık, Kırıntı) okunurluk denetimi için yan yana dizen geçici galeri
/// sahnesini (Assets/Prototip/Scenes/OyuncuGalerisi.unity) koddan kurar.
/// Açık sahneyi bozmamak için galeri EK (additive) sahne olarak, uzak bir noktada açılır.
/// Kamera oyunla aynı: ortografik, pitch 50°, yaw 45° (güneybatıdan).
/// </summary>
public static class OyuncuGalerisiKurucu
{
    private const string SahneYolu = "Assets/Prototip/Scenes/OyuncuGalerisi.unity";
    private const string ModelKlasoru = "Assets/Prototip/Models/Oyuncu/";
    private const string EkranKlasoru = "Temp/Ekran";
    private static readonly Vector3 Merkez = new Vector3(2000f, 0f, 2000f);

    // Kamera ekran eksenleri (yaw 45°): sağ = doğu-güney, geri = kuzey-doğu
    private static readonly Vector3 EkranSag = new Vector3(1f, 0f, -1f).normalized;
    private static readonly Vector3 EkranGeri = new Vector3(1f, 0f, 1f).normalized;

    private static readonly string[] ZarAdlari = { "Zar_d4", "Zar_d6", "Zar_d8", "Zar_d10", "Zar_d12", "Zar_d20" };
    private static readonly string[] IsaretAdlari = { "Isaret_Lutuf", "Isaret_Kirinti", "Isaret_Zar", "Isaret_Siginak" };
    private static readonly string[] SandikAdlari = { "Sandik_Lutuf", "Sandik_Kirinti", "Sandik_Zar" };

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

    [MenuItem("Zar Prototip/Görsel/Oyuncu Objeleri Galerisi Kur", false, 116)]
    public static void GaleriyiKur()
    {
        GaleriyiKapat();

        Scene galeri = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject kok = new GameObject("OyuncuGalerisi");
        SceneManager.MoveGameObjectToScene(kok, galeri);
        kok.transform.position = Merkez;

        // Zemin: sol (batı) yarı Mahzen, sağ (doğu) yarı Orman
        ZeminEkle(kok.transform, "Zemin_Mahzen", -EkranSag * 4.5f, MahzenZeminKarolari);
        ZeminEkle(kok.transform, "Zemin_Orman", EkranSag * 4.5f, OrmanZeminKarolari);

        // Arka sıra: iki kapı (biri kapalı, biri açık poz)
        KapiEkle(kok.transform, "Kapi_Mahzen", EkranGeri * 6.5f - EkranSag * 4.2f, false);
        KapiEkle(kok.transform, "Kapi_Orman", EkranGeri * 6.5f + EkranSag * 4.2f, true);

        // Orta sıra: üç sandık (Lütuf/Kırıntı/Zar)
        GameObject sandikPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prototip/Prefabs/Sandik.prefab");
        for (int i = 0; i < SandikAdlari.Length; i++)
        {
            Vector3 konum = EkranGeri * 2.6f + EkranSag * ((i - 1f) * 2.1f);
            if (sandikPrefab != null)
            {
                GameObject s = (GameObject)PrefabUtility.InstantiatePrefab(sandikPrefab, kok.transform);
                s.name = SandikAdlari[i];
                s.transform.localPosition = konum;
                s.transform.localRotation = Quaternion.Euler(0f, 225f, 0f); // ön yüz kameraya dönük
                // Prefab yalnızca Lütuf modelini açık tutar; galeride türe göre doğru modeli göster
                foreach (Transform c in s.GetComponentsInChildren<Transform>(true))
                {
                    for (int k = 0; k < SandikAdlari.Length; k++)
                    {
                        if (c.name == SandikAdlari[k]) c.gameObject.SetActive(k == i);
                    }
                }
            }
            else
            {
                FbxEkle(kok.transform, SandikAdlari[i], konum, Quaternion.Euler(0f, 225f, 0f));
            }
        }

        // Kader işaretleri (havada) ve tuzaklar (kapalı + açık)
        for (int i = 0; i < IsaretAdlari.Length; i++)
        {
            FbxEkle(kok.transform, IsaretAdlari[i], EkranGeri * 0.6f + EkranSag * ((i - 1.5f) * 1.1f - 4.6f) + Vector3.up * 0.9f,
                Quaternion.Euler(0f, 225f, 0f));
        }
        TuzakEkle(kok.transform, "Tuzak_Diken_Mahzen", EkranGeri * 0.6f + EkranSag * 0.6f, false);
        TuzakEkle(kok.transform, "Tuzak_Diken_Mahzen", EkranGeri * 0.6f + EkranSag * 1.9f, true);
        TuzakEkle(kok.transform, "Tuzak_Spor_Orman", EkranGeri * 0.6f + EkranSag * 3.4f, false);
        TuzakEkle(kok.transform, "Tuzak_Spor_Orman", EkranGeri * 0.6f + EkranSag * 4.7f, true);

        // Ön sıralar: sağlam ve çatlak zarlar + Kırıntı
        for (int i = 0; i < ZarAdlari.Length; i++)
        {
            float x = (i - 2.5f) * 1.05f;
            FbxEkle(kok.transform, ZarAdlari[i], -EkranGeri * 1.4f + EkranSag * x + Vector3.up * 0.5f, Quaternion.identity);
            FbxEkle(kok.transform, ZarAdlari[i] + "_Catlak", -EkranGeri * 2.7f + EkranSag * x + Vector3.up * 0.5f, Quaternion.identity);
        }
        GameObject kirinti = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prototip/Prefabs/KirintiParca.prefab");
        for (int i = 0; i < 3; i++)
        {
            Vector3 konum = -EkranGeri * 1.4f + EkranSag * (3.9f + i * 0.35f) + Vector3.up * 0.22f;
            if (kirinti != null)
            {
                GameObject k = (GameObject)PrefabUtility.InstantiatePrefab(kirinti, kok.transform);
                k.transform.localPosition = konum;
            }
            else
            {
                FbxEkle(kok.transform, "Kirinti_Parca", konum, Quaternion.identity);
            }
        }

        // Ölçek referansı: 1,8 birimlik karakter boyu çubuğu
        GameObject cubuk = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubuk.name = "Referans_1_8";
        cubuk.transform.SetParent(kok.transform, false);
        cubuk.transform.localPosition = -EkranGeri * 1.4f - EkranSag * 4.4f + Vector3.up * 0.9f;
        cubuk.transform.localScale = new Vector3(0.06f, 1.8f, 0.06f);
        Object.DestroyImmediate(cubuk.GetComponent<Collider>());

        // Oyun kamerası açısı
        GameObject kameraGo = new GameObject("GaleriKamera");
        kameraGo.transform.SetParent(kok.transform, false);
        Quaternion donus = Quaternion.Euler(50f, 45f, 0f);
        kameraGo.transform.rotation = donus;
        kameraGo.transform.position = Merkez + EkranGeri * 2.2f + new Vector3(0f, 0.8f, 0f) - donus * Vector3.forward * 40f;
        Camera kamera = kameraGo.AddComponent<Camera>();
        kamera.orthographic = true;
        kamera.orthographicSize = 6.4f;
        kamera.clearFlags = CameraClearFlags.SolidColor;
        kamera.backgroundColor = Color.black;
        kamera.nearClipPlane = 0.1f;
        kamera.farClipPlane = 100f;
        kamera.enabled = false; // yalnızca ekran görüntüsü için doğrudan render edilir

        GameObject isikGo = new GameObject("GaleriIsik");
        isikGo.transform.SetParent(kok.transform, false);
        isikGo.transform.rotation = Quaternion.Euler(55f, 20f, 0f);
        Light isik = isikGo.AddComponent<Light>();
        isik.type = LightType.Directional;
        isik.intensity = 0.55f;
        isik.color = new Color(0.92f, 0.94f, 1f);

        EditorSceneManager.SaveScene(galeri, SahneYolu);
        Debug.Log("[Oyuncu Galerisi] Galeri ek sahne olarak kuruldu: " + SahneYolu);
    }

    [MenuItem("Zar Prototip/Görsel/Oyuncu Objeleri Galerisi Kapat", false, 117)]
    public static void GaleriyiKapat()
    {
        Scene galeri = SceneManager.GetSceneByPath(SahneYolu);
        if (galeri.IsValid() && galeri.isLoaded && SceneManager.sceneCount > 1)
        {
            EditorSceneManager.CloseScene(galeri, true);
        }
    }

    /// <summary>Galeri kamerasını açık sahnenin ışık/hacimlerinden yalıtarak render eder; PNG Temp/Ekran'a yazılır.</summary>
    [MenuItem("Zar Prototip/Görsel/Oyuncu Objeleri Galerisi Ekran Görüntüsü Al", false, 118)]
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

        var kapatilanIsiklar = new List<Light>();
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l != isik && l.enabled && l.gameObject.scene != galeri) { l.enabled = false; kapatilanIsiklar.Add(l); }
        }
        var kapatilanHacimler = new List<Behaviour>();
        foreach (UnityEngine.Rendering.Volume v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
        {
            if (v.gameObject.scene != galeri && v.enabled) { v.enabled = false; kapatilanHacimler.Add(v); }
        }
        Light eskiGunes = RenderSettings.sun;
        RenderSettings.sun = isik;
        // Ek sahne aktifken varsayılan gökyüzü ortam ışığı galeriyi aşırı aydınlatır; oyundaki gibi kısık düz ortam
        UnityEngine.Rendering.AmbientMode eskiOrtamModu = RenderSettings.ambientMode;
        Color eskiOrtam = RenderSettings.ambientLight;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.15f, 0.17f);
        int ustId = Shader.PropertyToID("_YeraltiUstSolma");
        int altId = Shader.PropertyToID("_YeraltiAltSolma");
        Vector4 eskiUst = Shader.GetGlobalVector(ustId);
        Vector4 eskiAlt = Shader.GetGlobalVector(altId);
        Shader.SetGlobalVector(ustId, Vector4.zero);
        Shader.SetGlobalVector(altId, Vector4.zero);

        const int genislik = 1920, yukseklik = 1080;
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
            yol = EkranKlasoru + "/OyuncuGalerisi_" + System.DateTime.Now.ToString("HHmmss") + ".png";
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
            RenderSettings.ambientMode = eskiOrtamModu;
            RenderSettings.ambientLight = eskiOrtam;
            Shader.SetGlobalVector(ustId, eskiUst);
            Shader.SetGlobalVector(altId, eskiAlt);
        }
        Debug.Log("[Oyuncu Galerisi] Ekran görüntüsü: " + yol);
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    /// <summary>FBX örneğini bir ebeveyn boşluğa koyar; FBX kök dönüşü korunur, yön ebeveynle verilir.</summary>
    private static GameObject FbxEkle(Transform ebeveyn, string modelAdi, Vector3 yerelKonum, Quaternion yon)
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelKlasoru + modelAdi + ".fbx");
        if (fbx == null) return null;

        GameObject sarici = new GameObject(modelAdi + "_Sarici");
        sarici.transform.SetParent(ebeveyn, false);
        sarici.transform.localPosition = yerelKonum;
        sarici.transform.localRotation = yon;

        GameObject ornek = (GameObject)PrefabUtility.InstantiatePrefab(fbx, sarici.transform);
        ornek.name = modelAdi;
        ornek.transform.localPosition = Vector3.zero;
        // FBX kök eksen dönüşünü koru (-90° X sıfırlanırsa model yan yatar)
        ornek.transform.localRotation = fbx.transform.localRotation;
        return ornek;
    }

    private static void KapiEkle(Transform ebeveyn, string modelAdi, Vector3 konum, bool acik)
    {
        GameObject ornek = FbxEkle(ebeveyn, modelAdi, konum, Quaternion.Euler(0f, 225f, 0f));
        if (ornek == null) return;
        if (acik) KlipOrnekle(ornek, modelAdi, "Acik");
    }

    private static void TuzakEkle(Transform ebeveyn, string modelAdi, Vector3 konum, bool acik)
    {
        GameObject ornek = FbxEkle(ebeveyn, modelAdi, konum, Quaternion.Euler(0f, 225f, 0f));
        if (ornek == null) return;
        ornek.name = modelAdi + (acik ? "_Acik" : "_Kapali");
        KlipOrnekle(ornek, modelAdi, acik ? "Acik" : "Kapali");
    }

    /// <summary>FBX içindeki adlandırılmış klibin ilk karesini düzenleme modunda örnekler (statik poz).</summary>
    private static void KlipOrnekle(GameObject ornek, string modelAdi, string klipAdi)
    {
        foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(ModelKlasoru + modelAdi + ".fbx"))
        {
            AnimationClip klip = o as AnimationClip;
            if (klip != null && klip.name == klipAdi)
            {
                klip.SampleAnimation(ornek, 0f);
                return;
            }
        }
    }

    private static void ZeminEkle(Transform ebeveyn, string ad, Vector3 konum, string[] karoYollari)
    {
        GameObject zemin = new GameObject(ad);
        zemin.transform.SetParent(ebeveyn, false);
        zemin.transform.localPosition = konum;
        zemin.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);

        // 9 x 16 karo; sabit desen (her kurulumda aynı görüntü)
        for (int x = 0; x < 9; x++)
        {
            for (int z = 0; z < 16; z++)
            {
                string yol = karoYollari[(x * 7 + z * 3) % karoYollari.Length];
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
                if (fbx == null) continue;
                GameObject karo = (GameObject)PrefabUtility.InstantiatePrefab(fbx, zemin.transform);
                karo.transform.localRotation = fbx.transform.localRotation;
                karo.transform.localPosition = new Vector3(x - 4f, 0f, z - 6f);
            }
        }

        Renderer[] rendererlar = zemin.GetComponentsInChildren<Renderer>();
        if (rendererlar.Length == 0) return;
        Bounds sinir = rendererlar[0].bounds;
        foreach (Renderer r in rendererlar) sinir.Encapsulate(r.bounds);
        zemin.transform.position += new Vector3(0f, ebeveyn.position.y - sinir.max.y, 0f);
    }
}
