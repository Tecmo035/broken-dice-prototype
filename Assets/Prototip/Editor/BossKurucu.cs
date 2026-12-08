using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 3 boss prefabını (Zar Ustası, Sahte Peygamber, Çürük Cadı) greybox modelleri,
/// <see cref="BossData"/> verileri ve bileşen bağlantılarıyla kodla kuran sahne kurucu parçası.
/// </summary>
public static partial class PrototipSahneKurucu
{
    private static readonly Color BossUyariRengi = new Color(1f, 0.85f, 0.20f, 1f);
    private static readonly Color BossOfkeRengi = new Color(1f, 0.18f, 0.10f, 1f);
    private static readonly Color BossSersemRengi = new Color(0.45f, 0.55f, 0.85f, 1f);
    private static readonly Color BossHucumBasRenk = new Color(1f, 0.25f, 0.15f, 1f);
    private static readonly Color BossHucumSonRenk = new Color(1f, 0.60f, 0.10f, 1f);

    // Zar Ustası renkleri
    private static readonly Color ZarUstasiYedekRenk = new Color(0.847f, 0.816f, 0.737f, 1f);
    private static readonly Color ZarUstasiOnlukRenk = new Color(0.36f, 0.22f, 0.13f, 1f);
    private static readonly Color ZarUstasiBicakRenk = new Color(0.68f, 0.70f, 0.74f, 1f);
    private static readonly Color ZarUstasiBelZariRenk = new Color(0.92f, 0.88f, 0.78f, 1f);

    // Sahte Peygamber renkleri
    private static readonly Color PeygamberYedekRenk = new Color(0.478f, 0.122f, 0.141f, 1f);
    private static readonly Color PeygamberHaleRenk = new Color(0.76f, 0.70f, 0.42f, 1f);
    private static readonly Color PeygamberHaleEmisyon = new Color(0.24f, 0.21f, 0.10f, 1f);
    private static readonly Color PeygamberMaskeRenk = new Color(0.92f, 0.90f, 0.87f, 1f);
    private static readonly Color PeygamberAsaRenk = new Color(0.24f, 0.16f, 0.14f, 1f);

    // Çürük Cadı renkleri
    private static readonly Color CadiYedekRenk = new Color(0.369f, 0.420f, 0.227f, 1f);
    private static readonly Color CadiMorPelerinRenk = new Color(0.34f, 0.21f, 0.39f, 1f);
    private static readonly Color CadiMantarSapkaRenk = new Color(0.54f, 0.36f, 0.62f, 1f);
    private static readonly Color CadiMantarSapRenk = new Color(0.80f, 0.76f, 0.65f, 1f);
    private static readonly Color CadiAsaRenk = new Color(0.24f, 0.20f, 0.14f, 1f);
    private static readonly Color CadiAsaUcRenk = new Color(0.45f, 0.96f, 0.38f, 1f);
    private static readonly Color CadiAsaUcEmisyon = new Color(0.85f, 2.40f, 0.55f, 1f);

    /// <summary>
    /// 3 boss verisini garanti altına alır ve ilgili greybox prefabları
    /// Assets/Prototip/Prefabs altına kaydeder.
    /// </summary>
    private static void BossPrefablariniKur(
        Materyaller m,
        GameObject mermiPrefabi,
        GameObject iskeletPrefabi,
        GameObject mantarPrefabi,
        out GameObject zarUstasi,
        out GameObject peygamber,
        out GameObject cadi)
    {
        BossData[] veriler = VeriKurucu.BossVerileri(iskeletPrefabi, mantarPrefabi);

        BossData zarUstasiVeri = BossVerisiBul(veriler, BossPhaseMode.Flee, 0);
        BossData peygamberVeri = BossVerisiBul(veriler, BossPhaseMode.ScriptedEscape, 1);
        BossData cadiVeri = BossVerisiBul(veriler, BossPhaseMode.Enrage, 2);

        zarUstasi = ZarUstasiBossPrefabi(m, zarUstasiVeri, mermiPrefabi);
        peygamber = SahtePeygamberBossPrefabi(m, peygamberVeri, mermiPrefabi, iskeletPrefabi);
        cadi = CurukCadiBossPrefabi(m, cadiVeri, mermiPrefabi, mantarPrefabi);

        AssetDatabase.SaveAssets();

        // Greybox kurulduktan sonra Blender FBX modelleri, Animator ve köprü yerinde bağlanır
        // (FBX yoksa greybox korunur; prefab yolları ve referansları değişmez).
        BossPrefablariniFbxIleGuncelle();
    }

