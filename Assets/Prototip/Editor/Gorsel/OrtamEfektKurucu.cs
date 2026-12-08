using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Mahzen ve Çürük Orman için URP Particles Unlit malzemelerini,
/// prosedürel yumuşak parçacık dokularını, su/hüzme malzemelerini ve
/// tüm ortam parçacık prefablarını koddan üretip kaydeder.
/// </summary>
public static class OrtamEfektKurucu
{
    private const string MenuKok = "Zar Prototip/Görsel/";
    public const string EfektKlasoru = "Assets/Prototip/Gorsel/Efektler";
    private const string EfektMalzemeKlasoru = EfektKlasoru + "/Materials";
    private const string GorselMalzemeKlasoru = "Assets/Prototip/Gorsel/Materials";

    private const string YumusakNoktaYolu = EfektKlasoru + "/Doku_YumusakNokta.png";
    private const string SuHalkasiYolu = EfektKlasoru + "/Doku_SuHalkasi.png";

    /// <summary>Tüm ortam parçacık prefabları ve özel ortam malzemelerini toplu tutar.</summary>
    public struct EfektSeti
    {
        public GameObject mahzenMesaleAlevi;
        public GameObject mahzenHavadaToz;
        public GameObject mahzenTavanTozu;
        public GameObject mahzenUcurumSisi;
        public GameObject mahzenSuDamlasi;

        public GameObject ormanAtesBocegi;
        public GameObject ormanBataklikSisi;
        public GameObject ormanMantarSporu;
        public GameObject ormanZehirliKabarcik;

        public GameObject huzmeTozu;

        public Material suOrmanMalzeme;
        public Material huzmeMahzenMalzeme;
        public Material huzmeOrmanMalzeme;
        public Material dipsizTabanMahzenMalzeme;
        public Material dipsizTabanOrmanMalzeme;
    }

    [MenuItem(MenuKok + "Ortam Efektlerini Kur", false, 210)]
    public static void OrtamEfektleriniKurMenu()
    {
        EfektleriGarantile(true);
        Debug.Log("[Ortam Efekt Kurucu] Tüm Mahzen/Orman parçacık prefabları ve su/hüzme malzemeleri oluşturuldu: " + EfektKlasoru);
    }

