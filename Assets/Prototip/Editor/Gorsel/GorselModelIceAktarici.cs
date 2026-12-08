using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Palet dokularini (Point, mipmap kapali, sikistirmasiz, Clamp, sRGB) ve
/// Blender'dan gelen FBX modellerini (kamera/isik kapali, Generic, olcek 1,
/// Palet_X -> M_Toon_X malzeme eslemesi ve .klipler.json klip bolme sozlesmesi)
/// otomatik ice aktarma kurallarina gore yapilandirir.
/// </summary>
public class GorselModelIceAktarici : AssetPostprocessor
{
    private const string ModellerKlasoru = "Assets/Prototip/Models/";
    private const string OyuncuModelleriKlasoru = "Assets/Prototip/Models/Oyuncu/";
    private const string ElciFbxYolu = "Assets/Prototip/Models/Oyuncu/Elci.fbx";
    private const string ElciOnizlemeFbxYolu = "Assets/Prototip/Models/Oyuncu/Elci_Onizleme.fbx";
    private const string PaletlerKlasoru = "Assets/Prototip/Models/Paletler/";
    private const string MalzemelerKlasoru = "Assets/Prototip/Gorsel/Materials/";
    private const string KlipUzantisi = ".klipler.json";

    private static readonly Regex BlenderSayiSonEki = new Regex(@"\.\d{3}$", RegexOptions.Compiled);

    [Serializable]
    private class KlipDosyasi
    {
        public float fps = 30f;
        public KlipTanimi[] klipler;
    }

    [Serializable]
    private class KlipTanimi
    {
        public string ad;
        public float bas;
        public float bit;
        public bool dongu;
    }

    private void OnPreprocessTexture()
    {
        string yol = NormalizeYol(assetPath);
        if (!yol.StartsWith(PaletlerKlasoru, StringComparison.OrdinalIgnoreCase)) return;
        if (!yol.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return;

        TextureImporter importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Default;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.sRGBTexture = true;
        importer.npotScale = TextureImporterNPOTScale.None;
    }

    private void OnPreprocessModel()
    {
        string yol = NormalizeYol(assetPath);
        if (!FbxModeliMi(yol)) return;

        ModelImporter importer = (ModelImporter)assetImporter;
        importer.importCameras = false;
        importer.importLights = false;
        importer.globalScale = 1f;
        importer.useFileScale = true;

        // Kostum_*.fbx yalnızca mesh + kemik ağırlığı taşır: Generic, animasyon/materyal kapalı, normaller içe aktarılır.
        if (KostumFbxMi(yol))
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.isReadable = true;
            return;
        }

        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

        if (ElciFbxMi(yol))
        {
            // Elci.fbx önce Humanoid denenir, geçersizse ElciModelKurucu tarafından Generic'e düşürülür;
            // bu yüzden mevcut Human/Generic seçimi korunur, yalnızca None/Legacy ise Humanoid başlatılır.
            if (importer.animationType == ModelImporterAnimationType.None
                || importer.animationType == ModelImporterAnimationType.Legacy)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.autoGenerateAvatarMappingIfUnspecified = true;
            }
        }
        else
        {
            importer.animationType = ModelImporterAnimationType.Generic;
        }