    private static BossData BossVerisiBul(BossData[] veriler, BossPhaseMode mod, int yedekIndeks)
    {
        if (veriler == null) return null;

        for (int i = 0; i < veriler.Length; i++)
        {
            if (veriler[i] != null && veriler[i].PhaseMode == mod) return veriler[i];
        }

        if (yedekIndeks >= 0 && yedekIndeks < veriler.Length) return veriler[yedekIndeks];
        return null;
    }

    // =====================================================================
    // 1) Zar Ustası (1-8 mini boss, boy ~1.5)
    // =====================================================================

    private static GameObject ZarUstasiBossPrefabi(Materyaller m, BossData veri, GameObject mermiPrefabi)
    {
        GameObject kok = new GameObject("Boss_ZarUstasi");

        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = 0.50f;
        carpisma.height = 1.60f;
        carpisma.center = new Vector3(0f, 0.80f, 0f);

        Color tabanRenk = veri != null ? veri.BodyColor : ZarUstasiYedekRenk;
        Material govdeMat = Lit("M_Boss_ZarUstasi", tabanRenk, 0.28f, tabanRenk * 0.08f);
        Material onlukMat = Lit("M_Boss_ZarUstasiOnluk", ZarUstasiOnlukRenk, 0.22f, Color.black);
        Material bicakMat = Lit("M_Boss_ZarUstasiBicak", ZarUstasiBicakRenk, 0.60f, Color.black);
        Material zarMat = Lit("M_Boss_ZarUstasiZar", ZarUstasiBelZariRenk, 0.45f, ZarUstasiBelZariRenk * 0.14f);

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);

