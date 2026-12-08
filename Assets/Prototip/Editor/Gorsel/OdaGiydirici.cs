using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Editör zamanı, kararlı seed'li (FNV-1a) yeraltı oda giydiricisi.
/// Birleşik prosedürel zemin mesh'i, tehlike/su/köprü, kenar şeridi, uçurum kenarı,
/// dış çevre halkası, yukarıdan sarkanlar, oyun alanı dekoru, ışık bütçesi,
/// tavan çatlağı ışık hüzmesi ve ortam parçacık efektlerini kurar.
/// </summary>
public static class OdaGiydirici
{
    // =========================================================================
    // Kural Sabitleri (rapor ve ince ayar için merkezi)
    // =========================================================================

    public const float KaroPahGenisligi = 0.018f;
    public const float KaroPahDerinligi = 0.008f;
    public const float UcurumDuvarDerinligi = 8.0f;
    public const float TehlikeCukurDerinligi = 0.42f;
    public const float MahzenCukurDipDerinligi = 2.2f;
    public const float SuYuzeyiYuksekligi = -0.12f;
    public const float ZeminVaryantOrani = 0.05f; // Kit zemin parçaları açık hücre kullandığından seyrek tutulur

    public const float KenarSeridiMinOfset = 0.7f;
    public const float KenarSeridiMaxOfset = 2.6f;
    public const float KenarYuksekAdim = 3.1f;
    public const float KenarAlcakAdim = 2.6f;
    public const float KenarOlcekSapma = 0.15f; // ±%15
    public const float KenarHafifDonusAci = 16f;
    public const float KenarAlcakMaksYukseklik = 1.0f;

    public const float DisHalkaIcMesafe = 3.5f;
    public const float DisHalkaDisMesafe = 14.5f;
    public const float DisZeminGenisleme = 26f;

    public const int SarkanMinAdet = 6;
    public const int SarkanMaxAdet = 10;
    public const float SarkanMinY = 5.0f;
    public const float SarkanMaxY = 8.0f;

    public const int OyunAlaniMinAdet = 3;
    public const int OyunAlaniMaxAdet = 6;
    public const float OyunAlaniMaksYukseklik = 1.25f;
    public const float OyunAlaniKapiMesafe = 3.0f;
    public const float OyunAlaniDogmaMesafe = 1.5f;
    public const float OyunAlaniPropAraligi = 3.0f;

    public const int MaksimumNoktaIsik = 8;
    public const int MaksimumGolgeliIsik = 2;
    public const float IsikAraligi = 5.2f;
    public const float TavanHuzmesiOrani = 0.30f;

    // =========================================================================
    // Kararlı FNV-1a Hash ve XorShift32 Rastgele Üreteci
    // =========================================================================

    /// <summary>
    /// Düzen adı ve alan adından çalışma oturumundan bağımsız 32-bit FNV-1a seed üretir.
    /// </summary>
    public static int KararliSeedHesapla(string duzenAdi, string alanAdi)
    {
        string birlesik = (duzenAdi ?? string.Empty) + "|" + (alanAdi ?? string.Empty);
        byte[] baytlar = Encoding.UTF8.GetBytes(birlesik);

        uint hash = 2166136261u;
        for (int i = 0; i < baytlar.Length; i++)
        {
            hash ^= baytlar[i];
            hash *= 16777619u;
        }

        return unchecked((int)hash);
    }

    private struct KararliRastgele
    {
        private uint durum;

        public KararliRastgele(int seed)
        {
            durum = unchecked((uint)seed);
            if (durum == 0u) durum = 0x9E3779B9u;
        }

        public uint SonrakiUInt()
        {
            uint x = durum;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            durum = x;
            return x;
        }

        public float SonrakiFloat()
        {
            return (SonrakiUInt() & 0x00FFFFFFu) / 16777216f;
        }

        public float Aralik(float min, float max)
        {
            return min + (max - min) * SonrakiFloat();
        }

        public int AralikInt(int minDahil, int maxHaric)
        {
            if (maxHaric <= minDahil) return minDahil;
            return minDahil + (int)(SonrakiUInt() % (uint)(maxHaric - minDahil));
        }
    }

    private struct KopruAlani
    {
        public int minX;
        public int maxX;
        public int minSatir;
        public int maxSatir;
        public bool doguBatiYonlu;
    }

    // =========================================================================
    // Genel Giriş API'si
    // =========================================================================

    /// <summary>
    /// Verilen oda düzenini, dekor kitini ve alan görsel ayarını kullanarak
    /// kararlı seed ile tamamen giydirir.
    /// </summary>
    public static void Giydir(
        RoomLayoutData duzen,
        DekorKiti kit,
        AlanGorselAyari alan,
        Transform odaKok,
        int seed)
    {
        Giydir(duzen, kit, alan, odaKok, seed, false);
    }

    /// <summary>
    /// Odayı giydirir; huzmeZorla true ise tavan çatlağı ışık hüzmesi kesin olarak eklenir.
    /// </summary>
    public static void Giydir(
        RoomLayoutData duzen,
        DekorKiti kit,
        AlanGorselAyari alan,
        Transform odaKok,
        int seed,
        bool huzmeZorla)
    {
        if (duzen == null || odaKok == null || duzen.Rows == null || duzen.Width <= 0 || duzen.Height <= 0)
        {
            Debug.LogWarning("[Oda Giydirici] Geçersiz oda düzeni veya kök nesne.");
            return;
        }

        string[] satirlar = duzen.Rows;
        int genislik = duzen.Width;
        int yukseklik = duzen.Height;
        string alanAdi = alan != null && !string.IsNullOrEmpty(alan.AlanAdi)
            ? alan.AlanAdi
            : (kit != null ? kit.AlanAdi : "Mahzen");
        bool ormanMi = alanAdi.IndexOf("Orman", StringComparison.OrdinalIgnoreCase) >= 0;
        Material alanMat = alan != null ? alan.Malzeme : null;

        OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);
        KararliRastgele rng = new KararliRastgele(seed);

        // Önceki giydirme kökü varsa temizle (idempotent)
        Transform eskiGiydirme = odaKok.Find("Giydirme");
        if (eskiGiydirme != null) UnityEngine.Object.DestroyImmediate(eskiGiydirme.gameObject);

        GameObject giydirmeKok = new GameObject("Giydirme");
        giydirmeKok.transform.SetParent(odaKok, false);

        // Alt gruplar
        Transform zeminGrup = AltGrup(giydirmeKok.transform, "Zemin");
        Transform tehlikeGrup = AltGrup(giydirmeKok.transform, "Tehlike");
        Transform kenarGrup = AltGrup(giydirmeKok.transform, "KenarSeridi");
        Transform ucurumGrup = AltGrup(giydirmeKok.transform, "Ucurum");
        Transform disHalkaGrup = AltGrup(giydirmeKok.transform, "DisCevreHalkasi");
        Transform sarkanGrup = AltGrup(giydirmeKok.transform, "Sarkanlar");
        Transform oyunAlaniGrup = AltGrup(giydirmeKok.transform, "OyunAlaniDekor");
        Transform isikGrup = AltGrup(giydirmeKok.transform, "Isiklar");
        Transform efektGrup = AltGrup(giydirmeKok.transform, "OrtamEfektleri");

        // Köprü karolarını önceden bul (4A vb.)
        bool[,] kopruMaskesi = new bool[genislik, yukseklik];
        List<KopruAlani> kopruler = KopruleriTespitEt(satirlar, genislik, yukseklik, kopruMaskesi);

        // 1) Birleşik prosedürel zemin mesh'i + zemin varyantları
        BirlesikZeminMeshKur(satirlar, genislik, yukseklik, ormanMi, alanMat, zeminGrup, ref rng);
        ZeminVaryantlariniYerlestir(satirlar, genislik, yukseklik, kopruMaskesi, kit, alanMat, zeminGrup, ref rng);

        // 2) Tehlike ('H') yüzeyi, propları, kenar süsleri ve köprüler
        TehlikeVeKopruleriKur(satirlar, genislik, yukseklik, ormanMi, kopruler, kit, alanMat, efektler, tehlikeGrup, ref rng);

        // 3) Kenar şeridi (Kuzey/Doğu yüksek + derinlik + ışık adayları; Güney/Batı alçak; köşeler)
        List<Vector3> isikAdayKonumlari = new List<Vector3>();
        KenarSeridiniKur(satirlar, genislik, yukseklik, ormanMi, kit, alanMat, kenarGrup, isikAdayKonumlari, ref rng);

        // 4) Boşluk ('V') kenarları ve dipsiz uçurum içi
        UcurumlariKur(satirlar, genislik, yukseklik, ormanMi, kit, alanMat, efektler, ucurumGrup, ref rng);

        // 5) Dış çevre halkası (10-15 birim) + kadrajda boşluk kalmaması için dış zemin eteği
        DisCevreHalkasiniKur(satirlar, genislik, yukseklik, ormanMi, kit, alanMat, efektler, disHalkaGrup, ref rng);

        // 6) Yukarıdan sarkanlar (6-10 adet, Kuzey/Doğu üstünde Y=5..8)
        SarkanlariKur(satirlar, genislik, yukseklik, ormanMi, kit, alanMat, sarkanGrup, ref rng);

        // 7) Oynanabilir alan dekoru (3-6 adet, sıkı mesafe kuralları + düşük BoxCollider)
        OyunAlaniDekorunuKur(satirlar, genislik, yukseklik, kopruMaskesi, kit, alanMat, oyunAlaniGrup, ref rng);

        // 8) Işık kaynakları (oda başına en fazla 8 gerçek zamanlı nokta ışık, 1-2 gölgeli)
        OdaIsiklariniKur(isikAdayKonumlari, ormanMi, kit, alanMat, efektler, isikGrup, ref rng);

        // 9) Tavan çatlağı ışık hüzmesi (%30 seed'li ya da huzmeZorla)
        if (huzmeZorla || rng.SonrakiFloat() < TavanHuzmesiOrani)
        {
            TavanIsikHuzmesiKur(satirlar, genislik, yukseklik, ormanMi, efektler, efektGrup, ref rng);
        }

        // 10) Ortam parçacık efektleri (toz, tavan tozu, damlayan su / ateş böcekleri, bataklık sisi)
        OrtamEfektleriniKur(satirlar, genislik, yukseklik, ormanMi, efektler, efektGrup, ref rng);

