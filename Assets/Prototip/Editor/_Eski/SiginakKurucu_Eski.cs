// ESKİ Sığınak kurucusu (30x30 kutu tapınak). Kat planı tabanlı yeni SiginakKurucu.cs ile değiştirildi;
// başvuru için saklanıyor. PrototipSahneKurucu'nun private yardımcılarına (Kutu, NoktaIsik, Baglayici...)
// bağımlı olduğu için ayrı sınıf olarak derlenemez ve yeni dosyayla aynı adları paylaşır; bu yüzden
// SIGINAK_ESKI_KURUCU tanımlanmadıkça derlemeye girmez. Menü öğesi yoktur.
#if SIGINAK_ESKI_KURUCU
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Son Sığınak (lobi) sahnesinin kırık tapınak geometrisini, 7 yuvalı Tanrısal Zar sunağını,
/// 5 NPC'yi, kuzeydeki Zindan Kapısı'nı, vurgu ışıklarını, doğma noktasını ve NPC panelini
/// kodla kuran sahne kurucu parçası.
/// </summary>
public static class SiginakKurucu_Eski
{
    private const float SiginakBoyut = 30f;
    private const float SiginakYariBoyut = SiginakBoyut * 0.5f;

    private const int SunakYuvaSayisi = 7;
    private const float SunakYuvaYaricap = 1.8f;
    private const float SunakYuvaYukseklik = 0.62f;
    private const float SunakEtkilesimYaricap = 3.8f;
    private const float SunakIpucuYuksekligi = 2.8f;
    private const string TanrisalZarModelYolu = "Assets/Prototip/Models/Siginak/TanrisalZar.fbx";
    private const string SiginakToonMalzemeYolu = "Assets/Prototip/Gorsel/Materials/M_Toon_Siginak.mat";

    private const float NpcColliderYaricap = 0.45f;
    private const float NpcColliderYukseklik = 2f;
    private const float NpcBalonYuksekligi = 2.5f;
    private const float NpcEtkilesimYaricap = 2.8f;
    private const float NpcIpucuYuksekligi = 2.2f;

    private const float NpcIsikSiddeti = 2.6f;
    private const float NpcIsikMenzili = 6.5f;
    private const float NpcIsikYuksekligi = 2.2f;
    private const float NpcDolguIsikSiddeti = 0.6f;
    private const float NpcDolguIsikMenzili = 4f;
    private const float NpcDolguIsikYuksekligi = 1.6f;

    private const float LobiGenelIsikCarpani = 1.4f;

    private const float SunakAltinIsikSiddeti = 4.8f;
    private const float SunakAltinIsikMenzili = 15f;
    private const float SunakYuvaIsikSiddeti = 2.6f;
    private const float SunakYuvaIsikMenzili = 3.2f;

    private static readonly Vector3 ZindanKapisiKonum = new Vector3(0f, 0f, 12f);
    private static readonly Vector3 LobiDogmaKonum = new Vector3(0f, 0.1f, -9f);

    private static readonly Color SicakVurguIsikRengi = new Color(1f, 0.72f, 0.40f);
    private static readonly Color SogukDolguIsikRengi = new Color(0.55f, 0.72f, 1f);
    private static readonly Color SunakAltinIsikRengi = new Color(0.95f, 0.75f, 0.30f);
    private static readonly Color SunakBosTasRengi = new Color(0.102f, 0.102f, 0.122f);
    private static readonly Color SunakCekirdekRengi = new Color(0.56f, 0.40f, 0.14f);
    private static readonly Color SunakCekirdekEmisyon = new Color(0.50f, 0.34f, 0.08f);

    private readonly struct NpcYerlesim
    {
        public readonly NpcRole Rol;
        public readonly Vector3 Konum;
        public readonly Color YedekRenk;

        public NpcYerlesim(NpcRole rol, Vector3 konum, Color yedekRenk)
        {
            Rol = rol;
            Konum = konum;
            YedekRenk = yedekRenk;
        }
    }

