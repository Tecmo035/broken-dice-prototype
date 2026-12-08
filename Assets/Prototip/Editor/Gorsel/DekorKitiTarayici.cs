using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Assets/Prototip/Models/&lt;Alan&gt;/ altındaki &lt;Alan&gt;_&lt;Kategori&gt;_* FBX dosyalarını ve
/// isteğe bağlı .dekor.json yan dosyalarını okuyarak DekorKiti ScriptableObject varlıklarını
/// doldurur; Isik kategorisindeki modeller için hazır nokta ışık + parçacık prefabları üretir.
/// </summary>
public static class DekorKitiTarayici
{
    private const string MenuKok = "Zar Prototip/Görsel/";
    private const string ModellerKok = "Assets/Prototip/Models";
    public const string KitlerKlasoru = "Assets/Prototip/Gorsel/Kitler";
    public const string DekorPrefabKlasoru = "Assets/Prototip/Gorsel/DekorPrefablari";

    private static readonly string[] TaranacakAlanlar = { "Mahzen", "Orman" };

    [InitializeOnLoadMethod]
    private static void BaslangictaKitEsitlemePlanla()
    {
        EditorApplication.delayCall += EksikKitleriKontrolEtVeTara;
    }

    /// <summary>
    /// Models/&lt;Alan&gt; klasöründeki FBX sayısı kayıtlı DekorKiti girdilerinden farklıysa
    /// ilgili kiti otomatik yeniden tarar (yeni prop eklendiğinde kitin güncel kalması için).
    /// </summary>
    public static void EksikKitleriKontrolEtVeTara()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

        for (int i = 0; i < TaranacakAlanlar.Length; i++)
        {
            string alan = TaranacakAlanlar[i];
            string alanKlasoru = ModellerKok + "/" + alan;
            if (!AssetDatabase.IsValidFolder(alanKlasoru)) continue;

            string[] guidler = AssetDatabase.FindAssets("t:Model", new[] { alanKlasoru });
            int fbxSayisi = 0;
            string onEk = alan + "_";
            for (int g = 0; g < guidler.Length; g++)
            {
                string yol = AssetDatabase.GUIDToAssetPath(guidler[g]).Replace('\\', '/');
                if (!yol.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                string ad = Path.GetFileNameWithoutExtension(yol);
                if (ad.StartsWith(onEk, StringComparison.OrdinalIgnoreCase)) fbxSayisi++;
            }

            string kitYolu = KitlerKlasoru + "/DekorKiti_" + alan + ".asset";
            DekorKiti mevcut = AssetDatabase.LoadAssetAtPath<DekorKiti>(kitYolu);
            if (mevcut == null || mevcut.Girdiler.Count != fbxSayisi)
            {
                DekorKiti guncel = KitYukleVeyaTara(alan, true);
                Debug.Log("[Dekor Kiti Tarayıcı] Otomatik yenilendi: " + alan + " (" + (guncel != null ? guncel.Girdiler.Count : 0) + " prop)");
            }
        }
    }

    [Serializable]
    private class DekorJsonVerisi
    {
        public float[] ayak_izi;
        public float yukseklik;
        public string isik_rengi;
        public float agirlik = 1f;
    }

    [MenuItem(MenuKok + "Dekor Kitlerini Tara", false, 211)]
    public static void DekorKitleriniTaraMenu()
    {
        OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);
        int toplamModel = 0;

        for (int i = 0; i < TaranacakAlanlar.Length; i++)
        {
            DekorKiti kit = AlaniTara(TaranacakAlanlar[i], efektler);
            if (kit != null) toplamModel += kit.Girdiler.Count;
        }

