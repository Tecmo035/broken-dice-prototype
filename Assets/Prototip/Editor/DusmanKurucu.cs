using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Mahzen ve Çürük Orman diyarlarının 4 temel düşman prefabını (İskelet Gardiyan,
/// Zincirli Mahkûm, Mantar Kulu, Diken Kuşu) greybox modelleri, verileri ve
/// bileşen bağlantılarıyla kodla kuran sahne kurucu parçası.
/// </summary>
public static partial class PrototipSahneKurucu
{
    private static readonly Color YakinUyariGovdeRengi = new Color(1f, 0.78f, 0.12f, 1f);
    private static readonly Color UzakUyariGovdeRengi = new Color(1f, 0.30f, 0.75f, 1f);

    private static readonly Color IskeletYedekRenk = new Color(0.784f, 0.761f, 0.690f, 1f);
    private static readonly Color IskeletMetalRenk = new Color(0.48f, 0.50f, 0.54f, 1f);

    private static readonly Color MahkumYedekRenk = new Color(0.420f, 0.353f, 0.290f, 1f);
    private static readonly Color MahkumDemirRenk = new Color(0.22f, 0.24f, 0.27f, 1f);

    private static readonly Color MantarGovdeRenk = new Color(0.84f, 0.78f, 0.68f, 1f);
    private static readonly Color MantarSapkaYedekRenk = new Color(0.541f, 0.435f, 0.627f, 1f);
    private static readonly Color MantarBenekRenk = new Color(0.92f, 0.88f, 0.96f, 1f);

    private static readonly Color KusYedekRenk = new Color(0.624f, 0.690f, 0.290f, 1f);
    private static readonly Color KusGagaRenk = new Color(0.32f, 0.28f, 0.20f, 1f);

    private const float KusModelYuksekligi = 1.2f;
    private const string IskeletModelFbxYolu = "Assets/Prototip/Models/Dusmanlar/IskeletGardiyan.fbx";
    private const string IskeletPrefabYolu = "Assets/Prototip/Prefabs/Dusman_IskeletGardiyan.prefab";
    private const float IskeletOlumGecikmesi = 1.45f;

    // Diğer üç düşmanın ve mermilerinin Blender FBX modelleri
    private const string DusmanModelKlasoru = "Assets/Prototip/Models/Dusmanlar/";
    private const string MahkumFbxYolu = DusmanModelKlasoru + "ZincirliMahkum.fbx";
    private const string MantarFbxYolu = DusmanModelKlasoru + "MantarKulu.fbx";
    private const string KusFbxYolu = DusmanModelKlasoru + "DikenKusu.fbx";
    private const string MermiGulleFbxYolu = DusmanModelKlasoru + "Mermi_ZincirGulle.fbx";
    private const string MermiDikenFbxYolu = DusmanModelKlasoru + "Mermi_Diken.fbx";
    private const string MahkumPrefabYolu = "Assets/Prototip/Prefabs/Dusman_ZincirliMahkum.prefab";
    private const string MantarPrefabYolu = "Assets/Prototip/Prefabs/Dusman_MantarKulu.prefab";
    private const string KusPrefabYolu = "Assets/Prototip/Prefabs/Dusman_DikenKusu.prefab";
    private const string MermiMahkumPrefabYolu = "Assets/Prototip/Prefabs/Mermi_Mahkum.prefab";
    private const string MermiKusPrefabYolu = "Assets/Prototip/Prefabs/Mermi_DikenKusu.prefab";
    private const float FbxDusmanOlumGecikmesi = 1.45f;

    // Mermi izleri: Mahzen yeşil meşale (#4FD68A), Orman çürük sarısı (#B4A84A)
    private static readonly Color MahzenIzRengi = new Color(0.31f, 0.84f, 0.54f, 1f);
    private static readonly Color OrmanIzRengi = new Color(0.71f, 0.66f, 0.29f, 1f);

    /// <summary>FBX ile güncellenecek düşman prefabının boyut, yükseklik ve bağlantı ayarları.</summary>
    private struct FbxDusmanAyari
    {
        public string prefabYolu;
        public string fbxYolu;
        public string ornekAdi;
        public float kapsulYaricap;
        public float kapsulBoy;
        public float ajanBoy;
        public float basYuksekligi;
        public float canCubuguY;
        public GameObject mermi;
        public bool sporEkle;
        public bool suzulmeyiKapat;
    }

    /// <summary>
    /// İskelet Gardiyan, Zincirli Mahkûm, Mantar Kulu ve Diken Kuşu prefablarını Blender FBX
    /// modelleri, Animator ve DusmanAnimasyonKoprusu ile yerinde günceller; uzak düşmanlara
    /// kendi mermi prefablarını (Mermi_Mahkum, Mermi_DikenKusu) kurup bağlar.
    /// </summary>
    [MenuItem("Zar Prototip/Görsel/Düşman Prefablarını Güncelle (FBX)", false, 112)]
    public static void DusmanPrefablariniFbxIleGuncelle()
    {
        IskeletGardiyanPrefabiniGuncelle();
        UcFbxDusmaniGuncelle();
        AssetDatabase.SaveAssets();
        Debug.Log("[Düşman Kurucu] Dört düşman prefabı ve iki mermi prefabı FBX modelleriyle güncellendi.");
    }

    private static void UcFbxDusmaniGuncelle()
    {
        GameObject mermiMahkum = MermiModelPrefabiKur(MermiMahkumPrefabYolu, MermiGulleFbxYolu,
            "M_MermiIz_Mahzen", MahzenIzRengi);
        GameObject mermiKus = MermiModelPrefabiKur(MermiKusPrefabYolu, MermiDikenFbxYolu,
            "M_MermiIz_Orman", OrmanIzRengi);

        FbxDusmanPrefabiniGuncelle(new FbxDusmanAyari
        {
            prefabYolu = MahkumPrefabYolu, fbxYolu = MahkumFbxYolu, ornekAdi = "ZincirliMahkum",
            kapsulYaricap = 0.42f, kapsulBoy = 1.75f, ajanBoy = 1.75f,
            basYuksekligi = 1.9f, canCubuguY = 2.2f, mermi = mermiMahkum
        });
        FbxDusmanPrefabiniGuncelle(new FbxDusmanAyari
        {
            prefabYolu = MantarPrefabYolu, fbxYolu = MantarFbxYolu, ornekAdi = "MantarKulu",
            kapsulYaricap = 0.72f, kapsulBoy = 1.85f, ajanBoy = 1.85f,
            basYuksekligi = 2.0f, canCubuguY = 2.3f, sporEkle = true
        });
        FbxDusmanPrefabiniGuncelle(new FbxDusmanAyari
        {
            prefabYolu = KusPrefabYolu, fbxYolu = KusFbxYolu, ornekAdi = "DikenKusu",
            kapsulYaricap = 0.40f, kapsulBoy = 1.65f, ajanBoy = 1.65f,
            basYuksekligi = 1.8f, canCubuguY = 2.05f, mermi = mermiKus, suzulmeyiKapat = true
        });
    }

    /// <summary>
    /// Prefabı GUID'ini, CanCubugu'nu ve davranış bileşenlerini koruyarak açar; Model altındaki
    /// eski ilkel görselleri FBX örneğiyle değiştirir, Animator + köprü bağlar ve kaydeder.
    /// </summary>
    private static void FbxDusmanPrefabiniGuncelle(FbxDusmanAyari ayar)
    {
        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ayar.fbxYolu);
        if (fbxAsset == null)
        {
            Debug.LogWarning("[Düşman Kurucu] FBX bulunamadı, greybox korunuyor: " + ayar.fbxYolu);
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(ayar.prefabYolu) == null)
        {
            Debug.LogWarning("[Düşman Kurucu] Güncellenecek prefab bulunamadı: " + ayar.prefabYolu);
            return;
        }

        GameObject kok = PrefabUtility.LoadPrefabContents(ayar.prefabYolu);
        try
        {
            if (kok.TryGetComponent(out CapsuleCollider carpisma))
            {
                carpisma.radius = ayar.kapsulYaricap;
                carpisma.height = ayar.kapsulBoy;
                carpisma.center = new Vector3(0f, ayar.kapsulBoy * 0.5f, 0f);
            }

            if (kok.TryGetComponent(out NavMeshAgent ajan))
            {
                ajan.height = ayar.ajanBoy;
            }

            Transform modelTransform = kok.transform.Find("Model");
            GameObject model = modelTransform != null
                ? modelTransform.gameObject
                : ModelKokuOlustur(kok.transform, Vector3.zero);
            // FBX modelleri ayak tabanı pivotludur: Model yerde durur (eski kuş greybox'ı 1,2 yüksekteydi).
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            for (int i = model.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(model.transform.GetChild(i).gameObject);
            }

            Animator modelAnimator = FbxModeliYerlestir(model.transform, fbxAsset, ayar.fbxYolu, ayar.ornekAdi);

            if (ayar.sporEkle)
            {
                SirtSporuEkle(model.transform);
            }

            if (kok.TryGetComponent(out EnemyHealth can))
            {
                new Baglayici(can)
                    .Sayi("headHeight", ayar.basYuksekligi)
                    .Dizi("bodyRenderers", MeshRendererlariTopla(model.transform))
                    .Sayi("deathDestroyDelay", FbxDusmanOlumGecikmesi)
                    .Uygula();
            }

            if (kok.TryGetComponent(out ShooterEnemy atici))
            {
                Baglayici b = new Baglayici(atici);
                if (ayar.mermi != null) b.Nesne("projectilePrefab", ayar.mermi);
                // Bacaklı kuş yerde yürür: Spread türünün Model süzülmesi kapatılır (davranış kodu aynı kalır).
                if (ayar.suzulmeyiKapat) b.Sayi("hoverHeight", 0f).Sayi("hoverAmplitude", 0f);
                b.Uygula();
            }

            DusmanAnimasyonKoprusu kopru = kok.GetComponent<DusmanAnimasyonKoprusu>();
            if (kopru == null) kopru = kok.AddComponent<DusmanAnimasyonKoprusu>();
            new Baglayici(kopru)
                .Nesne("animator", modelAnimator)
                .Uygula();

            Transform canCubugu = kok.transform.Find("CanCubugu");
            if (canCubugu != null)
            {
                canCubugu.localPosition = new Vector3(0f, ayar.canCubuguY, 0f);
            }

            VurulmaParlamasiGarantile(kok);
            AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Dusman);

            PrefabUtility.SaveAsPrefabAsset(kok, ayar.prefabYolu);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(kok);
        }

        Debug.Log("[Düşman Kurucu] " + ayar.prefabYolu + " FBX model, Animator ve köprü ile güncellendi.");
    }

    /// <summary>FBX örneğini Model altına koyar (kök dönüşü korunur), collider'ları temizler, Animator bağlar.</summary>
    private static Animator FbxModeliYerlestir(Transform modelEbeveyn, GameObject fbxAsset, string fbxYolu, string ad)
    {
        GameObject fbxOrnegi = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, modelEbeveyn);
        fbxOrnegi.name = ad;
        fbxOrnegi.transform.localPosition = Vector3.zero;
        // FBX kök düğümü eksen dönüşü taşır (bake_space=False); sıfırlanırsa model yan yatar
        fbxOrnegi.transform.localRotation = fbxAsset.transform.localRotation;
        fbxOrnegi.transform.localScale = Vector3.one;

        // ModelKontrol kuralı: Model altında hiçbir collider bulunmamalı.
        Collider[] modelColliderlari = modelEbeveyn.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < modelColliderlari.Length; i++)
        {
            Object.DestroyImmediate(modelColliderlari[i]);
        }

        Animator modelAnimator = fbxOrnegi.GetComponent<Animator>();
        if (modelAnimator == null) modelAnimator = fbxOrnegi.AddComponent<Animator>();
        modelAnimator.runtimeAnimatorController = DusmanAnimatorKurucu.AnimatorKontrolcuYukleVeyaKur(fbxYolu);
        modelAnimator.applyRootMotion = false;
        modelAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        return modelAnimator;
    }

    /// <summary>Mantar Kulu'nun sırtına küçük ölçekli, seyrek spor parçacığı ekler.</summary>
    private static void SirtSporuEkle(Transform model)
    {
        OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);
        if (efektler.ormanMantarSporu == null) return;

        GameObject spor = (GameObject)PrefabUtility.InstantiatePrefab(efektler.ormanMantarSporu, model);
        spor.name = "SirtSporu";
        // Sırttaki spor keselerinin hizası (Unity'de arka = -Z)
        spor.transform.localPosition = new Vector3(0f, 1.05f, -0.30f);
        spor.transform.localRotation = Quaternion.identity;
        spor.transform.localScale = Vector3.one * 0.45f;
    }

    /// <summary>Model altındaki yalnızca mesh görsellerini (parçacık hariç) toplar.</summary>
    private static Object[] MeshRendererlariTopla(Transform model)
    {
        Renderer[] hepsi = model.GetComponentsInChildren<Renderer>(true);
        System.Collections.Generic.List<Object> liste = new System.Collections.Generic.List<Object>();
        for (int i = 0; i < hepsi.Length; i++)
        {
            if (hepsi[i] is MeshRenderer || hepsi[i] is SkinnedMeshRenderer) liste.Add(hepsi[i]);
        }

        return liste.ToArray();
    }

    /// <summary>
    /// Uçuş yönüne hizalı (EnemyProjectile.Setup kökü döndürür) ve FBX'teki "Don" klibiyle dönen
    /// mermi prefabı kurar. Var olan prefabın üstüne kaydeder (GUID korunur). Davranış bileşenleri
    /// Mermi.prefab ile aynıdır: kökte tetikleyici SphereCollider, TrailRenderer ve EnemyProjectile.
    /// </summary>
    private static GameObject MermiModelPrefabiKur(string prefabYolu, string fbxYolu, string izMalzemeAdi, Color izRengi)
    {
        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxYolu);
        if (fbxAsset == null)
        {
            Debug.LogWarning("[Düşman Kurucu] Mermi FBX'i bulunamadı: " + fbxYolu);
            return AssetDatabase.LoadAssetAtPath<GameObject>(prefabYolu);
        }

        string ad = System.IO.Path.GetFileNameWithoutExtension(prefabYolu);
        GameObject kok = new GameObject(ad);
        try
        {
            SphereCollider carpisma = kok.AddComponent<SphereCollider>();
            carpisma.radius = 0.2f;
            carpisma.isTrigger = true;

            GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);
            FbxModeliYerlestir(model.transform, fbxAsset, fbxYolu, System.IO.Path.GetFileNameWithoutExtension(fbxYolu));

            TrailRenderer iz = kok.AddComponent<TrailRenderer>();
            iz.sharedMaterial = MermiIzMalzemesiGarantile(izMalzemeAdi, izRengi);
            iz.time = 0.22f;
            iz.widthMultiplier = 0.24f;
            iz.minVertexDistance = 0.04f;
            iz.numCapVertices = 3;
            iz.alignment = LineAlignment.View;
            iz.textureMode = LineTextureMode.Stretch;
            iz.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            iz.receiveShadows = false;
            iz.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            iz.colorGradient = Gradient2(Color.white, 0.85f, Color.white, 0f);

            kok.AddComponent<EnemyProjectile>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(kok, prefabYolu);
            if (prefab == null) Debug.LogError("[Düşman Kurucu] Mermi prefabı kaydedilemedi: " + prefabYolu);
            return prefab;
        }
        finally
        {
            Object.DestroyImmediate(kok);
        }
    }

    /// <summary>Toplamalı URP parçacık iz malzemesini yoksa oluşturur, varsa ayarlarını günceller (GUID korunur).</summary>
    private static Material MermiIzMalzemesiGarantile(string ad, Color renk)
    {
        string yol = MateryalKlasor + "/" + ad + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(yol);
        bool yeni = m == null;
        if (yeni)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(s) { name = ad };
        }

        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", renk);
        if (m.HasProperty("_Color")) m.SetColor("_Color", renk);
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
        if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
        if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        if (yeni) AssetDatabase.CreateAsset(m, yol);
        else EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>
    /// İskelet Gardiyan prefabını mevcut GUID'i, CanCubugu ve sahne materyallerini bozmadan
    /// yerinde (FBX model, Animator ve DusmanAnimasyonKoprusu ile) günceller.
    /// </summary>
    [MenuItem("Zar Prototip/Görsel/İskelet Gardiyan Prefabını Güncelle", false, 111)]
    public static void IskeletGardiyanPrefabiniGuncelle()
    {
        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(IskeletModelFbxYolu);
        if (fbxAsset == null)
        {
            Debug.LogWarning("[Düşman Kurucu] FBX bulunamadı: " + IskeletModelFbxYolu);
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(IskeletPrefabYolu) == null)
        {
            Debug.LogWarning("[Düşman Kurucu] Güncellenecek prefab bulunamadı: " + IskeletPrefabYolu);
            return;
        }

        GameObject kok = PrefabUtility.LoadPrefabContents(IskeletPrefabYolu);
        try
        {
            // Collider ve NavMeshAgent boyutlarını ~1.98m iskelet modeline göre hizala.
            if (kok.TryGetComponent(out CapsuleCollider carpisma))
            {
                carpisma.radius = 0.42f;
                carpisma.height = 2.0f;
                carpisma.center = new Vector3(0f, 1.0f, 0f);
            }

            if (kok.TryGetComponent(out NavMeshAgent ajan))
            {
                ajan.height = 2.0f;
            }

            // "Model" çocuğunu bul (yoksa oluştur) ve içindeki eski ilkel görselleri temizle.
            Transform modelTransform = kok.transform.Find("Model");
            GameObject model = modelTransform != null
                ? modelTransform.gameObject
                : ModelKokuOlustur(kok.transform, Vector3.zero);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            for (int i = model.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(model.transform.GetChild(i).gameObject);
            }

            // FBX örneğini Model altına koy, Animator + controller bağla.
            Animator modelAnimator = IskeletFbxModeliYerlestir(model.transform, fbxAsset);

            // EnemyHealth renderer dizisi ve ölüm yok olma gecikmesini güncelle.
            if (kok.TryGetComponent(out EnemyHealth can))
            {
                Renderer[] modelRendererlari = model.GetComponentsInChildren<Renderer>(true);
                Object[] rendererDizisi = new Object[modelRendererlari.Length];
                for (int i = 0; i < modelRendererlari.Length; i++)
                {
                    rendererDizisi[i] = modelRendererlari[i];
                }

                new Baglayici(can)
                    .Sayi("headHeight", 2.35f)
                    .Dizi("bodyRenderers", rendererDizisi)
                    .Sayi("deathDestroyDelay", IskeletOlumGecikmesi)
                    .Uygula();
            }

            // Çalışma zamanı animasyon köprüsünü ekle/bağla.
            DusmanAnimasyonKoprusu kopru = kok.GetComponent<DusmanAnimasyonKoprusu>();
            if (kopru == null) kopru = kok.AddComponent<DusmanAnimasyonKoprusu>();
            new Baglayici(kopru)
                .Nesne("animator", modelAnimator)
                .Uygula();

            // Can çubuğu yüksekliğini miğfer tepesinin hemen üstüne ayarla (CanCubugu korunur).
            Transform canCubugu = kok.transform.Find("CanCubugu");
            if (canCubugu != null)
            {
                canCubugu.localPosition = new Vector3(0f, 2.65f, 0f);
            }

            VurulmaParlamasiGarantile(kok);
            AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Dusman);

            PrefabUtility.SaveAsPrefabAsset(kok, IskeletPrefabYolu);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(kok);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[Düşman Kurucu] Dusman_IskeletGardiyan prefabı FBX model, Animator ve köprü ile güncellendi.");
    }

    private static Animator IskeletFbxModeliYerlestir(Transform modelEbeveyn, GameObject fbxAsset)
    {
        return FbxModeliYerlestir(modelEbeveyn, fbxAsset, IskeletModelFbxYolu, "IskeletGardiyan");
    }

    /// <summary>
    /// 4 temel düşman verisini garanti altına alır ve ilgili greybox prefabları
    /// Assets/Prototip/Prefabs altına kaydeder.
    /// </summary>
    private static void DusmanPrefablariniKur(
        Materyaller m,
        GameObject mermiPrefabi,
        out GameObject iskelet,
        out GameObject mahkum,
        out GameObject mantar,
        out GameObject kus)
    {
        EnemyData[] veriler = VeriKurucu.DusmanVerileri();

        EnemyData iskeletVeri = DusmanVerisiBul(veriler, EnemyAttackKind.Sweep, 0);
        EnemyData mahkumVeri = DusmanVerisiBul(veriler, EnemyAttackKind.Single, 1);
        EnemyData mantarVeri = DusmanVerisiBul(veriler, EnemyAttackKind.Slam, 2);
        EnemyData kusVeri = DusmanVerisiBul(veriler, EnemyAttackKind.Spread, 3);

        iskelet = IskeletGardiyanPrefabi(m, iskeletVeri);
        mahkum = ZincirliMahkumPrefabi(m, mahkumVeri, mermiPrefabi);
        mantar = MantarKuluPrefabi(m, mantarVeri);
        kus = DikenKusuPrefabi(m, kusVeri, mermiPrefabi);

        AssetDatabase.SaveAssets();

        // Blender FBX modelleri varsa greybox görseller yerinde FBX + Animator + köprü ile değiştirilir
        // (prefab GUID'leri korunur; uzak düşmanlara kendi mermi prefabları bağlanır).
        UcFbxDusmaniGuncelle();
        GameObject guncel = AssetDatabase.LoadAssetAtPath<GameObject>(MahkumPrefabYolu);
        if (guncel != null) mahkum = guncel;
        guncel = AssetDatabase.LoadAssetAtPath<GameObject>(MantarPrefabYolu);
        if (guncel != null) mantar = guncel;
        guncel = AssetDatabase.LoadAssetAtPath<GameObject>(KusPrefabYolu);
        if (guncel != null) kus = guncel;
    }

    private static EnemyData DusmanVerisiBul(EnemyData[] veriler, EnemyAttackKind bicim, int yedekIndeks)
    {
        if (veriler == null) return null;

        for (int i = 0; i < veriler.Length; i++)
        {
            if (veriler[i] != null && veriler[i].AttackKind == bicim) return veriler[i];
        }

        if (yedekIndeks >= 0 && yedekIndeks < veriler.Length) return veriler[yedekIndeks];
        return null;
    }

    // =====================================================================
    // 1) İskelet Gardiyan — Mahzen yakın dövüş (Sweep)
    // =====================================================================

    private static GameObject IskeletGardiyanPrefabi(Materyaller m, EnemyData veri)
    {
        GameObject kok = new GameObject("Dusman_IskeletGardiyan");

        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = 0.42f;
        carpisma.height = 2.0f;
        carpisma.center = new Vector3(0f, 1.0f, 0f);

        Color tabanRenk = veri != null ? veri.BodyColor : IskeletYedekRenk;
        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(IskeletModelFbxYolu);
        Animator modelAnimator = null;
        float olumGecikmesi = 0f;

        if (fbxAsset != null)
        {
            modelAnimator = IskeletFbxModeliYerlestir(model.transform, fbxAsset);
            olumGecikmesi = IskeletOlumGecikmesi;
        }
        else
        {
            // FBX henüz yoksa yedek ilkel görsellerle kurulur.
            Material kemikMat = Lit("M_Dusman_Iskelet", tabanRenk, 0.25f, tabanRenk * 0.08f);
            Material metalMat = Lit("M_Dusman_IskeletMetal", IskeletMetalRenk, 0.50f, Color.black);

            Kapsul("Govde", model.transform, new Vector3(0f, 0.95f, 0f), new Vector3(0.62f, 0.95f, 0.56f), kemikMat, false);
            Kure("Kafatasi", model.transform, new Vector3(0f, 1.98f, 0.04f), new Vector3(0.44f, 0.46f, 0.44f), kemikMat, false);

            GameObject kilic = Kutu("Kilic", model.transform, new Vector3(0.46f, 1.10f, 0.36f),
                new Vector3(0.09f, 1.18f, 0.15f), metalMat, false);
            kilic.transform.localRotation = Quaternion.Euler(46f, 0f, -8f);

            GameObject kalkan = Kutu("Kalkan", model.transform, new Vector3(-0.44f, 1.32f, 0.14f),
                new Vector3(0.12f, 0.74f, 0.56f), metalMat, false);
            kalkan.transform.localRotation = Quaternion.Euler(0f, 16f, 8f);
        }

        float hiz = veri != null ? veri.MoveSpeed : 3.6f;
        NavMeshAgent ajan = kok.AddComponent<NavMeshAgent>();
        AjanAyarla(ajan, 0.45f, 2.0f, hiz, 1.2f);

        DusmanCaniBagla(kok, model.transform, veri, tabanRenk, YakinUyariGovdeRengi, 2.35f, olumGecikmesi);

        ChaserEnemy yakin = kok.AddComponent<ChaserEnemy>();
        new Baglayici(yakin)
            .Nesne("data", veri)
            .Sayi("moveSpeed", hiz)
            .Sayi("attackRange", veri != null ? veri.AttackRange : 1.9f)
            .Sayi("attackCooldown", veri != null ? veri.AttackCooldown : 1.3f)
            .Uygula();

        if (modelAnimator != null)
        {
            DusmanAnimasyonKoprusu kopru = kok.AddComponent<DusmanAnimasyonKoprusu>();
            new Baglayici(kopru)
                .Nesne("animator", modelAnimator)
                .Uygula();
        }

        CanCubuguEkle(kok.transform, 2.65f, 1.3f, m);

        return PrefabKaydet(kok, "Dusman_IskeletGardiyan");
    }

    // =====================================================================
    // 2) Zincirli Mahkûm — Mahzen menzilli (Single)
    // =====================================================================

    private static GameObject ZincirliMahkumPrefabi(Materyaller m, EnemyData veri, GameObject mermiPrefabi)
    {
        GameObject kok = new GameObject("Dusman_ZincirliMahkum");

        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = 0.48f;
        carpisma.height = 1.85f;
        carpisma.center = new Vector3(0f, 0.925f, 0f);

        Color tabanRenk = veri != null ? veri.BodyColor : MahkumYedekRenk;
        Material govdeMat = Lit("M_Dusman_Mahkum", tabanRenk, 0.22f, tabanRenk * 0.08f);
        Material demirMat = Lit("M_Dusman_MahkumDemir", MahkumDemirRenk, 0.55f, Color.black);

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);

        // Kambur koyu gövde, bileklerde zincir halkaları, elde demir top.
        GameObject govde = Kapsul("Govde", model.transform, new Vector3(0f, 0.88f, 0.08f),
            new Vector3(0.86f, 0.88f, 0.86f), govdeMat, false);
        govde.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);

        Kure("Bas", model.transform, new Vector3(0f, 1.64f, 0.34f), Vector3.one * 0.42f, govdeMat, false);

        Kure("BilekSolZincir1", model.transform, new Vector3(-0.46f, 0.92f, 0.30f), Vector3.one * 0.15f, demirMat, false);
        Kure("BilekSolZincir2", model.transform, new Vector3(-0.34f, 0.84f, 0.36f), Vector3.one * 0.13f, demirMat, false);
        Kure("BilekSagZincir1", model.transform, new Vector3(0.46f, 0.92f, 0.30f), Vector3.one * 0.15f, demirMat, false);
        Kure("BilekSagZincir2", model.transform, new Vector3(0.34f, 0.84f, 0.36f), Vector3.one * 0.13f, demirMat, false);
        Kure("ZincirOrta", model.transform, new Vector3(0.14f, 0.78f, 0.42f), Vector3.one * 0.12f, demirMat, false);

        Kure("DemirTop", model.transform, new Vector3(0.52f, 0.68f, 0.48f), Vector3.one * 0.42f, demirMat, false);

        float hiz = veri != null ? veri.MoveSpeed : 2.8f;
        NavMeshAgent ajan = kok.AddComponent<NavMeshAgent>();
        AjanAyarla(ajan, 0.5f, 1.85f, hiz, 0.1f);

        DusmanCaniBagla(kok, model.transform, veri, tabanRenk, UzakUyariGovdeRengi, 2.15f);

        ShooterEnemy atici = kok.AddComponent<ShooterEnemy>();
        new Baglayici(atici)
            .Nesne("data", veri)
            .Nesne("projectilePrefab", mermiPrefabi)
            .Sayi("moveSpeed", hiz)
            .Sayi("projectileSpeed", veri != null ? veri.ProjectileSpeed : 7f)
            .Sayi("fireInterval", veri != null ? veri.AttackCooldown : 2.2f)
            .Uygula();

        CanCubuguEkle(kok.transform, 2.55f, 1.3f, m);

        return PrefabKaydet(kok, "Dusman_ZincirliMahkum");
    }

    // =====================================================================
    // 3) Mantar Kulu — Çürük Orman yakın dövüş (Slam)
    // =====================================================================

    private static GameObject MantarKuluPrefabi(Materyaller m, EnemyData veri)
    {
        GameObject kok = new GameObject("Dusman_MantarKulu");

        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = 0.72f;
        carpisma.height = 1.75f;
        carpisma.center = new Vector3(0f, 0.875f, 0f);

        Color tabanRenk = veri != null ? veri.BodyColor : MantarSapkaYedekRenk;
        Material govdeMat = Lit("M_Dusman_MantarGovde", MantarGovdeRenk, 0.20f, Color.black);
        Material sapkaMat = Lit("M_Dusman_MantarSapka", tabanRenk, 0.30f, tabanRenk * 0.10f);
        Material benekMat = Lit("M_Dusman_MantarBenek", MantarBenekRenk, 0.35f, Color.black);

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);

        // Geniş kısa açık bej gövde, üstünde büyük yassı mor şapka ve açık benekler.
        Kapsul("Govde", model.transform, new Vector3(0f, 0.62f, 0f), new Vector3(1.12f, 0.62f, 1.12f), govdeMat, false);
        Kure("Sapka", model.transform, new Vector3(0f, 1.32f, 0f), new Vector3(1.85f, 0.68f, 1.85f), sapkaMat, false);

        Kure("Benek1", model.transform, new Vector3(0.42f, 1.56f, 0.34f), new Vector3(0.26f, 0.10f, 0.26f), benekMat, false);
        Kure("Benek2", model.transform, new Vector3(-0.48f, 1.54f, 0.20f), new Vector3(0.22f, 0.09f, 0.22f), benekMat, false);
        Kure("Benek3", model.transform, new Vector3(0.12f, 1.62f, -0.44f), new Vector3(0.28f, 0.10f, 0.28f), benekMat, false);
        Kure("Benek4", model.transform, new Vector3(-0.22f, 1.60f, -0.36f), new Vector3(0.18f, 0.08f, 0.18f), benekMat, false);
        Kure("Benek5", model.transform, new Vector3(0.0f, 1.65f, 0.12f), new Vector3(0.24f, 0.09f, 0.24f), benekMat, false);

        // Ağır cüsse: ajan yarıçapı standart düşmanlardan daha büyük.
        float hiz = veri != null ? veri.MoveSpeed : 2.4f;
        NavMeshAgent ajan = kok.AddComponent<NavMeshAgent>();
        AjanAyarla(ajan, 0.75f, 1.8f, hiz, 1.4f);

        DusmanCaniBagla(kok, model.transform, veri, tabanRenk, YakinUyariGovdeRengi, 2.0f);

        ChaserEnemy yakin = kok.AddComponent<ChaserEnemy>();
        new Baglayici(yakin)
            .Nesne("data", veri)
            .Sayi("moveSpeed", hiz)
            .Sayi("attackRange", veri != null ? veri.AttackRange : 2.8f)
            .Sayi("attackCooldown", veri != null ? veri.AttackCooldown : 2.0f)
            .Uygula();

        CanCubuguEkle(kok.transform, 2.45f, 1.6f, m);

        return PrefabKaydet(kok, "Dusman_MantarKulu");
    }

    // =====================================================================
    // 4) Diken Kuşu — Çürük Orman menzilli (Spread)
    // =====================================================================

    private static GameObject DikenKusuPrefabi(Materyaller m, EnemyData veri, GameObject mermiPrefabi)
    {
        GameObject kok = new GameObject("Dusman_DikenKusu");

        // Kök çarpıştırıcısı süzülen kuşun göğüs hizasını kapsar ki atılan zar rahatça vurabilsin.
        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = 0.45f;
        carpisma.height = 1.8f;
        carpisma.center = new Vector3(0f, 1.0f, 0f);

        Color tabanRenk = veri != null ? veri.BodyColor : KusYedekRenk;
        Material govdeMat = Lit("M_Dusman_DikenKusu", tabanRenk, 0.28f, tabanRenk * 0.08f);
        Material gagaMat = Lit("M_Dusman_DikenKusuGaga", KusGagaRenk, 0.35f, Color.black);

        // Model yerden ~1.2 birim yüksekte başlar.
        GameObject model = ModelKokuOlustur(kok.transform, new Vector3(0f, KusModelYuksekligi, 0f));

        // Küçük küre gövde, iki ince kanat, sivri gaga, kuyrukta dikenler.
        Kure("Govde", model.transform, Vector3.zero, new Vector3(0.64f, 0.54f, 0.74f), govdeMat, false);

        GameObject kanatSol = Kutu("KanatSol", model.transform, new Vector3(-0.62f, 0.08f, -0.02f),
            new Vector3(0.76f, 0.08f, 0.34f), govdeMat, false);
        kanatSol.transform.localRotation = Quaternion.Euler(0f, 10f, 14f);

        GameObject kanatSag = Kutu("KanatSag", model.transform, new Vector3(0.62f, 0.08f, -0.02f),
            new Vector3(0.76f, 0.08f, 0.34f), govdeMat, false);
        kanatSag.transform.localRotation = Quaternion.Euler(0f, -10f, -14f);

        GameObject gaga = Kutu("Gaga", model.transform, new Vector3(0f, -0.02f, 0.44f),
            new Vector3(0.14f, 0.14f, 0.34f), gagaMat, false);
        gaga.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        GameObject dikenOrta = Kutu("KuyrukDikenOrta", model.transform, new Vector3(0f, 0.04f, -0.52f),
            new Vector3(0.09f, 0.09f, 0.44f), gagaMat, false);
        dikenOrta.transform.localRotation = Quaternion.Euler(-12f, 0f, 45f);

        GameObject dikenSol = Kutu("KuyrukDikenSol", model.transform, new Vector3(-0.16f, 0.02f, -0.48f),
            new Vector3(0.08f, 0.08f, 0.36f), gagaMat, false);
        dikenSol.transform.localRotation = Quaternion.Euler(-8f, 24f, 45f);

        GameObject dikenSag = Kutu("KuyrukDikenSag", model.transform, new Vector3(0.16f, 0.02f, -0.48f),
            new Vector3(0.08f, 0.08f, 0.36f), gagaMat, false);
        dikenSag.transform.localRotation = Quaternion.Euler(-8f, -24f, 45f);

        float hiz = veri != null ? veri.MoveSpeed : 4.2f;
        NavMeshAgent ajan = kok.AddComponent<NavMeshAgent>();
        AjanAyarla(ajan, 0.45f, 1.8f, hiz, 0.1f);

        DusmanCaniBagla(kok, model.transform, veri, tabanRenk, UzakUyariGovdeRengi, 2.05f);

        // Model zaten yerden 1.2 birim yüksekte olduğu için ShooterEnemy ek süzülme yüksekliği 0 bağlanır.
        ShooterEnemy atici = kok.AddComponent<ShooterEnemy>();
        new Baglayici(atici)
            .Nesne("data", veri)
            .Nesne("projectilePrefab", mermiPrefabi)
            .Sayi("moveSpeed", hiz)
            .Sayi("projectileSpeed", veri != null ? veri.ProjectileSpeed : 8f)
            .Sayi("fireInterval", veri != null ? veri.AttackCooldown : 2.4f)
            .Sayi("hoverHeight", 0f)
            .Uygula();

        CanCubuguEkle(kok.transform, 2.35f, 1.2f, m);

        return PrefabKaydet(kok, "Dusman_DikenKusu");
    }

    // =====================================================================
    // Ortak Düşman Yardımcıları
    // =====================================================================

    private static GameObject ModelKokuOlustur(Transform ebeveyn, Vector3 yerelKonum)
    {
        GameObject model = new GameObject("Model");
        model.transform.SetParent(ebeveyn, false);
        model.transform.localPosition = yerelKonum;
        return model;
    }

    private static EnemyHealth DusmanCaniBagla(
        GameObject kok,
        Transform model,
        EnemyData veri,
        Color tabanRenk,
        Color uyariRenk,
        float basYuksekligi,
        float olumYokOlmaGecikmesi = 0f)
    {
        Renderer[] modelRendererlari = model.GetComponentsInChildren<Renderer>(true);
        Object[] rendererDizisi = new Object[modelRendererlari.Length];
        for (int i = 0; i < modelRendererlari.Length; i++)
        {
            rendererDizisi[i] = modelRendererlari[i];
        }

        EnemyHealth can = kok.AddComponent<EnemyHealth>();
        new Baglayici(can)
            .TamSayi("maxHealth", veri != null ? veri.MaxHealth : 40)
            .Sayi("headHeight", basYuksekligi)
            .Dizi("bodyRenderers", rendererDizisi)
            .Renk("baseColor", tabanRenk)
            .Renk("telegraphColor", uyariRenk)
            .TamSayi("shardReward", veri != null ? veri.ShardReward : -1)
            .Sayi("deathDestroyDelay", olumYokOlmaGecikmesi)
            .Uygula();

        VurulmaParlamasiGarantile(kok);
        AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Dusman);

        return can;
    }
}
