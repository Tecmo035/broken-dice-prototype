using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Boss prefablarını (İskelet Gardiyan ölçek referansıyla), Sahte Peygamber'in faz 1 / faz 2
/// görünümlerini ve üç boss mermisini yan yana dizen ek galeri sahnesi
/// (Assets/Prototip/Scenes/BossGalerisi.unity). Kamera oyunla aynı: ortografik, pitch 50°, yaw 45°.
/// Ekran görüntüsü, açık sahnenin ışık / hacimlerinden yalıtılarak Temp/Ekran'a yazılır.
/// </summary>
public static class BossGalerisiKurucu
{
    private const string SahneYolu = "Assets/Prototip/Scenes/BossGalerisi.unity";
    private const string EkranKlasoru = "Temp/Ekran";
    private static readonly Vector3 Merkez = new Vector3(1100f, 0f, 1000f);

    // (prefab yolu, faz) — faz 2 örneğinde Faz1_ parçaları kapanır, Faz2_ açılır
    private static readonly (string yol, int faz)[] Diziler =
    {
        ("Assets/Prototip/Prefabs/Dusman_IskeletGardiyan.prefab", 1),
        ("Assets/Prototip/Prefabs/Boss_ZarUstasi.prefab", 1),
        ("Assets/Prototip/Prefabs/Boss_SahtePeygamber.prefab", 1),
        ("Assets/Prototip/Prefabs/Boss_SahtePeygamber.prefab", 2),
        ("Assets/Prototip/Prefabs/Boss_CurukCadi.prefab", 1)
    };

    private static readonly string[] MermiPrefablari =
    {
        "Assets/Prototip/Prefabs/Mermi_Boss_ZarUstasi.prefab",
        "Assets/Prototip/Prefabs/Mermi_Boss_SahtePeygamber.prefab",
        "Assets/Prototip/Prefabs/Mermi_Boss_CurukCadi.prefab"
    };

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

    [MenuItem("Zar Prototip/Görsel/Boss Galerisi Sahnesini Kur", false, 116)]
    public static void GaleriyiKur()
    {
        GaleriyiKapat();

        Scene galeri = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject kok = new GameObject("BossGalerisi");
        SceneManager.MoveGameObjectToScene(kok, galeri);
        kok.transform.position = Merkez;

        // Mahzen bossları sol, Çürük Cadı sağ (Orman) zeminde
        ZeminEkle(kok.transform, "Zemin_Mahzen", new Vector3(-2f, 0f, -1f), MahzenZeminKarolari, 10, 18);
        ZeminEkle(kok.transform, "Zemin_Orman", new Vector3(8f, 0f, -1f), OrmanZeminKarolari, 10, 18);

        Vector3 ekranSag = new Vector3(1f, 0f, -1f).normalized;
        // Son sıra (Cadı) Orman zeminine düşsün diye biraz daha açık
        float[] siralar = { -2f, -1f, 0f, 1f, 2.45f };
        for (int i = 0; i < Diziler.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Diziler[i].yol);
            if (prefab == null) continue;
            GameObject ornek = (GameObject)PrefabUtility.InstantiatePrefab(prefab, kok.transform);
            ornek.transform.localPosition = ekranSag * (siralar[i] * 2.9f);
            ornek.transform.localRotation = Quaternion.identity;
            FazGorunumu(ornek.transform, Diziler[i].faz);
        }