        // Siginak klasörü varsa onu da tara
        if (AssetDatabase.IsValidFolder(ModellerKok + "/Siginak"))
        {
            DekorKiti siginakKit = AlaniTara("Siginak", efektler);
            if (siginakKit != null) toplamModel += siginakKit.Girdiler.Count;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Dekor Kiti Tarayıcı] Tarama tamamlandı. Toplam kayıtlı prop: " + toplamModel);
    }

    /// <summary>İstenen alanın DekorKiti varlığını yükler; yoksa veya istenirse tarayıp oluşturur.</summary>
    public static DekorKiti KitYukleVeyaTara(string alanAdi, bool herZamanTara = false)
    {
        string kitYolu = KitlerKlasoru + "/DekorKiti_" + alanAdi + ".asset";
        DekorKiti mevcut = AssetDatabase.LoadAssetAtPath<DekorKiti>(kitYolu);
        if (mevcut != null && !herZamanTara) return mevcut;

        OrtamEfektKurucu.EfektSeti efektler = OrtamEfektKurucu.EfektleriGarantile(false);
        DekorKiti kit = AlaniTara(alanAdi, efektler);
        AssetDatabase.SaveAssets();
        return kit;
    }

    /// <summary>Tek bir alan klasörünü (Mahzen, Orman vb.) tarayıp DekorKiti varlığını günceller.</summary>
    public static DekorKiti AlaniTara(string alanAdi, OrtamEfektKurucu.EfektSeti efektler)
    {
        KlasorGarantile(KitlerKlasoru);
        KlasorGarantile(DekorPrefabKlasoru);

        string kitYolu = KitlerKlasoru + "/DekorKiti_" + alanAdi + ".asset";
        DekorKiti kit = AssetDatabase.LoadAssetAtPath<DekorKiti>(kitYolu);
        if (kit == null)
        {
            kit = ScriptableObject.CreateInstance<DekorKiti>();
            kit.name = "DekorKiti_" + alanAdi;
            AssetDatabase.CreateAsset(kit, kitYolu);
        }

        List<DekorGirdisi> girdiler = new List<DekorGirdisi>();
        string alanKlasoru = ModellerKok + "/" + alanAdi;

        if (AssetDatabase.IsValidFolder(alanKlasoru))
        {
            string[] guidler = AssetDatabase.FindAssets("t:Model", new[] { alanKlasoru });
            Array.Sort(guidler, (a, b) => string.Compare(
                AssetDatabase.GUIDToAssetPath(a),
                AssetDatabase.GUIDToAssetPath(b),
                StringComparison.OrdinalIgnoreCase));

            string beklenenOnEk = alanAdi + "_";

            for (int i = 0; i < guidler.Length; i++)
            {
                string fbxYolu = AssetDatabase.GUIDToAssetPath(guidler[i]).Replace('\\', '/');
                if (!fbxYolu.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

                string dosyaAdi = Path.GetFileNameWithoutExtension(fbxYolu);
                if (!dosyaAdi.StartsWith(beklenenOnEk, StringComparison.OrdinalIgnoreCase)) continue;

                if (!KategoriCozumle(dosyaAdi, alanAdi, out DekorKategorisi kategori))
                {
                    Debug.LogWarning("[Dekor Kiti Tarayıcı] Bilinmeyen kategori, atlandı: " + dosyaAdi);
                    continue;
                }

                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxYolu);
                if (fbx == null) continue;

                DekorJsonVerisi json = DekorJsonOku(fbxYolu);
                SinirlariHesapla(fbx, out Vector2 tahminAyak, out float tahminYukseklik);

                Vector2 ayakIzi = (json != null && json.ayak_izi != null && json.ayak_izi.Length >= 2
                                   && json.ayak_izi[0] > 0f && json.ayak_izi[1] > 0f)
                    ? new Vector2(json.ayak_izi[0], json.ayak_izi[1])
                    : tahminAyak;

                float yukseklik = (json != null && json.yukseklik > 0f) ? json.yukseklik : tahminYukseklik;
                float agirlik = (json != null && json.agirlik > 0f) ? json.agirlik : 1f;
                Color isikRengi = IsikRenginiBelirle(alanAdi, json);
                string altTur = AltTurCozumle(dosyaAdi, kategori);

                GameObject uretilenPrefab = null;
                if (kategori == DekorKategorisi.Isik)
                {
                    uretilenPrefab = IsikPrefaniOlustur(dosyaAdi, alanAdi, fbx, yukseklik, isikRengi, efektler);
                }

                girdiler.Add(new DekorGirdisi(
                    dosyaAdi, fbx, uretilenPrefab, kategori, ayakIzi, yukseklik, agirlik, isikRengi, altTur));
            }
        }
        else
        {
            Debug.Log("[Dekor Kiti Tarayıcı] Model klasörü henüz yok (boş kit oluşturuldu): " + alanKlasoru);
        }

        kit.EditorGirdileriAyarla(alanAdi, girdiler);
        EditorUtility.SetDirty(kit);
        return kit;
    }

    // =========================================================================
    // Işık Kategorisi Prefab Üretimi
    // =========================================================================

    private static GameObject IsikPrefaniOlustur(
        string dosyaAdi,
        string alanAdi,
        GameObject fbx,
        float yukseklik,
        Color isikRengi,
        OrtamEfektKurucu.EfektSeti efektler)
    {
        bool ormanMi = alanAdi.IndexOf("Orman", StringComparison.OrdinalIgnoreCase) >= 0;
        bool mahzenMi = alanAdi.IndexOf("Mahzen", StringComparison.OrdinalIgnoreCase) >= 0;

        GameObject gecici = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        if (gecici == null) gecici = UnityEngine.Object.Instantiate(fbx);
        gecici.name = dosyaAdi;

        // Işık proplarında çarpıştırıcı bulunmasın
        Collider[] coller = gecici.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < coller.Length; i++)
        {
            UnityEngine.Object.DestroyImmediate(coller[i]);
        }

        // IsikNoktasi: nokta ışık + IsikTitremesi
        Transform isikNoktasi = AltNesneBul(gecici.transform, "IsikNoktasi");
        if (isikNoktasi == null)
        {
            GameObject noktaGo = new GameObject("IsikNoktasi");
            noktaGo.transform.SetParent(gecici.transform, false);
            noktaGo.transform.localPosition = new Vector3(0f, Mathf.Max(0.8f, yukseklik * 0.8f), 0f);
            isikNoktasi = noktaGo.transform;
        }

        Light isik = isikNoktasi.GetComponent<Light>();
        if (isik == null) isik = isikNoktasi.gameObject.AddComponent<Light>();
        isik.type = LightType.Point;
        isik.color = isikRengi;
        // Yerel isik havuzlari olussun: Mahzen mesale 4,5 / menzil 8; Orman mantar 4,0 / menzil 7
        isik.intensity = ormanMi ? 4.0f : 4.5f;
        isik.range = ormanMi ? 7.0f : 8.0f;
        isik.shadows = LightShadows.None;

        IsikTitremesi titreme = isikNoktasi.GetComponent<IsikTitremesi>();
        if (titreme == null) titreme = isikNoktasi.gameObject.AddComponent<IsikTitremesi>();
        titreme.TemelDegerleriAyarla(isik, isik.intensity, isik.range);

        // AlevNoktasi: Mahzen yeşil alev, Orman spor (veya dev mantar emisyon nabzı)
        Transform alevNoktasi = AltNesneBul(gecici.transform, "AlevNoktasi");
        if (mahzenMi && efektler.mahzenMesaleAlevi != null)
        {
            Transform hedef = alevNoktasi != null ? alevNoktasi : isikNoktasi;
            GameObject alev = (GameObject)PrefabUtility.InstantiatePrefab(efektler.mahzenMesaleAlevi);
            if (alev != null)
            {
                alev.name = "AlevEfekti";
                alev.transform.SetParent(hedef, false);
                alev.transform.localPosition = Vector3.zero;
            }
        }
        else if (ormanMi)
        {
            if (alevNoktasi != null && efektler.ormanMantarSporu != null)
            {
                GameObject spor = (GameObject)PrefabUtility.InstantiatePrefab(efektler.ormanMantarSporu);
                if (spor != null)
                {
                    spor.name = "SporEfekti";
                    spor.transform.SetParent(alevNoktasi, false);
                    spor.transform.localPosition = Vector3.zero;
                }
            }

            // Orman biyolüminesan mantarlarında yavaş emisyon nabzı
            if (gecici.GetComponent<NabizIsigi>() == null)
            {
                gecici.AddComponent<NabizIsigi>();
            }
        }

        string prefabYolu = DekorPrefabKlasoru + "/" + dosyaAdi + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(gecici, prefabYolu);
        UnityEngine.Object.DestroyImmediate(gecici);
        return prefab;
    }

    // =========================================================================
    // Yardımcılar
    // =========================================================================

    private static bool KategoriCozumle(string dosyaAdi, string alanAdi, out DekorKategorisi kategori)
    {
        string[] parcalar = dosyaAdi.Split('_');
        if (parcalar.Length < 2)
        {
            kategori = default;
            return false;
        }

        // İlk parça <Alan>, ikinci parça <Kategori>
        if (!string.Equals(parcalar[0], alanAdi, StringComparison.OrdinalIgnoreCase))
        {
            kategori = default;
            return false;
        }

        return Enum.TryParse(parcalar[1], true, out kategori);
    }

    private static string AltTurCozumle(string dosyaAdi, DekorKategorisi kategori)
    {
        if (kategori != DekorKategorisi.Ucurum) return string.Empty;

        if (dosyaAdi.IndexOf("IcKose", StringComparison.OrdinalIgnoreCase) >= 0) return "IcKose";
        if (dosyaAdi.IndexOf("DisKose", StringComparison.OrdinalIgnoreCase) >= 0) return "DisKose";
        return "Duz";
    }

    private static DekorJsonVerisi DekorJsonOku(string fbxAssetYolu)
    {
        string jsonAssetYolu = Path.ChangeExtension(fbxAssetYolu, null) + ".dekor.json";
        string projeKoku = Path.GetDirectoryName(Application.dataPath);
        string tamYol = Path.Combine(projeKoku, jsonAssetYolu);
        if (!File.Exists(tamYol)) return null;

        try
        {
            string icerik = File.ReadAllText(tamYol);
            if (string.IsNullOrWhiteSpace(icerik)) return null;
            return JsonUtility.FromJson<DekorJsonVerisi>(icerik);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[Dekor Kiti Tarayıcı] JSON okunamadı: " + jsonAssetYolu + " — " + ex.Message);
            return null;
        }
    }

    private static void SinirlariHesapla(GameObject fbx, out Vector2 ayakIzi, out float yukseklik)
    {
        MeshFilter[] filtreler = fbx.GetComponentsInChildren<MeshFilter>(true);
        Bounds toplam = new Bounds();
        bool ilk = true;

        for (int i = 0; i < filtreler.Length; i++)
        {
            Mesh m = filtreler[i].sharedMesh;
            if (m == null) continue;
            Bounds b = m.bounds;
            if (ilk)
            {
                toplam = b;
                ilk = false;
            }
            else
            {
                toplam.Encapsulate(b);
            }
        }

        if (ilk)
        {
            ayakIzi = Vector2.one;
            yukseklik = 1f;
            return;
        }

        ayakIzi = new Vector2(Mathf.Max(0.25f, toplam.size.x), Mathf.Max(0.25f, toplam.size.z));
        yukseklik = Mathf.Max(0.2f, toplam.size.y);
    }

    private static Color IsikRenginiBelirle(string alanAdi, DekorJsonVerisi json)
    {
        if (json != null && !string.IsNullOrEmpty(json.isik_rengi)
            && ColorUtility.TryParseHtmlString(json.isik_rengi, out Color ozel))
        {
            return ozel;
        }

        if (alanAdi.IndexOf("Orman", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return new Color(0.706f, 0.659f, 0.290f, 1f); // #B4A84A çürük sarısı
        }
        if (alanAdi.IndexOf("Siginak", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return new Color(0.788f, 0.463f, 0.235f, 1f); // #C9763C kısık kor
        }
        return new Color(0.310f, 0.839f, 0.541f, 1f); // #4FD68A yeşil meşale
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
