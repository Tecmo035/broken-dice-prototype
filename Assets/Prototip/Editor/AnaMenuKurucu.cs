using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Ana menü sahnesini koddan kurar, derleme sahne sırasını (AnaMenu → Prototip) ayarlar ve
/// editörde Play'e basıldığında oyunun her zaman ana menüden başlamasını sağlar.
/// </summary>
[InitializeOnLoad]
public static class AnaMenuKurucu
{
    private const string MenuKok = "Zar Prototip/";
    public const string AnaMenuSahneYolu = "Assets/Prototip/Scenes/AnaMenu.unity";
    private const string OyunSahneYolu = "Assets/Prototip/Scenes/Prototip.unity";
    private const string TanrisalZarYolu = "Assets/Prototip/Models/Siginak/TanrisalZar.fbx";
    private const string SiginakVolumeYolu = "Assets/Prototip/Gorsel/Volumes/VP_Siginak.asset";
    private const string SiginakAyarYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Siginak.asset";
    private const string PlayAyarAnahtari = "BrokenDice_AnaMenudenBasla";
    private const string PlayMenuYolu = MenuKok + "Play: Ana Menüden Başla";

    static AnaMenuKurucu()
    {
        // Editör yüklendiğinde Play başlangıç sahnesini tercihe göre ayarla
        EditorApplication.delayCall += PlayBaslangiciniUygula;
    }

    // =====================================================================
    // Ana menü sahnesi
    // =====================================================================

    [MenuItem(MenuKok + "Ana Menü Sahnesi Kur", false, 5)]
    public static void AnaMenuSahnesiKur()
    {
        // Sahneler koddan kurulur; otomasyonu kilitlememek için soru sormadan kaydet
        EditorSceneManager.SaveOpenScenes();
        Scene sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // --- Ortam: siyah, kısık sıcak ortam ışığı (Sığınak havası) ---
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.18f, 0.15f, 0.12f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.03f, 0.025f, 0.02f);
        RenderSettings.fogDensity = 0.035f;

        // --- Tanrısal Zar (sunakla birlikte), parçaları eksik: kırık hâli ---
        GameObject zarKok = new GameObject("TanrisalZar_Menu");
        Transform donen = zarKok.transform;
        Vector3 zarMerkez = new Vector3(0f, 3.3f, 0f);
        GameObject zarFbx = AssetDatabase.LoadAssetAtPath<GameObject>(TanrisalZarYolu);
        if (zarFbx != null)
        {
            GameObject zar = (GameObject)PrefabUtility.InstantiatePrefab(zarFbx, zarKok.transform);
            // FBX kök düğümü eksen dönüşü taşır (bake_space=False); sıfırlanırsa model yan yatar
            zar.transform.localRotation = zarFbx.transform.localRotation;

            Transform pivot = AltNesneBul(zar.transform, "ZarPivot");
            if (pivot != null)
            {
                zarMerkez = pivot.position;
                donen = pivot;
            }

            // Menüde zar kırık görünür: yedi parça yerinde değil
            for (int i = 1; i <= 7; i++)
            {
                Transform parca = AltNesneBul(zar.transform, "Parca_" + i);
                if (parca != null) parca.gameObject.SetActive(false);
            }

            // Animator varsa editör/menü dönüşünü biz yöneteceğimiz için kapat
            Animator animator = zar.GetComponentInChildren<Animator>();
            if (animator != null) animator.enabled = false;
        }
        else
        {
            Debug.LogWarning("[Ana Menü] TanrisalZar.fbx bulunamadı; menü arka planı boş kalacak.");
        }

        // --- Tavan çatlağından inen hüzme (anahtar ışık) ---
        GameObject huzmeGo = new GameObject("TavanCatlagiHuzmesi");
        huzmeGo.transform.position = zarMerkez + new Vector3(1.6f, 11f, 1.2f);
        huzmeGo.transform.rotation = Quaternion.LookRotation(zarMerkez - huzmeGo.transform.position);
        Light huzme = huzmeGo.AddComponent<Light>();
        huzme.type = LightType.Spot;
        huzme.color = new Color(0.86f, 0.82f, 0.74f);
        huzme.intensity = 42f;
        huzme.range = 18f;
        huzme.spotAngle = 30f;
        huzme.innerSpotAngle = 12f;
        huzme.shadows = LightShadows.Soft;

        // Sunağın önünden vuran zayıf sıcak dolgu ışığı (kor turuncu)
        GameObject dolguGo = new GameObject("SicakDolgu");
        dolguGo.transform.position = new Vector3(-2.2f, 1.2f, -2.6f);
        Light dolgu = dolguGo.AddComponent<Light>();
        dolgu.type = LightType.Point;
        dolgu.color = new Color(0.79f, 0.46f, 0.24f);
        dolgu.intensity = 3.5f;
        dolgu.range = 7f;