    private static readonly NpcYerlesim[] NpcYerlesimleri =
    {
        new NpcYerlesim(NpcRole.Egitmen, new Vector3(-9f, 0f, 3f), new Color(0.55f, 0.75f, 0.95f, 1f)),
        new NpcYerlesim(NpcRole.Tuccar, new Vector3(-9f, 0f, -5f), new Color(0.92f, 0.52f, 0.20f, 1f)),
        new NpcYerlesim(NpcRole.ZarUstasi, new Vector3(9f, 0f, 3f), new Color(0.88f, 0.85f, 0.78f, 1f)),
        new NpcYerlesim(NpcRole.FisiltiRuhu, new Vector3(7f, 0f, 9f), new Color(0.72f, 0.56f, 0.92f, 1f)),
        new NpcYerlesim(NpcRole.Tilki, new Vector3(9f, 0f, -6f), new Color(0.84f, 0.28f, 0.20f, 1f))
    };

    /// <summary>
    /// Son Sığınak lobisini baştan kurar: 30×30 kırık tapınak geometrisi, merkezde 7 yuvalı
    /// Tanrısal Zar sunağı, kuzeyde Zindan Kapısı, 5 NPC, yerel sıcak/altın ışıklar,
    /// oyuncu doğma noktası ve <see cref="NpcPanel"/> bileşeni.
    /// </summary>
    private static void SiginagiKur(
        Materyaller m,
        Transform ortamKok,
        Transform isikKok,
        Transform etkilesimKok,
        Transform yoneticiler,
        DungeonManager zindan,
        out Transform lobiDogma,
        out FragmentAltar sunak)
    {
        GameObject siginakIsikKok = new GameObject("SiginakIsiklari");
        siginakIsikKok.transform.SetParent(isikKok, false);

        // 1) 30x30 kırık tapınak geometrisi (NavMesh pişirmesine giren ortamKok altında)
        SiginakGeometrisiKur(ortamKok, m);

        // 2) Merkezde 7 yuvalı Tanrısal Zar sunağı + altın ve sıcak vurgu ışıkları
        sunak = TanrisalZarSunagiKur(etkilesimKok, siginakIsikKok.transform, m);

        // 3) Kuzeyde Zindan Kapısı
        DungeonEntrance giris = ZindanGirisiKur(etkilesimKok, ZindanKapisiKonum, m);
        new Baglayici(giris)
            .Nesne("dungeon", zindan)
            .Uygula();

        // 4) 5 Sığınak NPC'si + her birine yakın sıcak nokta ışık
        SiginakNpcleriniKur(etkilesimKok, siginakIsikKok.transform, m);

        // 5) Lobi doğma noktası ve NPC etkileşim paneli
        lobiDogma = Nokta("LobiDogma", yoneticiler, LobiDogmaKonum);

        NpcPanel npcPaneli = yoneticiler.gameObject.AddComponent<NpcPanel>();
        EditorUtility.SetDirty(npcPaneli);
    }

    // =====================================================================
    // Kırık Tapınak Geometrisi (30x30)
    // =====================================================================

