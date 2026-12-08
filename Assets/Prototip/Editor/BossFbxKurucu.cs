using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Boss prefablarını (Zar Ustası, Sahte Peygamber, Çürük Cadı) Blender FBX modelleri, boss
/// Animator'ı ve BossAnimasyonKoprusu ile yerinde (GUID korunarak) günceller; her boss'a kendi
/// mermi prefabını (Mermi_Boss_*) kurup bağlar. Davranış bileşenlerine yalnızca görsel alanlar yazılır.
/// </summary>
public static partial class PrototipSahneKurucu
{
    private const string BossModelKlasoru = "Assets/Prototip/Models/Bosslar/";
    private const string BossPrefabKlasoru = "Assets/Prototip/Prefabs/";
    private static readonly Color KemikIzRengi = new Color(0.86f, 0.82f, 0.70f, 1f);

    private struct FbxBossAyari
    {
        public string prefabAdi;
        public string fbxAdi;
        public string mermiFbxAdi;
        public string izMalzemesi;
        public Color izRengi;
        public float modelOlcegi;
        public float kapsulYaricap;
        public float kapsulBoy;
        public float basYuksekligi;
        public float namluYuksekligi;
        public float canCubuguY;
        public float olumGecikmesi;
    }

    [MenuItem("Zar Prototip/Görsel/Boss Prefablarını Güncelle (FBX)", false, 114)]
    public static void BossPrefablariniFbxIleGuncelle()
    {
        BossAnimatorKurucu.BossAnimatorleriniKur();

        // Zar Ustası kaçarak "ölür" (duman + anında yok olma): ölüm gecikmesi 0 kalır.
        FbxBossPrefabiniGuncelle(new FbxBossAyari
        {
            prefabAdi = "Boss_ZarUstasi", fbxAdi = "ZarUstasi_Boss", mermiFbxAdi = "Mermi_Boss_ZarUstasi",
            izMalzemesi = "M_MermiIz_Kemik", izRengi = KemikIzRengi, modelOlcegi = 1.2f,
            kapsulYaricap = 0.62f, kapsulBoy = 2.5f, basYuksekligi = 2.55f, namluYuksekligi = 1.5f,
            canCubuguY = 3.0f, olumGecikmesi = 0f
        });
        FbxBossPrefabiniGuncelle(new FbxBossAyari
        {
            prefabAdi = "Boss_SahtePeygamber", fbxAdi = "SahtePeygamber", mermiFbxAdi = "Mermi_Boss_Peygamber",
            izMalzemesi = "M_MermiIz_Mahzen", izRengi = MahzenIzRengi, modelOlcegi = 1.0f,
            kapsulYaricap = 0.7f, kapsulBoy = 2.9f, basYuksekligi = 3.0f, namluYuksekligi = 1.9f,
            canCubuguY = 3.85f, olumGecikmesi = 1.8f
        });
        FbxBossPrefabiniGuncelle(new FbxBossAyari
        {
            prefabAdi = "Boss_CurukCadi", fbxAdi = "CurukCadi", mermiFbxAdi = "Mermi_Boss_Cadi",
            izMalzemesi = "M_MermiIz_Orman", izRengi = OrmanIzRengi, modelOlcegi = 1.1f,
            kapsulYaricap = 0.75f, kapsulBoy = 2.5f, basYuksekligi = 2.6f, namluYuksekligi = 1.5f,
            canCubuguY = 3.15f, olumGecikmesi = 1.8f
        });

        AssetDatabase.SaveAssets();
        Debug.Log("[Boss Kurucu] Üç boss prefabı ve üç boss mermisi FBX modelleriyle güncellendi.");
    }

    private static void FbxBossPrefabiniGuncelle(FbxBossAyari ayar)
    {
        string fbxYolu = BossModelKlasoru + ayar.fbxAdi + ".fbx";
        string prefabYolu = BossPrefabKlasoru + ayar.prefabAdi + ".prefab";

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxYolu);
        if (fbxAsset == null)
        {
            Debug.LogWarning("[Boss Kurucu] FBX bulunamadı, greybox korunuyor: " + fbxYolu);
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabYolu) == null)
        {
            Debug.LogWarning("[Boss Kurucu] Güncellenecek prefab bulunamadı: " + prefabYolu);
            return;
        }

        GameObject mermi = MermiModelPrefabiKur(BossPrefabKlasoru + "Mermi_Boss_" + ayar.prefabAdi.Substring(5) + ".prefab",
            BossModelKlasoru + ayar.mermiFbxAdi + ".fbx", ayar.izMalzemesi, ayar.izRengi);
        GameObject kok = PrefabUtility.LoadPrefabContents(prefabYolu);
        try
        {
            if (kok.TryGetComponent(out CapsuleCollider carpisma))
            {
                carpisma.radius = ayar.kapsulYaricap;
                carpisma.height = ayar.kapsulBoy;
                carpisma.center = new Vector3(0f, ayar.kapsulBoy * 0.5f, 0f);
            }

            if (kok.TryGetComponent(out NavMeshAgent ajan)) ajan.height = ayar.kapsulBoy;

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

            Animator modelAnimator = FbxModeliYerlestir(model.transform, fbxAsset, fbxYolu, ayar.fbxAdi);
            modelAnimator.runtimeAnimatorController = BossAnimatorKurucu.KontrolcuKurVeyaGuncelle(fbxYolu);
            // Boss düşmanlardan belirgin büyük okunsun; FBX örneği ölçeklenir (kök dönüşü korunur).
            modelAnimator.transform.localScale = Vector3.one * ayar.modelOlcegi;

            // İkinci faz parçaları prefabda kapalı başlar (köprü faz geçişinde açar).
            Transform[] parcalar = model.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < parcalar.Length; i++)
            {
                if (parcalar[i].name.StartsWith("Faz2_", System.StringComparison.Ordinal))
                    parcalar[i].gameObject.SetActive(false);
            }

            if (kok.TryGetComponent(out EnemyHealth can))
            {
                new Baglayici(can)
                    .Sayi("headHeight", ayar.basYuksekligi)
                    .Dizi("bodyRenderers", MeshRendererlariTopla(model.transform))
                    .Sayi("deathDestroyDelay", ayar.olumGecikmesi)
                    .Uygula();
            }

            if (kok.TryGetComponent(out BossEnemy boss))
            {
                Baglayici b = new Baglayici(boss).Sayi("muzzleHeight", ayar.namluYuksekligi);
                if (mermi != null) b.Nesne("projectilePrefab", mermi);
                b.Uygula();
            }

            BossAnimasyonKoprusu kopru = kok.GetComponent<BossAnimasyonKoprusu>();
            if (kopru == null) kopru = kok.AddComponent<BossAnimasyonKoprusu>();
            new Baglayici(kopru).Nesne("animator", modelAnimator).Uygula();

            Transform canCubugu = kok.transform.Find("CanCubugu");
            if (canCubugu != null) canCubugu.localPosition = new Vector3(0f, ayar.canCubuguY, 0f);

            VurulmaParlamasiGarantile(kok);
            AyakAltiGostergesiEkle(kok.transform, AyakAltiGostergesi.CanliTipi.Boss);

            PrefabUtility.SaveAsPrefabAsset(kok, prefabYolu);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(kok);
        }

        Debug.Log("[Boss Kurucu] " + prefabYolu + " FBX model, Animator ve köprü ile güncellendi.");
    }
}
