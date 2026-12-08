using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Oyuncu Elçi modelinin SkinnedMeshRenderer parçalarını seçili kostüme göre değiştiren bileşen.
/// - Kostüm FBX prefablarından parça mesh ve kemik adlarını bir kez okuyup önbelleğe alır.
/// - Her parçanın bone dizisini hedef Elçi iskeletindeki AYNI ADLI kemiklerle eşler (bindposes mesh'ten gelir).
/// - Ek parçalar (Elci_Ekstra_*, Elci_Pelerin) için hedef Elçi altında yeni SkinnedMeshRenderer oluşturur.
/// - Seçili kostümde bulunmayan mevcut slotların renderer.enabled değerini false yapar (GameObject aktif kalır).
/// - Değişim sonrası PlayerHealth, VurulmaParlamasi, PlayerController (dash silueti) ve ElciAnimasyonKoprusu
///   renderer önbelleklerini yeniler.
/// - Aynı mantığı önizleme Elçi'si gibi başka bir örneğe uygulamak için yeniden kullanılabilir metotlar sunar.
/// </summary>
public class KostumUygulayici : MonoBehaviour
{
    /// <summary>Editör kurucusu tarafından bağlanan kostüm FBX ve materyal kaydı.</summary>
    [Serializable]
    public struct KostumVarlikKaydi
    {
        [Tooltip("KostumKatalogu'ndaki kostüm kimliği (ör. Gezgin, KemikOymaci).")]
        public string id;
        [Tooltip("Kostümün Elci_* SkinnedMeshRenderer parçalarını taşıyan FBX prefabı.")]
        public GameObject fbxPrefab;
        [Tooltip("Bu kostüm için BrokenDice/Toon + Palet_Oyuncu_<Ad> materyali.")]
        public Material materyal;
    }

    private sealed class ParcaVerisi
    {
        public string Ad;
        public Mesh Mesh;
        public string[] KemikAdlari;
        public string RootBoneAdi;
        public Bounds LocalBounds;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation;
        public Vector3 LocalScale;
        public ShadowCastingMode ShadowCastingMode;
        public bool ReceiveShadows;
    }

    private sealed class KostumOnbellek
    {
        public ParcaVerisi[] Parcalar;
    }

    /// <summary>Sahnedeki oyuncu KostumUygulayici örneği.</summary>
    public static KostumUygulayici Instance { get; private set; }

    [Header("Referanslar")]
    [SerializeField, Tooltip("Elçi FBX örneğini barındıran 'Model' kökü (boşsa Awake'te bulunur).")]
    private Transform modelKok;
    [SerializeField, Tooltip("Kostüm değişiminde renderer listesi yenilenecek oyuncu can bileşeni.")]
    private PlayerHealth playerHealth;
    [SerializeField, Tooltip("Kostüm değişiminde dash siluet önbelleği yenilenecek oyuncu kontrolcüsü.")]
    private PlayerController playerController;
    [SerializeField, Tooltip("Kostüm değişiminde parlama önbelleği yenilenecek vurulma bileşeni.")]
    private VurulmaParlamasi vurulmaParlamasi;
    [SerializeField, Tooltip("Kostüm değişiminde ölüm zemin koruması önbelleği yenilenecek animasyon köprüsü.")]
    private ElciAnimasyonKoprusu animasyonKoprusu;

    [Header("Kostüm Varlıkları (KostumKurucu Bağlar)")]
    [SerializeField, Tooltip("Katalogdaki her kostüm için FBX prefabı ve BrokenDice/Toon materyali.")]
    private KostumVarlikKaydi[] kostumVarliklari;

    // FBX prefabı başına bir kez çıkarılan parça ve kemik adı önbelleği (tüm örnekler paylaşır).
    private static readonly Dictionary<GameObject, KostumOnbellek> FbxOnbellegi = new Dictionary<GameObject, KostumOnbellek>(8);