        // Statik bayrakları (batching) güvenli biçimde uygula
        StatikBayraklariUygula(giydirmeKok.transform);
    }

    // =========================================================================
    // Son Sığınak Giriş API'si (kat planı tabanlı, düzensiz sınırlı tek alan)
    // =========================================================================

    /// <summary>
    /// Son Sığınak kat planını giydirir: birleşik zemin mesh'i (%85/%11/%4 ton), kenar şeridi
    /// (kuzey/doğu yüksek, güney/batı alçak), plan içindeki boşlukları da kapatan dış zemin eteği,
    /// dış çevre halkası, sarkanlar ve havada toz. Işık, oyun alanı dekoru ve istasyonlar
    /// çağıran kurucu tarafından yerleştirilir. haricAlanlar (kök yerel XZ) içine düşen kenar/halka
    /// propları silinir (kapılar, zindan girişi, niş önü boş kalsın).
    /// Plan karakterleri: '.' yürünebilir, 'G' batı/güney şeridi atlanan kapı, '1' kuzey/doğu şeridi
    /// atlanan kapı, '#' iç duvar/niş (zemin değil), ' ' oda dışı.
    /// </summary>
    public static void SiginakGiydir(
        string[] satirlar,
        int genislik,
        int yukseklik,
        DekorKiti kit,
        AlanGorselAyari alan,
        Transform kok,
        int seed,
        List<Bounds> haricAlanlar,
        List<Bounds> etekBosluklari = null)
    {
        if (satirlar == null || kok == null || genislik <= 0 || yukseklik <= 0)
        {
            Debug.LogWarning("[Oda Giydirici] Sığınak planı veya kök nesne geçersiz.");
            return;
        }

        Material alanMat = alan != null ? alan.Malzeme : null;
        OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);
        KararliRastgele rng = new KararliRastgele(seed);

        Transform eskiGiydirme = kok.Find("Giydirme");
        if (eskiGiydirme != null) UnityEngine.Object.DestroyImmediate(eskiGiydirme.gameObject);

        GameObject giydirmeKok = new GameObject("Giydirme");
        giydirmeKok.transform.SetParent(kok, false);

        Transform zeminGrup = AltGrup(giydirmeKok.transform, "Zemin");
        Transform kenarGrup = AltGrup(giydirmeKok.transform, "KenarSeridi");
        Transform disHalkaGrup = AltGrup(giydirmeKok.transform, "DisCevreHalkasi");
        Transform sarkanGrup = AltGrup(giydirmeKok.transform, "Sarkanlar");
        Transform efektGrup = AltGrup(giydirmeKok.transform, "OrtamEfektleri");

        // 1) Birleşik zemin mesh'i (MeshCollider ile NavMesh yüzeyi)
        BirlesikZeminMeshKur(satirlar, genislik, yukseklik, false, alanMat, zeminGrup, ref rng);

        // 2) Kenar şeridi (ışık adayları kullanılmaz; ışık bütçesini kurucu yönetir)
        List<Vector3> isikAdaylari = new List<Vector3>();
        KenarSeridiniKur(satirlar, genislik, yukseklik, false, kit, alanMat, kenarGrup, isikAdaylari, ref rng);

        // 3) Dış zemin eteği (plan içi boşluklar dahil) + dipsiz taban + katmanlı dış halka
        SiginakDisHalkasiniKur(satirlar, genislik, yukseklik, kit, alanMat, efektler, disHalkaGrup, haricAlanlar, etekBosluklari, ref rng);

        // 4) Yukarıdan sarkanlar (kuzey/doğu)
        SarkanlariKur(satirlar, genislik, yukseklik, false, kit, alanMat, sarkanGrup, ref rng);

        // 5) Havada süzülen toz (salonun tamamı)
        if (efektler.mahzenHavadaToz != null)
        {
            GameObject toz = EfektOrnekle(efektler.mahzenHavadaToz, efektGrup, new Vector3(0f, 2.4f, 0f), "HavadaToz");
            if (toz != null && toz.TryGetComponent(out ParticleSystem ps))
            {
                ParticleSystem.ShapeModule sekil = ps.shape;
                sekil.scale = new Vector3(genislik * 0.9f, 4.2f, yukseklik * 0.9f);
            }
        }

        // 6) Hariç alanlara düşen kenar/halka/sarkan proplarını temizle
        HaricAlanlardakileriSil(kenarGrup, haricAlanlar);
        HaricAlanlardakileriSil(disHalkaGrup, haricAlanlar);
        HaricAlanlardakileriSil(sarkanGrup, haricAlanlar);

        StatikBayraklariUygula(giydirmeKok.transform);
    }

    /// <summary>
    /// Belirli bir hedef noktaya (kök yerel) tavan çatlağından inen görünür ışık hüzmesi konisi ve
    /// içinde süzülen toz kurar. Sığınak'ta Tanrısal Zar'ın üstündeki hüzme için kullanılır.
    /// </summary>
    public static GameObject HedefliHuzmeKur(Transform ebeveyn, Vector3 hedef, Quaternion egim, Material mat,
        float ustYaricap, float altYaricap, float boy)
    {
        if (ebeveyn == null) return null;
        OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);

        GameObject huzmeKok = new GameObject("TavanIsikHuzmesi");
        huzmeKok.transform.SetParent(ebeveyn, false);
        huzmeKok.transform.localPosition = hedef + new Vector3(0f, -0.15f, 0f);
        huzmeKok.transform.localRotation = egim;

        GameObject koniGo = new GameObject("HuzmeKonisi");
        koniGo.transform.SetParent(huzmeKok.transform, false);
        koniGo.AddComponent<MeshFilter>().sharedMesh = AcikKoniMeshOlustur(ustYaricap, altYaricap, boy, 20);
        MeshRenderer mr = koniGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat != null ? mat : efektler.huzmeMahzenMalzeme;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        if (efektler.huzmeTozu != null)
        {
            EfektOrnekle(efektler.huzmeTozu, huzmeKok.transform, Vector3.zero, "HuzmeTozu");
        }
        return huzmeKok;
    }

    /// <summary>Verilen kökün altındaki MeshRenderer'lı statik nesnelere batching bayrağı uygular (dış kurucular için).</summary>
    public static void StatikBayraklariUygulaGenel(Transform kok)
    {
        if (kok != null) StatikBayraklariUygula(kok);
    }

    /// <summary>
    /// Yüksek görsel dekorlara (duvar, kaya kütlesi, sütun, kemer, sarkan) yalnızca kamera
    /// ön-kapama SphereCast taramasının yakalayabileceği tetikleyici (isTrigger=true) bir
    /// BoxCollider ekler. NavMesh, CharacterController ve QueryTriggerInteraction.Ignore
    /// kullanan oyun içi ışınlar tarafından tamamen yok sayılır.
    /// </summary>
    public static void TriggerEngelColliderEkle(GameObject kok, float minYukseklik = 1.2f)
    {
        if (kok == null) return;
        if (kok.GetComponent<Collider>() != null) return;

        Renderer[] rendererlar = kok.GetComponentsInChildren<Renderer>(false);
        if (rendererlar == null || rendererlar.Length == 0) return;

        bool ilk = true;
        Bounds dunyaSinir = default;
        for (int i = 0; i < rendererlar.Length; i++)
        {
            Renderer r = rendererlar[i];
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            if (ilk)
            {
                dunyaSinir = r.bounds;
                ilk = false;
            }
            else
            {
                dunyaSinir.Encapsulate(r.bounds);
            }
        }

        if (ilk || dunyaSinir.size.y < minYukseklik || dunyaSinir.max.y < minYukseklik) return;

        // Dünya sınır köşelerini kapsayıcı yerel uzayına çevirip tetikleyici kutuyu oturt.
        Matrix4x4 dunyadanYerele = kok.transform.worldToLocalMatrix;
        Vector3 min = dunyaSinir.min;
        Vector3 max = dunyaSinir.max;
        Bounds yerelSinir = new Bounds(dunyadanYerele.MultiplyPoint3x4(min), Vector3.zero);
        yerelSinir.Encapsulate(dunyadanYerele.MultiplyPoint3x4(new Vector3(min.x, min.y, max.z)));
        yerelSinir.Encapsulate(dunyadanYerele.MultiplyPoint3x4(new Vector3(min.x, max.y, min.z)));
        yerelSinir.Encapsulate(dunyadanYerele.MultiplyPoint3x4(new Vector3(min.x, max.y, max.z)));
        yerelSinir.Encapsulate(dunyadanYerele.MultiplyPoint3x4(new Vector3(max.x, min.y, min.z)));
        yerelSinir.Encapsulate(dunyadanYerele.MultiplyPoint3x4(new Vector3(max.x, min.y, max.z)));
        yerelSinir.Encapsulate(dunyadanYerele.MultiplyPoint3x4(new Vector3(max.x, max.y, min.z)));
        yerelSinir.Encapsulate(dunyadanYerele.MultiplyPoint3x4(max));

        BoxCollider col = kok.AddComponent<BoxCollider>();
        col.isTrigger = true;
        col.center = yerelSinir.center;
        col.size = yerelSinir.size;
    }

    private static void SiginakDisHalkasiniKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        DekorKiti kit,
        Material alanMat,
        OrtamEfektKurucu.EfektSeti efektler,
        Transform ebeveyn,
        List<Bounds> haricAlanlar,
        List<Bounds> etekBosluklari,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> yuksekHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> disHalkaHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> alcakHavuz = new List<DekorGirdisi>();
        if (kit != null)
        {
            kit.KategoriyeGoreTopla(DekorKategorisi.KenarYuksek, yuksekHavuz);
            kit.KategoriyeGoreTopla(DekorKategorisi.DisHalka, disHalkaHavuz);
            kit.KategoriyeGoreTopla(DekorKategorisi.KenarAlcak, alcakHavuz);
        }

        float yariEn = genislik * 0.5f;
        float yariBoy = yukseklik * 0.5f;

        // 1) Dış zemin eteği: dikdörtgen dışı 2x2 hücreler + plan içindeki ' ' hücreleri (1x1); etek boşlukları
        //    (ör. zindan merdiveninin indiği karanlık) atlanır
        List<Vector3> v = new List<Vector3>(2048);
        List<Vector3> n = new List<Vector3>(2048);
        List<Vector2> uv = new List<Vector2>(2048);
        List<int> t = new List<int>(3072);
        Vector2 koyuUv = PaletUv(0, 0);
        const float etekY = -0.35f;

        float icX = yariEn;
        float icZ = yariBoy;
        float disX = icX + DisZeminGenisleme;
        float disZ = icZ + DisZeminGenisleme;
        for (float gx = -disX; gx < disX; gx += 2f)
        {
            for (float gz = -disZ; gz < disZ; gz += 2f)
            {
                float mx = gx + 1f;
                float mz = gz + 1f;
                if (Mathf.Abs(mx) < icX && Mathf.Abs(mz) < icZ) continue;
                if (HaricIcindeMi(new Vector3(mx, 0f, mz), etekBosluklari)) continue;
                DortgenEkle(v, n, uv, t,
                    new Vector3(gx, etekY, gz), new Vector3(gx, etekY, gz + 2f),
                    new Vector3(gx + 2f, etekY, gz + 2f), new Vector3(gx + 2f, etekY, gz),
                    Vector3.up, koyuUv);
            }
        }

        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (KaroOku(satirlar, x, s) != ' ') continue;
                Vector3 p = KaroYerelKonumu(x, s, genislik, yukseklik);
                if (HaricIcindeMi(p, etekBosluklari)) continue;
                DortgenEkle(v, n, uv, t,
                    new Vector3(p.x - 0.5f, etekY, p.z - 0.5f), new Vector3(p.x - 0.5f, etekY, p.z + 0.5f),
                    new Vector3(p.x + 0.5f, etekY, p.z + 0.5f), new Vector3(p.x + 0.5f, etekY, p.z - 0.5f),
                    Vector3.up, koyuUv);
            }
        }

        if (v.Count > 0)
        {
            Mesh mesh = new Mesh { name = "SiginakDisZeminEtegiMesh" };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();

            GameObject etek = new GameObject("DisZeminEtegi");
            etek.transform.SetParent(ebeveyn, false);
            etek.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = etek.AddComponent<MeshRenderer>();
            mr.sharedMaterial = alanMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        // 2) Dipsiz karanlık taban (merdiven/boşluk altları siyaha erisin)
        Material dipsizMat = efektler.dipsizTabanMahzenMalzeme;
        GameObject dipsizTaban = YedekKutuEkle(ebeveyn, "DipsizKaranlikTaban", new Vector3(0f, -8.1f, 0f),
            new Vector3(genislik + DisZeminGenisleme * 2f, 0.2f, yukseklik + DisZeminGenisleme * 2f),
            Quaternion.identity, dipsizMat != null ? dipsizMat : alanMat, 0, 0);
        if (dipsizTaban != null && dipsizTaban.TryGetComponent(out MeshRenderer dipsizMr))
        {
            dipsizMr.shadowCastingMode = ShadowCastingMode.Off;
            dipsizMr.receiveShadows = false;
        }

        // 3) Kuzey/Doğu: yüksek, karanlığa erien tapınak kütleleri (3 katman)
        float[] mesafeKatmanlari = { 4.8f, 8.8f, 13.0f };
        float[] katmanYogunluk = { 0.85f, 0.6f, 0.4f };
        for (int k = 0; k < mesafeKatmanlari.Length; k++)
        {
            float mesafe = mesafeKatmanlari[k];
            float adim = 4.2f + k * 1.4f;
            for (float x = -yariEn - mesafe; x <= yariEn + mesafe; x += adim)
            {
                if (rng.SonrakiFloat() > katmanYogunluk[k]) continue;
                Vector3 konum = new Vector3(x + rng.Aralik(-1.2f, 1.2f), -0.3f, yariBoy + mesafe + rng.Aralik(-1.0f, 1.4f));
                if (HaricIcindeMi(konum, haricAlanlar)) continue;
                DisHalkaYuksekKoy(konum, false, k, yuksekHavuz, alanMat, ebeveyn, ref rng);
            }
            for (float z = -yariBoy - mesafe * 0.5f; z <= yariBoy + mesafe - adim; z += adim)
            {
                if (rng.SonrakiFloat() > katmanYogunluk[k]) continue;
                Vector3 konum = new Vector3(yariEn + mesafe + rng.Aralik(-1.0f, 1.4f), -0.3f, z + rng.Aralik(-1.2f, 1.2f));
                if (HaricIcindeMi(konum, haricAlanlar)) continue;
                DisHalkaYuksekKoy(konum, false, k, yuksekHavuz, alanMat, ebeveyn, ref rng);
            }
        }

        // 4) Güney/Batı: alçak moloz ve taş yığınları (kamerayı kapatmaz)
        float[] alcakKatmanlar = { 4.2f, 8.2f, 12.2f };
        float[] alcakYogunluk = { 0.55f, 0.38f, 0.22f };
        for (int k = 0; k < alcakKatmanlar.Length; k++)
        {
            float mesafe = alcakKatmanlar[k];
            float adim = 4.6f + k * 1.4f;
            for (float x = -yariEn - mesafe; x <= yariEn + mesafe * 0.7f; x += adim)
            {
                if (rng.SonrakiFloat() > alcakYogunluk[k]) continue;
                Vector3 konum = new Vector3(x + rng.Aralik(-1.2f, 1.2f), -0.25f, -yariBoy - mesafe + rng.Aralik(-1.2f, 1.2f));
                if (HaricIcindeMi(konum, haricAlanlar)) continue;
                DisHalkaAlcakKoy(konum, disHalkaHavuz, alcakHavuz, alanMat, ebeveyn, ref rng);
            }
            for (float z = -yariBoy - mesafe + adim; z <= yariBoy + mesafe * 0.7f; z += adim)
            {
                if (rng.SonrakiFloat() > alcakYogunluk[k]) continue;
                Vector3 konum = new Vector3(-yariEn - mesafe + rng.Aralik(-1.2f, 1.2f), -0.25f, z + rng.Aralik(-1.2f, 1.2f));
                if (HaricIcindeMi(konum, haricAlanlar)) continue;
                DisHalkaAlcakKoy(konum, disHalkaHavuz, alcakHavuz, alanMat, ebeveyn, ref rng);
            }
        }
    }

    private static bool HaricIcindeMi(Vector3 p, List<Bounds> haricAlanlar)
    {
        if (haricAlanlar == null) return false;
        for (int i = 0; i < haricAlanlar.Count; i++)
        {
            Bounds b = haricAlanlar[i];
            if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z) return true;
        }
        return false;
    }

    private static void HaricAlanlardakileriSil(Transform grup, List<Bounds> haricAlanlar)
    {
        if (grup == null || haricAlanlar == null || haricAlanlar.Count == 0) return;
        for (int i = grup.childCount - 1; i >= 0; i--)
        {
            Transform c = grup.GetChild(i);
            if (HaricIcindeMi(c.localPosition, haricAlanlar)) UnityEngine.Object.DestroyImmediate(c.gameObject);
        }
    }

    // =========================================================================
    // 1. ZEMİN — Birleşik Prosedürel Mesh + Varyant Karolar
    // =========================================================================

    private static void BirlesikZeminMeshKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool ormanMi,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        List<Vector3> noktalar = new List<Vector3>(genislik * yukseklik * 20);
        List<Vector3> normaller = new List<Vector3>(genislik * yukseklik * 20);
        List<Vector2> uvler = new List<Vector2>(genislik * yukseklik * 20);
        List<int> ucgenler = new List<int>(genislik * yukseklik * 30);

        Vector2 uvAna = PaletUv(1, 1);
        Vector2 uvKoyu = PaletUv(1, 0);
        Vector2 uvAcik = PaletUv(1, 2);
        // Derz çizgisi ince ve az kontrastlı olsun (siyah yerine ana yüzeyin koyu tonu)
        Vector2 uvDerz = PaletUv(1, 0);
        Vector2 uvUcurumUst = PaletUv(1, 0);
        Vector2 uvUcurumAlt = PaletUv(0, 0);
        Vector2 uvCukur = PaletUv(0, 0);

        float icYarim = 0.5f - KaroPahGenisligi;
        bool[,] acikKaro = new bool[genislik, yukseklik];

        for (int satir = 0; satir < yukseklik; satir++)
        {
            for (int x = 0; x < genislik; x++)
            {
                char c = KaroOku(satirlar, x, satir);
                if (!ZeminKarosuMu(c)) continue;

                Vector3 merkez = KaroYerelKonumu(x, satir, genislik, yukseklik);
                float cx = merkez.x;
                float cz = merkez.z;

                if (c == 'H')
                {
                    // Tehlike karosu: çökük taban; Mahzen'de karanlık derin çukur duvarları, Orman'da su havuzu
                    float tabanY = ormanMi ? -TehlikeCukurDerinligi : -MahzenCukurDipDerinligi;
                    DortgenEkle(noktalar, normaller, uvler, ucgenler,
                        new Vector3(cx - 0.5f, tabanY, cz - 0.5f),
                        new Vector3(cx - 0.5f, tabanY, cz + 0.5f),
                        new Vector3(cx + 0.5f, tabanY, cz + 0.5f),
                        new Vector3(cx + 0.5f, tabanY, cz - 0.5f),
                        Vector3.up, uvCukur);

                    // Bitişik normal zeminlere karşı iç çukur duvarları
                    if (NormalZeminMi(KaroOku(satirlar, x, satir - 1)))
                        DikeySeritEkle(noktalar, normaller, uvler, ucgenler, cx - 0.5f, cz + 0.5f, cx + 0.5f, cz + 0.5f, 0f, tabanY, Vector3.back, uvUcurumUst, uvUcurumAlt, 2);
                    if (NormalZeminMi(KaroOku(satirlar, x, satir + 1)))
                        DikeySeritEkle(noktalar, normaller, uvler, ucgenler, cx + 0.5f, cz - 0.5f, cx - 0.5f, cz - 0.5f, 0f, tabanY, Vector3.forward, uvUcurumUst, uvUcurumAlt, 2);
                    if (NormalZeminMi(KaroOku(satirlar, x - 1, satir)))
                        DikeySeritEkle(noktalar, normaller, uvler, ucgenler, cx - 0.5f, cz - 0.5f, cx - 0.5f, cz + 0.5f, 0f, tabanY, Vector3.right, uvUcurumUst, uvUcurumAlt, 2);
                    if (NormalZeminMi(KaroOku(satirlar, x + 1, satir)))
                        DikeySeritEkle(noktalar, normaller, uvler, ucgenler, cx + 0.5f, cz + 0.5f, cx + 0.5f, cz - 0.5f, 0f, tabanY, Vector3.left, uvUcurumUst, uvUcurumAlt, 2);
                }
                else
                {
                    // Normal yürünebilir + kapı karosu: %85 normal, %11 koyu, %4 açık (açık ton zeminden çok sıçradığı için seyrek; iki açık karo yan yana gelmez)
                    float tonSec = rng.SonrakiFloat();
                    Vector2 karoUv;
                    if (tonSec < 0.85f)
                    {
                        karoUv = uvAna;
                    }
                    else if (tonSec < 0.96f)
                    {
                        karoUv = uvKoyu;
                    }
                    else
                    {
                        bool komsuAcik = (x > 0 && acikKaro[x - 1, satir])
                            || (satir > 0 && acikKaro[x, satir - 1]);
                        if (komsuAcik)
                        {
                            karoUv = uvAna;
                        }
                        else
                        {
                            karoUv = uvAcik;
                            acikKaro[x, satir] = true;
                        }
                    }

                    // Kapı eşiklerinde hafif belirgin açık ton
                    if (c == 'G' || c == '1' || c == '2')
                    {
                        karoUv = uvAcik;
                        acikKaro[x, satir] = true;
                    }

                    // İç düz üst yüz (ince pah içeride)
                    DortgenEkle(noktalar, normaller, uvler, ucgenler,
                        new Vector3(cx - icYarim, 0f, cz - icYarim),
                        new Vector3(cx - icYarim, 0f, cz + icYarim),
                        new Vector3(cx + icYarim, 0f, cz + icYarim),
                        new Vector3(cx + icYarim, 0f, cz - icYarim),
                        Vector3.up, karoUv);

                    // 4 kenar ince, az kontrastlı derz pahı
                    float dy = -KaroPahDerinligi;
                    // Kuzey pah
                    DortgenEkle(noktalar, normaller, uvler, ucgenler,
                        new Vector3(cx - icYarim, 0f, cz + icYarim),
                        new Vector3(cx - 0.5f, dy, cz + 0.5f),
                        new Vector3(cx + 0.5f, dy, cz + 0.5f),
                        new Vector3(cx + icYarim, 0f, cz + icYarim),
                        new Vector3(0f, 0.94f, 0.34f).normalized, uvDerz);
                    // Güney pah
                    DortgenEkle(noktalar, normaller, uvler, ucgenler,
                        new Vector3(cx + icYarim, 0f, cz - icYarim),
                        new Vector3(cx + 0.5f, dy, cz - 0.5f),
                        new Vector3(cx - 0.5f, dy, cz - 0.5f),
                        new Vector3(cx - icYarim, 0f, cz - icYarim),
                        new Vector3(0f, 0.94f, -0.34f).normalized, uvDerz);
                    // Doğu pah
                    DortgenEkle(noktalar, normaller, uvler, ucgenler,
                        new Vector3(cx + icYarim, 0f, cz + icYarim),
                        new Vector3(cx + 0.5f, dy, cz + 0.5f),
                        new Vector3(cx + 0.5f, dy, cz - 0.5f),
                        new Vector3(cx + icYarim, 0f, cz - icYarim),
                        new Vector3(0.34f, 0.94f, 0f).normalized, uvDerz);
                    // Batı pah
                    DortgenEkle(noktalar, normaller, uvler, ucgenler,
                        new Vector3(cx - icYarim, 0f, cz - icYarim),
                        new Vector3(cx - 0.5f, dy, cz - 0.5f),
                        new Vector3(cx - 0.5f, dy, cz + 0.5f),
                        new Vector3(cx - icYarim, 0f, cz + icYarim),
                        new Vector3(-0.34f, 0.94f, 0f).normalized, uvDerz);
                }

                // 'V' boşluk kenarlarına aşağı 6 birim inen yan yüzler (alt solma ile karanlığa erir)
                float ustY = c == 'H' ? -TehlikeCukurDerinligi : -KaroPahDerinligi;
                float dipY = -UcurumDuvarDerinligi;

                if (KaroOku(satirlar, x, satir - 1) == 'V')
                    DikeySeritEkle(noktalar, normaller, uvler, ucgenler, cx + 0.5f, cz + 0.5f, cx - 0.5f, cz + 0.5f, ustY, dipY, Vector3.forward, uvUcurumUst, uvUcurumAlt, 3);
                if (KaroOku(satirlar, x, satir + 1) == 'V')
                    DikeySeritEkle(noktalar, normaller, uvler, ucgenler, cx - 0.5f, cz - 0.5f, cx + 0.5f, cz - 0.5f, ustY, dipY, Vector3.back, uvUcurumUst, uvUcurumAlt, 3);
                if (KaroOku(satirlar, x - 1, satir) == 'V')
                    DikeySeritEkle(noktalar, normaller, uvler, ucgenler, cx - 0.5f, cz + 0.5f, cx - 0.5f, cz - 0.5f, ustY, dipY, Vector3.left, uvUcurumUst, uvUcurumAlt, 3);
                if (KaroOku(satirlar, x + 1, satir) == 'V')
                    DikeySeritEkle(noktalar, normaller, uvler, ucgenler, cx + 0.5f, cz - 0.5f, cx + 0.5f, cz + 0.5f, ustY, dipY, Vector3.right, uvUcurumUst, uvUcurumAlt, 3);
            }
        }

        Mesh mesh = new Mesh { name = "OdaZeminMesh" };
        if (noktalar.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(noktalar);
        mesh.SetNormals(normaller);
        mesh.SetUVs(0, uvler);
        mesh.SetTriangles(ucgenler, 0);
        mesh.RecalculateBounds();

        GameObject go = new GameObject("ZeminMesh");
        go.transform.SetParent(ebeveyn, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = alanMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;

        MeshCollider col = go.AddComponent<MeshCollider>();
        col.sharedMesh = mesh;
    }

    private static void ZeminVaryantlariniYerlestir(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool[,] kopruMaskesi,
        DekorKiti kit,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> tumHavuz = new List<DekorGirdisi>();
        if (kit != null) kit.KategoriyeGoreTopla(DekorKategorisi.Zemin, tumHavuz);
        if (tumHavuz.Count == 0) return;

        // Kırık kenar karoları ('KirikKenar') yalnızca uçurum ('V') sınırındaki zemin karolarına yerleştirilir
        List<DekorGirdisi> duzHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> kirikKenarHavuz = new List<DekorGirdisi>();
        for (int i = 0; i < tumHavuz.Count; i++)
        {
            DekorGirdisi g = tumHavuz[i];
            if (g.Ad != null && g.Ad.IndexOf("KirikKenar", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                kirikKenarHavuz.Add(g);
            }
            else
            {
                duzHavuz.Add(g);
            }
        }

        for (int satir = 0; satir < yukseklik; satir++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (KaroOku(satirlar, x, satir) != '.' || kopruMaskesi[x, satir]) continue;

                // Uçurum ('V') bitişiğindeyse kırık kenar varyantını uçuruma dönük dene
                if (kirikKenarHavuz.Count > 0)
                {
                    bool vGuney = KaroOku(satirlar, x, satir + 1) == 'V';
                    bool vKuzey = KaroOku(satirlar, x, satir - 1) == 'V';
                    bool vBati = KaroOku(satirlar, x - 1, satir) == 'V';
                    bool vDogu = KaroOku(satirlar, x + 1, satir) == 'V';
                    if (vGuney || vKuzey || vBati || vDogu)
                    {
                        if (rng.SonrakiFloat() < 0.35f)
                        {
                            float rotY = vGuney ? 0f : (vKuzey ? 180f : (vBati ? 90f : -90f));
                            Vector3 kenarKonum = KaroYerelKonumu(x, satir, genislik, yukseklik) + new Vector3(0f, 0.005f, 0f);
                            PropOrnekle(AgirlikliSec(kirikKenarHavuz, ref rng), ebeveyn, kenarKonum,
                                Quaternion.Euler(0f, rotY, 0f), Vector3.one, false, alanMat);
                        }
                        continue;
                    }
                }

                if (duzHavuz.Count == 0 || rng.SonrakiFloat() >= ZeminVaryantOrani) continue;

                DekorGirdisi secim = AgirlikliSec(duzHavuz, ref rng);
                Vector3 konum = KaroYerelKonumu(x, satir, genislik, yukseklik) + new Vector3(0f, 0.005f, 0f);
                Quaternion donus = Quaternion.Euler(0f, rng.AralikInt(0, 4) * 90f, 0f);
                PropOrnekle(secim, ebeveyn, konum, donus, Vector3.one, false, alanMat);
            }
        }
    }

    // =========================================================================
    // 2. TEHLİKE ('H'), SU YÜZEYİ, KENAR SÜSÜ VE KÖPRÜ
    // =========================================================================

    private static void TehlikeVeKopruleriKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool ormanMi,
        List<KopruAlani> kopruler,
        DekorKiti kit,
        Material alanMat,
        OrtamEfektKurucu.EfektSeti efektler,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> tehlikeHavuzu = new List<DekorGirdisi>();
        List<DekorGirdisi> kenarHavuzu = new List<DekorGirdisi>();
        List<DekorGirdisi> kopruHavuzu = new List<DekorGirdisi>();

        if (kit != null)
        {
            kit.KategoriyeGoreTopla(DekorKategorisi.Tehlike, tehlikeHavuzu);
            kit.KategoriyeGoreTopla(DekorKategorisi.TehlikeKenar, kenarHavuzu);
            kit.KategoriyeGoreTopla(DekorKategorisi.Kopru, kopruHavuzu);
        }

        List<Vector3> suKarolari = new List<Vector3>();

        for (int satir = 0; satir < yukseklik; satir++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (KaroOku(satirlar, x, satir) != 'H') continue;

                Vector3 konum = KaroYerelKonumu(x, satir, genislik, yukseklik);
                suKarolari.Add(konum);

                if (tehlikeHavuzu.Count > 0)
                {
                    DekorGirdisi secim = AgirlikliSec(tehlikeHavuzu, ref rng);
                    Quaternion donus = Quaternion.Euler(0f, rng.AralikInt(0, 4) * 90f, 0f);
                    // Orman'da havuz tabanı modelleri su yüzeyinin (Y=-0,12) altında koyu kalmalı,
                    // böylece karo kenarları sudan çıkıp siyah ızgara çizgisi oluşturmaz
                    Vector3 propKonum = ormanMi ? konum + new Vector3(0f, -0.18f, 0f) : konum;
                    PropOrnekle(secim, ebeveyn, propKonum, donus, Vector3.one, false, alanMat);
                }

                // Tehlike kenar süsleri ('H' ile normal zemin sınırında)
                TehlikeKenarDene(satirlar, x, satir, 0, -1, 180f, genislik, yukseklik, kenarHavuzu, alanMat, ebeveyn, ref rng);
                TehlikeKenarDene(satirlar, x, satir, 0, 1, 0f, genislik, yukseklik, kenarHavuzu, alanMat, ebeveyn, ref rng);
                TehlikeKenarDene(satirlar, x, satir, -1, 0, 90f, genislik, yukseklik, kenarHavuzu, alanMat, ebeveyn, ref rng);
                TehlikeKenarDene(satirlar, x, satir, 1, 0, -90f, genislik, yukseklik, kenarHavuzu, alanMat, ebeveyn, ref rng);
            }
        }

        // Orman'da zehirli yeşil su yüzeyi (tüm 'H' bölgesini kaplayan kesintisiz tek mesh + kabarcıklar)
        if (ormanMi && suKarolari.Count > 0)
        {
            OrmanSuYuzeyiKur(satirlar, genislik, yukseklik, suKarolari, efektler, ebeveyn);
        }

        // Köprü havuzunu tam boy köprü (örn. 4x6 Orman_Kopru_CurukKutuk) ve modüler parça (1x2) olarak ayır
        List<DekorGirdisi> tamKopruHavuzu = new List<DekorGirdisi>();
        List<DekorGirdisi> modulerKopruHavuzu = new List<DekorGirdisi>();
        for (int i = 0; i < kopruHavuzu.Count; i++)
        {
            DekorGirdisi g = kopruHavuzu[i];
            if (g.AyakIzi.y <= 1.5f)
            {
                modulerKopruHavuzu.Add(g);
            }
            else
            {
                tamKopruHavuzu.Add(g);
            }
        }

        // Tespit edilen köprüler ('H' tehlike şeridi veya 'V' uçurum boşluğunu kesen yürünebilir geçitler)
        for (int i = 0; i < kopruler.Count; i++)
        {
            KopruAlani k = kopruler[i];
            float ortaX = (k.minX + k.maxX) * 0.5f - (genislik - 1) * 0.5f;
            float ortaZ = (yukseklik - 1) * 0.5f - (k.minSatir + k.maxSatir) * 0.5f;
            float enX = k.maxX - k.minX + 1;
            float boyZ = k.maxSatir - k.minSatir + 1;
            float hedefEn = k.doguBatiYonlu ? boyZ : enX;
            float hedefBoy = k.doguBatiYonlu ? enX : boyZ;
            // Köprü suyun/boşluğun ve zemin karolarının üstünde net okunur (z-fighting yok)
            Vector3 konum = new Vector3(ortaX, ormanMi ? 0.06f : 0.02f, ortaZ);

            // Önce ölçüsü tam uyan tek parça köprü (örn. 4x6 Orman_Kopru_CurukKutuk) var mı kontrol et
            DekorGirdisi tamEslesen = null;
            for (int t = 0; t < tamKopruHavuzu.Count; t++)
            {
                DekorGirdisi aday = tamKopruHavuzu[t];
                if (Mathf.Abs(hedefEn - aday.AyakIzi.x) <= 0.5f && Mathf.Abs(hedefBoy - aday.AyakIzi.y) <= 0.5f)
                {
                    tamEslesen = aday;
                    break;
                }
            }

            if (tamEslesen != null)
            {
                Vector3 olcek = new Vector3(
                    hedefEn / Mathf.Max(0.5f, tamEslesen.AyakIzi.x),
                    1f,
                    hedefBoy / Mathf.Max(0.5f, tamEslesen.AyakIzi.y));
                Quaternion donus = k.doguBatiYonlu ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                PropOrnekle(tamEslesen, ebeveyn, konum, donus, olcek, false, alanMat);
            }
            else if (modulerKopruHavuzu.Count > 0)
            {
                // Ölçüsü tek parçaya uymayan veya Mahzen taş köprülerinde modüler parçayı uzunluk boyunca parça parça diz
                DekorGirdisi parca = AgirlikliSec(modulerKopruHavuzu, ref rng);
                float parcaEn = Mathf.Max(0.5f, parca.AyakIzi.x);
                float parcaBoy = Mathf.Max(0.5f, parca.AyakIzi.y);
                int parcaSayisi = Mathf.Max(1, Mathf.RoundToInt(hedefBoy / parcaBoy));
                float adimBoy = hedefBoy / parcaSayisi;
                float enOlcek = hedefEn / parcaEn;
                float boyOlcek = adimBoy / parcaBoy;
                Vector3 boyYonu = k.doguBatiYonlu ? Vector3.right : Vector3.forward;
                float temelRotY = k.doguBatiYonlu ? 90f : 0f;

                for (int p = 0; p < parcaSayisi; p++)
                {
                    float ofset = -hedefBoy * 0.5f + (p + 0.5f) * adimBoy;
                    Vector3 parcaKonum = konum + boyYonu * ofset;
                    // Çift/tek parçalarda 180° çevirerek kırık korkuluk siluetini doğal çeşitlendir
                    Quaternion donus = Quaternion.Euler(0f, temelRotY + ((p % 2 == 1) ? 180f : 0f), 0f);
                    PropOrnekle(parca, ebeveyn, parcaKonum, donus, new Vector3(enOlcek, 1f, boyOlcek), false, alanMat);
                }
            }
            else if (kopruHavuzu.Count > 0)
            {
                DekorGirdisi secim = AgirlikliSec(kopruHavuzu, ref rng);
                Vector3 olcek = new Vector3(
                    hedefEn / Mathf.Max(0.5f, secim.AyakIzi.x),
                    1f,
                    hedefBoy / Mathf.Max(0.5f, secim.AyakIzi.y));
                Quaternion donus = k.doguBatiYonlu ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
                PropOrnekle(secim, ebeveyn, konum, donus, olcek, false, alanMat);
            }
            else if (ormanMi)
            {
                // Kit modeli henüz taranmamışsa palet UV'li prosedürel kütük köprü
                YedekKutukKopruKur(ebeveyn, konum, enX, boyZ, k.doguBatiYonlu, alanMat);
            }
        }
    }

    private static void TehlikeKenarDene(
        string[] satirlar,
        int hx,
        int hSatir,
        int dx,
        int dSatir,
        float rotY,
        int genislik,
        int yukseklik,
        List<DekorGirdisi> havuz,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        if (!NormalZeminMi(KaroOku(satirlar, hx + dx, hSatir + dSatir))) return;
        if (rng.SonrakiFloat() > 0.42f) return;

        Vector3 hKonum = KaroYerelKonumu(hx, hSatir, genislik, yukseklik);
        Vector3 kenarOfset = new Vector3(dx * 0.48f, 0f, -dSatir * 0.48f);
        Vector3 konum = hKonum + kenarOfset;
        Quaternion donus = Quaternion.Euler(0f, rotY + rng.Aralik(-14f, 14f), 0f);
        Vector3 olcek = Vector3.one * rng.Aralik(0.85f, 1.15f);

        if (havuz.Count > 0)
        {
            PropOrnekle(AgirlikliSec(havuz, ref rng), ebeveyn, konum, donus, olcek, false, alanMat);
        }
        else
        {
            // Yedek alçak kenar taşı/kök dudağı (koyu palet sütun 0-1)
            YedekKutuEkle(ebeveyn, "TehlikeKenarYedek", konum + new Vector3(0f, 0.11f, 0f),
                new Vector3(0.75f, 0.22f, 0.28f), donus, alanMat, 0, 1);
        }
    }

    private static void OrmanSuYuzeyiKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        List<Vector3> suKarolari,
        OrtamEfektKurucu.EfektSeti efektler,
        Transform ebeveyn)
    {
        // Tüm 'H' bölgesini ortak köşeli, 2x2 alt bölümlü kesintisiz tek mesh olarak üret:
        // böylece dalga hareketinde karo derzi veya siyah çizgi kesinlikle görünmez
        const int altBolum = 2;
        int gridX = genislik * altBolum + 1;
        int gridZ = yukseklik * altBolum + 1;
        int[,] koseIndeks = new int[gridX, gridZ];
        for (int gx = 0; gx < gridX; gx++)
        {
            for (int gz = 0; gz < gridZ; gz++) koseIndeks[gx, gz] = -1;
        }

        List<Vector3> noktalar = new List<Vector3>(suKarolari.Count * 9);
        List<Vector3> normaller = new List<Vector3>(suKarolari.Count * 9);
        List<Vector2> uvler = new List<Vector2>(suKarolari.Count * 9);
        List<int> ucgenler = new List<int>(suKarolari.Count * 24);

        float solKenar = -genislik * 0.5f;
        float ustKenar = yukseklik * 0.5f;
        float adim = 1f / altBolum;

        int KoseAlVeyaEkle(int gx, int gz)
        {
            int idx = koseIndeks[gx, gz];
            if (idx >= 0) return idx;

            float wx = solKenar + gx * adim;
            float wz = ustKenar - gz * adim;
            idx = noktalar.Count;
            noktalar.Add(new Vector3(wx, SuYuzeyiYuksekligi, wz));
            normaller.Add(Vector3.up);
            uvler.Add(new Vector2(wx * 0.1f, wz * 0.1f));
            koseIndeks[gx, gz] = idx;
            return idx;
        }

        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (KaroOku(satirlar, x, s) != 'H') continue;

                for (int dz = 0; dz < altBolum; dz++)
                {
                    for (int dx = 0; dx < altBolum; dx++)
                    {
                        int gx0 = x * altBolum + dx;
                        int gz0 = s * altBolum + dz;
                        // Saat yönünde yukarı bakan (+Y) üçgen düzeni
                        int vSolAlt = KoseAlVeyaEkle(gx0, gz0 + 1);
                        int vSolUst = KoseAlVeyaEkle(gx0, gz0);
                        int vSagUst = KoseAlVeyaEkle(gx0 + 1, gz0);
                        int vSagAlt = KoseAlVeyaEkle(gx0 + 1, gz0 + 1);

                        ucgenler.Add(vSolAlt);
                        ucgenler.Add(vSolUst);
                        ucgenler.Add(vSagUst);
                        ucgenler.Add(vSolAlt);
                        ucgenler.Add(vSagUst);
                        ucgenler.Add(vSagAlt);
                    }
                }
            }
        }

        Vector3 minK = suKarolari[0];
        Vector3 maxK = suKarolari[0];
        for (int i = 1; i < suKarolari.Count; i++)
        {
            Vector3 k = suKarolari[i];
            if (k.x < minK.x) minK.x = k.x;
            if (k.x > maxK.x) maxK.x = k.x;
            if (k.z < minK.z) minK.z = k.z;
            if (k.z > maxK.z) maxK.z = k.z;
        }

        Mesh suMesh = new Mesh { name = "ZehirliSuMesh" };
        if (noktalar.Count > 65000) suMesh.indexFormat = IndexFormat.UInt32;
        suMesh.SetVertices(noktalar);
        suMesh.SetNormals(normaller);
        suMesh.SetUVs(0, uvler);
        suMesh.SetTriangles(ucgenler, 0);
        suMesh.RecalculateBounds();

        GameObject suGo = new GameObject("ZehirliSuYuzeyi");
        suGo.transform.SetParent(ebeveyn, false);
        MeshFilter mf = suGo.AddComponent<MeshFilter>();
        mf.sharedMesh = suMesh;
        MeshRenderer mr = suGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = efektler.suOrmanMalzeme;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
        suGo.AddComponent<SuYuzeyi>();

        // Zehirli su kabarcıkları (büyük su havuzunu kaplayacak şekilde 2-3 yayıcı)
        if (efektler.ormanZehirliKabarcik != null)
        {
            float en = Mathf.Max(2f, maxK.x - minK.x + 1f);
            float boy = Mathf.Max(2f, maxK.z - minK.z + 1f);
            int yayiciSayisi = en > 12f ? 2 : 1;

            for (int i = 0; i < yayiciSayisi; i++)
            {
                float t = yayiciSayisi == 1 ? 0.5f : (i == 0 ? 0.25f : 0.75f);
                Vector3 merkez = new Vector3(Mathf.Lerp(minK.x, maxK.x, t), 0.02f, (minK.z + maxK.z) * 0.5f);
                GameObject kab = EfektOrnekle(efektler.ormanZehirliKabarcik, ebeveyn, merkez, "ZehirliKabarcik_" + (i + 1));
                if (kab != null && kab.TryGetComponent(out ParticleSystem ps))
                {
                    ParticleSystem.ShapeModule sekil = ps.shape;
                    sekil.scale = new Vector3(Mathf.Min(10f, en / yayiciSayisi), 0.05f, Mathf.Min(6f, boy));
                }
            }
        }
    }

    private static List<KopruAlani> KopruleriTespitEt(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool[,] kopruMaskesi)
    {
        List<KopruAlani> sonuc = new List<KopruAlani>();
        bool[,] adayNs = new bool[genislik, yukseklik];
        bool[,] adayDb = new bool[genislik, yukseklik];

        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (!NormalZeminMi(KaroOku(satirlar, x, s))) continue;

                // Batı ve Doğu'da 'H' veya 'V' ile çevrili dar geçit mi (Kuzey-Güney köprüsü)?
                int batiAdim = YondeKopruSiniriMesafesi(satirlar, x, s, -1, 0, 6);
                int doguAdim = YondeKopruSiniriMesafesi(satirlar, x, s, 1, 0, 6);
                if (batiAdim > 0 && doguAdim > 0 && (batiAdim + doguAdim - 1) <= 6)
                {
                    adayNs[x, s] = true;
                    kopruMaskesi[x, s] = true;
                    continue;
                }

                // Kuzey ve Güney'de 'H' veya 'V' ile çevrili dar geçit mi (Doğu-Batı köprüsü)?
                int kuzeyAdim = YondeKopruSiniriMesafesi(satirlar, x, s, 0, -1, 6);
                int guneyAdim = YondeKopruSiniriMesafesi(satirlar, x, s, 0, 1, 6);
                if (kuzeyAdim > 0 && guneyAdim > 0 && (kuzeyAdim + guneyAdim - 1) <= 6)
                {
                    adayDb[x, s] = true;
                    kopruMaskesi[x, s] = true;
                }
            }
        }

        KopruBilesenleriniTopla(adayNs, genislik, yukseklik, false, sonuc);
        KopruBilesenleriniTopla(adayDb, genislik, yukseklik, true, sonuc);

        // Elenen (köprü olmayan geniş ada vb.) karoları maskeden temizle
        Array.Clear(kopruMaskesi, 0, kopruMaskesi.Length);
        for (int i = 0; i < sonuc.Count; i++)
        {
            KopruAlani k = sonuc[i];
            for (int s = k.minSatir; s <= k.maxSatir; s++)
            {
                for (int x = k.minX; x <= k.maxX; x++)
                {
                    if (NormalZeminMi(KaroOku(satirlar, x, s))) kopruMaskesi[x, s] = true;
                }
            }
        }

        return sonuc;
    }

    private static int YondeKopruSiniriMesafesi(string[] satirlar, int x, int s, int dx, int ds, int maksAdim)
    {
        for (int adim = 1; adim <= maksAdim; adim++)
        {
            char c = KaroOku(satirlar, x + dx * adim, s + ds * adim);
            if (c == 'H' || c == 'V') return adim;
            if (!NormalZeminMi(c)) return -1;
        }
        return -1;
    }

    private static void KopruBilesenleriniTopla(
        bool[,] maske,
        int genislik,
        int yukseklik,
        bool doguBati,
        List<KopruAlani> hedef)
    {
        bool[,] ziyaret = new bool[genislik, yukseklik];
        Queue<Vector2Int> kuyruk = new Queue<Vector2Int>();

        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (!maske[x, s] || ziyaret[x, s]) continue;

                int minX = x, maxX = x, minS = s, maxS = s;
                int adet = 0;
                ziyaret[x, s] = true;
                kuyruk.Enqueue(new Vector2Int(x, s));

                while (kuyruk.Count > 0)
                {
                    Vector2Int p = kuyruk.Dequeue();
                    adet++;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.y < minS) minS = p.y;
                    if (p.y > maxS) maxS = p.y;

                    int[] dxs = { 1, -1, 0, 0 };
                    int[] dys = { 0, 0, 1, -1 };
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = p.x + dxs[k];
                        int ny = p.y + dys[k];
                        if (nx >= 0 && nx < genislik && ny >= 0 && ny < yukseklik && maske[nx, ny] && !ziyaret[nx, ny])
                        {
                            ziyaret[nx, ny] = true;
                            kuyruk.Enqueue(new Vector2Int(nx, ny));
                        }
                    }
                }

                int enX = maxX - minX + 1;
                int boyZ = maxS - minS + 1;
                int hedefEn = doguBati ? boyZ : enX;
                int hedefBoy = doguBati ? enX : boyZ;
                // Geniş orta adaları (örn. 6x20 arena şeridi) köprü sayma; dar geçitleri (en ≤ 6, 6'da boy ≤ 8) köprü say
                bool gecerliKopru = adet >= 4 && hedefEn <= 6 && (hedefEn < 6 || hedefBoy <= 8);
                if (gecerliKopru)
                {
                    hedef.Add(new KopruAlani
                    {
                        minX = minX,
                        maxX = maxX,
                        minSatir = minS,
                        maxSatir = maxS,
                        doguBatiYonlu = doguBati
                    });
                }
            }
        }
    }

    // =========================================================================
    // 3. KENAR ŞERİDİ (Kuzey/Doğu Yüksek + Derinlik + Işık; Güney/Batı Alçak)
    // =========================================================================

    private static void KenarSeridiniKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool ormanMi,
        DekorKiti kit,
        Material alanMat,
        Transform ebeveyn,
        List<Vector3> isikAdaylari,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> yuksekHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> alcakHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> koseHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> derinlikHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> disHalkaHavuz = new List<DekorGirdisi>();

        if (kit != null)
        {
            kit.KategoriyeGoreTopla(DekorKategorisi.KenarYuksek, yuksekHavuz);
            kit.KategoriyeGoreTopla(DekorKategorisi.KenarAlcak, alcakHavuz);
            kit.KategoriyeGoreTopla(DekorKategorisi.Kose, koseHavuz);
            kit.KategoriyeGoreTopla(DekorKategorisi.Derinlik, derinlikHavuz);
            kit.KategoriyeGoreTopla(DekorKategorisi.DisHalka, disHalkaHavuz);
        }

        // Odanın dış sınırları boyunca kuzey/doğu/güney/batı kenar noktalarını topla
        List<Vector3> kuzeyKenar = new List<Vector3>();
        List<Vector3> doguKenar = new List<Vector3>();
        List<Vector3> guneyKenar = new List<Vector3>();
        List<Vector3> batiKenar = new List<Vector3>();

        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                char c = KaroOku(satirlar, x, s);
                if (!ZeminKarosuMu(c)) continue;

                Vector3 p = KaroYerelKonumu(x, s, genislik, yukseklik);

                // Dış kenar: komşu oda dışı (' ') ise kenar şeridi ('V' ise uçurumdur)
                if (KaroOku(satirlar, x, s - 1) == ' ' && c != '1' && c != '2')
                    kuzeyKenar.Add(p + new Vector3(0f, 0f, 0.5f));
                if (KaroOku(satirlar, x + 1, s) == ' ' && c != '1' && c != '2')
                    doguKenar.Add(p + new Vector3(0.5f, 0f, 0f));
                if (KaroOku(satirlar, x, s + 1) == ' ' && c != 'G')
                    guneyKenar.Add(p + new Vector3(0f, 0f, -0.5f));
                if (KaroOku(satirlar, x - 1, s) == ' ' && c != 'G')
                    batiKenar.Add(p + new Vector3(-0.5f, 0f, 0f));
            }
        }

        // 1-2 Derinlik ipucu için kuzey ve doğudan birer konum seç
        int derinlikSayaci = 0;
        int hedefDerinlik = rng.AralikInt(1, 3); // 1 veya 2 adet

        // KUZEY (+Z): kesintisiz KenarYuksek + Derinlik + Isik adayları
        YuksekSeritYerlestir(kuzeyKenar, Vector3.forward, 0f, ormanMi, yuksekHavuz, derinlikHavuz, alanMat,
            ebeveyn, isikAdaylari, ref derinlikSayaci, hedefDerinlik, ref rng);

        // DOĞU (+X): kesintisiz KenarYuksek + Derinlik + Isik adayları
        YuksekSeritYerlestir(doguKenar, Vector3.right, 90f, ormanMi, yuksekHavuz, derinlikHavuz, alanMat,
            ebeveyn, isikAdaylari, ref derinlikSayaci, hedefDerinlik, ref rng);

        // GÜNEY (-Z): yalnızca KenarAlcak (≤ 1.0) ve seyrek DisHalka
        AlcakSeritYerlestir(guneyKenar, Vector3.back, 180f, alcakHavuz, disHalkaHavuz, alanMat, ebeveyn, ref rng);

        // BATI (-X): yalnızca KenarAlcak (≤ 1.0) ve seyrek DisHalka
        AlcakSeritYerlestir(batiKenar, Vector3.left, -90f, alcakHavuz, disHalkaHavuz, alanMat, ebeveyn, ref rng);

        // KÖŞELER: KD (yüksek), KB ve GD (orta/yüksek), GB (alçak — kamerayı kapatmasın)
        float yariEn = genislik * 0.5f;
        float yariBoy = yukseklik * 0.5f;

        KoseYerlestir(new Vector3(yariEn + 1.4f, 0f, yariBoy + 1.4f), 45f, true, koseHavuz, yuksekHavuz, alcakHavuz, alanMat, ebeveyn, ref rng);
        KoseYerlestir(new Vector3(-yariEn - 1.4f, 0f, yariBoy + 1.4f), -45f, true, koseHavuz, yuksekHavuz, alcakHavuz, alanMat, ebeveyn, ref rng);
        KoseYerlestir(new Vector3(yariEn + 1.4f, 0f, -yariBoy - 1.4f), 135f, false, koseHavuz, yuksekHavuz, alcakHavuz, alanMat, ebeveyn, ref rng);
        KoseYerlestir(new Vector3(-yariEn - 1.4f, 0f, -yariBoy - 1.4f), -135f, false, koseHavuz, yuksekHavuz, alcakHavuz, alanMat, ebeveyn, ref rng);
    }

    private static void YuksekSeritYerlestir(
        List<Vector3> kenarNoktalari,
        Vector3 disNormal,
        float temelRotY,
        bool ormanMi,
        List<DekorGirdisi> yuksekHavuz,
        List<DekorGirdisi> derinlikHavuz,
        Material alanMat,
        Transform ebeveyn,
        List<Vector3> isikAdaylari,
        ref int derinlikSayaci,
        int hedefDerinlik,
        ref KararliRastgele rng)
    {
        if (kenarNoktalari.Count == 0) return;

        // Noktaları şerit ekseninde sırala
        bool yatay = Mathf.Abs(disNormal.z) > 0.5f;
        kenarNoktalari.Sort((a, b) => yatay ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));

        float sonPropEksen = float.NegativeInfinity;
        float sonIsikEksen = float.NegativeInfinity;
        int ortaIndeks = kenarNoktalari.Count / 2;

        for (int i = 0; i < kenarNoktalari.Count; i++)
        {
            Vector3 p = kenarNoktalari[i];
            float eksen = yatay ? p.x : p.z;

            // Aralarda boşluk kalmayacak şekilde kesintisiz yerleştirme (hafif üst üste binme serbest)
            if (eksen - sonPropEksen >= KenarYuksekAdim || i == kenarNoktalari.Count - 1)
            {
                // Süreksiz segmentlerde (örn. kapı açıklığı sonrası) tekrar başlat
                float ofset = rng.Aralik(KenarSeridiMinOfset + 0.5f, KenarSeridiMaxOfset);
                Vector3 konum = p + disNormal * ofset;
                float olcekCarpan = rng.Aralik(1f - KenarOlcekSapma, 1f + KenarOlcekSapma);
                float donusY = temelRotY + rng.Aralik(-KenarHafifDonusAci, KenarHafifDonusAci);
                Quaternion donus = Quaternion.Euler(0f, donusY, 0f);

                bool derinlikKoy = derinlikSayaci < hedefDerinlik && Mathf.Abs(i - ortaIndeks) <= 3;
                if (derinlikKoy && derinlikHavuz.Count > 0)
                {
                    GameObject prop = PropOrnekle(AgirlikliSec(derinlikHavuz, ref rng), ebeveyn, konum, donus, Vector3.one * olcekCarpan, false, alanMat);
                    TriggerEngelColliderEkle(prop);
                    derinlikSayaci++;
                }
                else if (yuksekHavuz.Count > 0)
                {
                    GameObject prop = PropOrnekle(AgirlikliSec(yuksekHavuz, ref rng), ebeveyn, konum, donus, Vector3.one * olcekCarpan, false, alanMat);
                    TriggerEngelColliderEkle(prop);
                }
                else
                {
                    // Yedek yüksek yeraltı kaya/ağaç kütlesi (4,5 - 8,5 birim, sütun 0-1 koyu ton)
                    float y = rng.Aralik(4.8f, 8.6f) * olcekCarpan;
                    float g = rng.Aralik(3.2f, 4.4f) * olcekCarpan;
                    float d = rng.Aralik(1.8f, 2.8f) * olcekCarpan;
                    Vector3 boyut = yatay ? new Vector3(g, y, d) : new Vector3(d, y, g);
                    int sutun = rng.SonrakiFloat() < 0.65f ? 0 : 1;
                    GameObject yedek = YedekKutuEkle(ebeveyn, ormanMi ? "KenarYuksek_AgacYedek" : "KenarYuksek_KayaYedek",
                        konum + new Vector3(0f, y * 0.5f - 0.2f, 0f), boyut, donus, alanMat, sutun, 0);
                    TriggerEngelColliderEkle(yedek);

                    if (derinlikKoy)
                    {
                        // Derinlik kemeri/tüneli yedek ipucu
                        GameObject kemerYedek = YedekKutuEkle(ebeveyn, "Derinlik_KemerYedek",
                            konum - disNormal * 0.4f + new Vector3(0f, 2.1f, 0f),
                            yatay ? new Vector3(2.4f, 4.2f, 1.2f) : new Vector3(1.2f, 4.2f, 2.4f),
                            donus, alanMat, 0, 0);
                        TriggerEngelColliderEkle(kemerYedek);
                        derinlikSayaci++;
                    }
                }

                sonPropEksen = eksen;
            }

            // Işık adayları: yüksek kütlenin hemen önünde, ~4-6 m arayla
            if (eksen - sonIsikEksen >= IsikAraligi)
            {
                Vector3 isikKonum = p + disNormal * 0.55f;
                isikAdaylari.Add(isikKonum);
                sonIsikEksen = eksen;
            }
        }
    }

    private static void AlcakSeritYerlestir(
        List<Vector3> kenarNoktalari,
        Vector3 disNormal,
        float temelRotY,
        List<DekorGirdisi> alcakHavuz,
        List<DekorGirdisi> disHalkaHavuz,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        if (kenarNoktalari.Count == 0) return;

        bool yatay = Mathf.Abs(disNormal.z) > 0.5f;
        kenarNoktalari.Sort((a, b) => yatay ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));

        float sonEksen = float.NegativeInfinity;
        for (int i = 0; i < kenarNoktalari.Count; i++)
        {
            Vector3 p = kenarNoktalari[i];
            float eksen = yatay ? p.x : p.z;
            if (eksen - sonEksen < KenarAlcakAdim) continue;

            if (rng.SonrakiFloat() > 0.72f)
            {
                sonEksen = eksen;
                continue;
            }

            float ofset = rng.Aralik(0.7f, 2.0f);
            Vector3 konum = p + disNormal * ofset;
            Quaternion donus = Quaternion.Euler(0f, temelRotY + rng.Aralik(-24f, 24f), 0f);
            float olcekCarpan = rng.Aralik(0.85f, 1.12f);

            List<DekorGirdisi> kaynak = (alcakHavuz.Count > 0 && rng.SonrakiFloat() < 0.80f)
                ? alcakHavuz
                : (disHalkaHavuz.Count > 0 ? disHalkaHavuz : alcakHavuz);

            if (kaynak.Count > 0)
            {
                DekorGirdisi g = AgirlikliSec(kaynak, ref rng);
                float maksYOlcek = g.Yukseklik > 0.01f ? Mathf.Min(1f, KenarAlcakMaksYukseklik / g.Yukseklik) : 1f;
                Vector3 olcek = new Vector3(olcekCarpan, olcekCarpan * maksYOlcek, olcekCarpan);
                PropOrnekle(g, ebeveyn, konum, donus, olcek, false, alanMat);
            }
            else
            {
                float h = rng.Aralik(0.35f, 0.85f);
                YedekKutuEkle(ebeveyn, "KenarAlcak_Yedek", konum + new Vector3(0f, h * 0.5f - 0.1f, 0f),
                    new Vector3(rng.Aralik(1.1f, 2.1f), h, rng.Aralik(0.8f, 1.5f)),
                    donus, alanMat, 0, 1);
            }

            sonEksen = eksen;
        }
    }

    private static void KoseYerlestir(
        Vector3 konum,
        float rotY,
        bool yuksekOlsun,
        List<DekorGirdisi> koseHavuz,
        List<DekorGirdisi> yuksekHavuz,
        List<DekorGirdisi> alcakHavuz,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        Quaternion donus = Quaternion.Euler(0f, rotY + rng.Aralik(-10f, 10f), 0f);
        float olcekCarpan = rng.Aralik(0.92f, 1.14f);

        if (yuksekOlsun)
        {
            List<DekorGirdisi> kaynak = koseHavuz.Count > 0 ? koseHavuz : yuksekHavuz;
            if (kaynak.Count > 0)
            {
                GameObject koseProp = PropOrnekle(AgirlikliSec(kaynak, ref rng), ebeveyn, konum, donus, Vector3.one * olcekCarpan, false, alanMat);
                TriggerEngelColliderEkle(koseProp);
                return;
            }
            GameObject koseYedek = YedekKutuEkle(ebeveyn, "KoseYuksek_Yedek", konum + new Vector3(0f, 3.6f, 0f),
                new Vector3(3.8f, 7.6f, 3.8f) * olcekCarpan, donus, alanMat, 0, 0);
            TriggerEngelColliderEkle(koseYedek);
        }
        else
        {
            if (alcakHavuz.Count > 0)
            {
                DekorGirdisi g = AgirlikliSec(alcakHavuz, ref rng);
                float ySinir = g.Yukseklik > 0.01f ? Mathf.Min(1f, KenarAlcakMaksYukseklik / g.Yukseklik) : 1f;
                PropOrnekle(g, ebeveyn, konum, donus, new Vector3(olcekCarpan, olcekCarpan * ySinir, olcekCarpan), false, alanMat);
                return;
            }
            YedekKutuEkle(ebeveyn, "KoseAlcak_Yedek", konum + new Vector3(0f, 0.35f, 0f),
                new Vector3(1.8f, 0.75f, 1.8f) * olcekCarpan, donus, alanMat, 0, 1);
        }
    }

    // =========================================================================
    // 4. BOŞLUK ('V') KENARLARI VE DİPSİZ UÇURUM İÇİ
    // =========================================================================

    private static void UcurumlariKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool ormanMi,
        DekorKiti kit,
        Material alanMat,
        OrtamEfektKurucu.EfektSeti efektler,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> ucurumDuz = new List<DekorGirdisi>();
        List<DekorGirdisi> ucurumIc = new List<DekorGirdisi>();
        List<DekorGirdisi> ucurumDis = new List<DekorGirdisi>();
        List<DekorGirdisi> ucurumTum = new List<DekorGirdisi>();
        List<DekorGirdisi> disHalkaHavuz = new List<DekorGirdisi>();

        if (kit != null)
        {
            kit.KategoriyeGoreTopla(DekorKategorisi.Ucurum, ucurumDuz, "Duz");
            kit.KategoriyeGoreTopla(DekorKategorisi.Ucurum, ucurumIc, "IcKose");
            kit.KategoriyeGoreTopla(DekorKategorisi.Ucurum, ucurumDis, "DisKose");
            kit.KategoriyeGoreTopla(DekorKategorisi.Ucurum, ucurumTum);
            kit.KategoriyeGoreTopla(DekorKategorisi.DisHalka, disHalkaHavuz);
        }

        // 'V' kenarlarına Ucurum parçalarını sözleşmeye göre (-Z boşluğa bakar) yerleştir
        if (ucurumTum.Count > 0)
        {
            for (int s = 0; s < yukseklik; s++)
            {
                for (int x = 0; x < genislik; x++)
                {
                    if (!ZeminKarosuMu(KaroOku(satirlar, x, s))) continue;

                    bool vKuzey = KaroOku(satirlar, x, s - 1) == 'V';
                    bool vGuney = KaroOku(satirlar, x, s + 1) == 'V';
                    bool vBati = KaroOku(satirlar, x - 1, s) == 'V';
                    bool vDogu = KaroOku(satirlar, x + 1, s) == 'V';

                    Vector3 p = KaroYerelKonumu(x, s, genislik, yukseklik);
                    int vSayisi = (vKuzey ? 1 : 0) + (vGuney ? 1 : 0) + (vBati ? 1 : 0) + (vDogu ? 1 : 0);
                    List<DekorGirdisi> seciliHavuz = (vSayisi >= 2 && ucurumDis.Count > 0)
                        ? ucurumDis
                        : (ucurumDuz.Count > 0 ? ucurumDuz : ucurumTum);

                    if (vGuney)
                        PropOrnekle(AgirlikliSec(seciliHavuz, ref rng), ebeveyn, p + new Vector3(0f, 0f, -0.5f), Quaternion.Euler(0f, 0f, 0f), Vector3.one, false, alanMat);
                    if (vKuzey)
                        PropOrnekle(AgirlikliSec(seciliHavuz, ref rng), ebeveyn, p + new Vector3(0f, 0f, 0.5f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, false, alanMat);
                    if (vBati)
                        PropOrnekle(AgirlikliSec(seciliHavuz, ref rng), ebeveyn, p + new Vector3(-0.5f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, false, alanMat);
                    if (vDogu)
                        PropOrnekle(AgirlikliSec(seciliHavuz, ref rng), ebeveyn, p + new Vector3(0.5f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), Vector3.one, false, alanMat);
                }
            }

            // İç köşeler: bir 'V' karosunun iki bitişik dik yönünde zemin varsa
            if (ucurumIc.Count > 0)
            {
                for (int s = 0; s < yukseklik; s++)
                {
                    for (int x = 0; x < genislik; x++)
                    {
                        if (KaroOku(satirlar, x, s) != 'V') continue;
                        bool zK = ZeminKarosuMu(KaroOku(satirlar, x, s - 1));
                        bool zG = ZeminKarosuMu(KaroOku(satirlar, x, s + 1));
                        bool zB = ZeminKarosuMu(KaroOku(satirlar, x - 1, s));
                        bool zD = ZeminKarosuMu(KaroOku(satirlar, x + 1, s));
                        Vector3 vp = KaroYerelKonumu(x, s, genislik, yukseklik);

                        if (zK && zD) PropOrnekle(AgirlikliSec(ucurumIc, ref rng), ebeveyn, vp + new Vector3(0.5f, 0f, 0.5f), Quaternion.Euler(0f, 45f, 0f), Vector3.one, false, alanMat);
                        if (zK && zB) PropOrnekle(AgirlikliSec(ucurumIc, ref rng), ebeveyn, vp + new Vector3(-0.5f, 0f, 0.5f), Quaternion.Euler(0f, -45f, 0f), Vector3.one, false, alanMat);
                        if (zG && zD) PropOrnekle(AgirlikliSec(ucurumIc, ref rng), ebeveyn, vp + new Vector3(0.5f, 0f, -0.5f), Quaternion.Euler(0f, 135f, 0f), Vector3.one, false, alanMat);
                        if (zG && zB) PropOrnekle(AgirlikliSec(ucurumIc, ref rng), ebeveyn, vp + new Vector3(-0.5f, 0f, -0.5f), Quaternion.Euler(0f, -135f, 0f), Vector3.one, false, alanMat);
                    }
                }
            }
        }

        // Bitişik 'V' kümelerini bul: her kümenin içine aşağıda kaybolan kaya + alttan yükselen sis koy
        bool[,] ziyaret = new bool[genislik, yukseklik];
        Queue<Vector2Int> kuyruk = new Queue<Vector2Int>();
        int kumeNo = 0;

        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (KaroOku(satirlar, x, s) != 'V' || ziyaret[x, s]) continue;

                kumeNo++;
                Vector3 toplam = Vector3.zero;
                int adet = 0;
                int minX = x, maxX = x, minS = s, maxS = s;

                ziyaret[x, s] = true;
                kuyruk.Enqueue(new Vector2Int(x, s));

                while (kuyruk.Count > 0)
                {
                    Vector2Int p = kuyruk.Dequeue();
                    toplam += KaroYerelKonumu(p.x, p.y, genislik, yukseklik);
                    adet++;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.y < minS) minS = p.y;
                    if (p.y > maxS) maxS = p.y;

                    int[] dxs = { 1, -1, 0, 0 };
                    int[] dys = { 0, 0, 1, -1 };
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = p.x + dxs[k];
                        int ny = p.y + dys[k];
                        if (nx >= 0 && nx < genislik && ny >= 0 && ny < yukseklik
                            && KaroOku(satirlar, nx, ny) == 'V' && !ziyaret[nx, ny])
                        {
                            ziyaret[nx, ny] = true;
                            kuyruk.Enqueue(new Vector2Int(nx, ny));
                        }
                    }
                }

                Vector3 merkez = toplam / Mathf.Max(1, adet);
                float kumeEn = Mathf.Max(2f, maxX - minX + 1f);
                float kumeBoy = Mathf.Max(2f, maxS - minS + 1f);

                // Aşağıda kaybolan 1-3 karanlık kaya kulesi (alt solma ile karanlığa erir)
                int kayaAdedi = Mathf.Clamp(adet / 10, 1, 3);
                for (int r = 0; r < kayaAdedi; r++)
                {
                    Vector3 kKonum = merkez + new Vector3(
                        rng.Aralik(-kumeEn * 0.25f, kumeEn * 0.25f),
                        rng.Aralik(-4.2f, -2.8f),
                        rng.Aralik(-kumeBoy * 0.25f, kumeBoy * 0.25f));
                    Quaternion kDonus = Quaternion.Euler(rng.Aralik(-8f, 8f), rng.Aralik(0f, 360f), rng.Aralik(-8f, 8f));

                    if (disHalkaHavuz.Count > 0)
                    {
                        PropOrnekle(AgirlikliSec(disHalkaHavuz, ref rng), ebeveyn, kKonum, kDonus,
                            new Vector3(1.1f, 2.2f, 1.1f), false, alanMat);
                    }
                    else
                    {
                        YedekKutuEkle(ebeveyn, "UcurumKaya_" + kumeNo + "_" + (r + 1),
                            kKonum, new Vector3(rng.Aralik(1.1f, 2.0f), rng.Aralik(3.5f, 5.2f), rng.Aralik(1.1f, 2.0f)),
                            kDonus, alanMat, 0, 0);
                    }
                }

                // Alttan yükselen soğuk sis (Mahzen mavi-gri, Orman mor-yeşil bataklık sisi)
                GameObject sisPrefab = ormanMi ? efektler.ormanBataklikSisi : efektler.mahzenUcurumSisi;
                if (sisPrefab != null)
                {
                    GameObject sis = EfektOrnekle(sisPrefab, ebeveyn, merkez + new Vector3(0f, -1.6f, 0f), "UcurumSisi_" + kumeNo);
                    if (sis != null && sis.TryGetComponent(out ParticleSystem ps))
                    {
                        ParticleSystem.ShapeModule sekil = ps.shape;
                        sekil.scale = new Vector3(kumeEn * 0.85f, 0.8f, kumeBoy * 0.85f);
                    }
                }
            }
        }
    }

    // =========================================================================
    // 5. DIŞ ÇEVRE HALKASI (10-15 BİRİM) + DIŞ ZEMİN ETEĞİ
    // =========================================================================

    private static void DisCevreHalkasiniKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool ormanMi,
        DekorKiti kit,
        Material alanMat,
        OrtamEfektKurucu.EfektSeti efektler,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> yuksekHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> disHalkaHavuz = new List<DekorGirdisi>();
        List<DekorGirdisi> alcakHavuz = new List<DekorGirdisi>();

        if (kit != null)
        {
            kit.KategoriyeGoreTopla(DekorKategorisi.KenarYuksek, yuksekHavuz);
            kit.KategoriyeGoreTopla(DekorKategorisi.DisHalka, disHalkaHavuz);
            kit.KategoriyeGoreTopla(DekorKategorisi.KenarAlcak, alcakHavuz);
        }

        float yariEn = genislik * 0.5f;
        float yariBoy = yukseklik * 0.5f;

        // Kadrajda gökyüzü/boşluk görünmesin, ama 'V' uçurumları kesinlikle dipsiz kalsın:
        // 1) Dış zemin eteği ('V' boşluklarının içini ve bakış yönündeki uzantılarını kapsamaz)
        DisZeminEtegiKur(satirlar, genislik, yukseklik, yariEn, yariBoy, alanMat, ebeveyn);
        // 2) Boşlukların altında Y=-8'de ışıksız koyu sis/siyah dipsiz taban (asla açık gri görünmez)
        Material dipsizMat = ormanMi ? efektler.dipsizTabanOrmanMalzeme : efektler.dipsizTabanMahzenMalzeme;
        GameObject dipsizTaban = YedekKutuEkle(ebeveyn, "DipsizKaranlikTaban", new Vector3(0f, -8.1f, 0f),
            new Vector3(genislik + DisZeminGenisleme * 2f, 0.2f, yukseklik + DisZeminGenisleme * 2f),
            Quaternion.identity, dipsizMat != null ? dipsizMat : alanMat, 0, 0);
        if (dipsizTaban != null && dipsizTaban.TryGetComponent(out MeshRenderer dipsizMr))
        {
            dipsizMr.shadowCastingMode = ShadowCastingMode.Off;
            dipsizMr.receiveShadows = false;
        }

        // Kuzey/Doğu arka halkası: uzaklaştıkça yoğunluğu azalan, daha yüksek karanlık kütleler
        float[] mesafeKatmanlari = { 4.8f, 8.8f, 13.0f };
        float[] katmanYogunluk = { 0.85f, 0.58f, 0.36f };

        for (int k = 0; k < mesafeKatmanlari.Length; k++)
        {
            float mesafe = mesafeKatmanlari[k];
            float yogunluk = katmanYogunluk[k];
            float adim = 4.2f + k * 1.4f;

            // Kuzey arka şerit
            for (float x = -yariEn - mesafe; x <= yariEn + mesafe; x += adim)
            {
                if (rng.SonrakiFloat() > yogunluk) continue;
                Vector3 konum = new Vector3(x + rng.Aralik(-1.2f, 1.2f), -0.3f, yariBoy + mesafe + rng.Aralik(-1.0f, 1.4f));
                DisHalkaYuksekKoy(konum, ormanMi, k, yuksekHavuz, alanMat, ebeveyn, ref rng);
            }

            // Doğu arka şerit
            for (float z = -yariBoy - mesafe * 0.5f; z <= yariBoy + mesafe - adim; z += adim)
            {
                if (rng.SonrakiFloat() > yogunluk) continue;
                Vector3 konum = new Vector3(yariEn + mesafe + rng.Aralik(-1.0f, 1.4f), -0.3f, z + rng.Aralik(-1.2f, 1.2f));
                DisHalkaYuksekKoy(konum, ormanMi, k, yuksekHavuz, alanMat, ebeveyn, ref rng);
            }
        }

        // Güney/Batı dış halkası: alçak zemin devamı + seyrek alçak DisHalka kümeleri (kamerayı asla kapatmaz)
        float[] alcakKatmanlar = { 4.2f, 8.2f, 12.2f };
        float[] alcakYogunluk = { 0.55f, 0.38f, 0.22f };

        for (int k = 0; k < alcakKatmanlar.Length; k++)
        {
            float mesafe = alcakKatmanlar[k];
            float yogunluk = alcakYogunluk[k];
            float adim = 4.6f + k * 1.4f;

            // Güney dış şerit
            for (float x = -yariEn - mesafe; x <= yariEn + mesafe * 0.7f; x += adim)
            {
                if (rng.SonrakiFloat() > yogunluk) continue;
                Vector3 konum = new Vector3(x + rng.Aralik(-1.2f, 1.2f), -0.25f, -yariBoy - mesafe + rng.Aralik(-1.2f, 1.2f));
                DisHalkaAlcakKoy(konum, disHalkaHavuz, alcakHavuz, alanMat, ebeveyn, ref rng);
            }

            // Batı dış şerit
            for (float z = -yariBoy - mesafe + adim; z <= yariBoy + mesafe * 0.7f; z += adim)
            {
                if (rng.SonrakiFloat() > yogunluk) continue;
                Vector3 konum = new Vector3(-yariEn - mesafe + rng.Aralik(-1.2f, 1.2f), -0.25f, z + rng.Aralik(-1.2f, 1.2f));
                DisHalkaAlcakKoy(konum, disHalkaHavuz, alcakHavuz, alanMat, ebeveyn, ref rng);
            }
        }
    }

    private static void DisHalkaYuksekKoy(
        Vector3 konum,
        bool ormanMi,
        int katman,
        List<DekorGirdisi> yuksekHavuz,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        float olcekCarpan = rng.Aralik(1.12f, 1.48f) + katman * 0.14f;
        Quaternion donus = Quaternion.Euler(0f, rng.Aralik(0f, 360f), 0f);

        if (yuksekHavuz.Count > 0)
        {
            GameObject prop = PropOrnekle(AgirlikliSec(yuksekHavuz, ref rng), ebeveyn, konum, donus, Vector3.one * olcekCarpan, false, alanMat);
            TriggerEngelColliderEkle(prop);
        }
        else
        {
            float y = rng.Aralik(7.5f, 12.0f) * (1f + katman * 0.12f);
            float g = rng.Aralik(3.5f, 5.8f);
            GameObject yedek = YedekKutuEkle(ebeveyn, ormanMi ? "DisHalka_ArkaAgac" : "DisHalka_ArkaKaya",
                konum + new Vector3(0f, y * 0.5f, 0f), new Vector3(g, y, rng.Aralik(2.8f, 4.8f)),
                donus, alanMat, 0, 0);
            TriggerEngelColliderEkle(yedek);
        }
    }

    private static void DisHalkaAlcakKoy(
        Vector3 konum,
        List<DekorGirdisi> disHalkaHavuz,
        List<DekorGirdisi> alcakHavuz,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        Quaternion donus = Quaternion.Euler(0f, rng.Aralik(0f, 360f), 0f);
        float olcekCarpan = rng.Aralik(0.85f, 1.25f);
        List<DekorGirdisi> kaynak = disHalkaHavuz.Count > 0 ? disHalkaHavuz : alcakHavuz;

        if (kaynak.Count > 0)
        {
            DekorGirdisi g = AgirlikliSec(kaynak, ref rng);
            float ySinir = g.Yukseklik > 0.01f ? Mathf.Min(1f, 1.25f / g.Yukseklik) : 1f;
            PropOrnekle(g, ebeveyn, konum, donus, new Vector3(olcekCarpan, olcekCarpan * ySinir, olcekCarpan), false, alanMat);
        }
        else
        {
            float h = rng.Aralik(0.35f, 0.95f);
            YedekKutuEkle(ebeveyn, "DisHalka_AlcakKume", konum + new Vector3(0f, h * 0.5f, 0f),
                new Vector3(rng.Aralik(1.5f, 3.0f), h, rng.Aralik(1.3f, 2.6f)), donus, alanMat, 0, 0);
        }
    }

    private static void DisZeminEtegiKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        float yariEn,
        float yariBoy,
        Material alanMat,
        Transform ebeveyn)
    {
        // 'V' boşluklarının dünya XZ konumlarını topla ki dış etek hiçbir boşluğa veya kamera bakış hattına girmesin
        List<Vector2> boslukNoktalari = new List<Vector2>();
        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                if (KaroOku(satirlar, x, s) == 'V')
                {
                    Vector3 p = KaroYerelKonumu(x, s, genislik, yukseklik);
                    boslukNoktalari.Add(new Vector2(p.x, p.z));
                }
            }
        }

        // Odanın dış çevresini 2x2'lik koyu hücrelerle ör; oda içini ve 'V' boşluk çevresini atla
        float icX = yariEn + 0.4f;
        float icZ = yariBoy + 0.4f;
        float disX = icX + DisZeminGenisleme;
        float disZ = icZ + DisZeminGenisleme;
        const float hucreBoy = 2.0f;
        const float y = -0.35f;
        const float boslukKorumaYaricapiKare = 6.0f * 6.0f;

        List<Vector3> v = new List<Vector3>(1024);
        List<Vector3> n = new List<Vector3>(1024);
        List<Vector2> uv = new List<Vector2>(1024);
        List<int> t = new List<int>(1536);
        Vector2 koyuUv = PaletUv(0, 0);

        for (float gx = -disX; gx < disX; gx += hucreBoy)
        {
            float gx1 = Mathf.Min(disX, gx + hucreBoy);
            float mx = (gx + gx1) * 0.5f;

            for (float gz = -disZ; gz < disZ; gz += hucreBoy)
            {
                float gz1 = Mathf.Min(disZ, gz + hucreBoy);
                float mz = (gz + gz1) * 0.5f;

                // Oda dikdörtgeninin içini atla
                if (Mathf.Abs(mx) < icX && Mathf.Abs(mz) < icZ) continue;

                // Herhangi bir 'V' boşluğuna yakın hücreleri atla (boşluk dipsiz açılsın, aydınlık düzlem görünmesin)
                bool boslugaYakin = false;
                for (int i = 0; i < boslukNoktalari.Count; i++)
                {
                    float dx = mx - boslukNoktalari[i].x;
                    float dz = mz - boslukNoktalari[i].y;
                    if (dx * dx + dz * dz < boslukKorumaYaricapiKare)
                    {
                        boslugaYakin = true;
                        break;
                    }
                }
                if (boslugaYakin) continue;

                DortgenEkle(v, n, uv, t,
                    new Vector3(gx, y, gz),
                    new Vector3(gx, y, gz1),
                    new Vector3(gx1, y, gz1),
                    new Vector3(gx1, y, gz),
                    Vector3.up, koyuUv);
            }
        }

        if (v.Count == 0) return;

        Mesh mesh = new Mesh { name = "DisZeminEtegiMesh" };
        if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateBounds();

        GameObject go = new GameObject("DisZeminEtegi");
        go.transform.SetParent(ebeveyn, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = alanMat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;
    }

    // =========================================================================
    // 6. YUKARIDAN SARKANLAR (6-10 adet, Kuzey/Doğu üstünde Y=5..8)
    // =========================================================================

    private static void SarkanlariKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool ormanMi,
        DekorKiti kit,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> sarkanHavuz = new List<DekorGirdisi>();
        if (kit != null) kit.KategoriyeGoreTopla(DekorKategorisi.Sarkan, sarkanHavuz);

        float yariEn = genislik * 0.5f;
        float yariBoy = yukseklik * 0.5f;
        int adet = rng.AralikInt(SarkanMinAdet, SarkanMaxAdet + 1);

        for (int i = 0; i < adet; i++)
        {
            bool kuzeyTaraf = i < (adet + 1) / 2;
            Vector3 konum;
            if (kuzeyTaraf)
            {
                float x = rng.Aralik(-yariEn + 1.5f, yariEn + 2.5f);
                float z = yariBoy + rng.Aralik(0.2f, 4.5f);
                konum = new Vector3(x, rng.Aralik(SarkanMinY, SarkanMaxY), z);
            }
            else
            {
                float x = yariEn + rng.Aralik(0.2f, 4.5f);
                float z = rng.Aralik(-yariBoy + 2.5f, yariBoy + 1.5f);
                konum = new Vector3(x, rng.Aralik(SarkanMinY, SarkanMaxY), z);
            }

            Quaternion donus = Quaternion.Euler(0f, rng.Aralik(0f, 360f), 0f);
            Vector3 olcek = Vector3.one * rng.Aralik(0.88f, 1.18f);

            GameObject go;
            if (sarkanHavuz.Count > 0)
            {
                go = PropOrnekle(AgirlikliSec(sarkanHavuz, ref rng), ebeveyn, konum, donus, olcek, false, alanMat);
            }
            else
            {
                go = YedekSarkanKur(ebeveyn, ormanMi, konum, donus, olcek, alanMat, i + 1);
            }

            // "Sallanan" alt nesnesi varsa sarkaç sallanma bileşenini bağla; kamera ön-kapama için tetikleyici kutu ekle.
            if (go != null)
            {
                Transform sallanan = AltNesneBul(go.transform, "Sallanan");
                if (sallanan != null && sallanan.GetComponent<SallanmaAnimasyonu>() == null)
                {
                    sallanan.gameObject.AddComponent<SallanmaAnimasyonu>();
                }
                TriggerEngelColliderEkle(go);
            }
        }
    }

    // =========================================================================
    // 7. OYNANABİLİR ALAN DEKORU (3-6 adet, < 1.25 birim, düşük BoxCollider)
    // =========================================================================

    private static void OyunAlaniDekorunuKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool[,] kopruMaskesi,
        DekorKiti kit,
        Material alanMat,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> havuz = new List<DekorGirdisi>();
        if (kit != null) kit.KategoriyeGoreTopla(DekorKategorisi.OyunAlani, havuz);

        List<Vector3> kapiVeOzelNoktalar = new List<Vector3>();
        List<Vector3> dogmaNoktalari = new List<Vector3>();
        List<Vector3> adaylar = new List<Vector3>();

        for (int s = 0; s < yukseklik; s++)
        {
            for (int x = 0; x < genislik; x++)
            {
                char c = KaroOku(satirlar, x, s);
                Vector3 p = KaroYerelKonumu(x, s, genislik, yukseklik);

                if (c == 'G' || c == '1' || c == '2' || c == 'E' || c == 'C')
                {
                    kapiVeOzelNoktalar.Add(p);
                }
                else if (c == 'S' || c == 'B')
                {
                    dogmaNoktalari.Add(p);
                }
            }
        }

        float kapiMesafeKare = OyunAlaniKapiMesafe * OyunAlaniKapiMesafe;
        float dogmaMesafeKare = OyunAlaniDogmaMesafe * OyunAlaniDogmaMesafe;

        for (int s = 1; s < yukseklik - 1; s++)
        {
            for (int x = 1; x < genislik - 1; x++)
            {
                if (KaroOku(satirlar, x, s) != '.' || kopruMaskesi[x, s]) continue;

                // Dar geçitleri tıkamamak için 8 komşudan en az 6'sı normal yürünebilir zemin olsun
                int komsuSayisi = 0;
                for (int ds = -1; ds <= 1; ds++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && ds == 0) continue;
                        if (NormalZeminMi(KaroOku(satirlar, x + dx, s + ds))) komsuSayisi++;
                    }
                }
                if (komsuSayisi < 6) continue;

                Vector3 p = KaroYerelKonumu(x, s, genislik, yukseklik);
                if (HerhangiBirineYakinMi(p, kapiVeOzelNoktalar, kapiMesafeKare)) continue;
                if (HerhangiBirineYakinMi(p, dogmaNoktalari, dogmaMesafeKare)) continue;

                adaylar.Add(p);
            }
        }

        if (adaylar.Count == 0) return;

        // Adayları kararlı biçimde karıştır
        for (int i = adaylar.Count - 1; i > 0; i--)
        {
            int j = rng.AralikInt(0, i + 1);
            Vector3 gecici = adaylar[i];
            adaylar[i] = adaylar[j];
            adaylar[j] = gecici;
        }

        int hedefAdet = rng.AralikInt(OyunAlaniMinAdet, OyunAlaniMaxAdet + 1);
        List<Vector3> yerlesenler = new List<Vector3>(hedefAdet);
        float propAralikKare = OyunAlaniPropAraligi * OyunAlaniPropAraligi;

        for (int i = 0; i < adaylar.Count && yerlesenler.Count < hedefAdet; i++)
        {
            Vector3 p = adaylar[i];
            if (HerhangiBirineYakinMi(p, yerlesenler, propAralikKare)) continue;

            Quaternion donus = Quaternion.Euler(0f, rng.Aralik(0f, 360f), 0f);
            float olcekCarpan = rng.Aralik(0.88f, 1.08f);
            Vector2 ayak = new Vector2(0.85f, 0.85f);
            float yukseklikProp = 0.85f;
            GameObject go;

            if (havuz.Count > 0)
            {
                DekorGirdisi secim = AgirlikliSec(havuz, ref rng);
                float ySinir = secim.Yukseklik > 0.01f ? Mathf.Min(1f, OyunAlaniMaksYukseklik / secim.Yukseklik) : 1f;
                Vector3 olcek = new Vector3(olcekCarpan, olcekCarpan * ySinir, olcekCarpan);
                go = PropOrnekle(secim, ebeveyn, p, donus, olcek, false, alanMat);
                ayak = secim.AyakIzi * olcekCarpan;
                yukseklikProp = Mathf.Min(OyunAlaniMaksYukseklik, secim.Yukseklik * olcek.y);
            }
            else
            {
                yukseklikProp = rng.Aralik(0.45f, 0.95f);
                ayak = new Vector2(rng.Aralik(0.65f, 0.95f), rng.Aralik(0.65f, 0.95f));
                go = YedekKutuEkle(ebeveyn, "OyunAlani_Yedek_" + (yerlesenler.Count + 1),
                    p, Vector3.one, donus, alanMat, 0, 1);
                // Pivot tabanda olsun diye alt görseli ayarla
                if (go != null)
                {
                    go.transform.localScale = new Vector3(ayak.x, yukseklikProp, ayak.y);
                    go.transform.localPosition = p + new Vector3(0f, yukseklikProp * 0.5f, 0f);
                }
            }

            // Oynanabilir alan dekorlarına düşük BoxCollider (NavMesh engel pişirmesi için)
            if (go != null)
            {
                BoxCollider col = go.GetComponent<BoxCollider>();
                if (col == null) col = go.AddComponent<BoxCollider>();
                if (havuz.Count > 0)
                {
                    col.size = new Vector3(Mathf.Clamp(ayak.x, 0.4f, 1.1f), Mathf.Clamp(yukseklikProp, 0.4f, 1.1f), Mathf.Clamp(ayak.y, 0.4f, 1.1f));
                    col.center = new Vector3(0f, col.size.y * 0.5f, 0f);
                }
            }

            yerlesenler.Add(p);
        }
    }

    // =========================================================================
    // 8. IŞIK KAYNAKLARI (En Fazla 8 Gerçek Zamanlı Nokta Işık, 1-2 Gölgeli)
    // =========================================================================

    private static void OdaIsiklariniKur(
        List<Vector3> adayKonumlar,
        bool ormanMi,
        DekorKiti kit,
        Material alanMat,
        OrtamEfektKurucu.EfektSeti efektler,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        List<DekorGirdisi> isikHavuzu = new List<DekorGirdisi>();
        if (kit != null) kit.KategoriyeGoreTopla(DekorKategorisi.Isik, isikHavuzu);

        Color vurguRenk = ormanMi
            ? new Color(0.706f, 0.659f, 0.290f, 1f)  // #B4A84A çürük sarısı
            : new Color(0.310f, 0.839f, 0.541f, 1f); // #4FD68A yeşil meşale

        if (adayKonumlar.Count == 0)
        {
            adayKonumlar.Add(new Vector3(0f, 0f, 4f));
        }

        // Adayları oda kenar şeridine dengeli yayılacak şekilde sırala (en fazla 10 prop, en fazla 8 gerçek ışık)
        int gercekIsikSayaci = 0;
        int golgeliIsikSayaci = 0;
        int hedefPropSayisi = Mathf.Min(adayKonumlar.Count, MaksimumNoktaIsik + 2);
        int adim = Mathf.Max(1, adayKonumlar.Count / Mathf.Max(1, hedefPropSayisi));

        // Gölgeli ışıklar için iki dengeli indeks seç
        int golgeIndeks1 = Mathf.Max(0, hedefPropSayisi / 3);
        int golgeIndeks2 = Mathf.Max(golgeIndeks1 + 1, (hedefPropSayisi * 2) / 3);
        int yerlesenIndeks = 0;

        for (int i = 0; i < adayKonumlar.Count && yerlesenIndeks < hedefPropSayisi; i += adim)
        {
            Vector3 konum = adayKonumlar[i];
            Quaternion donus = Quaternion.Euler(0f, rng.Aralik(-20f, 20f), 0f);
            bool gercekIsikAcik = gercekIsikSayaci < MaksimumNoktaIsik;
            bool golgeAcik = gercekIsikAcik && golgeliIsikSayaci < MaksimumGolgeliIsik
                && (yerlesenIndeks == golgeIndeks1 || yerlesenIndeks == golgeIndeks2);

            GameObject propGo;
            if (isikHavuzu.Count > 0)
            {
                DekorGirdisi secim = AgirlikliSec(isikHavuzu, ref rng);
                propGo = PropOrnekle(secim, ebeveyn, konum, donus, Vector3.one, false, alanMat);

                if (propGo != null)
                {
                    Light[] isiklar = propGo.GetComponentsInChildren<Light>(true);
                    if (!gercekIsikAcik)
                    {
                        // 8 ışık bütçesi doldu: nokta ışığı ve titremeyi kapat, emisyon/parçacık kalsın
                        for (int l = 0; l < isiklar.Length; l++)
                        {
                            IsikTitremesi t = isiklar[l].GetComponent<IsikTitremesi>();
                            if (t != null) UnityEngine.Object.DestroyImmediate(t);
                            UnityEngine.Object.DestroyImmediate(isiklar[l]);
                        }
                    }
                    else if (isiklar.Length > 0)
                    {
                        Light ana = isiklar[0];
                        ana.intensity = ormanMi ? 4.0f : 4.5f;
                        ana.range = ormanMi ? 7.0f : 8.0f;
                        ana.shadows = golgeAcik ? LightShadows.Soft : LightShadows.None;
                        // URP'de Light.shadowResolution kullanılmaz (Built-In uyarısı verir); gölge çözünürlüğü URP varlığından gelir
                        IsikTitremesi titreme = ana.GetComponent<IsikTitremesi>();
                        if (titreme != null) titreme.TemelDegerleriAyarla(ana, ana.intensity, ana.range);
                        for (int l = 1; l < isiklar.Length; l++) UnityEngine.Object.DestroyImmediate(isiklar[l]);
                        gercekIsikSayaci++;
                        if (golgeAcik) golgeliIsikSayaci++;
                    }
                }
            }
            else
            {
                // Yedek meşale / biyolüminesan dev mantar
                propGo = YedekIsikKaynagiKur(ebeveyn, konum, ormanMi, vurguRenk, gercekIsikAcik, golgeAcik,
                    alanMat, efektler, yerlesenIndeks + 1);
                if (gercekIsikAcik) gercekIsikSayaci++;
                if (golgeAcik) golgeliIsikSayaci++;
            }

            yerlesenIndeks++;
        }
    }

    // =========================================================================
    // 9. TAVAN ÇATLAĞINDAN IŞIK HÜZMESİ
    // =========================================================================

    private static void TavanIsikHuzmesiKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool ormanMi,
        OrtamEfektKurucu.EfektSeti efektler,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        // Oynanabilir alanın kuzey/doğu kenarına yakın bir nokta seç
        Vector3 hedef = new Vector3(genislik * 0.18f, 0f, yukseklik * 0.16f);
        List<Vector3> adaylar = new List<Vector3>();

        for (int s = 2; s < Mathf.Min(yukseklik - 2, yukseklik / 2); s++)
        {
            for (int x = 2; x < genislik - 2; x++)
            {
                if (KaroOku(satirlar, x, s) == '.')
                {
                    adaylar.Add(KaroYerelKonumu(x, s, genislik, yukseklik));
                }
            }
        }

        if (adaylar.Count > 0)
        {
            hedef = adaylar[rng.AralikInt(0, adaylar.Count)];
        }

        GameObject huzmeKok = new GameObject("TavanIsikHuzmesi");
        huzmeKok.transform.SetParent(ebeveyn, false);
        // Tabanı zemine hafif gömerek eğik açıda bile yere değdiği kenarı yumuşak tut
        huzmeKok.transform.localPosition = hedef + new Vector3(0f, -0.15f, 0f);
        // Hafif tavan çatlağı eğimi
        huzmeKok.transform.localRotation = Quaternion.Euler(rng.Aralik(10f, 16f), rng.Aralik(-25f, 20f), rng.Aralik(-8f, 8f));

        Mesh koni = AcikKoniMeshOlustur(0.45f, 1.85f, 9.5f, 20);
        GameObject koniGo = new GameObject("HuzmeKonisi");
        koniGo.transform.SetParent(huzmeKok.transform, false);
        koniGo.AddComponent<MeshFilter>().sharedMesh = koni;
        MeshRenderer mr = koniGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = ormanMi ? efektler.huzmeOrmanMalzeme : efektler.huzmeMahzenMalzeme;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        if (efektler.huzmeTozu != null)
        {
            EfektOrnekle(efektler.huzmeTozu, huzmeKok.transform, Vector3.zero, "HuzmeTozu");
        }
    }

    private static Mesh AcikKoniMeshOlustur(float ustYaricap, float altYaricap, float yukseklik, int dilim)
    {
        List<Vector3> v = new List<Vector3>((dilim + 1) * 2);
        List<Vector3> n = new List<Vector3>((dilim + 1) * 2);
        List<Vector2> uv = new List<Vector2>((dilim + 1) * 2);
        List<int> t = new List<int>(dilim * 6);

        for (int i = 0; i <= dilim; i++)
        {
            float u = (float)i / dilim;
            float aci = u * Mathf.PI * 2f;
            float c = Mathf.Cos(aci);
            float s = Mathf.Sin(aci);
            Vector3 normal = new Vector3(c, 0.22f, s).normalized;

            v.Add(new Vector3(c * altYaricap, 0f, s * altYaricap));
            n.Add(normal);
            uv.Add(new Vector2(u, 0f));

            v.Add(new Vector3(c * ustYaricap, yukseklik, s * ustYaricap));
            n.Add(normal);
            uv.Add(new Vector2(u, 1f));
        }

        for (int i = 0; i < dilim; i++)
        {
            int a = i * 2;
            int b = a + 1;
            int c = a + 2;
            int d = a + 3;

            t.Add(a); t.Add(b); t.Add(c);
            t.Add(c); t.Add(b); t.Add(d);
        }

        Mesh m = new Mesh { name = "IsikHuzmesiKoni" };
        m.SetVertices(v);
        m.SetNormals(n);
        m.SetUVs(0, uv);
        m.SetTriangles(t, 0);
        m.RecalculateBounds();
        return m;
    }

    // =========================================================================
    // 10. ORTAM PARÇACIK EFEKTLERİ
    // =========================================================================

    private static void OrtamEfektleriniKur(
        string[] satirlar,
        int genislik,
        int yukseklik,
        bool ormanMi,
        OrtamEfektKurucu.EfektSeti efektler,
        Transform ebeveyn,
        ref KararliRastgele rng)
    {
        float yariEn = genislik * 0.5f;
        float yariBoy = yukseklik * 0.5f;

        if (!ormanMi)
        {
            // Mahzen: havada süzülen toz
            if (efektler.mahzenHavadaToz != null)
            {
                GameObject toz = EfektOrnekle(efektler.mahzenHavadaToz, ebeveyn, new Vector3(0f, 2.4f, 0f), "HavadaToz");
                if (toz != null && toz.TryGetComponent(out ParticleSystem ps))
                {
                    ParticleSystem.ShapeModule sekil = ps.shape;
                    sekil.scale = new Vector3(genislik * 0.9f, 4.2f, yukseklik * 0.9f);
                }
            }

            // Mahzen: seyrek tavandan dökülen toz/taş kırıntısı (oda başına 1-2 yayıcı)
            if (efektler.mahzenTavanTozu != null)
            {
                int adet = rng.AralikInt(1, 3);
                for (int i = 0; i < adet; i++)
                {
                    Vector3 konum = new Vector3(
                        rng.Aralik(-yariEn * 0.55f, yariEn * 0.65f),
                        6.8f,
                        rng.Aralik(0f, yariBoy * 0.75f));
                    EfektOrnekle(efektler.mahzenTavanTozu, ebeveyn, konum, "TavanTozu_" + (i + 1));
                }
            }

            // Mahzen: kenar şeridinde damlayan su + yerde minik halka (2-4 nokta)
            if (efektler.mahzenSuDamlasi != null)
            {
                int damlaAdedi = rng.AralikInt(2, 5);
                for (int i = 0; i < damlaAdedi; i++)
                {
                    bool kuzey = (i % 2 == 0);
                    Vector3 konum = kuzey
                        ? new Vector3(rng.Aralik(-yariEn * 0.65f, yariEn * 0.65f), 0f, yariBoy - 0.8f)
                        : new Vector3(yariEn - 0.8f, 0f, rng.Aralik(-yariBoy * 0.5f, yariBoy * 0.65f));
                    EfektOrnekle(efektler.mahzenSuDamlasi, ebeveyn, konum, "SuDamlasi_" + (i + 1));
                }
            }
        }
        else
        {
            // Orman: ateş böcekleri
            if (efektler.ormanAtesBocegi != null)
            {
                GameObject bocek = EfektOrnekle(efektler.ormanAtesBocegi, ebeveyn, new Vector3(0f, 1.8f, 0f), "AtesBocekleri");
                if (bocek != null && bocek.TryGetComponent(out ParticleSystem ps))
                {
                    ParticleSystem.ShapeModule sekil = ps.shape;
                    sekil.scale = new Vector3(genislik * 1.05f, 3.0f, yukseklik * 1.05f);
                }
            }

            // Orman: yerde sürünen mor-yeşil bataklık sisi
            if (efektler.ormanBataklikSisi != null)
            {
                GameObject sis = EfektOrnekle(efektler.ormanBataklikSisi, ebeveyn, new Vector3(0f, 0.35f, 0f), "BataklikSisi");
                if (sis != null && sis.TryGetComponent(out ParticleSystem ps))
                {
                    ParticleSystem.ShapeModule sekil = ps.shape;
                    sekil.scale = new Vector3(genislik * 1.15f, 0.5f, yukseklik * 1.15f);
                }
            }

            // Orman: kenar mantar sporları (2-3 nokta)
            if (efektler.ormanMantarSporu != null)
            {
                int sporAdedi = rng.AralikInt(2, 4);
                for (int i = 0; i < sporAdedi; i++)
                {
                    Vector3 konum = new Vector3(
                        rng.Aralik(-yariEn * 0.7f, yariEn * 0.85f),
                        1.1f,
                        rng.Aralik(0f, yariBoy + 0.6f));
                    EfektOrnekle(efektler.ormanMantarSporu, ebeveyn, konum, "MantarSporu_" + (i + 1));
                }
            }
        }
    }

    // =========================================================================
    // Prop Örnekleme, Yedek Geometri ve Mesh Yardımcıları
    // =========================================================================

    private static GameObject PropOrnekle(
        DekorGirdisi girdi,
        Transform ebeveyn,
        Vector3 konum,
        Quaternion donus,
        Vector3 olcek,
        bool colliderKalsin,
        Material yedekMat)
    {
        if (girdi == null || girdi.AktifModel == null) return null;

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(girdi.AktifModel);
        if (model == null) model = UnityEngine.Object.Instantiate(girdi.AktifModel);

        // FBX kökü eksen dönüşü (-90° X) taşır; sıfırlanırsa prop yan yatar. Bu yüzden yön ve ölçek
        // bir kap nesnesine uygulanır, model kap içinde kendi kök dönüşünü ve ölçeğini korur.
        GameObject go = new GameObject(model.name);
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;
        go.transform.localRotation = donus;
        go.transform.localScale = olcek;
        model.transform.SetParent(go.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = girdi.AktifModel.transform.localRotation;
        model.transform.localScale = girdi.AktifModel.transform.localScale;

        if (!colliderKalsin)
        {
            Collider[] coller = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < coller.Length; i++) UnityEngine.Object.DestroyImmediate(coller[i]);
        }

        if (yedekMat != null)
        {
            MeshRenderer[] rendererlar = go.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rendererlar.Length; i++)
            {
                if (rendererlar[i].sharedMaterial == null) rendererlar[i].sharedMaterial = yedekMat;
            }
        }

        return go;
    }

    private static GameObject EfektOrnekle(GameObject prefab, Transform ebeveyn, Vector3 konum, string ad)
    {
        if (prefab == null) return null;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (go == null) go = UnityEngine.Object.Instantiate(prefab);
        go.name = ad;
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;
        return go;
    }

    private static GameObject YedekKutuEkle(
        Transform ebeveyn,
        string ad,
        Vector3 konum,
        Vector3 olcek,
        Quaternion donus,
        Material mat,
        int paletSutun,
        int paletSatir)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = ad;
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = konum;
        go.transform.localRotation = donus;
        go.transform.localScale = olcek;

        if (go.TryGetComponent(out Collider c)) UnityEngine.Object.DestroyImmediate(c);
        if (go.TryGetComponent(out MeshRenderer mr) && mat != null) mr.sharedMaterial = mat;
        if (go.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
        {
            Mesh kopya = UnityEngine.Object.Instantiate(mf.sharedMesh);
            kopya.name = ad + "_Mesh";
            Vector2 uv = PaletUv(paletSutun, paletSatir);
            Vector2[] uvler = new Vector2[kopya.vertexCount];
            for (int i = 0; i < uvler.Length; i++) uvler[i] = uv;
            kopya.uv = uvler;
            mf.sharedMesh = kopya;
        }

        return go;
    }

    private static void YedekKutukKopruKur(
        Transform ebeveyn,
        Vector3 merkez,
        float enX,
        float boyZ,
        bool doguBati,
        Material alanMat)
    {
        GameObject kok = new GameObject("Kopru_Yedek");
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = merkez;
        if (doguBati) kok.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        float gercekEn = doguBati ? boyZ : enX;
        float gercekBoy = doguBati ? enX : boyZ;
        int kalasSayisi = Mathf.Max(4, Mathf.RoundToInt(gercekBoy * 1.4f));
        float aralik = gercekBoy / kalasSayisi;

        // İki ana kiriş + çürümüş kalas dizisi (koyu palet tonu)
        YedekKutuEkle(kok.transform, "KirisSol", new Vector3(-gercekEn * 0.36f, -0.04f, 0f),
            new Vector3(0.28f, 0.20f, gercekBoy + 0.3f), Quaternion.identity, alanMat, 0, 1);
        YedekKutuEkle(kok.transform, "KirisSag", new Vector3(gercekEn * 0.36f, -0.04f, 0f),
            new Vector3(0.28f, 0.20f, gercekBoy + 0.3f), Quaternion.identity, alanMat, 0, 1);

        for (int i = 0; i < kalasSayisi; i++)
        {
            float z = -gercekBoy * 0.5f + (i + 0.5f) * aralik;
            YedekKutuEkle(kok.transform, "Kalas_" + (i + 1), new Vector3(0f, 0.03f, z),
                new Vector3(gercekEn - 0.15f, 0.10f, aralik * 0.78f),
                Quaternion.Euler(0f, ((i % 2 == 0) ? 1.5f : -1.5f), 0f), alanMat, 1, 0);
        }
    }

    private static GameObject YedekSarkanKur(
        Transform ebeveyn,
        bool ormanMi,
        Vector3 konum,
        Quaternion donus,
        Vector3 olcek,
        Material alanMat,
        int no)
    {
        GameObject kok = new GameObject((ormanMi ? "Sarkan_Kok_" : "Sarkan_Zincir_") + no);
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = konum;
        kok.transform.localRotation = donus;
        kok.transform.localScale = olcek;

        // Üst bağlantı + sallanan alt gövde
        YedekKutuEkle(kok.transform, "Baglanti", new Vector3(0f, -0.4f, 0f),
            new Vector3(0.28f, 0.8f, 0.28f), Quaternion.identity, alanMat, 0, 0);

        GameObject sallanan = new GameObject("Sallanan");
        sallanan.transform.SetParent(kok.transform, false);
        sallanan.transform.localPosition = new Vector3(0f, -0.8f, 0f);

        float boy = ormanMi ? 2.8f : 2.5f;
        YedekKutuEkle(sallanan.transform, "Govde", new Vector3(0f, -boy * 0.5f, 0f),
            new Vector3(ormanMi ? 0.22f : 0.16f, boy, ormanMi ? 0.22f : 0.16f),
            Quaternion.identity, alanMat, 0, 1);

        return kok;
    }

    private static GameObject YedekIsikKaynagiKur(
        Transform ebeveyn,
        Vector3 konum,
        bool ormanMi,
        Color renk,
        bool gercekIsikAcik,
        bool golgeAcik,
        Material alanMat,
        OrtamEfektKurucu.EfektSeti efektler,
        int no)
    {
        GameObject kok = new GameObject((ormanMi ? "Isik_MantarYedek_" : "Isik_MesaleYedek_") + no);
        kok.transform.SetParent(ebeveyn, false);
        kok.transform.localPosition = konum;

        float isikY = ormanMi ? 1.55f : 2.15f;

        if (!ormanMi)
        {
            // Meşale gövdesi + HDR emisyonlu yeşil alev çekirdeği (sütun 3, satır 3)
            YedekKutuEkle(kok.transform, "Direk", new Vector3(0f, 1.0f, 0f),
                new Vector3(0.22f, 2.0f, 0.22f), Quaternion.identity, alanMat, 0, 1);
            YedekKutuEkle(kok.transform, "EmisyonCekirdek", new Vector3(0f, 2.15f, 0f),
                new Vector3(0.32f, 0.36f, 0.32f), Quaternion.identity, alanMat, 3, 3);
        }
        else
        {
            // Dev biyolüminesan mantar sapı + parlayan şapka (sütun 3, satır 3)
            YedekKutuEkle(kok.transform, "Sap", new Vector3(0f, 0.70f, 0f),
                new Vector3(0.34f, 1.40f, 0.34f), Quaternion.identity, alanMat, 0, 1);
            YedekKutuEkle(kok.transform, "Sapka", new Vector3(0f, 1.50f, 0f),
                new Vector3(1.15f, 0.36f, 1.15f), Quaternion.identity, alanMat, 3, 3);
            kok.AddComponent<NabizIsigi>();
        }

        if (gercekIsikAcik)
        {
            GameObject noktaGo = new GameObject("IsikNoktasi");
            noktaGo.transform.SetParent(kok.transform, false);
            noktaGo.transform.localPosition = new Vector3(0f, isikY + 0.35f, 0f);

            Light isik = noktaGo.AddComponent<Light>();
            isik.type = LightType.Point;
            isik.color = renk;
            // Yerel ışık havuzları: Mahzen 4,5 / menzil 8; Orman 4,0 / menzil 7
            isik.intensity = ormanMi ? 4.0f : 4.5f;
            isik.range = ormanMi ? 7.0f : 8.0f;
            isik.shadows = golgeAcik ? LightShadows.Soft : LightShadows.None;

            IsikTitremesi titreme = noktaGo.AddComponent<IsikTitremesi>();
            titreme.TemelDegerleriAyarla(isik, isik.intensity, isik.range);
        }

        if (!ormanMi && efektler.mahzenMesaleAlevi != null)
        {
            EfektOrnekle(efektler.mahzenMesaleAlevi, kok.transform, new Vector3(0f, isikY + 0.15f, 0f), "AlevEfekti");
        }
        else if (ormanMi && efektler.ormanMantarSporu != null)
        {
            EfektOrnekle(efektler.ormanMantarSporu, kok.transform, new Vector3(0f, isikY + 0.15f, 0f), "SporEfekti");
        }

        return kok;
    }

    private static void StatikBayraklariUygula(Transform kok)
    {
        // Hareketli bileşeni veya parçacığı olan nesneler statik batching'e sokulmaz
        Transform[] tumu = kok.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < tumu.Length; i++)
        {
            GameObject go = tumu[i].gameObject;
            if (go.GetComponent<SallanmaAnimasyonu>() != null
                || go.GetComponent<IsikTitremesi>() != null
                || go.GetComponent<NabizIsigi>() != null
                || go.GetComponent<SuYuzeyi>() != null
                || go.GetComponent<ParticleSystem>() != null
                || go.GetComponent<Light>() != null)
            {
                continue;
            }

            if (go.GetComponentInParent<SallanmaAnimasyonu>() != null) continue;
            if (go.GetComponentInParent<NabizIsigi>() != null) continue;

            if (go.GetComponent<MeshRenderer>() != null)
            {
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            }
        }
    }

    // =========================================================================
    // Küçük Yardımcılar
    // =========================================================================

    private static DekorGirdisi AgirlikliSec(List<DekorGirdisi> havuz, ref KararliRastgele rng)
    {
        if (havuz.Count == 1) return havuz[0];

        float toplam = 0f;
        for (int i = 0; i < havuz.Count; i++) toplam += havuz[i].Agirlik;
        float secim = rng.SonrakiFloat() * toplam;
        float biriken = 0f;

        for (int i = 0; i < havuz.Count; i++)
        {
            biriken += havuz[i].Agirlik;
            if (secim <= biriken) return havuz[i];
        }

        return havuz[havuz.Count - 1];
    }

    private static void DortgenEkle(
        List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 hucreUv)
    {
        int bas = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
        uv.Add(hucreUv); uv.Add(hucreUv); uv.Add(hucreUv); uv.Add(hucreUv);
        t.Add(bas); t.Add(bas + 1); t.Add(bas + 2);
        t.Add(bas); t.Add(bas + 2); t.Add(bas + 3);
    }

    private static void DikeySeritEkle(
        List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
        float x0, float z0, float x1, float z1,
        float ustY, float dipY, Vector3 normal,
        Vector2 ustUv, Vector2 altUv, int bolum)
    {
        for (int i = 0; i < bolum; i++)
        {
            float yA = Mathf.Lerp(ustY, dipY, (float)i / bolum);
            float yB = Mathf.Lerp(ustY, dipY, (float)(i + 1) / bolum);
            Vector2 hucre = i == 0 ? ustUv : altUv;

            DortgenEkle(v, n, uv, t,
                new Vector3(x0, yB, z0),
                new Vector3(x0, yA, z0),
                new Vector3(x1, yA, z1),
                new Vector3(x1, yB, z1),
                normal, hucre);
        }
    }

    private static Vector2 PaletUv(int sutun, int satir)
    {
        return new Vector2((sutun + 0.5f) / 4f, 1f - (satir + 0.5f) / 4f);
    }

    private static Transform AltGrup(Transform ebeveyn, string ad)
    {
        GameObject go = new GameObject(ad);
        go.transform.SetParent(ebeveyn, false);
        return go.transform;
    }

    private static bool HerhangiBirineYakinMi(Vector3 nokta, List<Vector3> liste, float esikKare)
    {
        for (int i = 0; i < liste.Count; i++)
        {
            Vector3 fark = nokta - liste[i];
            fark.y = 0f;
            if (fark.sqrMagnitude < esikKare) return true;
        }
        return false;
    }

    private static Transform AltNesneBul(Transform kok, string arananAd)
    {
        if (kok == null) return null;
        for (int i = 0; i < kok.childCount; i++)
        {
            Transform c = kok.GetChild(i);
            if (string.Equals(c.name, arananAd, StringComparison.OrdinalIgnoreCase)) return c;
            Transform alt = AltNesneBul(c, arananAd);
            if (alt != null) return alt;
        }
        return null;
    }

    public static char KaroOku(string[] satirlar, int x, int satir)
    {
        if (satirlar == null || satir < 0 || satir >= satirlar.Length) return ' ';
        string s = satirlar[satir];
        if (s == null || x < 0 || x >= s.Length) return ' ';
        return s[x];
    }

    public static bool ZeminKarosuMu(char c)
    {
        return c != '#' && c != ' ' && c != 'P' && c != 'V';
    }

    private static bool NormalZeminMi(char c)
    {
        return ZeminKarosuMu(c) && c != 'H';
    }

    public static Vector3 KaroYerelKonumu(int x, int satir, int genislik, int yukseklik)
    {
        return new Vector3(x - (genislik - 1) * 0.5f, 0f, (yukseklik - 1) * 0.5f - satir);
    }
}
