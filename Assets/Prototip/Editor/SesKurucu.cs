using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Ses sistemini koddan kuran editör yardımcısı:
/// - Assets/Prototip/Audio/OyunSesMikseri.mixer varlığını (SFX, Muzik, Ambiyans grupları ve
///   SfxVol, MuzikVol, AmbVol exposed parametreleri) reflection ile oluşturmayı dener;
///   oluşturulamazsa sorunsuz atlar (AudioManager yazılımsal grup hacmi yedeğiyle çalışır).
/// - Sahneye kök AudioManager nesnesi ekler, Imza klasöründeki hazır ses kliplerini ve mikseri bağlar.
/// </summary>
public static class SesKurucu
{
    private const string MenuKok = "Zar Prototip/";
    private const string SesKlasoru = "Assets/Prototip/Audio";
    private const string ImzaKlasoru = SesKlasoru + "/Imza";
    private const string MikserYolu = SesKlasoru + "/OyunSesMikseri.mixer";

    private const string YolZarTikirti = ImzaKlasoru + "/SFX_ZarTikirti.mp3";
    private static readonly string[] YollarZarAtisVaryasyon =
    {
        ImzaKlasoru + "/ZarAtis_v2.mp3",
        ImzaKlasoru + "/ZarAtis_v3.mp3",
        ImzaKlasoru + "/ZarAtis_v4.mp3"
    };
    private const string YolZarCatlama =ImzaKlasoru + "/SFX_ZarCatlama.mp3";
    private const string YolKritik = ImzaKlasoru + "/SFX_Kritik.mp3";
    private const string YolKombo = ImzaKlasoru + "/SFX_Kombo.mp3";
    private const string YolKirintiToplama = ImzaKlasoru + "/SFX_KirintiToplama.mp3";
    private const string YolSiginagaDonus = ImzaKlasoru + "/SFX_SiginagaDonus.mp3";
    private const string YolBossGiris = ImzaKlasoru + "/SFX_BossGiris.mp3";
    private const string YolAmbiyansOrman = ImzaKlasoru + "/AMB_Orman.mp3";

    private const string AnaMenuSahneYolu = "Assets/Prototip/Scenes/AnaMenu.unity";
    private const string OyunSahneYolu = "Assets/Prototip/Scenes/Prototip.unity";

