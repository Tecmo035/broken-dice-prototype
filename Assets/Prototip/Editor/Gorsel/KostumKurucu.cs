using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Kostüm sisteminin tüm varlık ve sahne kurulumunu tek adımda yapan editör kurucusu:
/// - Kostum_*.fbx ModelImporter ayarları (Generic, animasyon kapalı, materyal kapalı,
///   normaller içe aktar, Read/Write açık).
/// - Palet_Oyuncu_*.png dokularıyla BrokenDice/Toon kostüm materyalleri (M_Toon_Oyuncu ile aynı toon ayarları).
/// - TagManager'da "KostumOnizleme" katmanının garanti edilmesi ve ana kameradan dışlanması.
/// - Sahnedeki Oyuncu'ya KostumUygulayici eklenmesi ve tüm varlıkların bağlanması.
/// - Sahnedeki HUD/Yöneticiler nesnesine KostumPaneli eklenmesi ve Fısıltı Ruhu NPC'sine bağlanması.
/// </summary>
public static class KostumKurucu
{
    public const string MenuYolu = "Zar Prototip/Görsel/Kostümleri Kur";

    private const string OyuncuModelKlasoru = "Assets/Prototip/Models/Oyuncu";
    private const string PaletKlasoru = "Assets/Prototip/Models/Paletler";
    private const string MalzemeKlasoru = "Assets/Prototip/Gorsel/Materials";
    private const string ToonShaderAdi = "BrokenDice/Toon";

    [MenuItem(MenuYolu, false, 120)]
    public static void KostumleriKurMenu()
    {
        KostumleriKur(true);
    }

    /// <summary>
    /// Kostüm FBX içe aktarma ayarlarını, kostüm materyallerini ve açık sahnedeki
    /// KostumUygulayici + KostumPaneli + Fısıltı Ruhu bağlantılarını kurar.
    /// PrototipSahneKurucu ("3 - Tam Prototipi Kur") tarafından da çağrılır.
    /// </summary>
    public static void KostumleriKur(bool logla = true)
    {
        KlasorGarantile(MalzemeKlasoru);

        int onizlemeKatmani = OnizlemeKatmaniGarantile();
        PaletDokulariniGarantile();
        KostumFbxAyarlariniUygula();

        Material bazOyuncuMat = GorselKurucu.OyuncuMalzemesiGarantile();
        KostumUygulayici.KostumVarlikKaydi[] kayitlar = KostumMateryalleriniVeKayitlariHazirla(bazOyuncuMat);

        bool oyuncuBaglandi = SahnedekiOyuncuyuBagla(kayitlar, out KostumUygulayici uygulayici);
        bool panelBaglandi = SahnedekiPanelVeFisiltiyiBagla(uygulayici, onizlemeKatmani, out bool fisiltiBaglandi);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Scene sahne = SceneManager.GetActiveScene();
        if (sahne.IsValid() && (oyuncuBaglandi || panelBaglandi || fisiltiBaglandi))
        {
            EditorSceneManager.MarkSceneDirty(sahne);
        }

        if (logla)
        {
            Debug.Log("[Kostüm Kurucu] Kurulum tamamlandı — Kostüm: " + kayitlar.Length
                + ", Katman: " + onizlemeKatmani + " (" + KostumPaneli.OnizlemeKatmanAdi + ")"
                + ", Oyuncu: " + (oyuncuBaglandi ? "bağlandı" : "sahnede yok")
                + ", Panel: " + (panelBaglandi ? "eklendi" : "sahnede yok")
                + ", Fısıltı Ruhu: " + (fisiltiBaglandi ? "bağlandı" : "sahnede yok") + ".");
        }
    }

    // =====================================================================
    // 1) Katman, Palet Dokuları ve FBX Importer Ayarları
    // =====================================================================