    private static void SiginakGeometrisiKur(Transform ortamKok, Materyaller m)
    {
        GameObject kok = new GameObject("Siginak");
        kok.transform.SetParent(ortamKok, false);

        // Zemin: üst yüzeyi tam y = 0.
        Kutu("Zemin", kok.transform, new Vector3(0f, -0.5f, 0f),
            new Vector3(SiginakBoyut, 1f, SiginakBoyut), m.zemin);

        // Kapalı dış duvarlar: tüm çevre en az 2 birim yüksekliğinde ve boşluksuz;
        // farklı yüksekliklerle kırık tapınak silueti verir.
        float duvarOfset = SiginakYariBoyut + DuvarKalinligi * 0.5f;

        float[] kuzeyGenislikler = { 5f, 4f, 5f, 4f, 5f, 4f, 5f };
        float[] kuzeyYukseklikler = { 3.2f, 2.2f, 3.0f, 3.4f, 2.8f, 2.1f, 3.2f };
        YatayKirikDuvarKur("DuvarKuzey", kok.transform, duvarOfset, kuzeyGenislikler, kuzeyYukseklikler, m.duvar);

        float[] guneyGenislikler = { 6f, 4f, 4f, 4f, 4f, 4f, 6f };
        float[] guneyYukseklikler = { 3.0f, 2.0f, 2.6f, 2.0f, 2.9f, 2.1f, 3.1f };
        YatayKirikDuvarKur("DuvarGuney", kok.transform, -duvarOfset, guneyGenislikler, guneyYukseklikler, m.duvar);

        float[] batiGenislikler = { 5f, 5f, 5f, 5f, 5f, 5f };
        float[] batiYukseklikler = { 3.2f, 2.1f, 2.8f, 3.1f, 2.0f, 3.0f };
        DikeyKirikDuvarKur("DuvarBati", kok.transform, -duvarOfset, batiGenislikler, batiYukseklikler, m.duvar);

        float[] doguGenislikler = { 5f, 5f, 5f, 5f, 5f, 5f };
        float[] doguYukseklikler = { 2.9f, 2.2f, 3.2f, 2.0f, 2.7f, 3.1f };
        DikeyKirikDuvarKur("DuvarDogu", kok.transform, duvarOfset, doguGenislikler, doguYukseklikler, m.duvar);

        // Köşelerde iç kenara yaslı alçak (1-1.6 birim) kırık taş kalıntı blokları
        Kutu("Kalinti_GB", kok.transform, new Vector3(-14.1f, 0.65f, -13.5f), new Vector3(1.6f, 1.3f, 2.2f), m.duvar);
        Kutu("Kalinti_KD", kok.transform, new Vector3(14.1f, 0.55f, 13.5f), new Vector3(1.6f, 1.1f, 2.0f), m.duvar);
        Kutu("Kalinti_KB", kok.transform, new Vector3(-13.4f, 0.75f, 14.1f), new Vector3(2.4f, 1.5f, 1.4f), m.duvar);
        Kutu("Kalinti_GD", kok.transform, new Vector3(13.4f, 0.60f, -14.1f), new Vector3(2.2f, 1.2f, 1.4f), m.duvar);

        // 8 kırık sütun: 6 farklı yükseklikte ayakta, 2 devrilmiş yatay blok
        Material sutunMat = m.sutun != null ? m.sutun : m.duvar;

        Kutu("Sutun_KB", kok.transform, new Vector3(-11.5f, 2.10f, 10.5f), new Vector3(1.4f, 4.2f, 1.4f), sutunMat);
        Kutu("Sutun_KD", kok.transform, new Vector3(12.0f, 1.70f, 10.5f), new Vector3(1.4f, 3.4f, 1.4f), sutunMat);
        Kutu("Sutun_GB", kok.transform, new Vector3(-11.5f, 1.10f, -11.0f), new Vector3(1.4f, 2.2f, 1.4f), sutunMat);
        Kutu("Sutun_GD", kok.transform, new Vector3(12.0f, 1.80f, -11.0f), new Vector3(1.4f, 3.6f, 1.4f), sutunMat);
        Kutu("Sutun_IcKB", kok.transform, new Vector3(-5.5f, 1.55f, 8.5f), new Vector3(1.2f, 3.1f, 1.2f), sutunMat);
        Kutu("Sutun_IcGB", kok.transform, new Vector3(-5.5f, 1.25f, -10.5f), new Vector3(1.2f, 2.5f, 1.2f), sutunMat);

        GameObject devrikBati = Kutu("Sutun_DevrikBati", kok.transform,
            new Vector3(-11.8f, 0.55f, -0.8f), new Vector3(1.1f, 1.1f, 3.4f), sutunMat);
        devrikBati.transform.localRotation = Quaternion.Euler(0f, 24f, 0f);

        GameObject devrikGuney = Kutu("Sutun_DevrikGuney", kok.transform,
            new Vector3(5.8f, 0.50f, -11.2f), new Vector3(3.2f, 1.0f, 1.0f), sutunMat);
        devrikGuney.transform.localRotation = Quaternion.Euler(0f, -18f, 0f);
    }

    private static void YatayKirikDuvarKur(
        string onEk,
        Transform ebeveyn,
        float konumZ,
        float[] genislikler,
        float[] yukseklikler,
        Material mat)
    {
        float toplamUzunluk = 0f;
        for (int i = 0; i < genislikler.Length; i++) toplamUzunluk += genislikler[i];

        float imlecX = -toplamUzunluk * 0.5f;
        for (int i = 0; i < genislikler.Length; i++)
        {
            float en = genislikler[i];
            float boy = Mathf.Max(2f, yukseklikler[i]);
            float ortaX = imlecX + en * 0.5f;

            Kutu(onEk + "_" + (i + 1), ebeveyn,
                new Vector3(ortaX, boy * 0.5f, konumZ),
                new Vector3(en, boy, DuvarKalinligi),
                mat);

            imlecX += en;
        }
    }

