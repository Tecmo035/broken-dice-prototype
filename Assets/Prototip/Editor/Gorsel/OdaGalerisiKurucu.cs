using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Çizim odalarının giydirme, tema, kapı, tehlike, ışık bütçesi ve NavMesh uyumunu
/// doğrulamak için 6 örnek odayı (1C Mahzen, 2B Orman, 3D Ortak-Mahzen, 5E Ortak-Orman,
/// E1, B2) boş bir sahneye kurup Assets/Prototip/Scenes/OdaGalerisi.unity olarak kaydeder.
/// </summary>
public static class OdaGalerisiKurucu
{
    private const string MenuKok = "Zar Prototip/Görsel/";
    private const string SahneYolu = "Assets/Prototip/Scenes/OdaGalerisi.unity";
    private const string CizimKlasoru = "Assets/Prototip/Data/Odalar/Cizim/";

    private const string AyarMahzenYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Mahzen.asset";
    private const string AyarOrmanYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Orman.asset";
    private const string AyarSiginakYolu = "Assets/Prototip/Gorsel/Ayarlar/Ayar_Siginak.asset";

    private const float GaleriAraligi = 140f;
    private const float KameraPitch = 50f;
    private const float KameraYaw = 45f;
    private const float KameraMesafe = 32f;
    private const float VarsayilanOrthoBoyut = 9f;

    private readonly struct GaleriOrnegi
    {
        public readonly string OdaId;
        public readonly int Diyar;
        public readonly Vector3 Konum;

        public GaleriOrnegi(string odaId, int diyar, Vector3 konum)
        {
            OdaId = odaId;
            Diyar = diyar;
            Konum = konum;
        }
    }

    // 6 örnek oda: üst sırada (Z = 0) Mahzen örnekleri, alt sırada (Z = -140) Orman örnekleri.
    private static readonly GaleriOrnegi[] Ornekler =
    {
        new GaleriOrnegi("1C", 0, new Vector3(0f, 0f, 0f)),
        new GaleriOrnegi("3D", 0, new Vector3(GaleriAraligi, 0f, 0f)),
        new GaleriOrnegi("E1", 0, new Vector3(GaleriAraligi * 2f, 0f, 0f)),
        new GaleriOrnegi("2B", 1, new Vector3(0f, 0f, -GaleriAraligi)),
        new GaleriOrnegi("5E", 1, new Vector3(GaleriAraligi, 0f, -GaleriAraligi)),
        new GaleriOrnegi("B2", 1, new Vector3(GaleriAraligi * 2f, 0f, -GaleriAraligi))
    };

