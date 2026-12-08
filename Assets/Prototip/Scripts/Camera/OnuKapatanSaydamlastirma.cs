using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kamerayla oyuncu arasına giren yüksek dekorları (duvar, kaya kütlesi, sütun, kemer,
/// kuzey-doğu kütleleri ve sarkanlar) yumuşakça yarı saydam (~0.3) yapar, görüş açılınca
/// orijinal opak malzemesine döndürür.
///
/// Performans ve bellek kuralları:
/// - Update/LateUpdate içinde Find veya GetComponent çağrılmaz; alan taraması yalnızca
///   başlangıçta ve oda geçişinde (AlaniYenile) yapılır.
/// - Fizik sorgusu önceden ayrılmış diziyle SphereCastNonAlloc kullanır (sıfır GC).
/// - Her Renderer için ilk kullanımda saydam materyal ikizi üretilip önbelleğe alınır;
///   paylaşılan orijinal sharedMaterial asla bozulmaz.
/// - URP Lit materyallerinde _Surface/_BaseColor saydamlık, BrokenDice/Toon shader'ında
///   ise 4x4 Bayer ekran uzayı dither/alpha-clip (_SAYDAMLIK_DITHER) kullanılır.
/// </summary>
[RequireComponent(typeof(Camera))]
public class OnuKapatanSaydamlastirma : MonoBehaviour
{
    private const int CarpismaTamponBoyutu = 48;
    private const string ToonShaderAdi = "BrokenDice/Toon";
    private const string DitherAnahtar = "_SAYDAMLIK_DITHER";

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int BlendId = Shader.PropertyToID("_Blend");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int CutoffId = Shader.PropertyToID("_Cutoff");

    private static readonly string[] AtlanacakAdParcalari =
    {
        "Zemin",
        "DisZeminEtegi",
        "DipsizKaranlikTaban",
        "EsikZemin",
        "YedekZemin",
        "DuaHalisi",
        "Yaprak",
        "Huzme",
        "OrtamEfektleri",
        "Tehlike",
        "Ucurum",
        "Kopru",
        "Plaka",
        "SuYuzeyi",
        "AyakAlti"
    };

    private enum SaydamlikYontemi
    {
        UrpSaydam,
        ToonDither,
        AlphaClip,
        RenkAlfa
    }

    private sealed class MateryalPaketi
    {
        public Material[] Orijinal;
        public Material[] Ikizler;
        public Color[] TabanRenkler;
        public SaydamlikYontemi[] Yontemler;
        public int[] RenkOzellikId;
    }

    private sealed class AktifKayit
    {
        public Renderer Renderer;
        public MateryalPaketi Paket;
        public float MevcutAlfa;
        public bool Engelliyor;
    }

    private struct CollidersizDekor
    {
        public Renderer Renderer;
        public Bounds Sinir;
    }

    [Header("Referanslar")]
    [SerializeField, Tooltip("İzometrik kamera bileşeni (boşsa aynı nesneden alınır).")]
    private IsometricCamera isoCamera;
    [SerializeField, Tooltip("Takip edilen oyuncu dönüşümü (boşsa IsometricCamera.Target kullanılır).")]
    private Transform target;

    [Header("Tarama Ayarları")]
    [SerializeField, Min(0f), Tooltip("Kameradan oyuncuya ışın/küre tarama aralığı (saniye; 0.05 = saniyede 20 kez).")]
    private float taramaAraligi = 0.05f;
    [SerializeField, Min(0.05f), Tooltip("SphereCast yarıçapı (birim).")]
    private float kureYaricapi = 0.65f;
    [SerializeField, Tooltip("Oyuncu kökünden hedef gövde yüksekliği ofseti (birim).")]
    private float hedefYukseklikOfseti = 1.0f;
    [SerializeField, Min(0.2f), Tooltip("Yalnızca bu yükseklikten uzun dekorlar saydamlaştırılır (birim).")]
    private float minDekorYuksekligi = 1.2f;
    [SerializeField, Tooltip("Fizik taramasında dikkate alınacak katmanlar.")]
    private LayerMask engelKatmanlari = ~0;

    [Header("Saydamlık Geçişi")]
    [SerializeField, Range(0.1f, 0.8f), Tooltip("Ön kapatan dekorun hedef saydamlık değeri (~0.3).")]
    private float hedefAlfa = 0.3f;
    [SerializeField, Min(0.02f), Tooltip("Saydamlaşma ve geri dönme yumuşak geçiş süresi (saniye).")]
    private float gecisSuresi = 0.15f;

    // Önceden ayrılmış tamponlar ve havuzlar (Update/LateUpdate içinde sıfır GC).
    private readonly RaycastHit[] carpismaTamponu = new RaycastHit[CarpismaTamponBoyutu];
    private readonly Dictionary<int, Renderer[]> colliderRendererHaritasi = new Dictionary<int, Renderer[]>(128);
    private readonly List<CollidersizDekor> collidersizDekorlar = new List<CollidersizDekor>(128);
    private readonly Dictionary<Renderer, MateryalPaketi> materyalOnbellegi = new Dictionary<Renderer, MateryalPaketi>(64);
    private readonly Dictionary<Renderer, AktifKayit> aktifHarita = new Dictionary<Renderer, AktifKayit>(32);
    private readonly List<AktifKayit> aktifListe = new List<AktifKayit>(32);
    private readonly Stack<AktifKayit> kayitHavuzu = new Stack<AktifKayit>(32);
    private readonly HashSet<Renderer> buKareEngeller = new HashSet<Renderer>();
    private readonly List<Renderer> geciciRendererListesi = new List<Renderer>(16);

    private Camera cam;
    private float taramaSayaci;
    private bool onbellekHazir;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (isoCamera == null) isoCamera = GetComponent<IsometricCamera>();
    }

    private void Start()
    {
        if (target == null && isoCamera != null) target = isoCamera.Target;
        if (target == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) target = pc.transform;
        }

        AlaniYenile(null);
    }

    private void LateUpdate()
    {
        if (cam == null) return;
        if (target == null)
        {
            if (isoCamera != null) target = isoCamera.Target;
            if (target == null) return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        if (!onbellekHazir)
        {
            AlaniYenile(null);
        }

        taramaSayaci -= dt;
        if (taramaSayaci <= 0f)
        {
            taramaSayaci = taramaAraligi;
            EngelleriTara();
        }

        SaydamliklariGuncelle(dt);
    }

    private void OnDisable()
    {
        TumunuAnindaGeriGetir();
    }

    private void OnDestroy()
    {
        TumunuAnindaGeriGetir();

        // Oluşturulan materyal ikizlerini bellek sızıntısı olmaması için temizle.
        foreach (KeyValuePair<Renderer, MateryalPaketi> kv in materyalOnbellegi)
        {
            MateryalPaketi paket = kv.Value;
            if (paket == null || paket.Ikizler == null) continue;
            for (int i = 0; i < paket.Ikizler.Length; i++)
            {
                if (paket.Ikizler[i] != null) Destroy(paket.Ikizler[i]);
            }
        }
        materyalOnbellegi.Clear();
    }

    /// <summary>
    /// Oda geçişi veya Sığınak'a dönüşte çağrılır: aktif alandaki yüksek dekorları ve
    /// çarpıştırıcı-görsel eşleşmelerini bir kez önbelleğe alır (Update'te GetComponent yapılmaz).
    /// </summary>
    public void AlaniYenile(DungeonRoom aktifOda)
    {
        TumunuAnindaGeriGetir();

        colliderRendererHaritasi.Clear();
        collidersizDekorlar.Clear();

        HashSet<Renderer> colliderliRendererlar = new HashSet<Renderer>();

        // 1) Sahnede etkin çarpıştırıcılar ile altlarındaki uygun yüksek dekor görsellerini eşle.
        Collider[] tumColliderlar = FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < tumColliderlar.Length; i++)
        {
            Collider col = tumColliderlar[i];
            if (col == null || !col.enabled) continue;

            geciciRendererListesi.Clear();
            col.GetComponentsInChildren(false, geciciRendererListesi);
            if (geciciRendererListesi.Count == 0) continue;

            int uygunAdet = 0;
            for (int r = 0; r < geciciRendererListesi.Count; r++)
            {
                if (SaydamlastirmayaUygunMu(geciciRendererListesi[r]))
                {
                    uygunAdet++;
                }
            }

            if (uygunAdet == 0) continue;

            Renderer[] dizi = new Renderer[uygunAdet];
            int idx = 0;
            for (int r = 0; r < geciciRendererListesi.Count; r++)
            {
                Renderer rend = geciciRendererListesi[r];
                if (SaydamlastirmayaUygunMu(rend))
                {
                    dizi[idx++] = rend;
                    colliderliRendererlar.Add(rend);
                }
            }

            colliderRendererHaritasi[col.GetInstanceID()] = dizi;
        }

        // 2) Çarpıştırıcısız yüksek dekorları (ör. sahne yeniden kurulmadan önceki KenarSeridi/DisCevreHalkasi)
        //    önbelleğe al; böylece ışın-kutu kesişimiyle sıfır GC olarak yakalanırlar.
        MeshRenderer[] tumRendererlar = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < tumRendererlar.Length; i++)
        {
            MeshRenderer mr = tumRendererlar[i];
            if (mr == null || !mr.enabled) continue;
            if (colliderliRendererlar.Contains(mr)) continue;
            if (!SaydamlastirmayaUygunMu(mr)) continue;

            collidersizDekorlar.Add(new CollidersizDekor
            {
                Renderer = mr,
                Sinir = mr.bounds
            });
        }

        geciciRendererListesi.Clear();
        onbellekHazir = true;
        taramaSayaci = 0f;
    }

    /// <summary>Kamera anında hedefe yapıştığında (SnapToTarget) beklemeden taramayı tetikler.</summary>
    public void HemenTara()
    {
        taramaSayaci = 0f;
        if (onbellekHazir && cam != null && target != null)
        {
            EngelleriTara();
        }
    }

    private void EngelleriTara()
    {
        buKareEngeller.Clear();

        Vector3 oyuncuHedef = target.position + Vector3.up * hedefYukseklikOfseti;
        Vector3 yon;
        Vector3 baslangic;
        float mesafe;

        if (cam.orthographic)
        {
            // Ortografik kamerada görüş ışınları kameranın ileri eksenine paraleldir.
            yon = cam.transform.forward;
            mesafe = Vector3.Dot(oyuncuHedef - cam.transform.position, yon);
            if (mesafe <= 0.25f) return;
            baslangic = oyuncuHedef - yon * mesafe;
        }
        else
        {
            Vector3 fark = oyuncuHedef - cam.transform.position;
            mesafe = fark.magnitude;
            if (mesafe <= 0.25f) return;
            yon = fark / mesafe;
            baslangic = cam.transform.position;
        }

        // Oyuncunun tam arkasındaki nesneleri kesmemek için mesafeyi hafif kısalt.
        float taramaMesafesi = Mathf.Max(0.1f, mesafe - 0.55f);

        // 1) Önceden ayrılmış diziyle SphereCastNonAlloc (sıfır GC).
        int hitSayisi = Physics.SphereCastNonAlloc(
            baslangic,
            kureYaricapi,
            yon,
            carpismaTamponu,
            taramaMesafesi,
            engelKatmanlari,
            QueryTriggerInteraction.Collide);

        for (int i = 0; i < hitSayisi; i++)
        {
            Collider col = carpismaTamponu[i].collider;
            if (col == null) continue;

            if (!colliderRendererHaritasi.TryGetValue(col.GetInstanceID(), out Renderer[] rendererlar))
            {
                continue;
            }

            for (int r = 0; r < rendererlar.Length; r++)
            {
                Renderer rend = rendererlar[r];
                if (rend != null && rend.enabled)
                {
                    buKareEngeller.Add(rend);
                }
            }
        }

        // 2) Çarpıştırıcısız yüksek dekorlar için önceden önbelleklenmiş sınır kutularıyla ışın kesişimi.
        if (collidersizDekorlar.Count > 0)
        {
            Ray isin = new Ray(baslangic, yon);
            float genisleme = kureYaricapi * 2f;

            for (int i = 0; i < collidersizDekorlar.Count; i++)
            {
                CollidersizDekor kayit = collidersizDekorlar[i];
                Renderer rend = kayit.Renderer;
                if (rend == null || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;

                Bounds genisSinir = kayit.Sinir;
                genisSinir.Expand(genisleme);

                if (genisSinir.IntersectRay(isin, out float t) && t >= 0f && t <= taramaMesafesi)
                {
                    buKareEngeller.Add(rend);
                }
            }
        }

        // Önce mevcut aktif kayıtları işaretle: bu karede artık engellemiyorsa geri dönecek.
        for (int i = 0; i < aktifListe.Count; i++)
        {
            AktifKayit k = aktifListe[i];
            k.Engelliyor = k.Renderer != null && buKareEngeller.Contains(k.Renderer);
        }

        // Yeni engelleri havuzdan aktif listeye al.
        foreach (Renderer rend in buKareEngeller)
        {
            if (aktifHarita.ContainsKey(rend)) continue;

            MateryalPaketi paket = MateryalPaketiniGetirVeyaOlustur(rend);
            if (paket == null) continue;

            AktifKayit yeni = kayitHavuzu.Count > 0 ? kayitHavuzu.Pop() : new AktifKayit();
            yeni.Renderer = rend;
            yeni.Paket = paket;
            yeni.MevcutAlfa = 1f;
            yeni.Engelliyor = true;

            IkizMateryalleriTak(rend, paket);
            aktifHarita.Add(rend, yeni);
            aktifListe.Add(yeni);
        }
    }

    private void SaydamliklariGuncelle(float dt)
    {
        if (aktifListe.Count == 0) return;

        float adim = gecisSuresi > 0.001f ? ((1f - hedefAlfa) / gecisSuresi) * dt : 10f;

        for (int i = aktifListe.Count - 1; i >= 0; i--)
        {
            AktifKayit kayit = aktifListe[i];
            if (kayit.Renderer == null)
            {
                AktifKaydiKaldir(i, false);
                continue;
            }

            float istenen = kayit.Engelliyor ? hedefAlfa : 1f;
            kayit.MevcutAlfa = Mathf.MoveTowards(kayit.MevcutAlfa, istenen, adim);

            PaketAlfasiniUygula(kayit.Paket, kayit.MevcutAlfa);

            if (!kayit.Engelliyor && kayit.MevcutAlfa >= 0.999f)
            {
                AktifKaydiKaldir(i, true);
            }
        }
    }

    private void AktifKaydiKaldir(int listeIndeks, bool orijinaleDondur)
    {
        AktifKayit kayit = aktifListe[listeIndeks];

        if (orijinaleDondur && kayit.Renderer != null && kayit.Paket != null)
        {
            OrijinalMateryalleriTak(kayit.Renderer, kayit.Paket);
        }

        if (kayit.Renderer != null)
        {
            aktifHarita.Remove(kayit.Renderer);
        }

        int son = aktifListe.Count - 1;
        aktifListe[listeIndeks] = aktifListe[son];
        aktifListe.RemoveAt(son);

        kayit.Renderer = null;
        kayit.Paket = null;
        kayit.Engelliyor = false;
        kayitHavuzu.Push(kayit);
    }

    private void TumunuAnindaGeriGetir()
    {
        for (int i = aktifListe.Count - 1; i >= 0; i--)
        {
            AktifKaydiKaldir(i, true);
        }
        aktifHarita.Clear();
        buKareEngeller.Clear();
    }

    private MateryalPaketi MateryalPaketiniGetirVeyaOlustur(Renderer rend)
    {
        if (rend == null) return null;
        if (materyalOnbellegi.TryGetValue(rend, out MateryalPaketi mevcut)) return mevcut;

        Material[] orijinaller = rend.sharedMaterials;
        if (orijinaller == null || orijinaller.Length == 0) return null;

        int adet = orijinaller.Length;
        Material[] ikizler = new Material[adet];
        Color[] tabanRenkler = new Color[adet];
        SaydamlikYontemi[] yontemler = new SaydamlikYontemi[adet];
        int[] renkIdler = new int[adet];
        bool enAzBirDestekli = false;

        for (int i = 0; i < adet; i++)
        {
            Material kaynak = orijinaller[i];
            if (kaynak == null) continue;

            Material ikiz = new Material(kaynak);
            ikiz.name = kaynak.name + "_OnuKapatanIkiz";

            SaydamlikYontemi yontem = IkiziHazirla(ikiz, out int renkId, out Color tabanRenk);
            ikizler[i] = ikiz;
            tabanRenkler[i] = tabanRenk;
            yontemler[i] = yontem;
            renkIdler[i] = renkId;
            enAzBirDestekli = true;
        }

        if (!enAzBirDestekli) return null;

        MateryalPaketi paket = new MateryalPaketi
        {
            Orijinal = orijinaller,
            Ikizler = ikizler,
            TabanRenkler = tabanRenkler,
            Yontemler = yontemler,
            RenkOzellikId = renkIdler
        };

        materyalOnbellegi.Add(rend, paket);
        return paket;
    }

    private static SaydamlikYontemi IkiziHazirla(Material ikiz, out int renkId, out Color tabanRenk)
    {
        renkId = ikiz.HasProperty(BaseColorId) ? BaseColorId
            : (ikiz.HasProperty(LegacyColorId) ? LegacyColorId : -1);
        tabanRenk = renkId != -1 ? ikiz.GetColor(renkId) : Color.white;

        // 1) URP Lit / URP Unlit (_Surface özelliğini destekleyen materyaller)
        if (ikiz.HasProperty(SurfaceId))
        {
            ikiz.SetFloat(SurfaceId, 1f);
            if (ikiz.HasProperty(BlendId)) ikiz.SetFloat(BlendId, 0f);
            if (ikiz.HasProperty(ZWriteId)) ikiz.SetFloat(ZWriteId, 0f);
            if (ikiz.HasProperty(SrcBlendId)) ikiz.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (ikiz.HasProperty(DstBlendId)) ikiz.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);

            ikiz.SetOverrideTag("RenderType", "Transparent");
            ikiz.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ikiz.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            ikiz.renderQueue = (int)RenderQueue.Transparent;
            return SaydamlikYontemi.UrpSaydam;
        }

        // 2) Projedeki BrokenDice/Toon shader: opak kuyrukta 4x4 Bayer ekran uzayı dither kesme
        if (ikiz.shader != null && string.Equals(ikiz.shader.name, ToonShaderAdi, StringComparison.Ordinal))
        {
            ikiz.EnableKeyword(DitherAnahtar);
            return SaydamlikYontemi.ToonDither;
        }

        // 3) Alpha clip (_Cutoff) destekleyen diğer shader'lar
        if (ikiz.HasProperty(CutoffId))
        {
            ikiz.EnableKeyword("_ALPHATEST_ON");
            return SaydamlikYontemi.AlphaClip;
        }

        return SaydamlikYontemi.RenkAlfa;
    }

    private static void PaketAlfasiniUygula(MateryalPaketi paket, float alfa)
    {
        if (paket == null || paket.Ikizler == null) return;

        for (int i = 0; i < paket.Ikizler.Length; i++)
        {
            Material mat = paket.Ikizler[i];
            if (mat == null) continue;

            SaydamlikYontemi yontem = paket.Yontemler[i];
            if (yontem == SaydamlikYontemi.AlphaClip)
            {
                mat.SetFloat(CutoffId, Mathf.Clamp01(1f - alfa));
            }
            else if (paket.RenkOzellikId[i] != -1)
            {
                Color c = paket.TabanRenkler[i];
                c.a = alfa;
                mat.SetColor(paket.RenkOzellikId[i], c);
            }
        }
    }

    private static void IkizMateryalleriTak(Renderer rend, MateryalPaketi paket)
    {
        if (paket.Ikizler.Length == 1)
        {
            rend.sharedMaterial = paket.Ikizler[0];
        }
        else
        {
            rend.sharedMaterials = paket.Ikizler;
        }
    }

    private static void OrijinalMateryalleriTak(Renderer rend, MateryalPaketi paket)
    {
        if (paket.Orijinal.Length == 1)
        {
            rend.sharedMaterial = paket.Orijinal[0];
        }
        else
        {
            rend.sharedMaterials = paket.Orijinal;
        }
    }

    /// <summary>
    /// Yalnızca başlangıç/oda geçişinde (AlaniYenile) çağrılır; yüksek dekor dışındaki tüm
    /// karakter, zemin, zar, NPC, düşman, tuzak ve efekt görsellerini eler.
    /// </summary>
    private bool SaydamlastirmayaUygunMu(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SpriteRenderer)
        {
            return false;
        }

        // Yükseklik eşiği: zemin altı uçurum duvarları veya alçak dekorlar (~1.2 altı) elenir.
        Bounds b = r.bounds;
        if (b.size.y < minDekorYuksekligi || b.max.y < minDekorYuksekligi)
        {
            return false;
        }

        // Zaten saydam/efekt shader'lı görselleri atla (ışık hüzmesi, ruh, su vb.)
        Material mat = r.sharedMaterial;
        if (mat == null || mat.shader == null) return false;
        string shaderAdi = mat.shader.name;
        if (shaderAdi.IndexOf("IsikHuzmesi", StringComparison.OrdinalIgnoreCase) >= 0
            || shaderAdi.IndexOf("ToonRuh", StringComparison.OrdinalIgnoreCase) >= 0
            || shaderAdi.IndexOf("ToonSu", StringComparison.OrdinalIgnoreCase) >= 0
            || shaderAdi.IndexOf("Particles", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        // Oyuncu, düşman, NPC, zar, tuzak, sandık ve arayüz bileşenlerini hariç tut.
        Transform t = r.transform;
        if (t.GetComponentInParent<PlayerController>() != null
            || t.GetComponentInParent<PlayerHealth>() != null
            || t.GetComponentInParent<EnemyHealth>() != null
            || t.GetComponentInParent<BossEnemy>() != null
            || t.GetComponentInParent<SiginakNpc>() != null
            || t.GetComponentInParent<NpcAnimasyon>() != null
            || t.GetComponentInParent<MaskeliYabanciGorunumu>() != null
            || t.GetComponentInParent<Dice>() != null
            || t.GetComponentInParent<EnemyProjectile>() != null
            || t.GetComponentInParent<TrapTile>() != null
            || t.GetComponentInParent<TreasureChest>() != null
            || t.GetComponentInParent<AyakAltiGostergesi>() != null
            || t.GetComponentInParent<EnemyHealthBar>() != null
            || t.GetComponentInParent<TelegraphIndicator>() != null
            || t.GetComponentInParent<OneShotParticle>() != null
            || t.GetComponentInParent<KirintiParcaEfekti>() != null
            || t.GetComponentInParent<SuYuzeyi>() != null
            || t.GetComponent<TMP_Text>() != null)
        {
            return false;
        }

        // Hiyerarşi adlarında zemin/yaprak/efekt parçalarını hariç tut.
        Transform imlec = t;
        int derinlik = 0;
        while (imlec != null && derinlik < 5)
        {
            string ad = imlec.name;
            for (int i = 0; i < AtlanacakAdParcalari.Length; i++)
            {
                if (ad.IndexOf(AtlanacakAdParcalari[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }

            imlec = imlec.parent;
            derinlik++;
        }

        return true;
    }
}
