using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Oyuncu objeleri (zarlar, Kader Sandıkları, kapılar, kader işaretleri, tuzaklar,
/// Kırıntı) için FBX içe aktarma malzemesini, Animator Controller varlıklarını,
/// KirintiParca prefabını ve sahne/prefab görsel bağlamalarını kuran editör aracı.
/// </summary>
[InitializeOnLoad]
public static class OyuncuModelKurucu
{
    private const string MenuYolu = "Zar Prototip/Görsel/Oyuncu Objelerini Kur";
    private const string ModellerKlasoru = "Assets/Prototip/Models/Oyuncu";
    private const string PrefabKlasoru = "Assets/Prototip/Prefabs";
    private const string GorselMalzemeKlasoru = "Assets/Prototip/Gorsel/Materials";
    private const string KirintiPrefabYolu = PrefabKlasoru + "/KirintiParca.prefab";
    private const string AltinParcacikMatYolu = GorselMalzemeKlasoru + "/M_Parcacik_AltinKirinti.mat";
    private const string ZarDisHatMatYolu = "Assets/Prototip/Materials/M_ZarDisHat.mat";
    private const string ZarDisHatNesneAdi = "DisHat";
    private const string ZarTipEtiketiAdi = "TipEtiketi";
    public const float ZarDunyaOlcegi = 1.6f;
    public const float ZarDisHatOlcegi = 1.07f;
    private static readonly Color ZarAltinRenk = new Color(242f / 255f, 184f / 255f, 75f / 255f, 1f); // #F2B84B

    private const string ParamAc = "Ac";
    private const string ParamAcik = "Acik";

    private static readonly string[] ZarAdlari =
    {
        "Zar_d4", "Zar_d6", "Zar_d8", "Zar_d10", "Zar_d12", "Zar_d20"
    };

    private static readonly string[] CatlakZarAdlari =
    {
        "Zar_d4_Catlak", "Zar_d6_Catlak", "Zar_d8_Catlak",
        "Zar_d10_Catlak", "Zar_d12_Catlak", "Zar_d20_Catlak"
    };

    private static readonly string[] SandikAdlari =
    {
        "Sandik_Lutuf", "Sandik_Kirinti", "Sandik_Zar"
    };

    private static readonly string[] IsaretAdlari =
    {
        "Isaret_Lutuf", "Isaret_Kirinti", "Isaret_Zar", "Isaret_Siginak"
    };

    private static readonly string[] KapiAdlari =
    {
        "Kapi_Mahzen", "Kapi_Orman"
    };

    private static readonly string[] TuzakAdlari =
    {
        "Tuzak_Diken_Mahzen", "Tuzak_Spor_Orman"
    };

    static OyuncuModelKurucu()
    {
        // FBX'ler içe aktarıldığında M_Toon_Oyuncu ve Animator Controller'lar eksikse bir kez kur.
        EditorApplication.delayCall += EksikVarliklariTamamla;
    }

    private static void EksikVarliklariTamamla()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!AssetDatabase.IsValidFolder(ModellerKlasoru)) return;

        bool malzemeEksik = AssetDatabase.LoadAssetAtPath<Material>(GorselMalzemeKlasoru + "/M_Toon_Oyuncu.mat") == null;
        if (malzemeEksik)
        {
            GorselKurucu.OyuncuMalzemesiGarantile();
            OyuncuFbxMalzemeleriniYenile();
        }

        bool degisti = false;
        for (int i = 0; i < SandikAdlari.Length; i++)
        {
            if (EksikControllerKur(SandikAdlari[i], ControllerTipi.Sandik)) degisti = true;
        }
        for (int i = 0; i < KapiAdlari.Length; i++)
        {
            if (EksikControllerKur(KapiAdlari[i], ControllerTipi.Kapi)) degisti = true;
        }
        for (int i = 0; i < TuzakAdlari.Length; i++)
        {
            if (EksikControllerKur(TuzakAdlari[i], ControllerTipi.Tuzak)) degisti = true;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(KirintiPrefabYolu) == null
            && AssetDatabase.LoadAssetAtPath<GameObject>(FbxYolu("Kirinti_Parca")) != null)
        {
            KirintiPrefabiKur();
            degisti = true;
        }

        if (degisti || malzemeEksik)
        {
            AssetDatabase.SaveAssets();
        }
    }

    private enum ControllerTipi
    {
        Sandik,
        Kapi,
        Tuzak
    }

    // =====================================================================
    // Editör Menüsü
    // =====================================================================

    [MenuItem(MenuYolu, false, 115)]
    public static void OyuncuObjeleriniKurMenu()
    {
        GorselKurucu.OyuncuMalzemesiGarantile();
        OyuncuFbxMalzemeleriniYenile();

        int controllerSayisi = TumAnimatorControllerlariKur();
        GameObject kirintiPrefab = KirintiPrefabiKur();

        // Mevcut Zar ve Sandik prefabları varsa sahneyi bozmadan güncelle.
        PrototipSahneKurucu.OyuncuPrefablariniGuncelle(kirintiPrefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Oyuncu Model Kurucu] M_Toon_Oyuncu, " + controllerSayisi +
                  " Animator Controller ve Oyuncu prefabları güncellendi.");
    }

    /// <summary>M_Toon_Oyuncu sonradan oluşturulduysa Oyuncu FBX'lerini yeniden içe aktarır.</summary>
    public static void OyuncuFbxMalzemeleriniYenile()
    {
        if (!AssetDatabase.IsValidFolder(ModellerKlasoru)) return;

        string[] guidler = AssetDatabase.FindAssets("t:Model", new[] { ModellerKlasoru });
        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]);
            if (string.IsNullOrEmpty(yol) || !yol.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
            AssetDatabase.ImportAsset(yol, ImportAssetOptions.ForceUpdate);
        }
    }

    /// <summary>Sandık, kapı ve tuzak FBX'leri için bütün Animator Controller varlıklarını kurar/günceller.</summary>
    public static int TumAnimatorControllerlariKur()
    {
        int kurulan = 0;
        for (int i = 0; i < SandikAdlari.Length; i++)
        {
            if (ControllerKurVeyaGuncelle(FbxYolu(SandikAdlari[i]), ControllerTipi.Sandik) != null) kurulan++;
        }
        for (int i = 0; i < KapiAdlari.Length; i++)
        {
            if (ControllerKurVeyaGuncelle(FbxYolu(KapiAdlari[i]), ControllerTipi.Kapi) != null) kurulan++;
        }
        for (int i = 0; i < TuzakAdlari.Length; i++)
        {
            if (ControllerKurVeyaGuncelle(FbxYolu(TuzakAdlari[i]), ControllerTipi.Tuzak) != null) kurulan++;
        }
        return kurulan;
    }

    // =====================================================================
    // Sahne ve Prefab Kurucu Kancaları
    // =====================================================================

    /// <summary>
    /// Zar.prefab'ın "Model" çocuğu altına 6 sağlam + 6 çatlak zar FBX'ini kurar.
    /// FBX'ler yoksa false döner (kurucu yedek küpe düşer).
    /// </summary>
    public static bool ZarModelleriniKur(
        Transform modelKok,
        out GameObject[] saglamModeller,
        out GameObject[] catlakModeller)
    {
        saglamModeller = new GameObject[ZarAdlari.Length];
        catlakModeller = new GameObject[CatlakZarAdlari.Length];

        if (modelKok == null) return false;
        GorselKurucu.OyuncuMalzemesiGarantile();

        bool enAzBirVar = false;
        for (int i = 0; i < ZarAdlari.Length; i++)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxYolu(ZarAdlari[i]));
            if (fbx != null)
            {
                enAzBirVar = true;
                break;
            }
        }
        if (!enAzBirVar) return false;

        CocuklariTemizle(modelKok);

        for (int i = 0; i < ZarAdlari.Length; i++)
        {
            GameObject ornek = FbxOrnegiKur(FbxYolu(ZarAdlari[i]), modelKok, ZarAdlari[i]);
            if (ornek != null)
            {
                // Başlangıçta d6 (indeks 1) görünür olsun; çalışma zamanında Dice.SyncFaceModel seçer.
                ornek.SetActive(i == 1);
                saglamModeller[i] = ornek;
            }
        }

        for (int i = 0; i < CatlakZarAdlari.Length; i++)
        {
            GameObject ornek = FbxOrnegiKur(FbxYolu(CatlakZarAdlari[i]), modelKok, CatlakZarAdlari[i]);
            if (ornek != null)
            {
                ornek.SetActive(false);
                catlakModeller[i] = ornek;
            }
        }

        // Zarları dünyada okunur boyuta (~1,6x) ölçekle ve ince altın (#F2B84B) dış hat ekle.
        modelKok.localScale = Vector3.one * ZarDunyaOlcegi;
        ZarDisHatlariniKur(modelKok, ZarDisHatMalzemesiGarantile(), ZarDisHatOlcegi);

        return true;
    }

    /// <summary>
    /// URP Unlit ters-yüzlü (Cull Front) altın (#F2B84B) zar dış hat malzemesini oluşturur veya günceller.
    /// </summary>
    public static Material ZarDisHatMalzemesiGarantile()
    {
        KlasorGarantile("Assets/Prototip/Materials");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(ZarDisHatMatYolu);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        bool yeni = mat == null;
        if (yeni)
        {
            mat = new Material(shader) { name = "M_ZarDisHat" };
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ZarAltinRenk);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", ZarAltinRenk);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 1f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Front);
        mat.renderQueue = (int)RenderQueue.Geometry;

        if (yeni) AssetDatabase.CreateAsset(mat, ZarDisHatMatYolu);
        else EditorUtility.SetDirty(mat);

        return AssetDatabase.LoadAssetAtPath<Material>(ZarDisHatMatYolu);
    }

    /// <summary>
    /// Mevcut zar mesh ve materyallerini bozmadan her zar mesh'inin altına hafif büyük,
    /// ters-yüzlü (Cull Front) altın dış hat kafesi ("DisHat") kurar.
    /// </summary>
    public static void ZarDisHatlariniKur(Transform modelKok, Material disHatMat, float disHatOlcek = ZarDisHatOlcegi)
    {
        if (modelKok == null || disHatMat == null) return;

        float olcek = Mathf.Max(1.01f, disHatOlcek);
        MeshFilter[] filtreler = modelKok.GetComponentsInChildren<MeshFilter>(true);

        for (int i = 0; i < filtreler.Length; i++)
        {
            MeshFilter mf = filtreler[i];
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.gameObject.name == ZarDisHatNesneAdi) continue;
            if (mf.GetComponent<TMP_Text>() != null || mf.GetComponent<TextMesh>() != null) continue;

            Transform mevcut = mf.transform.Find(ZarDisHatNesneAdi);
            GameObject kafesGo;
            MeshFilter kafesFiltre;
            MeshRenderer kafesRenderer;

            if (mevcut != null)
            {
                kafesGo = mevcut.gameObject;
                kafesFiltre = kafesGo.GetComponent<MeshFilter>();
                if (kafesFiltre == null) kafesFiltre = kafesGo.AddComponent<MeshFilter>();
                kafesRenderer = kafesGo.GetComponent<MeshRenderer>();
                if (kafesRenderer == null) kafesRenderer = kafesGo.AddComponent<MeshRenderer>();
            }
            else
            {
                kafesGo = new GameObject(ZarDisHatNesneAdi);
                kafesGo.transform.SetParent(mf.transform, false);
                kafesFiltre = kafesGo.AddComponent<MeshFilter>();
                kafesRenderer = kafesGo.AddComponent<MeshRenderer>();
            }

            Vector3 merkez = mf.sharedMesh.bounds.center;
            kafesGo.transform.localPosition = merkez * (1f - olcek);
            kafesGo.transform.localRotation = Quaternion.identity;
            kafesGo.transform.localScale = Vector3.one * olcek;

            kafesFiltre.sharedMesh = mf.sharedMesh;
            kafesRenderer.sharedMaterial = disHatMat;
            kafesRenderer.shadowCastingMode = ShadowCastingMode.Off;
            kafesRenderer.receiveShadows = false;
            kafesRenderer.lightProbeUsage = LightProbeUsage.Off;
            kafesRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }

    /// <summary>
    /// Zar kökünün altında dönerken yüz tipini ("d8") gösterecek 3B TextMeshPro etiketini kurar veya günceller.
    /// </summary>
    public static TextMeshPro ZarTipEtiketiKur(Transform zarKok)
    {
        if (zarKok == null) return null;

        Transform mevcut = zarKok.Find(ZarTipEtiketiAdi);
        GameObject go;
        if (mevcut != null)
        {
            go = mevcut.gameObject;
        }
        else
        {
            go = new GameObject(ZarTipEtiketiAdi);
            go.transform.SetParent(zarKok, false);
        }

        go.transform.localPosition = new Vector3(0f, 0.68f, 0f);
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        TextMeshPro etiket = go.GetComponent<TextMeshPro>();
        if (etiket == null) etiket = go.AddComponent<TextMeshPro>();

        if (TMP_Settings.defaultFontAsset != null) etiket.font = TMP_Settings.defaultFontAsset;
        etiket.text = "d6";
        etiket.fontSize = 3.4f;
        etiket.fontStyle = FontStyles.Bold;
        etiket.alignment = TextAlignmentOptions.Center;
        etiket.textWrappingMode = TextWrappingModes.NoWrap;
        etiket.color = ZarAltinRenk;
        etiket.rectTransform.sizeDelta = new Vector2(3f, 1f);

        if (etiket.TryGetComponent(out MeshRenderer mr))
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        go.SetActive(false);
        return etiket;
    }

    /// <summary>
    /// Sandik.prefab'ın gövde kökü altına Lütuf, Kırıntı ve Zar sandığı FBX modellerini
    /// ve açılış Animator Controller'larını bağlar.
    /// </summary>
    public static bool SandikModelleriniKur(
        Transform govdeKok,
        out GameObject[] turModelleri,
        out Animator[] turAnimatorleri)
    {
        turModelleri = new GameObject[SandikAdlari.Length];
        turAnimatorleri = new Animator[SandikAdlari.Length];

        if (govdeKok == null) return false;
        GorselKurucu.OyuncuMalzemesiGarantile();

        bool enAzBirVar = false;
        for (int i = 0; i < SandikAdlari.Length; i++)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxYolu(SandikAdlari[i])) != null)
            {
                enAzBirVar = true;
                break;
            }
        }
        if (!enAzBirVar) return false;

        CocuklariTemizle(govdeKok);

        for (int i = 0; i < SandikAdlari.Length; i++)
        {
            string fbxYolu = FbxYolu(SandikAdlari[i]);
            GameObject ornek = FbxOrnegiKur(fbxYolu, govdeKok, SandikAdlari[i]);
            if (ornek == null) continue;

            Animator anim = AnimatorBagla(ornek, fbxYolu, ControllerTipi.Sandik);
            ornek.SetActive(i == 0);
            turModelleri[i] = ornek;
            turAnimatorleri[i] = anim;
        }

        return true;
    }

    /// <summary>
    /// RoomDoor'un "Model" çocuğu altına Mahzen ve Orman kapı FBX'lerini kurar (genişliğe uyarlar)
    /// ve 4 kader işareti FBX prefabını döndürür.
    /// </summary>
    public static bool KapiModelleriniKur(
        Transform modelKok,
        float kapiEni,
        out GameObject mahzenModel,
        out GameObject ormanModel,
        out Animator mahzenAnim,
        out Animator ormanAnim,
        out GameObject[] isaretPrefablari)
    {
        mahzenModel = null;
        ormanModel = null;
        mahzenAnim = null;
        ormanAnim = null;
        isaretPrefablari = IsaretFbxPrefablariniYukle();

        if (modelKok == null) return false;

        string mahzenYolu = FbxYolu("Kapi_Mahzen");
        string ormanYolu = FbxYolu("Kapi_Orman");
        bool mahzenVar = AssetDatabase.LoadAssetAtPath<GameObject>(mahzenYolu) != null;
        bool ormanVar = AssetDatabase.LoadAssetAtPath<GameObject>(ormanYolu) != null;
        if (!mahzenVar && !ormanVar) return false;

        CocuklariTemizle(modelKok);

        // Kapı FBX'leri 4 karoluk (4,0 birim) açıklığa göre modellendi; 3 karoluk eski odalarda X'te uyarlanır.
        float enOlcek = Mathf.Clamp(kapiEni / 4f, 0.7f, 1.35f);

        if (mahzenVar)
        {
            GameObject sarici = new GameObject("Kapi_Mahzen_Sarici");
            sarici.transform.SetParent(modelKok, false);
            sarici.transform.localScale = new Vector3(enOlcek, 1f, 1f);

            GameObject ornek = FbxOrnegiKur(mahzenYolu, sarici.transform, "Kapi_Mahzen");
            mahzenAnim = AnimatorBagla(ornek, mahzenYolu, ControllerTipi.Kapi);
            mahzenModel = sarici;
        }

        if (ormanVar)
        {
            GameObject sarici = new GameObject("Kapi_Orman_Sarici");
            sarici.transform.SetParent(modelKok, false);
            sarici.transform.localScale = new Vector3(enOlcek, 1f, 1f);

            GameObject ornek = FbxOrnegiKur(ormanYolu, sarici.transform, "Kapi_Orman");
            ormanAnim = AnimatorBagla(ornek, ormanYolu, ControllerTipi.Kapi);
            ormanModel = sarici;
            ormanModel.SetActive(!mahzenVar);
        }

        return true;
    }

    /// <summary>
    /// TrapTile'ın "Model" çocuğu altına Mahzen diken ve Orman spor tuzağı FBX'lerini kurar.
    /// </summary>
    public static bool TuzakModelleriniKur(
        Transform modelKok,
        out GameObject mahzenModel,
        out GameObject ormanModel,
        out Animator mahzenAnim,
        out Animator ormanAnim,
        out Renderer[] mahzenRendererlar,
        out Renderer[] ormanRendererlar)
    {
        mahzenModel = null;
        ormanModel = null;
        mahzenAnim = null;
        ormanAnim = null;
        mahzenRendererlar = Array.Empty<Renderer>();
        ormanRendererlar = Array.Empty<Renderer>();

        if (modelKok == null) return false;

        string mahzenYolu = FbxYolu("Tuzak_Diken_Mahzen");
        string ormanYolu = FbxYolu("Tuzak_Spor_Orman");
        bool mahzenVar = AssetDatabase.LoadAssetAtPath<GameObject>(mahzenYolu) != null;
        bool ormanVar = AssetDatabase.LoadAssetAtPath<GameObject>(ormanYolu) != null;
        if (!mahzenVar && !ormanVar) return false;

        CocuklariTemizle(modelKok);

        if (mahzenVar)
        {
            GameObject ornek = FbxOrnegiKur(mahzenYolu, modelKok, "Tuzak_Diken_Mahzen");
            mahzenAnim = AnimatorBagla(ornek, mahzenYolu, ControllerTipi.Tuzak);
            mahzenRendererlar = ornek.GetComponentsInChildren<Renderer>(true);
            mahzenModel = ornek;
        }

        if (ormanVar)
        {
            GameObject ornek = FbxOrnegiKur(ormanYolu, modelKok, "Tuzak_Spor_Orman");
            ormanAnim = AnimatorBagla(ornek, ormanYolu, ControllerTipi.Tuzak);
            ormanRendererlar = ornek.GetComponentsInChildren<Renderer>(true);
            ormanModel = ornek;
            ormanModel.SetActive(!mahzenVar);
        }

        return true;
    }

    // =====================================================================
    // Mevcut Prefabları Yerinde Güncelleme (sahne referansları kopmasın)
    // =====================================================================
    // Not: Prefabı silip yeniden kaydetmek kök nesnenin fileID'sini değiştirir ve kurulu
    // sahnedeki (Prototip.unity) dicePrefab/chestPrefab referansları "None" olur. Bu yüzden
    // tam sahne kurulumu dışındaki güncellemeler prefab içeriğini açıp yerinde değiştirir.

    /// <summary>Zar.prefab'ın "Model" altını FBX zarlarla değiştirir; kök ve bileşen fileID'leri korunur.</summary>
    public static bool ZarPrefabiniYerindeGuncelle(string prefabYolu)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabYolu) == null) return false;

        GameObject icerik = PrefabUtility.LoadPrefabContents(prefabYolu);
        try
        {
            Transform model = icerik.transform.Find("Model");
            Dice zar = icerik.GetComponent<Dice>();
            if (model == null || zar == null) return false;

            if (!ZarModelleriniKur(model, out GameObject[] saglam, out GameObject[] catlak)) return false;

            Material disHatMat = ZarDisHatMalzemesiGarantile();
            TextMeshPro tipEtiketi = ZarTipEtiketiKur(icerik.transform);

            SerializedObject so = new SerializedObject(zar);
            DiziYaz(so.FindProperty("faceModels"), saglam);
            DiziYaz(so.FindProperty("crackedFaceModels"), catlak);
            SerializedProperty modelKokProp = so.FindProperty("modelRoot");
            if (modelKokProp != null) modelKokProp.objectReferenceValue = model;
            SerializedProperty olcekProp = so.FindProperty("modelScale");
            if (olcekProp != null) olcekProp.floatValue = ZarDunyaOlcegi;
            SerializedProperty disHatOlcekProp = so.FindProperty("outlineScale");
            if (disHatOlcekProp != null) disHatOlcekProp.floatValue = ZarDisHatOlcegi;
            SerializedProperty disHatMatProp = so.FindProperty("goldOutlineMaterial");
            if (disHatMatProp != null) disHatMatProp.objectReferenceValue = disHatMat;
            SerializedProperty tipEtiketProp = so.FindProperty("typeLabel");
            if (tipEtiketProp != null) tipEtiketProp.objectReferenceValue = tipEtiketi;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(icerik, prefabYolu);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(icerik);
        }
    }

    /// <summary>Sandik.prefab'ın Model/Govde altını üç tür FBX sandıkla değiştirir; fileID'ler korunur.</summary>
    public static bool SandikPrefabiniYerindeGuncelle(string prefabYolu)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabYolu) == null) return false;

        GameObject icerik = PrefabUtility.LoadPrefabContents(prefabYolu);
        try
        {
            Transform model = icerik.transform.Find("Model");
            Transform govde = model != null ? model.Find("Govde") : null;
            TreasureChest sandik = icerik.GetComponent<TreasureChest>();
            if (govde == null || sandik == null) return false;

            if (!SandikModelleriniKur(govde, out GameObject[] turModelleri, out Animator[] turAnimatorleri)) return false;

            // Eski ilkel taban kaldırılır; FBX sandıkların pivotu tabanda, hafif taban ofseti yeterli.
            Transform taban = model.Find("Taban");
            if (taban != null) UnityEngine.Object.DestroyImmediate(taban.gameObject);
            govde.localPosition = new Vector3(0f, 0.06f, 0f);

            SerializedObject so = new SerializedObject(sandik);
            DiziYaz(so.FindProperty("kindModels"), turModelleri);
            DiziYaz(so.FindProperty("kindAnimators"), turAnimatorleri);
            SerializedProperty istem = so.FindProperty("promptHeight");
            if (istem != null) istem.floatValue = 1.6f;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(icerik, prefabYolu);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(icerik);
        }
    }

    private static void DiziYaz(SerializedProperty dizi, UnityEngine.Object[] degerler)
    {
        if (dizi == null || degerler == null) return;
        dizi.arraySize = degerler.Length;
        for (int i = 0; i < degerler.Length; i++)
        {
            dizi.GetArrayElementAtIndex(i).objectReferenceValue = degerler[i];
        }
    }

    /// <summary>4 kader işareti FBX prefabını (0=Lütuf, 1=Kırıntı, 2=Zar, 3=Sığınak) yükler.</summary>
    public static GameObject[] IsaretFbxPrefablariniYukle()
    {
        GameObject[] dizi = new GameObject[IsaretAdlari.Length];
        for (int i = 0; i < IsaretAdlari.Length; i++)
        {
            dizi[i] = AssetDatabase.LoadAssetAtPath<GameObject>(FbxYolu(IsaretAdlari[i]));
        }
        return dizi;
    }

    /// <summary>
    /// Kirinti_Parca.fbx + küçük altın parıltı parçacık sistemini içeren
    /// Assets/Prototip/Prefabs/KirintiParca.prefab varlığını oluşturur veya günceller.
    /// </summary>
    public static GameObject KirintiPrefabiKur(bool yenidenKur = false)
    {
        string fbxYolu = FbxYolu("Kirinti_Parca");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxYolu) == null) return null;

        // Prefab zaten varsa koru (silip yeniden kurmak sahnedeki Fx.shardDropPrefab referansını koparır);
        // FBX iç içe örnek olduğu için model değişiklikleri kendiliğinden yansır.
        GameObject mevcut = AssetDatabase.LoadAssetAtPath<GameObject>(KirintiPrefabYolu);
        if (mevcut != null && !yenidenKur) return mevcut;

        GorselKurucu.OyuncuMalzemesiGarantile();
        KlasorGarantile(PrefabKlasoru);

        GameObject kok = new GameObject("KirintiParca");

        // ModelKontrol uyumu: tüm görseller collider'sız "Model" alt nesnesi içinde.
        GameObject model = new GameObject("Model");
        model.transform.SetParent(kok.transform, false);
        FbxOrnegiKur(fbxYolu, model.transform, "Kirinti_Parca");

        // Küçük altın parıltı parçacığı
        GameObject pariltiGo = new GameObject("AltinParilti");
        pariltiGo.transform.SetParent(kok.transform, false);
        ParticleSystem ps = pariltiGo.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.playOnAwake = true;
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.085f);
        ana.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.88f, 0.54f, 1f),
            new Color(0.95f, 0.72f, 0.29f, 1f));
        ana.gravityModifier = -0.15f;
        ana.maxParticles = 18;

        ParticleSystem.EmissionModule emisyon = ps.emission;
        emisyon.enabled = true;
        emisyon.rateOverTime = 10f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.enabled = true;
        sekil.shapeType = ParticleSystemShapeType.Sphere;
        sekil.radius = 0.12f;

        ParticleSystem.SizeOverLifetimeModule boyut = ps.sizeOverLifetime;
        boyut.enabled = true;
        boyut.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.3f),
            new Keyframe(0.3f, 1f),
            new Keyframe(1f, 0f)));

        ParticleSystemRenderer psr = pariltiGo.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = AltinParcacikMalzemesiGarantile();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        KirintiParcaEfekti efekt = kok.AddComponent<KirintiParcaEfekti>();
        SerializedObject so = new SerializedObject(efekt);
        so.FindProperty("modelRoot").objectReferenceValue = model.transform;
        so.ApplyModifiedPropertiesWithoutUndo();

        AssetDatabase.DeleteAsset(KirintiPrefabYolu);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(kok, KirintiPrefabYolu);
        UnityEngine.Object.DestroyImmediate(kok);
        return prefab;
    }

    // =====================================================================
    // Animator Controller Üretimi
    // =====================================================================

    private static bool EksikControllerKur(string modelAdi, ControllerTipi tip)
    {
        string fbxYolu = FbxYolu(modelAdi);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxYolu) == null) return false;

        string controllerYolu = Path.ChangeExtension(fbxYolu, ".controller").Replace('\\', '/');
        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerYolu) != null) return false;

        return ControllerKurVeyaGuncelle(fbxYolu, tip) != null;
    }

    private static Animator AnimatorBagla(GameObject ornek, string fbxYolu, ControllerTipi tip)
    {
        if (ornek == null) return null;

        string controllerYolu = Path.ChangeExtension(fbxYolu, ".controller").Replace('\\', '/');
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerYolu);
        if (controller == null)
        {
            controller = ControllerKurVeyaGuncelle(fbxYolu, tip);
        }

        Animator anim = ornek.GetComponent<Animator>();
        if (anim == null) anim = ornek.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return anim;
    }

    private static AnimatorController ControllerKurVeyaGuncelle(string fbxYolu, ControllerTipi tip)
    {
        Dictionary<string, AnimationClip> klipler = FbxKlipleriniOku(fbxYolu);
        if (klipler.Count == 0) return null;

        string controllerYolu = Path.ChangeExtension(fbxYolu, ".controller").Replace('\\', '/');
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerYolu) != null)
        {
            AssetDatabase.DeleteAsset(controllerYolu);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerYolu);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        klipler.TryGetValue("Kapali", out AnimationClip kapaliKlip);
        klipler.TryGetValue("Acilis", out AnimationClip acilisKlip);
        klipler.TryGetValue("Acik", out AnimationClip acikKlip);

        AnimatorState sKapali = DurumEkle(sm, "Kapali", kapaliKlip, new Vector3(240f, 80f, 0f));
        AnimatorState sAcilis = DurumEkle(sm, "Acilis", acilisKlip, new Vector3(480f, 80f, 0f));
        AnimatorState sAcik = DurumEkle(sm, "Acik", acikKlip, new Vector3(720f, 80f, 0f));
        sm.defaultState = sKapali;

        if (tip == ControllerTipi.Sandik)
        {
            controller.AddParameter(ParamAc, AnimatorControllerParameterType.Trigger);

            AnimatorStateTransition tAc = sKapali.AddTransition(sAcilis);
            tAc.hasExitTime = false;
            tAc.duration = 0.04f;
            tAc.hasFixedDuration = true;
            tAc.AddCondition(AnimatorConditionMode.If, 0f, ParamAc);

            AnimatorStateTransition tAcik = sAcilis.AddTransition(sAcik);
            tAcik.hasExitTime = true;
            tAcik.exitTime = 0.96f;
            tAcik.duration = 0.04f;
            tAcik.hasFixedDuration = true;
        }
        else if (tip == ControllerTipi.Kapi)
        {
            controller.AddParameter(ParamAcik, AnimatorControllerParameterType.Bool);

            AnimatorStateTransition tAc = sKapali.AddTransition(sAcilis);
            tAc.hasExitTime = false;
            tAc.duration = 0.05f;
            tAc.hasFixedDuration = true;
            tAc.AddCondition(AnimatorConditionMode.If, 0f, ParamAcik);

            AnimatorStateTransition tAcik = sAcilis.AddTransition(sAcik);
            tAcik.hasExitTime = true;
            tAcik.exitTime = 0.96f;
            tAcik.duration = 0.05f;
            tAcik.hasFixedDuration = true;

            AnimatorStateTransition tKapa1 = sAcik.AddTransition(sKapali);
            tKapa1.hasExitTime = false;
            tKapa1.duration = 0.05f;
            tKapa1.hasFixedDuration = true;
            tKapa1.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamAcik);

            AnimatorStateTransition tKapa2 = sAcilis.AddTransition(sKapali);
            tKapa2.hasExitTime = false;
            tKapa2.duration = 0.05f;
            tKapa2.hasFixedDuration = true;
            tKapa2.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamAcik);
        }
        else // Tuzak
        {
            controller.AddParameter(ParamAcik, AnimatorControllerParameterType.Bool);
            klipler.TryGetValue("Kapanis", out AnimationClip kapanisKlip);
            AnimatorState sKapanis = DurumEkle(sm, "Kapanis", kapanisKlip != null ? kapanisKlip : kapaliKlip,
                new Vector3(480f, 180f, 0f));

            AnimatorStateTransition tAc = sKapali.AddTransition(sAcilis);
            tAc.hasExitTime = false;
            tAc.duration = 0.02f;
            tAc.hasFixedDuration = true;
            tAc.AddCondition(AnimatorConditionMode.If, 0f, ParamAcik);

            AnimatorStateTransition tAcik = sAcilis.AddTransition(sAcik);
            tAcik.hasExitTime = true;
            tAcik.exitTime = 0.95f;
            tAcik.duration = 0.02f;
            tAcik.hasFixedDuration = true;

            AnimatorStateTransition tKapa = sAcik.AddTransition(sKapanis);
            tKapa.hasExitTime = false;
            tKapa.duration = 0.03f;
            tKapa.hasFixedDuration = true;
            tKapa.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamAcik);

            AnimatorStateTransition tAcilisKapa = sAcilis.AddTransition(sKapanis);
            tAcilisKapa.hasExitTime = false;
            tAcilisKapa.duration = 0.03f;
            tAcilisKapa.hasFixedDuration = true;
            tAcilisKapa.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamAcik);

            AnimatorStateTransition tKapali = sKapanis.AddTransition(sKapali);
            tKapali.hasExitTime = true;
            tKapali.exitTime = 0.95f;
            tKapali.duration = 0.03f;
            tKapali.hasFixedDuration = true;
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    private static GameObject FbxOrnegiKur(string fbxYolu, Transform ebeveyn, string ad)
    {
        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxYolu);
        if (fbxAsset == null) return null;

        GameObject ornek = PrefabUtility.InstantiatePrefab(fbxAsset, ebeveyn) as GameObject;
        if (ornek == null)
        {
            ornek = UnityEngine.Object.Instantiate(fbxAsset, ebeveyn);
        }

        ornek.name = ad;
        ornek.transform.localPosition = Vector3.zero;
        // FBX kök eksen dönüşünü koru (-90° X sıfırlanırsa model yan yatar)
        ornek.transform.localRotation = fbxAsset.transform.localRotation;
        ornek.transform.localScale = Vector3.one;

        // ModelKontrol kuralı: "Model" altında hiçbir collider kalmamalı.
        Collider[] colliderlar = ornek.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliderlar.Length; i++)
        {
            if (colliderlar[i] != null) UnityEngine.Object.DestroyImmediate(colliderlar[i]);
        }

        return ornek;
    }

    private static Material AltinParcacikMalzemesiGarantile()
    {
        Material mevcut = AssetDatabase.LoadAssetAtPath<Material>(AltinParcacikMatYolu);
        if (mevcut != null) return mevcut;

        // OrtamEfektKurucu'nun parlak toplamalı parçacık malzemesi varsa doğrudan onu kullan.
        Material ortakParlak = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/Prototip/Gorsel/Efektler/Materials/M_Parcacik_Toplamali_Parlak.mat");
        if (ortakParlak != null) return ortakParlak;

        KlasorGarantile(GorselMalzemeKlasoru);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        Material mat = new Material(shader) { name = "M_Parcacik_AltinKirinti" };
        Color hdrAltin = new Color(2.4f, 1.85f, 0.72f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrAltin);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrAltin);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;

        AssetDatabase.CreateAsset(mat, AltinParcacikMatYolu);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Dictionary<string, AnimationClip> FbxKlipleriniOku(string fbxYolu)
    {
        Dictionary<string, AnimationClip> sonuc = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        UnityEngine.Object[] altVarliklar = AssetDatabase.LoadAllAssetsAtPath(fbxYolu);
        for (int i = 0; i < altVarliklar.Length; i++)
        {
            if (altVarliklar[i] is AnimationClip klip && !klip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            {
                sonuc[klip.name] = klip;
            }
        }
        return sonuc;
    }

    private static AnimatorState DurumEkle(AnimatorStateMachine sm, string ad, AnimationClip klip, Vector3 konum)
    {
        AnimatorState durum = sm.AddState(ad, konum);
        durum.motion = klip;
        durum.writeDefaultValues = true;
        return durum;
    }

    private static void CocuklariTemizle(Transform ebeveyn)
    {
        for (int i = ebeveyn.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.DestroyImmediate(ebeveyn.GetChild(i).gameObject);
        }
    }

    private static string FbxYolu(string modelAdi)
    {
        return ModellerKlasoru + "/" + modelAdi + ".fbx";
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