    private static void DikeyKirikDuvarKur(
        string onEk,
        Transform ebeveyn,
        float konumX,
        float[] uzunluklar,
        float[] yukseklikler,
        Material mat)
    {
        float toplamUzunluk = 0f;
        for (int i = 0; i < uzunluklar.Length; i++) toplamUzunluk += uzunluklar[i];

        float imlecZ = -toplamUzunluk * 0.5f;
        for (int i = 0; i < uzunluklar.Length; i++)
        {
            float uzunluk = uzunluklar[i];
            float boy = Mathf.Max(2f, yukseklikler[i]);
            float ortaZ = imlecZ + uzunluk * 0.5f;

            Kutu(onEk + "_" + (i + 1), ebeveyn,
                new Vector3(konumX, boy * 0.5f, ortaZ),
                new Vector3(DuvarKalinligi, boy, uzunluk),
                mat);

            imlecZ += uzunluk;
        }
    }

    // =====================================================================
    // Merkezde 7 Yuvalı Tanrısal Zar Sunağı
    // =====================================================================

    private static FragmentAltar TanrisalZarSunagiKur(Transform etkilesimKok, Transform siginakIsikKok, Materyaller m)
    {
        GameObject kok = new GameObject("TanrisalZarSunagi");
        kok.transform.SetParent(etkilesimKok, false);
        kok.transform.localPosition = Vector3.zero;

        // Kök çarpıştırıcısı: tüm görsel mesh'ler Model altında ve collider'sızdır.
        BoxCollider carpisma = kok.AddComponent<BoxCollider>();
        carpisma.center = new Vector3(0f, 1.1f, 0f);
        carpisma.size = new Vector3(4.4f, 2.2f, 4.4f);

        GameObject model = new GameObject("Model");
        model.transform.SetParent(kok.transform, false);

        GameObject yuvaIsikKok = new GameObject("YuvaIsiklari");
        yuvaIsikKok.transform.SetParent(kok.transform, false);

        Object[] yuvaIsiklari = new Object[SunakYuvaSayisi];

        // Sunağın üstünde altın ışık ve yakınında sıcak zayıf nokta ışık (mevcut ışık düzeni korunur).
        Light ustAltinIsik = NoktaIsik(siginakIsikKok, new Vector3(0f, 3.6f, 0f),
            SunakAltinIsikRengi, SunakAltinIsikSiddeti, SunakAltinIsikMenzili);
        ustAltinIsik.name = "SunakAltinIsik";

        Light yakinSicakIsik = NoktaIsik(siginakIsikKok, new Vector3(0f, 1.9f, -2.8f),
            SicakVurguIsikRengi, 2.4f, 6.5f);
        yakinSicakIsik.name = "SunakSicakIsik";

        FragmentAltar sunak = kok.AddComponent<FragmentAltar>();

        // 3B TanrisalZar.fbx modeli varsa onu kur; yoksa eski ilkel görsele geri düş.
        GameObject zarFbx = AssetDatabase.LoadAssetAtPath<GameObject>(TanrisalZarModelYolu);
        if (zarFbx != null)
        {
            GameObject zarOrnek = PrefabUtility.InstantiatePrefab(zarFbx, model.transform) as GameObject;
            if (zarOrnek == null) zarOrnek = Object.Instantiate(zarFbx, model.transform);

            zarOrnek.name = "TanrisalZar";
            zarOrnek.transform.localPosition = Vector3.zero;
            // FBX kök düğümü eksen dönüşü taşır (bake_space=False); sıfırlanırsa model yan yatar
            zarOrnek.transform.localRotation = zarFbx.transform.localRotation;
            zarOrnek.transform.localScale = Vector3.one;

            // ModelKontrol kuralı: Model altında hiçbir collider bulunmamalıdır.
            Collider[] modelColliderlari = zarOrnek.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < modelColliderlari.Length; c++)
            {
                if (modelColliderlari[c] != null) Object.DestroyImmediate(modelColliderlari[c]);
            }

            // Boş Animator varsa kapat ki ZarPivot prosedürel dönüş/süzülme engellenmesin.
            Animator animator = zarOrnek.GetComponent<Animator>();
            if (animator != null && animator.runtimeAnimatorController == null)
            {
                animator.enabled = false;
            }

            // Malzeme eşlemesi eksik kaldıysa M_Toon_Siginak ata.
            Material toonSiginak = AssetDatabase.LoadAssetAtPath<Material>(SiginakToonMalzemeYolu);
            if (toonSiginak != null)
            {
                Renderer[] modelRendererlari = zarOrnek.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < modelRendererlari.Length; r++)
                {
                    if (modelRendererlari[r] != null && modelRendererlari[r].sharedMaterial == null)
                    {
                        modelRendererlari[r].sharedMaterial = toonSiginak;
                    }
                }
            }