    /// <summary>
    /// Aktif sahneye kök AudioManager nesnesini ekler (varsa günceller), Imza kliplerini ve
    /// varsa AudioMixer gruplarını SerializedObject üzerinden bağlar.
    /// </summary>
    public static AudioManager AudioManagerKur()
    {
        AudioMixer mikser = MikserGarantile();
        // Exposed parametreler açılamadıysa mikser atanmaz: AudioManager AudioSource hacim çarpanlarıyla çalışır
        // (olmayan parametreye SetFloat her çağrıda konsola hata yazar).
        string mikserDosyasi = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), MikserYolu);
        if (mikser != null && (!System.IO.File.Exists(mikserDosyasi)
            || !System.IO.File.ReadAllText(mikserDosyasi).Contains(AudioManager.SfxMikserParametresi)))
        {
            Debug.LogWarning("[Ses Kurucu] Mikser parametreleri açılamadı; hacim çarpanı yedeği kullanılacak.");
            mikser = null;
        }
        AudioMixerGroup sfxGrubu = GrupBul(mikser, "SFX");
        AudioMixerGroup muzikGrubu = GrupBul(mikser, "Muzik");
        AudioMixerGroup ambiyansGrubu = GrupBul(mikser, "Ambiyans");

        AudioManager mevcut = UnityEngine.Object.FindFirstObjectByType<AudioManager>();
        GameObject kok;
        if (mevcut != null)
        {
            kok = mevcut.gameObject;
            // DontDestroyOnLoad yalnızca kök nesnelerde sorunsuz çalışır
            if (kok.transform.parent != null) kok.transform.SetParent(null, false);
        }
        else
        {
            kok = new GameObject("AudioManager");
            mevcut = kok.AddComponent<AudioManager>();
        }

        SerializedObject so = new SerializedObject(mevcut);
        ReferansAta(so, "sesMikseri", mikser);
        ReferansAta(so, "sfxGrubu", sfxGrubu);
        ReferansAta(so, "muzikGrubu", muzikGrubu);
        ReferansAta(so, "ambiyansGrubu", ambiyansGrubu);

        ReferansAta(so, "imzaZarTikirti", AssetDatabase.LoadAssetAtPath<AudioClip>(YolZarTikirti));
        // Zar fırlatma ek varyasyonları (ZarAtis_v2..v4): AudioManager bunlar ve imzaZarTikirti arasından rastgele seçer
        SerializedProperty varyasyonlar = so.FindProperty("zarAtisVaryasyonlari");
        if (varyasyonlar != null)
        {
            varyasyonlar.arraySize = YollarZarAtisVaryasyon.Length;
            for (int i = 0; i < YollarZarAtisVaryasyon.Length; i++)
                varyasyonlar.GetArrayElementAtIndex(i).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>(YollarZarAtisVaryasyon[i]);
        }
        ReferansAta(so, "imzaZarCatlama", AssetDatabase.LoadAssetAtPath<AudioClip>(YolZarCatlama));
        ReferansAta(so, "imzaKritik", AssetDatabase.LoadAssetAtPath<AudioClip>(YolKritik));
        ReferansAta(so, "imzaKombo", AssetDatabase.LoadAssetAtPath<AudioClip>(YolKombo));
        ReferansAta(so, "imzaKirintiToplama", AssetDatabase.LoadAssetAtPath<AudioClip>(YolKirintiToplama));
        ReferansAta(so, "imzaSiginagaDonus", AssetDatabase.LoadAssetAtPath<AudioClip>(YolSiginagaDonus));
        ReferansAta(so, "imzaBossGiris", AssetDatabase.LoadAssetAtPath<AudioClip>(YolBossGiris));
        ReferansAta(so, "imzaAmbiyansOrman", AssetDatabase.LoadAssetAtPath<AudioClip>(YolAmbiyansOrman));
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(mevcut);
        return mevcut;
    }

    /// <summary>
    /// AudioMixer varlığını yükler; yoksa UnityEditor.Audio iç API'sini reflection ile kullanarak
    /// SFX/Muzik/Ambiyans grupları ve SfxVol/MuzikVol/AmbVol exposed parametreleriyle oluşturur.
    /// Başarısız olursa null döner ve AudioManager yazılımsal grup hacmi yedeğini kullanır.
    /// </summary>
    public static AudioMixer MikserGarantile()
    {
        AudioMixer mevcut = AssetDatabase.LoadAssetAtPath<AudioMixer>(MikserYolu);
        if (mevcut != null) return mevcut;

        KlasorGarantile(SesKlasoru);

        try
        {
            Assembly editorAsm = typeof(Editor).Assembly;
            Type controllerTipi = editorAsm.GetType("UnityEditor.Audio.AudioMixerController");
            Type grupTipi = editorAsm.GetType("UnityEditor.Audio.AudioMixerGroupController");

            if (controllerTipi == null || grupTipi == null)
            {
                Debug.Log("[Ses Kurucu] İç AudioMixerController API'sine erişilemedi; yazılımsal grup hacmi yedeği kullanılacak.");
                return null;
            }

            MethodInfo olustur = controllerTipi.GetMethod(
                "CreateMixerControllerAtPath",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[] { typeof(string) },
                null);

            if (olustur == null)
            {
                Debug.Log("[Ses Kurucu] CreateMixerControllerAtPath bulunamadı; yazılımsal grup hacmi yedeği kullanılacak.");
                return null;
            }

            object controller = olustur.Invoke(null, new object[] { MikserYolu });
            if (controller == null) return null;

            PropertyInfo masterProp = controllerTipi.GetProperty("masterGroup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            object masterGrup = masterProp != null ? masterProp.GetValue(controller, null) : null;

            if (masterGrup != null)
            {
                GrupEkleVeParametreAc(controllerTipi, grupTipi, controller, masterGrup, "SFX", AudioManager.SfxMikserParametresi);
                GrupEkleVeParametreAc(controllerTipi, grupTipi, controller, masterGrup, "Muzik", AudioManager.MuzikMikserParametresi);
                GrupEkleVeParametreAc(controllerTipi, grupTipi, controller, masterGrup, "Ambiyans", AudioManager.AmbiyansMikserParametresi);
            }

            if (controller is UnityEngine.Object uo) EditorUtility.SetDirty(uo);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            AudioMixer yuklenen = AssetDatabase.LoadAssetAtPath<AudioMixer>(MikserYolu);
            if (yuklenen != null)
            {
                Debug.Log("[Ses Kurucu] AudioMixer oluşturuldu: " + MikserYolu);
            }
            return yuklenen;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Ses Kurucu] AudioMixer otomatik oluşturulamadı (yazılımsal yedek etkin): " + ex.Message);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(MikserYolu);
        }
    }

    [MenuItem(MenuKok + "Ses Sistemini Sahnelerde Güncelle", false, 8)]
    public static void SahnelerdeSesGuncelle()
    {
        EditorSceneManager.SaveOpenScenes();
        SahneGuncelle(AnaMenuSahneYolu, false);
        SahneGuncelle(OyunSahneYolu, true);
        AssetDatabase.SaveAssets();
        Debug.Log("[Ses Kurucu] AnaMenu ve Prototip sahnelerinde AudioManager güncellendi.");
    }

    private static void SahneGuncelle(string sahneYolu, bool kameraDinleyiciKontrol)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(sahneYolu) == null) return;

        Scene sahne = EditorSceneManager.OpenScene(sahneYolu, OpenSceneMode.Single);
        AudioManagerKur();

        if (kameraDinleyiciKontrol && UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null)
        {
            Camera cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam != null) cam.gameObject.AddComponent<AudioListener>();
        }

        EditorSceneManager.MarkSceneDirty(sahne);
        EditorSceneManager.SaveScene(sahne);
    }

    private static void GrupEkleVeParametreAc(
        Type controllerTipi,
        Type grupTipi,
        object controller,
        object masterGrup,
        string grupAdi,
        string exposedAd)
    {
        MethodInfo yeniGrup = controllerTipi.GetMethod(
            "CreateNewGroup",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(string), typeof(bool) },
            null);

        MethodInfo ekle = controllerTipi.GetMethod(
            "AddChildToParent",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        if (yeniGrup == null || ekle == null) return;

        object grup = yeniGrup.Invoke(controller, new object[] { grupAdi, false });
        if (grup == null) return;

        ekle.Invoke(controller, new[] { grup, masterGrup });

        // Grup ses düzeyini exposed parametre olarak aç ve adını ayarla
        MethodInfo guidAl = grupTipi.GetMethod("GetGUIDForVolume", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        MethodInfo exposeEt = controllerTipi.GetMethod("ExposeParameter", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        PropertyInfo exposedProp = controllerTipi.GetProperty("exposedParameters", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        if (guidAl == null || exposeEt == null || exposedProp == null) return;

        object guid = guidAl.Invoke(grup, null);
        if (guid == null) return;

        // ExposeParameter(AudioMixerController, GUID) veya ExposeParameter(GUID) imzasına uy
        ParameterInfo[] pBilgi = exposeEt.GetParameters();
        if (pBilgi.Length == 1)
        {
            exposeEt.Invoke(controller, new[] { guid });
        }
        else if (pBilgi.Length == 2)
        {
            exposeEt.Invoke(controller, new[] { guid, exposedAd });
        }

        Array dizi = exposedProp.GetValue(controller, null) as Array;
        if (dizi == null || dizi.Length == 0) return;

        int son = dizi.Length - 1;
        object oge = dizi.GetValue(son);
        if (oge == null) return;

        Type ogeTipi = oge.GetType();
        FieldInfo adAlani = ogeTipi.GetField("name", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        if (adAlani != null)
        {
            adAlani.SetValue(oge, exposedAd);
            dizi.SetValue(oge, son);
            exposedProp.SetValue(controller, dizi, null);
        }
    }

    private static AudioMixerGroup GrupBul(AudioMixer mikser, string grupAdi)
    {
        if (mikser == null || string.IsNullOrEmpty(grupAdi)) return null;
        AudioMixerGroup[] gruplar = mikser.FindMatchingGroups(grupAdi);
        return gruplar != null && gruplar.Length > 0 ? gruplar[0] : null;
    }

    private static void ReferansAta(SerializedObject so, string alan, UnityEngine.Object deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.objectReferenceValue = deger;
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