    // Uygulama sırasında geçici tahsisi azaltan yeniden kullanılabilir sözlükler.
    private static readonly Dictionary<string, Transform> KemikSozluguTamponu = new Dictionary<string, Transform>(64, StringComparer.Ordinal);
    private static readonly Dictionary<string, SkinnedMeshRenderer> MevcutSmrTamponu = new Dictionary<string, SkinnedMeshRenderer>(24, StringComparer.Ordinal);
    private static readonly HashSet<string> KullanilanParcaTamponu = new HashSet<string>(StringComparer.Ordinal);

    private PlayerProgress aboneProgress;
    private string aktifKostumId;

    /// <summary>Oyuncuya en son uygulanan kostüm kimliği.</summary>
    public string AktifKostumId => string.IsNullOrEmpty(aktifKostumId) ? KostumKatalogu.VarsayilanKostumId : aktifKostumId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        Instance = null;
        FbxOnbellegi.Clear();
        KemikSozluguTamponu.Clear();
        MevcutSmrTamponu.Clear();
        KullanilanParcaTamponu.Clear();
    }

    private void Awake()
    {
        Instance = this;
        ReferanslariCoz();
    }

    private void OnEnable()
    {
        ProgressAboneOl();
    }

    private void Start()
    {
        ReferanslariCoz();
        ProgressAboneOl();

        string kayitli = aboneProgress != null
            ? aboneProgress.SelectedCostume
            : KostumKatalogu.VarsayilanKostumId;

        Uygula(kayitli);
    }

    private void OnDisable()
    {
        ProgressAyril();
    }

    private void OnDestroy()
    {
        ProgressAyril();
        if (Instance == this) Instance = null;
    }

    /// <summary>Verilen kostüm kimliğini bu oyuncunun Elçi modeline uygular ve bağlı sistemleri yeniler.</summary>
    public bool Uygula(string kostumId)
    {
        string hedefId = KostumKatalogu.GecerliIdMi(kostumId) ? kostumId : KostumKatalogu.VarsayilanKostumId;
        Transform elciKok = ElciKokunuCoz(modelKok != null ? modelKok : transform);
        if (elciKok == null) return false;

        if (!HedefeUygula(elciKok, hedefId, null)) return false;

        aktifKostumId = hedefId;
        BagliSistemleriYenile();
        return true;
    }

    /// <summary>
    /// Verilen kostüm kimliğini herhangi bir Elçi örneğine (ör. 3B önizleme Elçi'si) uygular.
    /// <paramref name="materyalOverride"/> doluysa (ör. kilitli siluet) tüm parçalara o materyal atanır.
    /// </summary>
    public bool HedefeUygula(Transform hedefElciKok, string kostumId, Material materyalOverride = null)
    {
        if (hedefElciKok == null) return false;
        if (!VarlikBul(kostumId, out GameObject fbxPrefab, out Material kostumMat))
        {
            if (!VarlikBul(KostumKatalogu.VarsayilanKostumId, out fbxPrefab, out kostumMat))
            {
                return false;
            }
        }

        Material uygulanacakMat = materyalOverride != null ? materyalOverride : kostumMat;
        return KostumUygulaHedefe(hedefElciKok, fbxPrefab, uygulanacakMat);
    }

    /// <summary>Verilen kostüm kimliği için kayıtlı FBX prefabı ve materyalini döner.</summary>
    public bool VarlikBul(string kostumId, out GameObject fbxPrefab, out Material materyal)
    {
        fbxPrefab = null;
        materyal = null;

        if (kostumVarliklari == null || kostumVarliklari.Length == 0) return false;

        for (int i = 0; i < kostumVarliklari.Length; i++)
        {
            if (string.Equals(kostumVarliklari[i].id, kostumId, StringComparison.Ordinal))
            {
                fbxPrefab = kostumVarliklari[i].fbxPrefab;
                materyal = kostumVarliklari[i].materyal;
                return fbxPrefab != null;
            }
        }

        return false;
    }

    /// <summary>
    /// Yeniden kullanılabilir statik kostüm uygulama metodu:
    /// Verilen kostüm FBX'indeki tüm SkinnedMeshRenderer parçalarını hedef Elçi örneğine aktarır;
    /// kemikleri ada göre eşler, eksik ek parçaları oluşturur ve kostümde olmayan slotları gizler.
    /// </summary>
    public static bool KostumUygulaHedefe(Transform hedefKok, GameObject kostumFbxPrefab, Material materyal)
    {
        if (hedefKok == null || kostumFbxPrefab == null) return false;

        Transform elciKok = ElciKokunuCoz(hedefKok);
        if (elciKok == null) return false;

        KostumOnbellek onbellek = FbxOnbellegiGetir(kostumFbxPrefab);
        if (onbellek == null || onbellek.Parcalar == null || onbellek.Parcalar.Length == 0) return false;

        // 1) Hedef Elçi iskeletindeki tüm kemikleri ad -> Transform sözlüğüne topla.
        KemikSozlugunuDoldur(elciKok, KemikSozluguTamponu, out Transform hipsKemigi, out Transform armatureKok);
        Transform yedekRoot = hipsKemigi != null ? hipsKemigi : (armatureKok != null ? armatureKok : elciKok);

        // 2) Hedef Elçi altındaki mevcut tüm SkinnedMeshRenderer parçalarını adla indeksle.
        MevcutSmrTamponu.Clear();
        SkinnedMeshRenderer[] mevcutlar = elciKok.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Transform parcaEbeveyni = elciKok;
        ShadowCastingMode varsayilanGolge = ShadowCastingMode.On;
        bool varsayilanGolgeAl = true;

        for (int i = 0; i < mevcutlar.Length; i++)
        {
            SkinnedMeshRenderer smr = mevcutlar[i];
            if (smr == null) continue;

            if (MevcutSmrTamponu.Count == 0 && smr.transform.parent != null)
            {
                parcaEbeveyni = smr.transform.parent;
                varsayilanGolge = smr.shadowCastingMode;
                varsayilanGolgeAl = smr.receiveShadows;
            }

            if (!MevcutSmrTamponu.ContainsKey(smr.gameObject.name))
            {
                MevcutSmrTamponu.Add(smr.gameObject.name, smr);
            }
        }

        // 3) Kostüm FBX'indeki her parçayı eşle veya yeni SkinnedMeshRenderer çocuğu oluştur.
        KullanilanParcaTamponu.Clear();
        int hedefKatman = parcaEbeveyni.gameObject.layer;

        for (int i = 0; i < onbellek.Parcalar.Length; i++)
        {
            ParcaVerisi parca = onbellek.Parcalar[i];
            if (parca == null || parca.Mesh == null) continue;

            KullanilanParcaTamponu.Add(parca.Ad);

            if (!MevcutSmrTamponu.TryGetValue(parca.Ad, out SkinnedMeshRenderer hedefSmr) || hedefSmr == null)
            {
                GameObject yeniParcaGo = new GameObject(parca.Ad);
                yeniParcaGo.layer = hedefKatman;
                yeniParcaGo.transform.SetParent(parcaEbeveyni, false);
                yeniParcaGo.transform.localPosition = parca.LocalPosition;
                yeniParcaGo.transform.localRotation = parca.LocalRotation;
                yeniParcaGo.transform.localScale = parca.LocalScale;

                hedefSmr = yeniParcaGo.AddComponent<SkinnedMeshRenderer>();
                hedefSmr.shadowCastingMode = varsayilanGolge;
                hedefSmr.receiveShadows = varsayilanGolgeAl;
                MevcutSmrTamponu[parca.Ad] = hedefSmr;
            }

            // Hedef iskelette rootBone (öncelik kaynak rootBone, yoksa Hips) ve kemik dizisini ada göre eşle.
            Transform hedefRoot = yedekRoot;
            if (!string.IsNullOrEmpty(parca.RootBoneAdi)
                && KemikSozluguTamponu.TryGetValue(parca.RootBoneAdi, out Transform bulunanRoot))
            {
                hedefRoot = bulunanRoot;
            }

            int kemikSayisi = parca.KemikAdlari != null ? parca.KemikAdlari.Length : 0;
            Transform[] eslenmisKemikler = new Transform[kemikSayisi];
            for (int k = 0; k < kemikSayisi; k++)
            {
                string kemikAdi = parca.KemikAdlari[k];
                if (!string.IsNullOrEmpty(kemikAdi)
                    && KemikSozluguTamponu.TryGetValue(kemikAdi, out Transform eslesenKemik))
                {
                    eslenmisKemikler[k] = eslesenKemik;
                }
                else
                {
                    eslenmisKemikler[k] = yedekRoot;
                }
            }

            // bindposes kostüm mesh'inin üzerinde gelir; bones sırası kaynak FBX ile birebir aynıdır.
            hedefSmr.rootBone = hedefRoot;
            hedefSmr.bones = eslenmisKemikler;
            hedefSmr.sharedMesh = parca.Mesh;
            hedefSmr.localBounds = parca.LocalBounds;
            hedefSmr.enabled = true;

            if (materyal != null)
            {
                MateryalAta(hedefSmr, materyal);
            }
        }

        // 4) Yeni kostümde bulunmayan mevcut slotları gizle (GameObject aktif kalsın).
        foreach (KeyValuePair<string, SkinnedMeshRenderer> kvp in MevcutSmrTamponu)
        {
            if (kvp.Value == null) continue;
            if (!KullanilanParcaTamponu.Contains(kvp.Key))
            {
                kvp.Value.enabled = false;
            }
        }

        KemikSozluguTamponu.Clear();
        MevcutSmrTamponu.Clear();
        KullanilanParcaTamponu.Clear();
        return true;
    }

    // =====================================================================
    // İç Yardımcılar
    // =====================================================================

    private void ReferanslariCoz()
    {
        if (modelKok == null) modelKok = transform.Find("Model");
        if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
        if (playerController == null) playerController = GetComponent<PlayerController>();
        if (vurulmaParlamasi == null) vurulmaParlamasi = GetComponent<VurulmaParlamasi>();
        if (animasyonKoprusu == null) animasyonKoprusu = GetComponent<ElciAnimasyonKoprusu>();
    }

    private void ProgressAboneOl()
    {
        PlayerProgress p = PlayerProgress.Instance;
        if (p == null || aboneProgress == p) return;

        ProgressAyril();
        aboneProgress = p;
        aboneProgress.OnCostumeChanged += HandleCostumeChanged;
    }

    private void ProgressAyril()
    {
        if (aboneProgress == null) return;
        aboneProgress.OnCostumeChanged -= HandleCostumeChanged;
        aboneProgress = null;
    }

    private void HandleCostumeChanged(string yeniKostumId)
    {
        Uygula(yeniKostumId);
    }

    private void BagliSistemleriYenile()
    {
        // Önce PlayerHealth (yalnızca etkin kostüm slotlarını önbelleğe alır ve VurulmaParlamasi'ni yeniler).
        if (playerHealth != null)
        {
            playerHealth.RefreshModelRenderers();
        }
        else if (vurulmaParlamasi != null)
        {
            vurulmaParlamasi.RendererlariYenile();
        }

        // Dash silueti için SkinnedMeshRenderer önbelleğini güncelle (ek parçalar dahil).
        if (playerController != null)
        {
            playerController.RefreshModelRenderers();
        }

        // Ölüm zemin koruması renderer önbelleğini güncelle.
        if (animasyonKoprusu != null)
        {
            animasyonKoprusu.RendererlariYenile();
        }
    }

    private static KostumOnbellek FbxOnbellegiGetir(GameObject fbxPrefab)
    {
        if (FbxOnbellegi.TryGetValue(fbxPrefab, out KostumOnbellek mevcut))
        {
            return mevcut;
        }

        SkinnedMeshRenderer[] kaynakSmrler = fbxPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        List<ParcaVerisi> parcalar = new List<ParcaVerisi>(kaynakSmrler.Length);

        for (int i = 0; i < kaynakSmrler.Length; i++)
        {
            SkinnedMeshRenderer smr = kaynakSmrler[i];
            if (smr == null || smr.sharedMesh == null) continue;

            Transform[] kaynakKemikler = smr.bones;
            string[] kemikAdlari = new string[kaynakKemikler != null ? kaynakKemikler.Length : 0];
            for (int k = 0; k < kemikAdlari.Length; k++)
            {
                kemikAdlari[k] = kaynakKemikler[k] != null ? kaynakKemikler[k].name : string.Empty;
            }

            parcalar.Add(new ParcaVerisi
            {
                Ad = smr.gameObject.name,
                Mesh = smr.sharedMesh,
                KemikAdlari = kemikAdlari,
                RootBoneAdi = smr.rootBone != null ? smr.rootBone.name : "Hips",
                LocalBounds = smr.localBounds,
                LocalPosition = smr.transform.localPosition,
                LocalRotation = smr.transform.localRotation,
                LocalScale = smr.transform.localScale,
                ShadowCastingMode = smr.shadowCastingMode,
                ReceiveShadows = smr.receiveShadows
            });
        }

        KostumOnbellek yeni = new KostumOnbellek { Parcalar = parcalar.ToArray() };
        FbxOnbellegi[fbxPrefab] = yeni;
        return yeni;
    }

    private static Transform ElciKokunuCoz(Transform kok)
    {
        if (kok == null) return null;

        // Doğrudan Elci_Armature içeriyorsa bu zaten Elci köküdür.
        if (kok.Find("Elci_Armature") != null) return kok;

        // "Model" verilmişse altındaki "Elci" düğümünü bul.
        Transform elci = kok.Find("Elci");
        if (elci != null) return elci;

        // Yedek: herhangi bir alt düğümde Elci_Armature ara ve onun ebeveynini dön.
        Transform armature = AltTransformBul(kok, "Elci_Armature");
        if (armature != null && armature.parent != null) return armature.parent;

        return kok;
    }

    private static void KemikSozlugunuDoldur(
        Transform elciKok,
        Dictionary<string, Transform> hedef,
        out Transform hipsKemigi,
        out Transform armatureKok)
    {
        hedef.Clear();
        hipsKemigi = null;
        armatureKok = elciKok.Find("Elci_Armature") ?? AltTransformBul(elciKok, "Elci_Armature");

        // Önce iskelet (Elci_Armature) altındaki kemikleri ekle ki mesh düğümleriyle isim çakışması olmasın.
        Transform taramaKoku = armatureKok != null ? armatureKok : elciKok;
        Transform[] dugumler = taramaKoku.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < dugumler.Length; i++)
        {
            Transform t = dugumler[i];
            if (t == null) continue;

            if (!hedef.ContainsKey(t.name))
            {
                hedef.Add(t.name, t);
            }

            if (hipsKemigi == null && string.Equals(t.name, "Hips", StringComparison.Ordinal))
            {
                hipsKemigi = t;
            }
        }

        // Eksik kaldıysa kökün kendisini de ekle.
        if (!hedef.ContainsKey(elciKok.name))
        {
            hedef.Add(elciKok.name, elciKok);
        }
    }

    private static Transform AltTransformBul(Transform kok, string arananAd)
    {
        if (kok == null) return null;
        if (string.Equals(kok.name, arananAd, StringComparison.Ordinal)) return kok;

        for (int i = 0; i < kok.childCount; i++)
        {
            Transform bulunan = AltTransformBul(kok.GetChild(i), arananAd);
            if (bulunan != null) return bulunan;
        }

        return null;
    }

    private static void MateryalAta(SkinnedMeshRenderer smr, Material materyal)
    {
        int subMeshSayisi = smr.sharedMesh != null ? Mathf.Max(1, smr.sharedMesh.subMeshCount) : 1;
        if (subMeshSayisi <= 1)
        {
            smr.sharedMaterial = materyal;
            return;
        }

        Material[] slotlar = new Material[subMeshSayisi];
        for (int i = 0; i < subMeshSayisi; i++)
        {
            slotlar[i] = materyal;
        }
        smr.sharedMaterials = slotlar;
    }
}