        // Hüzme içinde süzülen toz (varsa)
        OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);
        if (efektler.huzmeTozu != null)
        {
            GameObject toz = (GameObject)PrefabUtility.InstantiatePrefab(efektler.huzmeTozu);
            toz.transform.position = zarMerkez + new Vector3(0.6f, 2f, 0.4f);
        }

        // --- Son işlem: Sığınak Volume'u ---
        GameObject volGo = new GameObject("SonIslemVolume");
        Volume vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SiginakVolumeYolu);

        // --- Kamera: zarı sağ üçte bire alan alçak açılı perspektif ---
        GameObject camGo = new GameObject("MenuKamerasi");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.fieldOfView = 34f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 80f;
        Vector3 bakisHedefi = zarMerkez + new Vector3(-2.3f, -0.4f, 0f);
        camGo.transform.position = zarMerkez + new Vector3(-5.2f, 0.6f, -10.5f);
        camGo.transform.rotation = Quaternion.LookRotation(bakisHedefi - camGo.transform.position);
        UniversalAdditionalCameraData urp = camGo.AddComponent<UniversalAdditionalCameraData>();
        urp.renderPostProcessing = true;
        camGo.AddComponent<AudioListener>();

        // --- Yeraltı atmosferi: toon shader'ın yükseklik solması ve ortam ayarları Sığınak'a göre ---
        AlanGorselAyari siginakAyari = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(SiginakAyarYolu);
        if (siginakAyari != null)
        {
            GameObject atmosferGo = new GameObject("YeraltiAtmosferi");
            YeraltiAtmosferi atmosfer = atmosferGo.AddComponent<YeraltiAtmosferi>();
            SerializedObject aso = new SerializedObject(atmosfer);
            aso.FindProperty("siginakAyari").objectReferenceValue = siginakAyari;
            aso.FindProperty("baslangicAyari").objectReferenceValue = siginakAyari;
            aso.FindProperty("globalVolume").objectReferenceValue = vol;
            aso.FindProperty("hedefKamera").objectReferenceValue = cam;
            aso.ApplyModifiedPropertiesWithoutUndo();
            atmosfer.Uygula(siginakAyari);
        }
        else
        {
            Debug.LogWarning("[Ana Menü] Sığınak görsel ayarı bulunamadı: " + SiginakAyarYolu);
        }

        // --- Ses yöneticisi (UI sesleri ve Sığınak ambiyansı ana menüde de çalışsın) ---
        SesKurucu.AudioManagerKur();

        // --- Menü yöneticisi ---
        GameObject menuGo = new GameObject("AnaMenu");
        AnaMenu menu = menuGo.AddComponent<AnaMenu>();
        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("donenNesne").objectReferenceValue = donen;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(sahne, AnaMenuSahneYolu);
        DerlemeSahneleriniAyarla();
        PlayBaslangiciniUygula();
        Debug.Log("[Ana Menü] Sahne kuruldu: " + AnaMenuSahneYolu + " (derleme sırası: AnaMenu → Prototip)");
    }

    /// <summary>Derleme sahne listesini AnaMenu (0) ve Prototip (1) olarak ayarlar.</summary>
    public static void DerlemeSahneleriniAyarla()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(AnaMenuSahneYolu) == null)
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(OyunSahneYolu, true) };
            return;
        }

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(AnaMenuSahneYolu, true),
            new EditorBuildSettingsScene(OyunSahneYolu, true)
        };
    }

    // =====================================================================
    // Duraklatma menüsünü mevcut oyun sahnesine ekleme
    // =====================================================================

    [MenuItem(MenuKok + "Duraklatma Menüsünü Oyun Sahnesine Ekle", false, 6)]
    public static void DuraklatmaMenusunuEkle()
    {
        EditorSceneManager.SaveOpenScenes();
        Scene sahne = EditorSceneManager.OpenScene(OyunSahneYolu, OpenSceneMode.Single);

        GameObject yoneticiler = null;
        foreach (GameObject kok in sahne.GetRootGameObjects())
        {
            if (kok.name == "Yoneticiler") yoneticiler = kok;
        }

        if (yoneticiler == null)
        {
            Debug.LogError("[Ana Menü] Oyun sahnesinde 'Yoneticiler' bulunamadı.");
            return;
        }

        if (yoneticiler.GetComponent<DuraklatmaMenusu>() == null)
        {
            DuraklatmaMenusu dm = yoneticiler.AddComponent<DuraklatmaMenusu>();
            SerializedObject so = new SerializedObject(dm);
            so.FindProperty("zindan").objectReferenceValue = yoneticiler.GetComponent<DungeonManager>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(sahne);
        EditorSceneManager.SaveScene(sahne);
        Debug.Log("[Ana Menü] Duraklatma menüsü oyun sahnesine eklendi.");
    }

    // =====================================================================
    // Play başlangıç sahnesi
    // =====================================================================

    [MenuItem(PlayMenuYolu, false, 7)]
    private static void PlayBaslangiciniDegistir()
    {
        EditorPrefs.SetBool(PlayAyarAnahtari, !EditorPrefs.GetBool(PlayAyarAnahtari, true));
        PlayBaslangiciniUygula();
    }

    [MenuItem(PlayMenuYolu, true)]
    private static bool PlayBaslangiciniDogrula()
    {
        Menu.SetChecked(PlayMenuYolu, EditorPrefs.GetBool(PlayAyarAnahtari, true));
        return true;
    }

    /// <summary>Açıksa editörde Play her zaman ana menü sahnesinden başlar.</summary>
    public static void PlayBaslangiciniUygula()
    {
        bool acik = EditorPrefs.GetBool(PlayAyarAnahtari, true);
        SceneAsset anaMenu = AssetDatabase.LoadAssetAtPath<SceneAsset>(AnaMenuSahneYolu);
        EditorSceneManager.playModeStartScene = acik ? anaMenu : null;
    }

    private static Transform AltNesneBul(Transform kok, string ad)
    {
        if (kok.name == ad) return kok;
        foreach (Transform cocuk in kok)
        {
            Transform bulunan = AltNesneBul(cocuk, ad);
            if (bulunan != null) return bulunan;
        }
        return null;
    }
}