        // Kambur kemik beyazı kapsül gövde + baş
        GameObject govde = Kapsul("Govde", model.transform, new Vector3(0f, 0.68f, 0.06f),
            new Vector3(0.74f, 0.68f, 0.74f), govdeMat, false);
        govde.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);

        Kure("Bas", model.transform, new Vector3(0f, 1.36f, 0.24f), new Vector3(0.38f, 0.36f, 0.38f), govdeMat, false);

        // Yassı kahverengi önlük
        GameObject onluk = Kutu("Onluk", model.transform, new Vector3(0f, 0.64f, 0.38f),
            new Vector3(0.58f, 0.86f, 0.10f), onlukMat, false);
        onluk.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);

        // Bir elinde oyma bıçağı
        GameObject sap = Kutu("BicakSap", model.transform, new Vector3(0.44f, 0.84f, 0.30f),
            new Vector3(0.08f, 0.20f, 0.08f), onlukMat, false);
        sap.transform.localRotation = Quaternion.Euler(60f, 0f, -12f);

        GameObject bicak = Kutu("OymaBicagi", model.transform, new Vector3(0.48f, 0.90f, 0.52f),
            new Vector3(0.05f, 0.09f, 0.44f), bicakMat, false);
        bicak.transform.localRotation = Quaternion.Euler(12f, 6f, 0f);

        // Belde asılı küçük zarlar
        GameObject belZari1 = Kutu("BelZari1", model.transform, new Vector3(-0.36f, 0.56f, 0.16f),
            Vector3.one * 0.16f, zarMat, false);
        belZari1.transform.localRotation = Quaternion.Euler(18f, 25f, 10f);

        GameObject belZari2 = Kutu("BelZari2", model.transform, new Vector3(-0.30f, 0.50f, -0.04f),
            Vector3.one * 0.14f, zarMat, false);
        belZari2.transform.localRotation = Quaternion.Euler(-12f, 40f, 22f);

        GameObject belZari3 = Kutu("BelZari3", model.transform, new Vector3(0.34f, 0.54f, -0.06f),
            Vector3.one * 0.15f, zarMat, false);
        belZari3.transform.localRotation = Quaternion.Euler(24f, -30f, 15f);

        BossBilesenleriniBagla(
            kok,
            model.transform,
            m,
            veri,
            "Zar Ustası",
            280,
            3.2f,
            tabanRenk,
            0.55f,
            1.60f,
            1.85f,
            0.85f,
            1.00f,
            0.70f,
            mermiPrefabi,
            null,
            2.15f,
            2.00f);

        return PrefabKaydet(kok, "Boss_ZarUstasi");
    }

    // =====================================================================
    // 2) Sahte Peygamber (1-9 boss, boy ~2.6)
    // =====================================================================

    private static GameObject SahtePeygamberBossPrefabi(
        Materyaller m,
        BossData veri,
        GameObject mermiPrefabi,
        GameObject iskeletPrefabi)
    {
        GameObject kok = new GameObject("Boss_SahtePeygamber");

        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = 0.78f;
        carpisma.height = 2.70f;
        carpisma.center = new Vector3(0f, 1.35f, 0f);

        Color tabanRenk = veri != null ? veri.BodyColor : PeygamberYedekRenk;
        Material cuppeMat = Lit("M_Boss_PeygamberCuppe", tabanRenk, 0.28f, tabanRenk * 0.10f);
        Material haleMat = Lit("M_Boss_PeygamberHale", PeygamberHaleRenk, 0.35f, PeygamberHaleEmisyon);
        Material maskeMat = Lit("M_Boss_PeygamberMaske", PeygamberMaskeRenk, 0.42f, PeygamberMaskeRenk * 0.10f);
        Material asaMat = Lit("M_Boss_PeygamberAsa", PeygamberAsaRenk, 0.30f, Color.black);

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);

        // Uzun koyu kırmızı cüppe: uzatılmış kapsül + aşağı genişleyen koni etkisi kutuları
        Kapsul("CuppeGovde", model.transform, new Vector3(0f, 1.24f, 0f),
            new Vector3(0.92f, 1.18f, 0.92f), cuppeMat, false);
        Kutu("CuppeEtekUst", model.transform, new Vector3(0f, 0.92f, 0f),
            new Vector3(1.06f, 0.62f, 1.06f), cuppeMat, false);
        Kutu("CuppeEtekOrta", model.transform, new Vector3(0f, 0.50f, 0f),
            new Vector3(1.26f, 0.52f, 1.26f), cuppeMat, false);
        Kutu("CuppeEtekAlt", model.transform, new Vector3(0f, 0.18f, 0f),
            new Vector3(1.48f, 0.36f, 1.48f), cuppeMat, false);

        // Başlık ve beyaz küre yarısı maske yüzü
        Kure("Bas", model.transform, new Vector3(0f, 2.34f, 0f), new Vector3(0.52f, 0.56f, 0.52f), cuppeMat, false);
        Kure("Maske", model.transform, new Vector3(0f, 2.34f, 0.22f),
            new Vector3(0.42f, 0.48f, 0.18f), maskeMat, false);

        // Başının arkasında soluk kirli-sarı ince yassı hale halkası (altın değil)
        GameObject hale = Silindir("HaleHalkasi", model.transform, new Vector3(0f, 2.48f, -0.26f),
            new Vector3(1.18f, 0.04f, 1.18f), haleMat, false);
        hale.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        // Elinde uzun asa
        GameObject asaGovde = Silindir("AsaGovde", model.transform, new Vector3(0.74f, 1.38f, 0.30f),
            new Vector3(0.11f, 1.35f, 0.11f), asaMat, false);
        asaGovde.transform.localRotation = Quaternion.Euler(8f, 0f, -6f);

        Kutu("AsaBasYatay", model.transform, new Vector3(0.86f, 2.62f, 0.48f),
            new Vector3(0.40f, 0.11f, 0.12f), haleMat, false);
        Kutu("AsaBasDikey", model.transform, new Vector3(0.86f, 2.72f, 0.48f),
            new Vector3(0.11f, 0.36f, 0.12f), haleMat, false);

        BossBilesenleriniBagla(
            kok,
            model.transform,
            m,
            veri,
            "Sahte Peygamber",
            600,
            2.8f,
            tabanRenk,
            0.85f,
            2.70f,
            2.95f,
            1.35f,
            1.70f,
            1.10f,
            mermiPrefabi,
            iskeletPrefabi,
            3.30f,
            3.00f);

        return PrefabKaydet(kok, "Boss_SahtePeygamber");
    }

    // =====================================================================
    // 3) Çürük Cadı (2-9 boss, boy ~2.2)
    // =====================================================================

    private static GameObject CurukCadiBossPrefabi(
        Materyaller m,
        BossData veri,
        GameObject mermiPrefabi,
        GameObject mantarPrefabi)
    {
        GameObject kok = new GameObject("Boss_CurukCadi");

        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = 0.68f;
        carpisma.height = 2.30f;
        carpisma.center = new Vector3(0f, 1.15f, 0f);

        Color tabanRenk = veri != null ? veri.BodyColor : CadiYedekRenk;
        Material cuppeMat = Lit("M_Boss_CadiCuppe", tabanRenk, 0.25f, tabanRenk * 0.08f);
        Material morPelerinMat = Lit("M_Boss_CadiMor", CadiMorPelerinRenk, 0.24f, CadiMorPelerinRenk * 0.12f);
        Material mantarSapkaMat = Lit("M_Boss_CadiMantar", CadiMantarSapkaRenk, 0.30f, CadiMantarSapkaRenk * 0.14f);
        Material mantarSapMat = Lit("M_Boss_CadiMantarSap", CadiMantarSapRenk, 0.20f, Color.black);
        Material asaMat = Lit("M_Boss_CadiAsa", CadiAsaRenk, 0.25f, Color.black);
        Material parlakYesilMat = Lit("M_Boss_CadiAsaUc", CadiAsaUcRenk, 0.70f, CadiAsaUcEmisyon);

        GameObject model = ModelKokuOlustur(kok.transform, Vector3.zero);

        // Kambur mor-yeşil cüppe
        GameObject govde = Kapsul("CuppeGovde", model.transform, new Vector3(0f, 1.00f, 0.12f),
            new Vector3(1.06f, 1.02f, 1.04f), cuppeMat, false);
        govde.transform.localRotation = Quaternion.Euler(22f, 0f, 0f);

        GameObject pelerin = Kutu("CuppePelerin", model.transform, new Vector3(0f, 1.44f, -0.08f),
            new Vector3(1.16f, 0.74f, 0.92f), morPelerinMat, false);
        pelerin.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);

        Kutu("CuppeEtek", model.transform, new Vector3(0f, 0.28f, -0.04f),
            new Vector3(1.24f, 0.56f, 1.20f), cuppeMat, false);

        Kure("Bas", model.transform, new Vector3(0f, 1.98f, 0.42f),
            new Vector3(0.48f, 0.50f, 0.52f), morPelerinMat, false);

        // Sırtında küçük mantarlar (sap + yassı şapka)
        SirtMantariEkle(model.transform, "SirtMantari1", new Vector3(0.04f, 1.66f, -0.50f),
            Quaternion.Euler(-38f, 0f, 0f), 1.0f, mantarSapMat, mantarSapkaMat);
        SirtMantariEkle(model.transform, "SirtMantari2", new Vector3(-0.34f, 1.42f, -0.44f),
            Quaternion.Euler(-32f, -24f, 12f), 0.80f, mantarSapMat, mantarSapkaMat);
        SirtMantariEkle(model.transform, "SirtMantari3", new Vector3(0.36f, 1.36f, -0.42f),
            Quaternion.Euler(-30f, 22f, -14f), 0.72f, mantarSapMat, mantarSapkaMat);

        // Elinde ucu parlayan (emisyonlu yeşil küre) eğri asa
        GameObject asaAlt = Silindir("AsaAlt", model.transform, new Vector3(0.66f, 0.78f, 0.28f),
            new Vector3(0.10f, 0.78f, 0.10f), asaMat, false);
        asaAlt.transform.localRotation = Quaternion.Euler(12f, 0f, -10f);

        GameObject asaUst = Silindir("AsaUst", model.transform, new Vector3(0.78f, 1.78f, 0.50f),
            new Vector3(0.09f, 0.46f, 0.09f), asaMat, false);
        asaUst.transform.localRotation = Quaternion.Euler(26f, 0f, 18f);

        Kure("AsaUc", model.transform, new Vector3(0.70f, 2.22f, 0.72f),
            Vector3.one * 0.34f, parlakYesilMat, false);

        BossBilesenleriniBagla(
            kok,
            model.transform,
            m,
            veri,
            "Çürük Cadı",
            750,
            2.6f,
            tabanRenk,
            0.75f,
            2.30f,
            2.55f,
            1.15f,
            1.45f,
            0.95f,
            mermiPrefabi,
            mantarPrefabi,
            2.85f,
            2.80f);

        return PrefabKaydet(kok, "Boss_CurukCadi");
    }

    // =====================================================================
    // Ortak Boss Yardımcıları
    // =====================================================================

    private static void BossBilesenleriniBagla(
        GameObject kok,
        Transform model,
        Materyaller m,
        BossData veri,
        string yedekAd,
        int yedekCan,
        float yedekHiz,
        Color tabanRenk,
        float ajanYaricap,
        float ajanYukseklik,
        float basYuksekligi,
        float alevYuksekligi,
        float namluYuksekligi,
        float cizgiGenisligi,
        GameObject mermiPrefabi,
        GameObject cagrilanPrefab,
        float canCubuguYuksekligi,
        float canCubuguGenisligi)
    {
        float hiz = veri != null ? veri.MoveSpeed : yedekHiz;
        NavMeshAgent ajan = kok.AddComponent<NavMeshAgent>();
        AjanAyarla(ajan, ajanYaricap, ajanYukseklik, hiz, 1.5f);

        Renderer[] modelRendererlari = model.GetComponentsInChildren<Renderer>(true);
        Object[] rendererDizisi = new Object[modelRendererlari.Length];
        for (int i = 0; i < modelRendererlari.Length; i++)
        {
            rendererDizisi[i] = modelRendererlari[i];
        }

        EnemyHealth can = kok.AddComponent<EnemyHealth>();
        new Baglayici(can)
            .TamSayi("maxHealth", veri != null ? veri.MaxHealth : yedekCan)
            .Sayi("headHeight", basYuksekligi)
            .Dizi("bodyRenderers", rendererDizisi)
            .Renk("baseColor", tabanRenk)
            .Renk("telegraphColor", BossUyariRengi)
            .Renk("enragedColor", BossOfkeRengi)
            .Renk("stunnedColor", BossSersemRengi)
            .Dogru("isBoss", true)
            .Sayi("flameHeight", alevYuksekligi)
            .TamSayi("shardReward", veri != null ? veri.ShardReward : -1)
            .Uygula();

        // Hücum yönünü gösteren yer çizgisi.
        GameObject cizgiGo = new GameObject("HucumCizgisi");
        cizgiGo.transform.SetParent(kok.transform, false);
        LineRenderer cizgi = cizgiGo.AddComponent<LineRenderer>();
        CizgiAyarla(cizgi, m.hucumCizgisi, cizgiGenisligi,
            BossHucumBasRenk, 0.85f, BossHucumSonRenk, 0.1f);
        cizgi.enabled = false;

        BossEnemy boss = kok.AddComponent<BossEnemy>();
        new Baglayici(boss)
            .Nesne("data", veri)
            .Metin("bossName", veri != null && !string.IsNullOrEmpty(veri.BossName) ? veri.BossName : yedekAd)
            .Sayi("moveSpeed", hiz)
            .Nesne("chargeLine", cizgi)
            .Nesne("projectilePrefab", mermiPrefabi)
            .Nesne("summonPrefab", cagrilanPrefab)
            .Sayi("muzzleHeight", namluYuksekligi)
            .Uygula();

        CanCubuguEkle(kok.transform, canCubuguYuksekligi, canCubuguGenisligi, m);
        VurulmaParlamasiGarantile(kok);
        AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Boss);
    }

    private static void SirtMantariEkle(
        Transform model,
        string ad,
        Vector3 yerelKonum,
        Quaternion yerelRot,
        float olcek,
        Material sapMat,
        Material sapkaMat)
    {
        GameObject mantarKok = new GameObject(ad);
        mantarKok.transform.SetParent(model, false);
        mantarKok.transform.localPosition = yerelKonum;
        mantarKok.transform.localRotation = yerelRot;
        mantarKok.transform.localScale = Vector3.one * olcek;

        Silindir("Sap", mantarKok.transform, new Vector3(0f, 0.14f, 0f),
            new Vector3(0.11f, 0.14f, 0.11f), sapMat, false);
        Kure("Sapka", mantarKok.transform, new Vector3(0f, 0.28f, 0f),
            new Vector3(0.38f, 0.16f, 0.38f), sapkaMat, false);
    }

    private static GameObject Silindir(string ad, Transform ebeveyn, Vector3 konum, Vector3 olcek,
        Material mat, bool colliderKalsin = true)
    {
        return Primitif(PrimitiveType.Cylinder, ad, ebeveyn, konum, olcek, mat, colliderKalsin);
    }
}