        for (int i = 0; i < MermiPrefablari.Length; i++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MermiPrefablari[i]);
            if (prefab == null) continue;
            GameObject ornek = (GameObject)PrefabUtility.InstantiatePrefab(prefab, kok.transform);
            ornek.transform.localPosition = ekranSag * ((i - 1f) * 1.6f) + new Vector3(-3.2f, 1.2f, -3.2f);
            ornek.transform.localRotation = Quaternion.identity;
        }

        GameObject kameraGo = new GameObject("GaleriKamera");
        kameraGo.transform.SetParent(kok.transform, false);
        Quaternion donus = Quaternion.Euler(50f, 45f, 0f);
        kameraGo.transform.rotation = donus;
        kameraGo.transform.position = Merkez + new Vector3(-0.6f, 1.2f, -0.6f) - donus * Vector3.forward * 30f;
        Camera kamera = kameraGo.AddComponent<Camera>();
        kamera.orthographic = true;
        kamera.orthographicSize = 5.0f;
        kamera.clearFlags = CameraClearFlags.SolidColor;
        kamera.backgroundColor = Color.black;
        kamera.nearClipPlane = 0.1f;
        kamera.farClipPlane = 80f;
        kamera.enabled = false;

        GameObject isikGo = new GameObject("GaleriIsik");
        isikGo.transform.SetParent(kok.transform, false);
        isikGo.transform.rotation = Quaternion.Euler(55f, 20f, 0f);
        Light isik = isikGo.AddComponent<Light>();
        isik.type = LightType.Directional;
        isik.intensity = 0.55f;
        isik.color = new Color(0.92f, 0.94f, 1f);

        EditorSceneManager.SaveScene(galeri, SahneYolu);
        Debug.Log("[Boss Galerisi] Galeri ek sahne olarak kuruldu: " + SahneYolu);
    }

    [MenuItem("Zar Prototip/Görsel/Boss Galerisi Sahnesini Kapat", false, 117)]
    public static void GaleriyiKapat()
    {
        Scene galeri = SceneManager.GetSceneByPath(SahneYolu);
        if (galeri.IsValid() && galeri.isLoaded && SceneManager.sceneCount > 1)
        {
            EditorSceneManager.CloseScene(galeri, true);
        }
    }

    /// <summary>Galeri örneğinde istenen fazın parçalarını açar, diğerini kapatır (prefab değişmez).</summary>
    private static void FazGorunumu(Transform ornek, int faz)
    {
        Transform[] hepsi = ornek.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < hepsi.Length; i++)
        {
            string ad = hepsi[i].name;
            if (ad.StartsWith("Faz1_", System.StringComparison.Ordinal)) hepsi[i].gameObject.SetActive(faz == 1);
            else if (ad.StartsWith("Faz2_", System.StringComparison.Ordinal)) hepsi[i].gameObject.SetActive(faz == 2);
        }
    }

    private static void ZeminEkle(Transform ebeveyn, string ad, Vector3 konum, string[] karoYollari, int en, int boy)
    {
        GameObject zemin = new GameObject(ad);
        zemin.transform.SetParent(ebeveyn, false);
        zemin.transform.localPosition = konum;

        for (int x = 0; x < en; x++)
        {
            for (int z = 0; z < boy; z++)
            {
                string yol = karoYollari[(x * 7 + z * 3) % karoYollari.Length];
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
                if (fbx == null) continue;
                GameObject karo = (GameObject)PrefabUtility.InstantiatePrefab(fbx, zemin.transform);
                // FBX kök dönüşü korunur
                karo.transform.localRotation = fbx.transform.localRotation;
                karo.transform.localPosition = new Vector3(x - (en - 1) * 0.5f, 0f, z - (boy - 1) * 0.5f);
            }
        }

        Renderer[] rendererlar = zemin.GetComponentsInChildren<Renderer>();
        if (rendererlar.Length == 0) return;
        Bounds sinir = rendererlar[0].bounds;
        foreach (Renderer r in rendererlar) sinir.Encapsulate(r.bounds);
        zemin.transform.position += new Vector3(0f, ebeveyn.position.y - sinir.max.y, 0f);
    }

    [MenuItem("Zar Prototip/Görsel/Boss Galerisi Ekran Görüntüsü Al", false, 118)]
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

        // Galeri dışındaki ışık ve hacimler geçici kapatılır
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
            yol = EkranKlasoru + "/BossGalerisi_" + System.DateTime.Now.ToString("HHmmss") + ".png";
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
        Debug.Log("[Boss Galerisi] Ekran görüntüsü: " + yol);
    }
}