        // Yaninda .klipler.json dosyasi varsa animasyonu ac, yoksa kapat.
        KlipDosyasi veri = KlipVerisiniOku(yol);
        importer.importAnimation = veri != null && veri.klipler != null && veri.klipler.Length > 0;
    }

    private void OnPreprocessAnimation()
    {
        string yol = NormalizeYol(assetPath);
        if (!FbxModeliMi(yol)) return;

        KlipDosyasi veri = KlipVerisiniOku(yol);
        if (veri == null || veri.klipler == null || veri.klipler.Length == 0) return;

        ModelImporter importer = (ModelImporter)assetImporter;
        ModelImporterClipAnimation[] varsayilanlar = importer.defaultClipAnimations;
        string varsayilanTake = (varsayilanlar != null && varsayilanlar.Length > 0 && !string.IsNullOrEmpty(varsayilanlar[0].takeName))
            ? varsayilanlar[0].takeName
            : "Take 001";

        bool elciMi = ElciFbxMi(yol);
        ModelImporterClipAnimation[] bolunmus = new ModelImporterClipAnimation[veri.klipler.Length];
        for (int i = 0; i < veri.klipler.Length; i++)
        {
            KlipTanimi k = veri.klipler[i];
            ModelImporterClipAnimation klip = new ModelImporterClipAnimation
            {
                name = string.IsNullOrEmpty(k.ad) ? "Klip_" + i : k.ad,
                takeName = varsayilanTake,
                firstFrame = k.bas,
                lastFrame = k.bit,
                loopTime = k.dongu,
                loopPose = k.dongu,
                wrapMode = k.dongu ? WrapMode.Loop : WrapMode.Once
            };

            // Elçi kliplerinde kök hareketi kapalı: dönüş, Y ve XZ poza pişirilir (Bake Into Pose).
            if (elciMi)
            {
                klip.lockRootRotation = true;
                klip.lockRootHeightY = true;
                klip.lockRootPositionXZ = true;
                klip.keepOriginalOrientation = true;
                klip.keepOriginalPositionY = true;
                klip.keepOriginalPositionXZ = true;
            }

            bolunmus[i] = klip;
        }

        importer.clipAnimations = bolunmus;
    }

    private Material OnAssignMaterialModel(Material material, Renderer renderer)
    {
        string yol = NormalizeYol(assetPath);
        if (!FbxModeliMi(yol) || material == null) return null;

        string ad = material.name != null ? material.name.Trim() : string.Empty;
        if (string.IsNullOrEmpty(ad)) return null;

        Material eslesen = MalzemeAdiylaBul(ad, yol);
        if (eslesen != null) return eslesen;

        // Blender kopya son eklerini (.001 vb.) temizleyip tekrar dene.
        string temizAd = BlenderSayiSonEki.Replace(ad, string.Empty);
        if (!string.Equals(temizAd, ad, StringComparison.Ordinal))
        {
            return MalzemeAdiylaBul(temizAd, yol);
        }

        return null;
    }

    /// <summary>
    /// Bir .klipler.json dosyasi sonradan eklendiginde veya guncellendiginde
    /// yanindaki ayni adli FBX dosyasini otomatik yeniden ice aktarir.
    /// </summary>
    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (importedAssets == null) return;

        for (int i = 0; i < importedAssets.Length; i++)
        {
            string yol = NormalizeYol(importedAssets[i]);
            if (!yol.StartsWith(ModellerKlasoru, StringComparison.OrdinalIgnoreCase)) continue;
            if (!yol.EndsWith(KlipUzantisi, StringComparison.OrdinalIgnoreCase)) continue;

            string fbxYolu = yol.Substring(0, yol.Length - KlipUzantisi.Length) + ".fbx";
            string tamFbxYolu = TamYol(fbxYolu);
            if (File.Exists(tamFbxYolu))
            {
                AssetDatabase.ImportAsset(fbxYolu, ImportAssetOptions.ForceUpdate);
            }
        }
    }

    private static Material MalzemeAdiylaBul(string fbxMalzemeAdi, string fbxAssetYolu)
    {
        const string onEk = "Palet_";
        if (!fbxMalzemeAdi.StartsWith(onEk, StringComparison.OrdinalIgnoreCase)) return null;

        string kalan = fbxMalzemeAdi.Substring(onEk.Length);
        if (string.IsNullOrEmpty(kalan)) return null;

        // Elci.fbx 8x8 Palet_Oyuncu.png kullanan M_Toon_Oyuncu materyalini alır;
        // zar/sandık/işaret/kırıntı 4x4 Palet_Siginak UV'si kullandığından M_Toon_OyuncuObjeleri ile eşleşir.
        if (string.Equals(kalan, "Oyuncu", StringComparison.OrdinalIgnoreCase)
            && !ElciVeyaOnizlemeMi(fbxAssetYolu)
            && fbxAssetYolu.StartsWith(OyuncuModelleriKlasoru, StringComparison.OrdinalIgnoreCase))
        {
            Material objeMat = AssetDatabase.LoadAssetAtPath<Material>(MalzemelerKlasoru + "M_Toon_OyuncuObjeleri.mat");
            if (objeMat != null) return objeMat;
        }

        string hedefYol = MalzemelerKlasoru + "M_Toon_" + kalan + ".mat";
        return AssetDatabase.LoadAssetAtPath<Material>(hedefYol);
    }

    private static bool ElciFbxMi(string normalizeYol)
    {
        return string.Equals(normalizeYol, ElciFbxYolu, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ElciVeyaOnizlemeMi(string normalizeYol)
    {
        return string.Equals(normalizeYol, ElciFbxYolu, StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizeYol, ElciOnizlemeFbxYolu, StringComparison.OrdinalIgnoreCase);
    }

    private static bool KostumFbxMi(string normalizeYol)
    {
        if (!normalizeYol.StartsWith(OyuncuModelleriKlasoru, StringComparison.OrdinalIgnoreCase)) return false;
        string dosyaAdi = Path.GetFileName(normalizeYol);
        return !string.IsNullOrEmpty(dosyaAdi)
            && dosyaAdi.StartsWith("Kostum_", StringComparison.OrdinalIgnoreCase)
            && dosyaAdi.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
    }

    private static KlipDosyasi KlipVerisiniOku(string fbxAssetYolu)
    {
        string jsonAssetYolu = Path.ChangeExtension(fbxAssetYolu, null) + KlipUzantisi;
        string tamJsonYolu = TamYol(jsonAssetYolu);
        if (!File.Exists(tamJsonYolu)) return null;

        try
        {
            string icerik = File.ReadAllText(tamJsonYolu);
            if (string.IsNullOrWhiteSpace(icerik)) return null;
            return JsonUtility.FromJson<KlipDosyasi>(icerik);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[GorselModelIceAktarici] Klip JSON okunamadi: " + jsonAssetYolu + " — " + ex.Message);
            return null;
        }
    }

    private static bool FbxModeliMi(string normalizeYol)
    {
        return normalizeYol.StartsWith(ModellerKlasoru, StringComparison.OrdinalIgnoreCase)
            && normalizeYol.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeYol(string yol)
    {
        return string.IsNullOrEmpty(yol) ? string.Empty : yol.Replace('\\', '/');
    }

    private static string TamYol(string assetYolu)
    {
        string projeKoku = Path.GetDirectoryName(Application.dataPath);
        return Path.Combine(projeKoku, assetYolu);
    }
}