    /// <summary>
    /// Efekt prefabları ve malzemeleri eksikse (veya zorlaYenile true ise) oluşturur
    /// ve kullanıma hazır referans setini döner.
    /// </summary>
    public static EfektSeti EfektleriGarantile(bool zorlaYenile = false)
    {
        KlasorGarantile(EfektKlasoru);
        KlasorGarantile(EfektMalzemeKlasoru);
        KlasorGarantile(GorselMalzemeKlasoru);

        Texture2D yumusakNokta = YumusakNoktaDokusuGarantile(zorlaYenile);
        Texture2D suHalkasi = SuHalkasiDokusuGarantile(zorlaYenile);

        Material matToplamali = ParcacikMalzemesiKur("M_Parcacik_Toplamali_Parlak", yumusakNokta, true, zorlaYenile);
        Material matAlfa = ParcacikMalzemesiKur("M_Parcacik_Alfa_Yumusak", yumusakNokta, false, zorlaYenile);
        Material matHalka = ParcacikMalzemesiKur("M_Parcacik_Alfa_Halka", suHalkasi, false, zorlaYenile);

        EfektSeti set = new EfektSeti
        {
            mahzenMesaleAlevi = PrefabGarantile("Efekt_Mahzen_MesaleAlevi", zorlaYenile,
                () => MahzenMesaleAleviKur(matToplamali)),
            mahzenHavadaToz = PrefabGarantile("Efekt_Mahzen_HavadaToz", zorlaYenile,
                () => MahzenHavadaTozKur(matAlfa)),
            mahzenTavanTozu = PrefabGarantile("Efekt_Mahzen_TavanTozu", zorlaYenile,
                () => MahzenTavanTozuKur(matAlfa)),
            mahzenUcurumSisi = PrefabGarantile("Efekt_Mahzen_UcurumSisi", zorlaYenile,
                () => MahzenUcurumSisiKur(matAlfa)),
            mahzenSuDamlasi = PrefabGarantile("Efekt_Mahzen_SuDamlasi", zorlaYenile,
                () => MahzenSuDamlasiKur(matAlfa, matHalka)),

            ormanAtesBocegi = PrefabGarantile("Efekt_Orman_AtesBocegi", zorlaYenile,
                () => OrmanAtesBocegiKur(matToplamali)),
            ormanBataklikSisi = PrefabGarantile("Efekt_Orman_BataklikSisi", zorlaYenile,
                () => OrmanBataklikSisiKur(matAlfa)),
            ormanMantarSporu = PrefabGarantile("Efekt_Orman_MantarSporu", zorlaYenile,
                () => OrmanMantarSporuKur(matAlfa)),
            ormanZehirliKabarcik = PrefabGarantile("Efekt_Orman_ZehirliKabarcik", zorlaYenile,
                () => OrmanZehirliKabarcikKur(matAlfa)),

            huzmeTozu = PrefabGarantile("Efekt_HuzmeTozu", zorlaYenile,
                () => HuzmeTozuKur(matAlfa)),

            suOrmanMalzeme = OrmanSuMalzemesiGarantile(zorlaYenile),
            huzmeMahzenMalzeme = IsikHuzmesiMalzemesiGarantile(
                "M_IsikHuzmesi_Mahzen", new Color(0.60f, 0.78f, 0.88f, 0.07f), zorlaYenile),
            huzmeOrmanMalzeme = IsikHuzmesiMalzemesiGarantile(
                "M_IsikHuzmesi_Orman", new Color(0.58f, 0.80f, 0.54f, 0.065f), zorlaYenile),
            dipsizTabanMahzenMalzeme = DipsizTabanMalzemesiGarantile(
                "M_DipsizTaban_Mahzen", new Color(0.024f, 0.031f, 0.043f, 1f), zorlaYenile),
            dipsizTabanOrmanMalzeme = DipsizTabanMalzemesiGarantile(
                "M_DipsizTaban_Orman", new Color(0.031f, 0.024f, 0.047f, 1f), zorlaYenile)
        };

        AssetDatabase.SaveAssets();
        return set;
    }

    // =========================================================================
    // Mahzen Parçacık Prefabları
    // =========================================================================