    private static int OnizlemeKatmaniGarantile()
    {
        int mevcut = LayerMask.NameToLayer(KostumPaneli.OnizlemeKatmanAdi);
        if (mevcut >= 8 && mevcut <= 31) return mevcut;

        UnityEngine.Object[] varliklar = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (varliklar == null || varliklar.Length == 0) return 31;

        SerializedObject tagManager = new SerializedObject(varliklar[0]);
        SerializedProperty layersProp = tagManager.FindProperty("layers");
        if (layersProp == null || !layersProp.isArray) return 31;

        // Önce 31. yuvayı dene; doluysa 8..30 arası ilk boş yuvayı seç.
        int hedefYuva = -1;
        if (layersProp.arraySize > 31 && string.IsNullOrEmpty(layersProp.GetArrayElementAtIndex(31).stringValue))
        {
            hedefYuva = 31;
        }
        else
        {
            for (int i = 8; i < layersProp.arraySize; i++)
            {
                string ad = layersProp.GetArrayElementAtIndex(i).stringValue;
                if (string.Equals(ad, KostumPaneli.OnizlemeKatmanAdi, StringComparison.Ordinal))
                {
                    return i;
                }
                if (hedefYuva < 0 && string.IsNullOrEmpty(ad))
                {
                    hedefYuva = i;
                }
            }
        }

        if (hedefYuva < 0) return 31;

        layersProp.GetArrayElementAtIndex(hedefYuva).stringValue = KostumPaneli.OnizlemeKatmanAdi;
        tagManager.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(varliklar[0]);
        return hedefYuva;
    }

    private static void PaletDokulariniGarantile()
    {
        for (int i = 0; i < KostumKatalogu.Hepsi.Length; i++)
        {
            string yol = PaletKlasoru + "/" + KostumKatalogu.Hepsi[i].PaletDosyaAdi;
            if (!(AssetImporter.GetAtPath(yol) is TextureImporter ti)) continue;

            bool degisti =
                ti.textureType != TextureImporterType.Default ||
                ti.filterMode != FilterMode.Point ||
                ti.mipmapEnabled ||
                ti.textureCompression != TextureImporterCompression.Uncompressed ||
                ti.wrapMode != TextureWrapMode.Clamp ||
                !ti.sRGBTexture ||
                ti.npotScale != TextureImporterNPOTScale.None;

            if (!degisti) continue;

            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.sRGBTexture = true;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.SaveAndReimport();
        }
    }

    private static void KostumFbxAyarlariniUygula()
    {
        for (int i = 0; i < KostumKatalogu.Hepsi.Length; i++)
        {
            string fbxYolu = OyuncuModelKlasoru + "/" + KostumKatalogu.Hepsi[i].FbxAdi + ".fbx";
            ModelImporter importer = AssetImporter.GetAtPath(fbxYolu) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning("[Kostüm Kurucu] Kostüm FBX bulunamadı: " + fbxYolu);
                continue;
            }

            bool degisti =
                importer.animationType != ModelImporterAnimationType.Generic ||
                importer.importAnimation ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None ||
                importer.importNormals != ModelImporterNormals.Import ||
                !importer.isReadable ||
                importer.importCameras ||
                importer.importLights;

            if (!degisti) continue;

            importer.importCameras = false;
            importer.importLights = false;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    // =====================================================================
    // 2) Kostüm Materyalleri (M_Toon_Oyuncu ile aynı BrokenDice/Toon ayarları)
    // =====================================================================

    private static KostumUygulayici.KostumVarlikKaydi[] KostumMateryalleriniVeKayitlariHazirla(Material bazOyuncuMat)
    {
        Shader toonShader = Shader.Find(ToonShaderAdi);
        if (toonShader == null)
        {
            Debug.LogError("[Kostüm Kurucu] Shader bulunamadı: " + ToonShaderAdi);
        }

        Texture2D emisyonOyuncu = AssetDatabase.LoadAssetAtPath<Texture2D>(PaletKlasoru + "/Palet_Oyuncu_Emisyon.png");
        int adet = KostumKatalogu.Sayi;
        KostumUygulayici.KostumVarlikKaydi[] kayitlar = new KostumUygulayici.KostumVarlikKaydi[adet];

        for (int i = 0; i < adet; i++)
        {
            KostumTanimi tanim = KostumKatalogu.Hepsi[i];
            string fbxYolu = OyuncuModelKlasoru + "/" + tanim.FbxAdi + ".fbx";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxYolu);

            Material mat;
            if (string.Equals(tanim.Id, KostumKatalogu.VarsayilanKostumId, StringComparison.Ordinal) && bazOyuncuMat != null)
            {
                mat = bazOyuncuMat;
            }
            else
            {
                Texture2D palet = AssetDatabase.LoadAssetAtPath<Texture2D>(PaletKlasoru + "/" + tanim.PaletDosyaAdi);
                if (palet == null)
                {
                    Debug.LogWarning("[Kostüm Kurucu] Palet dokusu bulunamadı: " + PaletKlasoru + "/" + tanim.PaletDosyaAdi);
                }
                mat = KostumMateryaliKur(tanim.MateryalAdi, toonShader, bazOyuncuMat, palet, emisyonOyuncu);
            }

            kayitlar[i] = new KostumUygulayici.KostumVarlikKaydi
            {
                id = tanim.Id,
                fbxPrefab = fbx,
                materyal = mat
            };
        }

        return kayitlar;
    }