            Transform zarPivot = AltNesneBul(zarOrnek.transform, "ZarPivot");
            Object[] parcaNesneleri = new Object[SunakYuvaSayisi];
            Object[] yeniYuvaRendererlari = new Object[SunakYuvaSayisi];

            Vector3 zarMerkez = zarPivot != null ? zarPivot.position : new Vector3(0f, 2.92f, 0f);
            float adimDerece = 360f / SunakYuvaSayisi;

            // Tavandaki çatlaktan Tanrısal Zar'a inen soluk ışık hüzmesi (anahtar ışık).
            // Hafif kuzeydoğudan eğik iner ki zarın kameraya bakan yüzü aydınlansın.
            GameObject huzmeGo = new GameObject("TavanCatlagiHuzmesi");
            huzmeGo.transform.SetParent(siginakIsikKok, false);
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

            for (int i = 0; i < SunakYuvaSayisi; i++)
            {
                int no = i + 1;
                Transform parcaT = AltNesneBul(zarOrnek.transform, "Parca_" + no);
                Transform yuvaT = AltNesneBul(zarOrnek.transform, "Yuva_" + no);

                if (parcaT != null) parcaNesneleri[i] = parcaT.gameObject;
                if (yuvaT != null) yeniYuvaRendererlari[i] = yuvaT.GetComponent<Renderer>();

                // Yuva ışığını ilgili kırık yuvanın hemen dışına konumlandır (başlangıçta kapalı).
                Vector3 isikKonum;
                if (yuvaT != null)
                {
                    Vector3 yon = yuvaT.position - zarMerkez;
                    yon = yon.sqrMagnitude > 0.001f ? yon.normalized : Vector3.up;
                    isikKonum = zarMerkez + yon * 1.65f;
                }
                else
                {
                    float radyan = (i * adimDerece) * Mathf.Deg2Rad;
                    isikKonum = zarMerkez + new Vector3(Mathf.Sin(radyan) * 1.65f, 0.1f, Mathf.Cos(radyan) * 1.65f);
                }

                Transform isikEbeveyn = zarPivot != null ? zarPivot : yuvaIsikKok.transform;
                Light yuvaIsik = NoktaIsik(isikEbeveyn,
                    Vector3.zero,
                    SunakAltinIsikRengi,
                    SunakYuvaIsikSiddeti,
                    SunakYuvaIsikMenzili);
                yuvaIsik.transform.position = isikKonum;
                yuvaIsik.name = "YuvaIsik_" + no;
                yuvaIsik.enabled = false;
                yuvaIsiklari[i] = yuvaIsik;
            }

            new Baglayici(sunak)
                .Dizi("slotRenderers", System.Array.Empty<Object>())
                .Dizi("slotLights", yuvaIsiklari)
                .Nesne("zarPivot", zarPivot)
                .Dizi("parcaNesneleri", parcaNesneleri)
                .Dizi("yuvaRendererlari", yeniYuvaRendererlari)
                .Sayi("radius", SunakEtkilesimYaricap)
                .Sayi("promptHeight", SunakIpucuYuksekligi)
                .Uygula();