    [MenuItem(MenuKok + "Oda Galerisi Kur", false, 225)]
    public static void OdaGalerisiKur()
    {
        // Dialog açmadan mevcut açık sahneleri kaydet ve yeni boş sahne aç.
        EditorSceneManager.SaveOpenScenes();
        Scene sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Eski odaları _Eski altına taşı ve çizim oda varlıklarının hazır olduğundan emin ol.
        VeriKurucu.CizimOdaDuzenleri();
        GorselKurucu.VarliklariGuncelle();
        GorselKurucu.OyuncuMalzemesiGarantile();
        OyuncuModelKurucu.TumAnimatorControllerlariKur();
        OrtamEfektKurucu.EfektleriGarantile(false);

        AlanGorselAyari ayarMahzen = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarMahzenYolu);
        AlanGorselAyari ayarOrman = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarOrmanYolu);
        AlanGorselAyari ayarSiginak = AssetDatabase.LoadAssetAtPath<AlanGorselAyari>(AyarSiginakYolu);
        DekorKiti kitMahzen = DekorKitiTarayici.KitYukleVeyaTara("Mahzen", false);
        DekorKiti kitOrman = DekorKitiTarayici.KitYukleVeyaTara("Orman", false);

        GameObject ortamKok = new GameObject("Ortam");
        GameObject dekorKok = new GameObject("OdaDekorlari");
        GameObject kapiKok = new GameObject("Kapilar");
        GameObject isikKok = new GameObject("Isiklar");
        GameObject odaKok = new GameObject("Odalar");

        int kurulanOda = 0;
        int toplamNoktaIsik = 0;
        int maksNoktaIsik = 0;

        for (int i = 0; i < Ornekler.Length; i++)
        {
            GaleriOrnegi ornek = Ornekler[i];
            string yol = CizimKlasoru + "Oda_" + ornek.OdaId + ".asset";
            RoomLayoutData duzen = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(yol);
            if (duzen == null)
            {
                Debug.LogWarning("[Oda Galerisi] Oda düzeni bulunamadı: " + yol);
                continue;
            }

            DekorKiti kit = ornek.Diyar == 1 ? kitOrman : kitMahzen;
            AlanGorselAyari ayar = ornek.Diyar == 1 ? ayarOrman : ayarMahzen;

            DungeonRoom oda = PrototipSahneKurucu.TekCizimOdasiKur(
                duzen, ornek.Diyar, ornek.Konum, kit, ayar,
                ortamKok.transform, dekorKok.transform, kapiKok.transform,
                isikKok.transform, odaKok.transform, false);

            if (oda != null)
            {
                kurulanOda++;
                Transform odaDekoru = dekorKok.transform.Find(oda.name);
                if (odaDekoru != null)
                {
                    int odaIsik = NoktaIsikSayisi(odaDekoru);
                    toplamNoktaIsik += odaIsik;
                    if (odaIsik > maksNoktaIsik) maksNoktaIsik = odaIsik;
                }
            }
        }

        // NavMeshSurface yalnızca Ortam altındaki Zemin + OyunAlaniDekor + eşik zeminini pişirir.
        NavMeshSurface yuzey = ortamKok.AddComponent<NavMeshSurface>();
        yuzey.collectObjects = CollectObjects.Children;
        yuzey.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        yuzey.defaultArea = 0;
        yuzey.layerMask = ~0;
        yuzey.BuildNavMesh();

        // Yönlü ışık
        GameObject yonluGo = new GameObject("YonluIsik");
        yonluGo.transform.SetParent(isikKok.transform, false);
        yonluGo.transform.SetPositionAndRotation(new Vector3(0f, 16f, 0f), Quaternion.Euler(50f, -30f, 0f));
        Light yonluIsik = yonluGo.AddComponent<Light>();
        yonluIsik.type = LightType.Directional;
        yonluIsik.shadows = LightShadows.Soft;

        // Global Volume ve YeraltiAtmosferi
        GameObject volGo = new GameObject("YeraltiVolume");
        volGo.transform.SetParent(isikKok.transform, false);
        Volume globalVolume = volGo.AddComponent<Volume>();
        globalVolume.isGlobal = true;
        globalVolume.priority = 1f;

        GameObject atmosferGo = new GameObject("YeraltiAtmosferi");
        YeraltiAtmosferi atmosfer = atmosferGo.AddComponent<YeraltiAtmosferi>();

        // İzometrik kamera (pitch 50°, yaw 45°, ortho size 9; başlangıçta 1C Mahzen odaklı)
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

        Quaternion bakis = Quaternion.Euler(KameraPitch, KameraYaw, 0f);
        cam.transform.SetPositionAndRotation(Vector3.zero - bakis * Vector3.forward * KameraMesafe, bakis);

        SerializedObject so = new SerializedObject(atmosfer);
        so.FindProperty("siginakAyari").objectReferenceValue = ayarSiginak;
        so.FindProperty("mahzenAyari").objectReferenceValue = ayarMahzen;
        so.FindProperty("ormanAyari").objectReferenceValue = ayarOrman;
        so.FindProperty("baslangicAyari").objectReferenceValue = ayarMahzen;
        so.FindProperty("globalVolume").objectReferenceValue = globalVolume;
        so.FindProperty("hedefKamera").objectReferenceValue = cam;
        so.FindProperty("yonluIsik").objectReferenceValue = yonluIsik;
        so.ApplyModifiedPropertiesWithoutUndo();

        if (ayarMahzen != null) atmosfer.Uygula(ayarMahzen);

        int toplamRenderer = ortamKok.GetComponentsInChildren<Renderer>(true).Length
            + dekorKok.GetComponentsInChildren<Renderer>(true).Length
            + kapiKok.GetComponentsInChildren<Renderer>(true).Length;

        KlasorGarantile(Path.GetDirectoryName(SahneYolu).Replace('\\', '/'));
        EditorSceneManager.MarkSceneDirty(sahne);
        EditorSceneManager.SaveScene(sahne, SahneYolu);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[Oda Galerisi] Sahne kaydedildi: " + SahneYolu
            + " | Kurulan oda: " + kurulanOda
            + " | Nokta ışık: " + toplamNoktaIsik + " (oda başı maks: " + maksNoktaIsik + ")"
            + " | Toplam Renderer: " + toplamRenderer);
    }

    private static int NoktaIsikSayisi(Transform kok)
    {
        Light[] isiklar = kok.GetComponentsInChildren<Light>(true);
        int sayac = 0;
        for (int i = 0; i < isiklar.Length; i++)
        {
            if (isiklar[i] != null && isiklar[i].type == LightType.Point) sayac++;
        }
        return sayac;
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