    private static Material KostumMateryaliKur(
        string materyalAdi,
        Shader toonShader,
        Material bazOyuncuMat,
        Texture2D palet,
        Texture2D emisyon)
    {
        string yol = MalzemeKlasoru + "/" + materyalAdi + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mat == null)
        {
            mat = new Material(toonShader) { name = materyalAdi };
            AssetDatabase.CreateAsset(mat, yol);
        }
        else if (toonShader != null && mat.shader != toonShader)
        {
            mat.shader = toonShader;
        }

        if (bazOyuncuMat != null)
        {
            mat.CopyPropertiesFromMaterial(bazOyuncuMat);
        }
        else
        {
            // M_Toon_Oyuncu ile birebir aynı BrokenDice/Toon özellikleri
            mat.SetColor("_BaseColor", Color.white);
            mat.SetColor("_EmissionColor", Color.white);
            mat.SetFloat("_EmissionStrength", 1.0f);
            mat.SetFloat("_RampSteps", 3f);
            mat.SetFloat("_RampSmoothness", 0.04f);
            mat.SetFloat("_ShadowThreshold", 0f);
            mat.SetColor("_ShadowColor", HexRenk("#382C22"));
            mat.SetFloat("_MaxDiffuseBrightness", 1.12f);
            mat.SetFloat("_Parlaklik", 1.18f);
            mat.SetColor("_RimColor", HexRenk("#F2B84B"));
            mat.SetFloat("_RimStrength", 0.35f);
            mat.SetFloat("_RimPower", 2.8f);
            mat.SetFloat("_RimThreshold", 0.42f);
            mat.SetFloat("_OutlineWidth", 1.6f);
            mat.SetColor("_OutlineColor", HexRenk("#17130F"));
        }

        mat.SetTexture("_BaseMap", palet);
        if (emisyon != null) mat.SetTexture("_EmissionMap", emisyon);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // =====================================================================
    // 3) Sahne Bağlantıları (Oyuncu, HUD/KostumPaneli, Kamera, Fısıltı Ruhu)
    // =====================================================================