            return sunak;
        }

        // --- Yedek (TanrisalZar.fbx yoksa eski ilkel sunak görseli) ---
        // Geniş basamaklı kaide (2 kutu)
        Kutu("KaideAlt", model.transform, new Vector3(0f, 0.175f, 0f), new Vector3(4.4f, 0.35f, 4.4f), m.sunak, false);
        Kutu("KaideUst", model.transform, new Vector3(0f, 0.575f, 0f), new Vector3(2.6f, 0.45f, 2.6f), m.sunak, false);

        // Ortada yavaş dönen eğik kırık zar ("Core", koyu altın)
        Material cekirdekMat = Lit("M_SunakCekirdek", SunakCekirdekRengi, 0.65f, SunakCekirdekEmisyon);
        GameObject cekirdek = Kutu("Core", model.transform, new Vector3(0f, 1.75f, 0f),
            Vector3.one * 0.75f, cekirdekMat, false);
        cekirdek.transform.localRotation = Quaternion.Euler(35f, 45f, 20f);

        // Yuva materyali: _EMISSION anahtar kelimesi açık kalsın ama başlangıçta karanlık olsun ki
        // FragmentAltar.Refresh MaterialPropertyBlock ile altın parıltıyı açabilsin.
        Material yuvaMat = Lit("M_SunakYuva", SunakBosTasRengi, 0.55f, new Color(0.01f, 0.01f, 0.01f));
        if (yuvaMat != null && yuvaMat.HasProperty("_EmissionColor"))
        {
            yuvaMat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(yuvaMat);
        }

        Object[] yuvaRendererlari = new Object[SunakYuvaSayisi];

        float yedekAdimDerece = 360f / SunakYuvaSayisi;
        for (int i = 0; i < SunakYuvaSayisi; i++)
        {
            float derece = i * yedekAdimDerece;
            float radyan = derece * Mathf.Deg2Rad;
            float x = Mathf.Sin(radyan) * SunakYuvaYaricap;
            float z = Mathf.Cos(radyan) * SunakYuvaYaricap;

            // Sekizyüzlü görünümlü döndürülmüş küçük küp
            GameObject yuva = Kutu("Yuva_" + (i + 1), model.transform,
                new Vector3(x, SunakYuvaYukseklik, z),
                Vector3.one * 0.32f,
                yuvaMat,
                false);
            yuva.transform.localRotation = Quaternion.Euler(45f, derece, 45f);
            yuvaRendererlari[i] = yuva.GetComponent<MeshRenderer>();

            // Başta kapalı küçük altın nokta ışık
            Light yuvaIsik = NoktaIsik(yuvaIsikKok.transform,
                new Vector3(x, SunakYuvaYukseklik + 0.38f, z),
                SunakAltinIsikRengi,
                SunakYuvaIsikSiddeti,
                SunakYuvaIsikMenzili);
            yuvaIsik.name = "YuvaIsik_" + (i + 1);
            yuvaIsik.enabled = false;
            yuvaIsiklari[i] = yuvaIsik;
        }

        new Baglayici(sunak)
            .Dizi("slotRenderers", yuvaRendererlari)
            .Dizi("slotLights", yuvaIsiklari)
            .Sayi("radius", SunakEtkilesimYaricap)
            .Sayi("promptHeight", SunakIpucuYuksekligi)
            .Uygula();

        return sunak;
    }

    private static Transform AltNesneBul(Transform kok, string arananAd)
    {
        if (kok == null || string.IsNullOrEmpty(arananAd)) return null;
        if (string.Equals(kok.name, arananAd, System.StringComparison.Ordinal)) return kok;

        for (int i = 0; i < kok.childCount; i++)
        {
            Transform bulunan = AltNesneBul(kok.GetChild(i), arananAd);
            if (bulunan != null) return bulunan;
        }

        return null;
    }

    // =====================================================================
    // 5 Sığınak NPC'si
    // =====================================================================

    private static void SiginakNpcleriniKur(Transform etkilesimKok, Transform siginakIsikKok, Materyaller m)
    {
        NpcData[] veriler = VeriKurucu.NpcVerileri();

        for (int i = 0; i < NpcYerlesimleri.Length; i++)
        {
            NpcYerlesim yerlesim = NpcYerlesimleri[i];
            NpcData veri = NpcVerisiBul(veriler, yerlesim.Rol);
            if (veri == null)
            {
                Debug.LogWarning("[Zar Prototip] NPC verisi bulunamadı: " + yerlesim.Rol);
            }

            NpcKur(etkilesimKok, siginakIsikKok, yerlesim, veri, m);
        }
    }

    private static NpcData NpcVerisiBul(NpcData[] liste, NpcRole rol)
    {
        if (liste == null) return null;

        for (int i = 0; i < liste.Length; i++)
        {
            if (liste[i] != null && liste[i].Role == rol) return liste[i];
        }

        return null;
    }

    private static void NpcKur(
        Transform etkilesimKok,
        Transform siginakIsikKok,
        NpcYerlesim yerlesim,
        NpcData veri,
        Materyaller m)
    {
        GameObject kok = new GameObject("Npc_" + yerlesim.Rol);
        kok.transform.SetParent(etkilesimKok, false);
        kok.transform.localPosition = yerlesim.Konum;

        // Başlangıçta sunak merkezine baksın.
        Vector3 merkezeYon = -yerlesim.Konum;
        merkezeYon.y = 0f;
        if (merkezeYon.sqrMagnitude > 0.001f)
        {
            kok.transform.localRotation = Quaternion.LookRotation(merkezeYon.normalized, Vector3.up);
        }

        CapsuleCollider carpisma = kok.AddComponent<CapsuleCollider>();
        carpisma.radius = NpcColliderYaricap;
        carpisma.height = NpcColliderYukseklik;
        carpisma.center = new Vector3(0f, NpcColliderYukseklik * 0.5f, 0f);

        Transform balonNoktasi = Nokta("BalonNoktasi", kok.transform, new Vector3(0f, NpcBalonYuksekligi, 0f));

        GameObject model = new GameObject("Model");
        model.transform.SetParent(kok.transform, false);

        Color npcRengi = veri != null ? veri.Color : yerlesim.YedekRenk;
        Material npcMat = NpcMateryaliOlustur(yerlesim.Rol, npcRengi);

        NpcModeliKur(yerlesim.Rol, model.transform, npcMat, m);

        SiginakNpc bilesen = kok.AddComponent<SiginakNpc>();
        new Baglayici(bilesen)
            .Nesne("data", veri)
            .Nesne("bubbleAnchor", balonNoktasi)
            .Sayi("radius", NpcEtkilesimYaricap)
            .Sayi("promptHeight", NpcIpucuYuksekligi)
            .Uygula();

        // NPC'ye yakın, sıcak renkli zayıf nokta ışık
        Vector3 isikYonu = merkezeYon.sqrMagnitude > 0.001f ? merkezeYon.normalized : Vector3.forward;
        Vector3 isikKonum = yerlesim.Konum + isikYonu * 1.2f + new Vector3(0f, NpcIsikYuksekligi, 0f);
        Light npcIsik = NoktaIsik(siginakIsikKok, isikKonum, SicakVurguIsikRengi, NpcIsikSiddeti, NpcIsikMenzili);
        npcIsik.name = "Isik_" + yerlesim.Rol;

        // NPC silüetini karanlık arka plandan ayırmak için zayıf soğuk renkli dolgu ışığı
        Vector3 yanYon = Vector3.Cross(Vector3.up, isikYonu);
        Vector3 dolguKonum = yerlesim.Konum - isikYonu * 0.8f + yanYon * 0.9f + new Vector3(0f, NpcDolguIsikYuksekligi, 0f);
        Light npcDolguIsik = NoktaIsik(siginakIsikKok, dolguKonum, SogukDolguIsikRengi, NpcDolguIsikSiddeti, NpcDolguIsikMenzili);
        npcDolguIsik.name = "DolguIsik_" + yerlesim.Rol;
    }

    private static Material NpcMateryaliOlustur(NpcRole rol, Color renk)
    {
        string ad = "M_Npc_" + rol;

        switch (rol)
        {
            case NpcRole.Egitmen:
            {
                // Soluk mavi yarı saydam hayaletimsi görünüm
                Material mat = Lit(ad, renk, 0.5f, renk * 0.35f);
                YariSaydamYap(mat, renk, 0.70f);
                return mat;
            }

            case NpcRole.FisiltiRuhu:
                // Soluk mor hafif ışıldayan küre
                return Lit(ad, renk, 0.65f, renk * 0.90f);

            default:
                return Lit(ad, renk, 0.35f, renk * 0.08f);
        }
    }

    private static void YariSaydamYap(Material mat, Color renk, float alfa)
    {
        if (mat == null) return;

        Color c = new Color(renk.r, renk.g, renk.b, alfa);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
    }

    private static void NpcModeliKur(NpcRole rol, Transform model, Material npcMat, Materyaller m)
    {
        // Blender modeli varsa onu tak (Animator + NpcAnimasyon dahil); yoksa eski ilkel görsele düş
        if (NpcModelKurucu.ModelTak(rol, model)) return;

        Material aksesuarKoyu = m.sunak != null ? m.sunak : m.duvar;
        Material aksesuarTas = m.sutun != null ? m.sutun : m.sunak;

        switch (rol)
        {
            case NpcRole.Egitmen:
                // Soluk mavi yarı saydam kapsül gövde + kask küpü
                Kapsul("Govde", model, new Vector3(0f, 1.0f, 0f), new Vector3(0.90f, 1.0f, 0.90f), npcMat, false);
                Kutu("Kask", model, new Vector3(0f, 1.88f, 0.02f), new Vector3(0.58f, 0.50f, 0.62f), npcMat, false);
                Kutu("KaskSiperi", model, new Vector3(0f, 1.86f, 0.34f), new Vector3(0.42f, 0.12f, 0.08f), aksesuarKoyu, false);
                break;

            case NpcRole.Tuccar:
                // Turuncu kapsül + sırtında kutu çanta + yanında küçük tezgâh (tezgâh Model'in parçası)
                Kapsul("Govde", model, new Vector3(0f, 1.0f, 0f), new Vector3(0.95f, 1.0f, 0.95f), npcMat, false);
                Kutu("Canta", model, new Vector3(0f, 1.15f, -0.52f), new Vector3(0.60f, 0.72f, 0.36f), aksesuarTas, false);
                Kutu("TezgahGovde", model, new Vector3(1.20f, 0.42f, 0.15f), new Vector3(1.10f, 0.84f, 0.70f), aksesuarKoyu, false);
                Kutu("TezgahUst", model, new Vector3(1.20f, 0.88f, 0.15f), new Vector3(1.24f, 0.10f, 0.82f), aksesuarTas, false);
                Kutu("TezgahSandik", model, new Vector3(1.10f, 1.05f, 0.12f), new Vector3(0.32f, 0.24f, 0.24f), npcMat, false);
                break;

            case NpcRole.ZarUstasi:
            {
                // Kemik beyazı kambur kapsül + yanında örs/kütük
                GameObject govde = Kapsul("Govde", model, new Vector3(0f, 0.88f, 0.08f),
                    new Vector3(0.88f, 0.88f, 0.88f), npcMat, false);
                govde.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);

                Kutu("Kutuk", model, new Vector3(-1.05f, 0.32f, 0.20f), new Vector3(0.64f, 0.64f, 0.64f), aksesuarTas, false);
                Kutu("Ors", model, new Vector3(-1.05f, 0.75f, 0.20f), new Vector3(0.76f, 0.22f, 0.42f), aksesuarKoyu, false);
                break;
            }

            case NpcRole.FisiltiRuhu:
                // Soluk mor küçük süzülen küre + arkasında/altında küçük süzülen iz
                Kure("Kure", model, new Vector3(0f, 1.55f, 0f), Vector3.one * 0.62f, npcMat, false);
                Kure("Iz_1", model, new Vector3(0f, 1.12f, -0.14f), Vector3.one * 0.34f, npcMat, false);
                Kure("Iz_2", model, new Vector3(0.06f, 0.78f, -0.26f), Vector3.one * 0.22f, npcMat, false);
                Kure("Iz_3", model, new Vector3(-0.05f, 0.52f, -0.34f), Vector3.one * 0.13f, npcMat, false);
                break;

            case NpcRole.Tilki:
            {
                // Kızıl alçak kutu gövde + baş + iki üçgenimsi kulak (döndürülmüş küçük küpler) + kuyruk
                Kutu("Govde", model, new Vector3(0f, 0.38f, 0f), new Vector3(0.54f, 0.44f, 0.92f), npcMat, false);
                Kutu("Bas", model, new Vector3(0f, 0.58f, 0.46f), new Vector3(0.42f, 0.36f, 0.44f), npcMat, false);

                GameObject kulakSol = Kutu("KulakSol", model, new Vector3(-0.14f, 0.82f, 0.42f),
                    new Vector3(0.14f, 0.22f, 0.10f), npcMat, false);
                kulakSol.transform.localRotation = Quaternion.Euler(10f, 0f, 35f);

                GameObject kulakSag = Kutu("KulakSag", model, new Vector3(0.14f, 0.82f, 0.42f),
                    new Vector3(0.14f, 0.22f, 0.10f), npcMat, false);
                kulakSag.transform.localRotation = Quaternion.Euler(10f, 0f, -35f);

                GameObject kuyruk = Kutu("Kuyruk", model, new Vector3(0f, 0.44f, -0.68f),
                    new Vector3(0.22f, 0.22f, 0.62f), npcMat, false);
                kuyruk.transform.localRotation = Quaternion.Euler(18f, 0f, 0f);
                break;
            }
        }
    }
}
#endif