    private static GameObject MahzenMesaleAleviKur(Material matToplamali)
    {
        GameObject kok = new GameObject("Efekt_Mahzen_MesaleAlevi");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        // Yeşil meşale alevi (#4FD68A, hafif HDR ile yalnızca vurgu bloom'a girer)
        Color alevHdr = new Color(0.31f * 1.45f, 0.84f * 1.45f, 0.54f * 1.45f, 1f);
        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 2f;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.58f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        ana.startColor = new ParticleSystem.MinMaxGradient(alevHdr);
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(-0.22f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = 40;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 18f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Cone;
        sekil.angle = 12f;
        sekil.radius = 0.08f;
        sekil.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient3(
            new Color(0.75f, 1.0f, 0.86f), 0.9f,
            new Color(0.31f, 0.84f, 0.54f), 0.75f,
            new Color(0.08f, 0.30f, 0.22f), 0f));

        ParticleSystem.SizeOverLifetimeModule boyut = ps.sizeOverLifetime;
        boyut.enabled = true;
        boyut.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.9f, 1f, 0.12f));

        ParcacikRendererAyarla(kok, matToplamali);

        // Az sayıda yükselen yeşil kıvılcım
        GameObject kivilcimGo = new GameObject("Kivilcim");
        kivilcimGo.transform.SetParent(kok.transform, false);
        ParticleSystem kps = kivilcimGo.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule kana = kps.main;
        kana.loop = true;
        kana.duration = 2f;
        kana.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
        kana.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.55f);
        kana.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.075f);
        kana.startColor = new ParticleSystem.MinMaxGradient(new Color(0.60f * 1.8f, 1.0f * 1.8f, 0.76f * 1.8f, 1f));
        kana.gravityModifier = new ParticleSystem.MinMaxCurve(-0.12f);
        kana.simulationSpace = ParticleSystemSimulationSpace.World;
        kana.maxParticles = 16;

        ParticleSystem.EmissionModule kem = kps.emission;
        kem.rateOverTime = 4.5f;

        ParticleSystem.ShapeModule ksekil = kps.shape;
        ksekil.shapeType = ParticleSystemShapeType.Cone;
        ksekil.angle = 24f;
        ksekil.radius = 0.10f;
        ksekil.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.NoiseModule kgurultu = kps.noise;
        kgurultu.enabled = true;
        kgurultu.strength = 0.35f;
        kgurultu.frequency = 1.6f;

        ParticleSystem.ColorOverLifetimeModule krenk = kps.colorOverLifetime;
        krenk.enabled = true;
        krenk.color = new ParticleSystem.MinMaxGradient(Gradient2(Color.white, 1f, new Color(0.31f, 0.84f, 0.54f), 0f));

        ParcacikRendererAyarla(kivilcimGo, matToplamali);
        return kok;
    }

    private static GameObject MahzenHavadaTozKur(Material matAlfa)
    {
        GameObject kok = new GameObject("Efekt_Mahzen_HavadaToz");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 10f;
        ana.prewarm = true;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        ana.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.62f, 0.60f, 0.32f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(0.005f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = 60;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 6f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Box;
        sekil.scale = new Vector3(16f, 4.5f, 16f);

        ParticleSystem.NoiseModule gurultu = ps.noise;
        gurultu.enabled = true;
        gurultu.strength = 0.16f;
        gurultu.frequency = 0.35f;

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient3(
            Color.white, 0f, Color.white, 0.8f, Color.white, 0f));

        ParcacikRendererAyarla(kok, matAlfa);
        return kok;
    }

    private static GameObject MahzenTavanTozuKur(Material matAlfa)
    {
        GameObject kok = new GameObject("Efekt_Mahzen_TavanTozu");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        // Seyrek tavandan dökülen toz ve minik taş kırıntısı (uzun aralıklı)
        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 7.5f;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.4f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        ana.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.32f, 0.36f, 0.38f, 0.55f),
            new Color(0.45f, 0.50f, 0.48f, 0.42f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(0.55f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = 24;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[]
        {
            new ParticleSystem.Burst(0.5f, 4, 9, 1, 7.5f)
        });

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Circle;
        sekil.radius = 0.45f;
        sekil.rotation = new Vector3(90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient2(Color.white, 0.75f, Color.white, 0f));

        ParcacikRendererAyarla(kok, matAlfa);
        return kok;
    }

    private static GameObject MahzenUcurumSisiKur(Material matAlfa)
    {
        GameObject kok = new GameObject("Efekt_Mahzen_UcurumSisi");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        // Uçurumdan yavaşça yükselen soğuk mavi-gri sis (bloom yok)
        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 8f;
        ana.prewarm = true;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 8.0f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
        ana.startSize = new ParticleSystem.MinMaxCurve(2.2f, 4.0f);
        ana.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ana.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.20f, 0.27f, 0.34f, 0.24f),
            new Color(0.28f, 0.35f, 0.40f, 0.18f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(-0.02f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = 36;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 3.8f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Box;
        sekil.scale = new Vector3(4.5f, 0.8f, 4.5f);
        sekil.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient3(
            Color.white, 0f, Color.white, 0.85f, Color.white, 0f));

        ParticleSystem.SizeOverLifetimeModule boyut = ps.sizeOverLifetime;
        boyut.enabled = true;
        boyut.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 1.35f));

        ParcacikRendererAyarla(kok, matAlfa);
        return kok;
    }

    private static GameObject MahzenSuDamlasiKur(Material matAlfa, Material matHalka)
    {
        GameObject kok = new GameObject("Efekt_Mahzen_SuDamlasi");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        // Yukarıdan düşen damla (Y=5.2 -> Y=0 yaklaşık 1.05 sn)
        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 3.6f;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(1.04f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.2f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.10f);
        ana.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.74f, 0.78f, 0.70f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(0.95f);
        ana.simulationSpace = ParticleSystemSimulationSpace.Local;
        ana.maxParticles = 6;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 1) });

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.SingleSidedEdge;
        sekil.radius = 0.05f;
        sekil.position = new Vector3(0f, 5.2f, 0f);

        ParticleSystemRenderer pr = ParcacikRendererAyarla(kok, matAlfa);
        pr.renderMode = ParticleSystemRenderMode.Stretch;
        pr.lengthScale = 2.6f;
        pr.velocityScale = 0.06f;

        // Yerde minik genişleyen su halkası (damla inişiyle eşzamanlı, Y=0.04)
        GameObject halkaGo = new GameObject("YerHalkasi");
        halkaGo.transform.SetParent(kok.transform, false);
        halkaGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        ParticleSystem hps = halkaGo.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule hana = hps.main;
        hana.loop = true;
        hana.duration = 3.6f;
        hana.startLifetime = new ParticleSystem.MinMaxCurve(0.55f);
        hana.startSpeed = new ParticleSystem.MinMaxCurve(0f);
        hana.startSize = new ParticleSystem.MinMaxCurve(0.52f);
        hana.startColor = new ParticleSystem.MinMaxGradient(new Color(0.52f, 0.74f, 0.76f, 0.55f));
        hana.simulationSpace = ParticleSystemSimulationSpace.Local;
        hana.maxParticles = 4;

        ParticleSystem.EmissionModule hem = hps.emission;
        hem.rateOverTime = 0f;
        hem.SetBursts(new[] { new ParticleSystem.Burst(1.04f, 1) });

        ParticleSystem.ShapeModule hsekil = hps.shape;
        hsekil.enabled = false;

        ParticleSystem.SizeOverLifetimeModule hboyut = hps.sizeOverLifetime;
        hboyut.enabled = true;
        hboyut.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.15f, 1f, 1.0f));

        ParticleSystem.ColorOverLifetimeModule hrenk = hps.colorOverLifetime;
        hrenk.enabled = true;
        hrenk.color = new ParticleSystem.MinMaxGradient(Gradient2(Color.white, 0.7f, Color.white, 0f));

        ParticleSystemRenderer hpr = ParcacikRendererAyarla(halkaGo, matHalka);
        hpr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;

        return kok;
    }

    // =========================================================================
    // Çürük Orman Parçacık Prefabları
    // =========================================================================

    private static GameObject OrmanAtesBocegiKur(Material matToplamali)
    {
        GameObject kok = new GameObject("Efekt_Orman_AtesBocegi");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        // Yavaş süzülen çürük sarısı (#B4A84A) parlak ateş böcekleri (HDR bloom'a girer)
        Color sariHdr = new Color(0.706f * 1.75f, 0.659f * 1.75f, 0.290f * 1.75f, 1f);
        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 10f;
        ana.prewarm = true;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.16f);
        ana.startColor = new ParticleSystem.MinMaxGradient(sariHdr);
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(0f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = 45;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 5.5f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Box;
        sekil.scale = new Vector3(18f, 2.8f, 18f);

        ParticleSystem.NoiseModule gurultu = ps.noise;
        gurultu.enabled = true;
        gurultu.strength = 0.42f;
        gurultu.frequency = 0.45f;
        gurultu.scrollSpeed = 0.25f;

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient3(
            Color.white, 0f, Color.white, 1f, Color.white, 0f));

        ParcacikRendererAyarla(kok, matToplamali);
        return kok;
    }

    private static GameObject OrmanBataklikSisiKur(Material matAlfa)
    {
        GameObject kok = new GameObject("Efekt_Orman_BataklikSisi");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        // Yerde sürünen mor-yeşil bataklık sisi (bloom yok)
        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 10f;
        ana.prewarm = true;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 10.0f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
        ana.startSize = new ParticleSystem.MinMaxCurve(2.6f, 4.6f);
        ana.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        ana.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.21f, 0.16f, 0.28f, 0.22f),
            new Color(0.24f, 0.34f, 0.20f, 0.18f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(0f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = 32;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 3.2f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Box;
        sekil.scale = new Vector3(14f, 0.4f, 14f);

        ParticleSystem.NoiseModule gurultu = ps.noise;
        gurultu.enabled = true;
        gurultu.strength = 0.22f;
        gurultu.frequency = 0.2f;

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient3(
            Color.white, 0f, Color.white, 0.85f, Color.white, 0f));

        ParcacikRendererAyarla(kok, matAlfa);
        return kok;
    }

    private static GameObject OrmanMantarSporuKur(Material matAlfa)
    {
        GameObject kok = new GameObject("Efekt_Orman_MantarSporu");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 6f;
        ana.prewarm = true;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.35f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
        ana.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.706f, 0.659f, 0.290f, 0.62f),
            new Color(0.45f, 0.58f, 0.32f, 0.48f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(-0.04f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = 24;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 4.5f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Sphere;
        sekil.radius = 0.55f;

        ParticleSystem.NoiseModule gurultu = ps.noise;
        gurultu.enabled = true;
        gurultu.strength = 0.25f;
        gurultu.frequency = 0.6f;

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient3(
            Color.white, 0f, Color.white, 0.9f, Color.white, 0f));

        ParcacikRendererAyarla(kok, matAlfa);
        return kok;
    }

    private static GameObject OrmanZehirliKabarcikKur(Material matAlfa)
    {
        GameObject kok = new GameObject("Efekt_Orman_ZehirliKabarcik");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 4f;
        ana.prewarm = true;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.35f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.20f);
        ana.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.56f, 0.68f, 0.30f, 0.72f),
            new Color(0.706f, 0.659f, 0.290f, 0.65f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(-0.05f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.maxParticles = 28;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 5.5f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Box;
        sekil.scale = new Vector3(4.0f, 0.05f, 4.0f);
        sekil.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.SizeOverLifetimeModule boyut = ps.sizeOverLifetime;
        boyut.enabled = true;
        AnimationCurve egrisi = new AnimationCurve(
            new Keyframe(0f, 0.2f),
            new Keyframe(0.75f, 1.0f),
            new Keyframe(0.95f, 1.15f),
            new Keyframe(1f, 0f));
        boyut.size = new ParticleSystem.MinMaxCurve(1f, egrisi);

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient2(Color.white, 0.8f, Color.white, 0f));

        ParcacikRendererAyarla(kok, matAlfa);
        return kok;
    }

    private static GameObject HuzmeTozuKur(Material matAlfa)
    {
        GameObject kok = new GameObject("Efekt_HuzmeTozu");
        ParticleSystem ps = kok.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.duration = 8f;
        ana.prewarm = true;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.085f);
        ana.startColor = new ParticleSystem.MinMaxGradient(new Color(0.84f, 0.90f, 0.92f, 0.45f));
        ana.gravityModifier = new ParticleSystem.MinMaxCurve(0.008f);
        ana.simulationSpace = ParticleSystemSimulationSpace.Local;
        ana.maxParticles = 32;

        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = 5.5f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.ConeVolume;
        sekil.angle = 12f;
        sekil.radius = 0.7f;
        sekil.length = 7.5f;
        sekil.rotation = new Vector3(90f, 0f, 0f);
        sekil.position = new Vector3(0f, 8.0f, 0f);

        ParticleSystem.NoiseModule gurultu = ps.noise;
        gurultu.enabled = true;
        gurultu.strength = 0.14f;
        gurultu.frequency = 0.4f;

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = new ParticleSystem.MinMaxGradient(Gradient3(
            Color.white, 0f, Color.white, 0.85f, Color.white, 0f));

        ParcacikRendererAyarla(kok, matAlfa);
        return kok;
    }

    // =========================================================================
    // Malzeme ve Prosedürel Doku Yardımcıları
    // =========================================================================

    private static Material ParcacikMalzemesiKur(string ad, Texture2D doku, bool toplamali, bool zorlaYenile)
    {
        string yol = EfektMalzemeKlasoru + "/" + ad + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mat != null && !zorlaYenile) return mat;

        Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Unlit");

        if (mat == null)
        {
            mat = new Material(s) { name = ad };
            AssetDatabase.CreateAsset(mat, yol);
        }
        else if (s != null)
        {
            mat.shader = s;
        }

        if (doku != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", doku);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

        if (toplamali)
        {
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
            if (mat.HasProperty("_BlendOp")) mat.SetFloat("_BlendOp", (float)BlendOp.Add);
        }
        else
        {
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_BlendOp")) mat.SetFloat("_BlendOp", (float)BlendOp.Add);
        }

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material OrmanSuMalzemesiGarantile(bool zorlaYenile)
    {
        string yol = GorselMalzemeKlasoru + "/M_Toon_Su_Orman.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mat != null && !zorlaYenile) return mat;

        Shader s = Shader.Find("BrokenDice/ToonSu");
        if (s == null)
        {
            Debug.LogWarning("[Ortam Efekt Kurucu] BrokenDice/ToonSu shader bulunamadı.");
            return null;
        }

        if (mat == null)
        {
            mat = new Material(s) { name = "M_Toon_Su_Orman" };
            AssetDatabase.CreateAsset(mat, yol);
        }
        else
        {
            mat.shader = s;
        }

        // Zehirli yesil ama sakin: koyu taban, seyrek ve dusuk kontrastli parilti (zemin/oyuncudan rol calmasin)
        mat.SetColor("_BaseColor", new Color(0.255f, 0.369f, 0.200f, 1f));
        mat.SetColor("_DeepColor", new Color(0.137f, 0.200f, 0.118f, 1f));
        mat.SetColor("_HighlightColor", new Color(0.420f, 0.541f, 0.247f, 1f));
        if (mat.HasProperty("_TemelEmisyon")) mat.SetFloat("_TemelEmisyon", 0.22f);
        mat.SetFloat("_EmissionStrength", 0.30f);
        mat.SetFloat("_WaveSpeed", 0.45f);
        mat.SetFloat("_WaveScale", 0.85f);
        mat.SetFloat("_WaveHeight", 0.018f);
        mat.SetFloat("_RippleThreshold", 0.86f);
        mat.SetFloat("_RampSteps", 3f);
        mat.SetColor("_ShadowColor", new Color(0.14f, 0.20f, 0.14f, 1f));

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material IsikHuzmesiMalzemesiGarantile(string ad, Color renk, bool zorlaYenile)
    {
        string yol = GorselMalzemeKlasoru + "/" + ad + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mat != null && !zorlaYenile) return mat;

        Shader s = Shader.Find("BrokenDice/IsikHuzmesi");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        if (mat == null)
        {
            mat = new Material(s) { name = ad };
            AssetDatabase.CreateAsset(mat, yol);
        }
        else if (s != null)
        {
            mat.shader = s;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", renk);
        if (mat.HasProperty("_KenarYumusaklik")) mat.SetFloat("_KenarYumusaklik", 2.6f);
        if (mat.HasProperty("_AltSolma")) mat.SetFloat("_AltSolma", 0.38f);
        if (mat.HasProperty("_UstSolma")) mat.SetFloat("_UstSolma", 0.28f);
        if (mat.HasProperty("_TitremeHizi")) mat.SetFloat("_TitremeHizi", 0.35f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material DipsizTabanMalzemesiGarantile(string ad, Color renk, bool zorlaYenile)
    {
        string yol = GorselMalzemeKlasoru + "/" + ad + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mat != null && !zorlaYenile) return mat;

        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Unlit/Color");

        if (mat == null)
        {
            mat = new Material(s) { name = ad };
            AssetDatabase.CreateAsset(mat, yol);
        }
        else if (s != null)
        {
            mat.shader = s;
        }

        // Isiksiz saf karanlik/sis rengi: bosluk ('V') altinda aydinlik gri duzlem olusmaz
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", renk);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", renk);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D YumusakNoktaDokusuGarantile(bool zorlaYenile)
    {
        Texture2D mevcut = AssetDatabase.LoadAssetAtPath<Texture2D>(YumusakNoktaYolu);
        if (mevcut != null && !zorlaYenile) return mevcut;

        const int boyut = 64;
        Texture2D tex = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false);
        float yarim = (boyut - 1) * 0.5f;

        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                float dx = (x - yarim) / yarim;
                float dy = (y - yarim) / yarim;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float alfa = Mathf.Clamp01(1f - r);
                alfa = alfa * alfa * (3f - 2f * alfa);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alfa));
            }
        }

        tex.Apply();
        byte[] png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);

        string tamYol = TamYol(YumusakNoktaYolu);
        File.WriteAllBytes(tamYol, png);
        AssetDatabase.ImportAsset(YumusakNoktaYolu, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(YumusakNoktaYolu) is TextureImporter ti)
        {
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(YumusakNoktaYolu);
    }

    private static Texture2D SuHalkasiDokusuGarantile(bool zorlaYenile)
    {
        Texture2D mevcut = AssetDatabase.LoadAssetAtPath<Texture2D>(SuHalkasiYolu);
        if (mevcut != null && !zorlaYenile) return mevcut;

        const int boyut = 64;
        Texture2D tex = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false);
        float yarim = (boyut - 1) * 0.5f;

        for (int y = 0; y < boyut; y++)
        {
            for (int x = 0; x < boyut; x++)
            {
                float dx = (x - yarim) / yarim;
                float dy = (y - yarim) / yarim;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float halka = 1f - Mathf.Clamp01(Mathf.Abs(r - 0.78f) / 0.16f);
                halka = halka * halka;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, halka));
            }
        }

        tex.Apply();
        byte[] png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);

        string tamYol = TamYol(SuHalkasiYolu);
        File.WriteAllBytes(tamYol, png);
        AssetDatabase.ImportAsset(SuHalkasiYolu, ImportAssetOptions.ForceUpdate);

        if (AssetImporter.GetAtPath(SuHalkasiYolu) is TextureImporter ti)
        {
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(SuHalkasiYolu);
    }

    private static GameObject PrefabGarantile(string ad, bool zorlaYenile, System.Func<GameObject> uretici)
    {
        string yol = EfektKlasoru + "/" + ad + ".prefab";
        GameObject mevcut = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
        if (mevcut != null && !zorlaYenile) return mevcut;

        GameObject gecici = uretici();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(gecici, yol);
        Object.DestroyImmediate(gecici);
        return prefab;
    }

    private static ParticleSystemRenderer ParcacikRendererAyarla(GameObject go, Material mat)
    {
        ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.alignment = ParticleSystemRenderSpace.View;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
        return pr;
    }

    private static Gradient Gradient2(Color basRenk, float basAlfa, Color sonRenk, float sonAlfa)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(basRenk, 0f), new GradientColorKey(sonRenk, 1f) },
            new[] { new GradientAlphaKey(basAlfa, 0f), new GradientAlphaKey(sonAlfa, 1f) });
        return g;
    }

    private static Gradient Gradient3(Color r1, float a1, Color r2, float a2, Color r3, float a3)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(r1, 0f),
                new GradientColorKey(r2, 0.5f),
                new GradientColorKey(r3, 1f)
            },
            new[]
            {
                new GradientAlphaKey(a1, 0f),
                new GradientAlphaKey(a2, 0.45f),
                new GradientAlphaKey(a3, 1f)
            });
        return g;
    }

    private static string TamYol(string assetYolu)
    {
        string projeKoku = Path.GetDirectoryName(Application.dataPath);
        return Path.Combine(projeKoku, assetYolu);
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
