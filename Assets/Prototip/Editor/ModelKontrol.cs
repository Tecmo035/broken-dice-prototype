using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Prefablar ve açık sahnedeki karakter/etkileşim/kapı/tuzak nesnelerinin
/// "Model" alt nesnesi kuralına uygunluğunu denetleyen editör menüsü.
/// Kural: tüm görsel mesh'ler "Model" adlı tek çocuğun altında, Model altında
/// collider yok, kökte doğrudan MeshRenderer yok.
/// </summary>
public static class ModelKontrol
{
    private const string MenuYolu = "Zar Prototip/5 - Model Kontrolü";
    private const string PrefabKlasoru = "Assets/Prototip/Prefabs";
    private const string ModelCocukAdi = "Model";

    // Görsel efekt ve dünya yazısı prefabları kural kapsamı dışındadır.
    private static readonly string[] AtlanacakEfektParcalari =
    {
        "Patlama",
        "Efekt",
        "Olum",
        "Belirme",
        "Alev",
        "Yazi",
        "Gostergesi"
    };

    // Eski, oyunda artık kullanılmayan miras prefablar.
    private static readonly string[] AtlanacakEskiPrefablar =
    {
        "Kovalayan",
        "MermiAtan",
        "Boss",
        "Esya"
    };

    [MenuItem(MenuYolu, false, 5)]
    public static void ModelleriKontrolEt()
    {
        List<string> sorunlar = new List<string>();
        int toplamNesne = 0;
        int tamamNesne = 0;

        // 1) Assets/Prototip/Prefabs altındaki prefablar
        PrefablariTara(sorunlar, ref toplamNesne, ref tamamNesne);

        // 2) Açık sahnedeki hedef bileşenler
        HashSet<GameObject> tarananSahneNesneleri = new HashSet<GameObject>();
        SahneTipiniTara<PlayerController>(tarananSahneNesneleri, sorunlar, ref toplamNesne, ref tamamNesne);
        SahneTipiniTara<SiginakNpc>(tarananSahneNesneleri, sorunlar, ref toplamNesne, ref tamamNesne);
        SahneTipiniTara<FragmentAltar>(tarananSahneNesneleri, sorunlar, ref toplamNesne, ref tamamNesne);
        SahneTipiniTara<DungeonEntrance>(tarananSahneNesneleri, sorunlar, ref toplamNesne, ref tamamNesne);
        SahneTipiniTara<RoomDoor>(tarananSahneNesneleri, sorunlar, ref toplamNesne, ref tamamNesne);
        SahneTipiniTara<TrapTile>(tarananSahneNesneleri, sorunlar, ref toplamNesne, ref tamamNesne);

        if (sorunlar.Count == 0)
        {
            Debug.Log("[Model Kontrolü] " + tamamNesne + " nesne tamam, 0 sorun");
            return;
        }

        StringBuilder rapor = new StringBuilder();
        rapor.Append("[Model Kontrolü] ")
            .Append(tamamNesne)
            .Append('/')
            .Append(toplamNesne)
            .Append(" nesne tamam, ")
            .Append(sorunlar.Count)
            .Append(" sorun:");

        for (int i = 0; i < sorunlar.Count; i++)
        {
            rapor.Append("\n  • ").Append(sorunlar[i]);
        }

        Debug.LogWarning(rapor.ToString());
    }

    private static void PrefablariTara(List<string> sorunlar, ref int toplamNesne, ref int tamamNesne)
    {
        if (!AssetDatabase.IsValidFolder(PrefabKlasoru)) return;

        string[] guidler = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabKlasoru });
        List<GameObject> prefablar = new List<GameObject>(guidler.Length);

        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
            if (prefab == null) continue;
            if (AtlanacakPrefabMi(prefab.name)) continue;

            prefablar.Add(prefab);
        }

        prefablar.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

        for (int i = 0; i < prefablar.Count; i++)
        {
            GameObject prefab = prefablar[i];
            NesneyiKontrolEt(prefab, "Prefab: " + prefab.name, sorunlar, ref toplamNesne, ref tamamNesne);
        }
    }

    private static void SahneTipiniTara<T>(
        HashSet<GameObject> tarananlar,
        List<string> sorunlar,
        ref int toplamNesne,
        ref int tamamNesne)
        where T : Component
    {
        T[] bilesenler = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Array.Sort(bilesenler, (a, b) => string.CompareOrdinal(a.name, b.name));

        for (int i = 0; i < bilesenler.Length; i++)
        {
            T bilesen = bilesenler[i];
            if (bilesen == null) continue;

            GameObject go = bilesen.gameObject;
            if (EditorUtility.IsPersistent(go) || !go.scene.IsValid()) continue;
            if (!tarananlar.Add(go)) continue;

            string etiket = "Sahne (" + typeof(T).Name + "): " + HiyerarsiYolu(go.transform);
            NesneyiKontrolEt(go, etiket, sorunlar, ref toplamNesne, ref tamamNesne);
        }
    }

    private static void NesneyiKontrolEt(
        GameObject kok,
        string etiket,
        List<string> sorunlar,
        ref int toplamNesne,
        ref int tamamNesne)
    {
        toplamNesne++;
        int oncekiSorun = sorunlar.Count;

        Transform model = kok.transform.Find(ModelCocukAdi);
        if (model == null)
        {
            sorunlar.Add(etiket + " — \"" + ModelCocukAdi + "\" alt nesnesi yok.");
        }
        else
        {
            Collider[] modelColliderlari = model.GetComponentsInChildren<Collider>(true);
            if (modelColliderlari.Length > 0)
            {
                sorunlar.Add(etiket + " — \"" + ModelCocukAdi + "\" altında " +
                             modelColliderlari.Length + " collider var (" +
                             ColliderAdlari(modelColliderlari) + ").");
            }
        }

        if (kok.GetComponent<MeshRenderer>() != null)
        {
            sorunlar.Add(etiket + " — kökte doğrudan MeshRenderer var.");
        }

        if (sorunlar.Count == oncekiSorun)
        {
            tamamNesne++;
        }
    }

    private static bool AtlanacakPrefabMi(string ad)
    {
        if (string.IsNullOrEmpty(ad)) return true;

        for (int i = 0; i < AtlanacakEfektParcalari.Length; i++)
        {
            if (ad.IndexOf(AtlanacakEfektParcalari[i], StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        for (int i = 0; i < AtlanacakEskiPrefablar.Length; i++)
        {
            if (string.Equals(ad, AtlanacakEskiPrefablar[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string ColliderAdlari(Collider[] colliderlar)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < colliderlar.Length; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(colliderlar[i].gameObject.name);
        }
        return sb.ToString();
    }

    private static string HiyerarsiYolu(Transform t)
    {
        if (t == null) return string.Empty;

        Stack<string> parcalar = new Stack<string>();
        Transform imlec = t;
        while (imlec != null)
        {
            parcalar.Push(imlec.name);
            imlec = imlec.parent;
        }

        return string.Join("/", parcalar);
    }
}