    private static bool SahnedekiOyuncuyuBagla(
        KostumUygulayici.KostumVarlikKaydi[] kayitlar,
        out KostumUygulayici uygulayici)
    {
        uygulayici = null;
        PlayerController oyuncu = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (oyuncu == null) return false;

        GameObject kok = oyuncu.gameObject;
        uygulayici = kok.GetComponent<KostumUygulayici>();
        if (uygulayici == null) uygulayici = kok.AddComponent<KostumUygulayici>();

        SerializedObject so = new SerializedObject(uygulayici);
        AlanBagla(so, "modelKok", kok.transform.Find("Model"));
        AlanBagla(so, "playerHealth", kok.GetComponent<PlayerHealth>());
        AlanBagla(so, "playerController", oyuncu);
        AlanBagla(so, "vurulmaParlamasi", kok.GetComponent<VurulmaParlamasi>());
        AlanBagla(so, "animasyonKoprusu", kok.GetComponent<ElciAnimasyonKoprusu>());

        SerializedProperty diziProp = so.FindProperty("kostumVarliklari");
        if (diziProp != null)
        {
            diziProp.arraySize = kayitlar.Length;
            for (int i = 0; i < kayitlar.Length; i++)
            {
                SerializedProperty eleman = diziProp.GetArrayElementAtIndex(i);
                SerializedProperty idProp = eleman.FindPropertyRelative("id");
                SerializedProperty fbxProp = eleman.FindPropertyRelative("fbxPrefab");
                SerializedProperty matProp = eleman.FindPropertyRelative("materyal");
                if (idProp != null) idProp.stringValue = kayitlar[i].id;
                if (fbxProp != null) fbxProp.objectReferenceValue = kayitlar[i].fbxPrefab;
                if (matProp != null) matProp.objectReferenceValue = kayitlar[i].materyal;
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(uygulayici);
        return true;
    }

    private static bool SahnedekiPanelVeFisiltiyiBagla(
        KostumUygulayici uygulayici,
        int onizlemeKatmani,
        out bool fisiltiBaglandi)
    {
        fisiltiBaglandi = false;

        // KostumPaneli'ni HUD yöneticisinin (Yoneticiler) üzerine ekle; zaten varsa yeniden kullan.
        KostumPaneli panel = UnityEngine.Object.FindFirstObjectByType<KostumPaneli>(FindObjectsInactive.Include);
        if (panel == null)
        {
            PrototipHud hud = UnityEngine.Object.FindFirstObjectByType<PrototipHud>(FindObjectsInactive.Include);
            GameObject hedefGo = hud != null ? hud.gameObject : GameObject.Find("Yoneticiler");
            if (hedefGo == null)
            {
                return false;
            }
            panel = hedefGo.AddComponent<KostumPaneli>();
        }

        GameObject elciFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ElciModelKurucu.ElciFbxYolu);
        RuntimeAnimatorController elciController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ElciModelKurucu.ElciControllerYolu);

        SerializedObject panelSo = new SerializedObject(panel);
        AlanBagla(panelSo, "kostumUygulayici", uygulayici);
        AlanBagla(panelSo, "elciFbxPrefab", elciFbx);
        AlanBagla(panelSo, "elciController", elciController);

        SerializedProperty katmanProp = panelSo.FindProperty("onizlemeKatmani");
        if (katmanProp != null) katmanProp.intValue = onizlemeKatmani;

        panelSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(panel);

        // Ana kameranın culling mask'inden önizleme katmanını çıkar.
        Camera anaKamera = Camera.main;
        if (anaKamera == null)
        {
            IsometricCamera iso = UnityEngine.Object.FindFirstObjectByType<IsometricCamera>();
            if (iso != null) anaKamera = iso.GetComponent<Camera>();
        }
        if (anaKamera != null)
        {
            int maske = anaKamera.cullingMask & ~(1 << onizlemeKatmani);
            if (anaKamera.cullingMask != maske)
            {
                anaKamera.cullingMask = maske;
                EditorUtility.SetDirty(anaKamera);
            }
        }

        // Fısıltı Ruhu NPC'sini bulup KostumPaneli'ne bağla.
        SiginakNpc[] npcler = UnityEngine.Object.FindObjectsByType<SiginakNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < npcler.Length; i++)
        {
            SiginakNpc npc = npcler[i];
            if (npc == null || npc.Data == null || npc.Data.Role != NpcRole.FisiltiRuhu) continue;

            SerializedObject npcSo = new SerializedObject(npc);
            AlanBagla(npcSo, "kostumPaneli", panel);
            npcSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(npc);
            fisiltiBaglandi = true;
        }

        return true;
    }

    private static void AlanBagla(SerializedObject so, string alan, UnityEngine.Object deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.objectReferenceValue = deger;
        else Debug.LogWarning("[Kostüm Kurucu] Alan bulunamadı: " + so.targetObject.GetType().Name + "." + alan);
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

    private static Color HexRenk(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color renk) ? renk : Color.white;
    }
}
