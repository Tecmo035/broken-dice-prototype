using UnityEngine;

/// <summary>
/// Tüm Sığınak NPC'leri için ortak animasyon ve prosedürel canlılık bileşeni.
/// - Idle durumundayken rastgele aralıklarla Idle_Var1 / Idle_Var2 varyasyonlarını tetikler.
/// - <see cref="SiginakNpc"/> etkileşiminde Talk animasyonunu oynatır.
/// - Oyuncu belirli yarıçapa girince "Kafa" alt nesnesini LateUpdate'te yumuşakça (Slerp)
///   oyuncuya çevirir; Blender FBX'lerinin -90° X yerel dönüşünü bozmamak için animasyonun
///   o karedeki dünya dönüşü üzerine fark dönüşü uygular.
/// - İsteğe bağlı prosedürel nefes ölçeği katmanı sunar.
/// - İsteğe bağlı saydamlık katmanı: ToonRuh malzemeli parçalarda "_Alpha" nefes gibi nabız atar;
///   belirli bir durumda (ör. Idle_Var1) alfa 0'a inip yeniden 1'e çıkar (kaybolup belirme).
/// - Zamanlı efektler: bir durumun belirli normalize anında parçacık patlatır (ör. çekiç kıvılcımı).
/// </summary>
public class NpcAnimasyon : MonoBehaviour
{
    /// <summary>Bir animasyon durumunun belirli normalize anında tetiklenen parçacık patlaması.</summary>
    [System.Serializable]
    public struct ZamanliEfekt
    {
        [Tooltip("Animator durum adı (ör. Idle, Talk).")]
        public string durumAdi;

        [Tooltip("Klip içindeki normalize an (0-1).")]
        [Range(0f, 1f)] public float normalizeZaman;

        [Tooltip("Bu anda yayılacak parçacık sayısı.")]
        public int parcacikSayisi;
    }

    [Header("Animatör Bağlantısı")]
    [SerializeField, Tooltip("NPC Animator bileşeni. Boşsa aynı nesnede veya çocuklarda bir kez aranır.")]
    private Animator animator;

    [SerializeField, Tooltip("Bağlı SiginakNpc bileşeni. Boşsa ebeveynlerde bir kez aranır.")]
    private SiginakNpc siginakNpc;

    [SerializeField, Tooltip("Temel bekleme durumunun Animator'daki adı.")]
    private string idleDurumAdi = "Idle";

    [SerializeField, Tooltip("Rastgele idle varyasyonu tetikleyici parametre adı.")]
    private string rastgeleIdleTetik = "RastgeleIdle";

    [SerializeField, Tooltip("Hangi idle varyasyonunun oynayacağını belirleyen int parametre adı.")]
    private string idleNoParametre = "IdleNo";

    [SerializeField, Tooltip("Konuşma/etkileşim animasyonu tetikleyici parametre adı.")]
    private string konusTetik = "Konus";

    [Header("Rastgele Idle Varyasyonları")]
    [SerializeField, Tooltip("Toplam idle varyasyonu sayısı (ör. 2 -> Idle_Var1 ve Idle_Var2).")]
    private int idleVaryasyonSayisi = 2;

    [SerializeField, Tooltip("İki rastgele idle varyasyonu arasındaki en kısa bekleme (saniye).")]
    private float minRastgeleBekleme = 6f;

    [SerializeField, Tooltip("İki rastgele idle varyasyonu arasındaki en uzun bekleme (saniye).")]
    private float maxRastgeleBekleme = 14f;

    [Header("Prosedürel Kafa Bakışı")]
    [SerializeField, Tooltip("Oyuncuya dönecek kafa alt nesnesi. Boşsa kafaAdi ile bir kez bulunur.")]
    private Transform kafa;

    [SerializeField, Tooltip("kafa alanı boşsa hiyerarşide aranacak düğüm adı.")]
    private string kafaAdi = "Kafa";

    [SerializeField, Tooltip("Oyuncunun bakış takibini başlatacağı yatay yarıçap (birim).")]
    private float bakisYaricapi = 5f;

    [SerializeField, Tooltip("Kafanın sola/sağa dönebileceği en fazla yatay açı (derece).")]
    private float maksBakisAcisi = 70f;

    [SerializeField, Tooltip("Kafanın yukarı/aşağı eğilebileceği en fazla dikey açı (derece).")]
    private float maksDikeyBakisAcisi = 18f;

    [SerializeField, Tooltip("Kafa bakış dönüşünün yumuşaklık hızı.")]
    private float bakisHizi = 6f;

    [SerializeField, Tooltip("Oyuncu konumuna eklenecek hedef bakış yüksekliği (birim).")]
    private float oyuncuHedefYuksekligi = 1.25f;

    [Header("İsteğe Bağlı Prosedürel Nefes")]
    [SerializeField, Tooltip("Açıksa animasyonun üstüne hafif bir nefes ölçeği katmanı ekler.")]
    private bool prosedurelNefesAcik = false;

    [SerializeField, Tooltip("Nefes ölçeği uygulanacak hedef. Boşsa bu nesnenin kökü kullanılır.")]
    private Transform nefesHedefi;

    [SerializeField, Tooltip("Nefes ölçeği genliği.")]
    private float nefesGenligi = 0.02f;

    [SerializeField, Tooltip("Nefes alma hızı (rad/sn).")]
    private float nefesHizi = 2.1f;

    [Header("İsteğe Bağlı Saydamlık (ToonRuh _Alpha)")]
    [SerializeField, Tooltip("Açıksa ToonRuh malzemeli parçaların saydamlığı nefes gibi yavaşça artıp azalır.")]
    private bool saydamlikNabziAcik = false;

    [SerializeField, Tooltip("Saydamlık nabzının bağıl genliği (temel alfaya oranla).")]
    private float saydamlikGenligi = 0.25f;

    [SerializeField, Tooltip("Saydamlık nabzı hızı (rad/sn).")]
    private float saydamlikHizi = 1.1f;

    [SerializeField, Tooltip("Açıksa kaybolmaDurumAdi oynarken alfa 0'a inip yeniden belirir.")]
    private bool kaybolmaAcik = false;

    [SerializeField, Tooltip("Kaybolup belirme davranışının bağlı olduğu durum adı.")]
    private string kaybolmaDurumAdi = "Idle_Var1";

    [SerializeField, Tooltip("Normalize zaman: solmaya başlama, tam kaybolma, yeniden görünmeye başlama, tam belirme.")]
    private Vector4 kaybolmaZamanlari = new Vector4(0.10f, 0.27f, 0.32f, 0.48f);

    [Header("Zamanlı Efektler")]
    [SerializeField, Tooltip("Zamanlı efektlerde patlatılacak parçacık sistemi (ör. örs kıvılcımı).")]
    private ParticleSystem efektSistemi;

    [SerializeField, Tooltip("Durum + normalize an -> parçacık patlaması listesi.")]
    private ZamanliEfekt[] zamanliEfektler = new ZamanliEfekt[0];

    private int idleDurumHash;
    private int rastgeleIdleHash;
    private int idleNoHash;
    private int konusHash;

    private Transform oyuncuTransform;
    private Transform yonReferans;
    private Quaternion mevcutBakisFarki = Quaternion.identity;

    private float sonrakiVaryasyonSuresi;
    private int sonSecilenVaryasyon;
    private float nefesFazi;

    // Saydamlık katmanı önbelleği
    private static readonly int AlfaId = Shader.PropertyToID("_Alpha");
    private Renderer[] ruhRendererlari;
    private float[] ruhTemelAlfalari;
    private MaterialPropertyBlock alfaBlogu;
    private float saydamlikFazi;
    private int kaybolmaHash;

    // Zamanlı efekt önbelleği
    private int[] efektDurumHashleri;
    private int sonEfektDurumHash;
    private float sonEfektNormalize;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (siginakNpc == null) siginakNpc = GetComponentInParent<SiginakNpc>();

        if (kafa == null && !string.IsNullOrEmpty(kafaAdi))
        {
            kafa = AltNesneBul(transform, kafaAdi);
        }

        if (nefesHedefi == null) nefesHedefi = transform;

        // NPC kök yönünü (Unity +Z ileri) referans al; tüm modeller ortak.py gereği +Z'ye bakar.
        // SiginakNpc yoksa (ör. etkileşimsiz Maskeli Yabancı) FBX örneğinin ebeveyni ("Model") kullanılır;
        // FBX kökü -90° X eksen dönüşü taşıdığı için kendi forward'ı yukarıyı gösterir.
        if (siginakNpc != null) yonReferans = siginakNpc.transform;
        else yonReferans = transform.parent != null ? transform.parent : transform;

        idleDurumHash = Animator.StringToHash(idleDurumAdi);
        rastgeleIdleHash = Animator.StringToHash(rastgeleIdleTetik);
        idleNoHash = Animator.StringToHash(idleNoParametre);
        konusHash = Animator.StringToHash(konusTetik);

        nefesFazi = (transform.position.x * 0.73f + transform.position.z * 1.19f) * 1.5f;
        saydamlikFazi = nefesFazi * 0.7f;
        kaybolmaHash = Animator.StringToHash(kaybolmaDurumAdi);
        SaydamlikOnbellegiKur();
        EfektOnbellegiKur();
        VaryasyonSayaciniSifirla();
    }

    private void OnEnable()
    {
        if (siginakNpc != null)
        {
            siginakNpc.OnInteracted += KonusTetikle;
        }
    }

    private void Start()
    {
        // Oyuncu referansı yaşam döngüsünde yalnızca bir kez önbelleklenir.
        if (oyuncuTransform == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) oyuncuTransform = pc.transform;
        }
    }

    private void OnDisable()
    {
        if (siginakNpc != null)
        {
            siginakNpc.OnInteracted -= KonusTetikle;
        }
    }

    private void Update()
    {
        if (GamePause.Paused) return;
        RastgeleIdleGuncelle(Time.deltaTime);
        ZamanliEfektleriGuncelle();
    }

    private void LateUpdate()
    {
        float dt = GamePause.Paused ? 0f : Time.deltaTime;
        KafaBakisiniGuncelle(dt);
        ProsedurelNefesiGuncelle(dt);
        SaydamligiGuncelle(dt);
    }

    /// <summary>
    /// Etkileşimde veya dışarıdan çağrıldığında konuşma (Talk) animasyonunu tetikler.
    /// </summary>
    public void KonusTetikle()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        animator.ResetTrigger(rastgeleIdleHash);
        animator.SetTrigger(konusHash);
        VaryasyonSayaciniSifirla();
    }

    private void RastgeleIdleGuncelle(float dt)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (idleVaryasyonSayisi <= 0) return;

        // Yalnızca temel Idle durumundayken ve geçiş yokken geri say.
        if (animator.IsInTransition(0)) return;
        AnimatorStateInfo durum = animator.GetCurrentAnimatorStateInfo(0);
        if (durum.shortNameHash != idleDurumHash) return;

        sonrakiVaryasyonSuresi -= dt;
        if (sonrakiVaryasyonSuresi > 0f) return;

        int secim = VaryasyonSec();
        animator.SetInteger(idleNoHash, secim);
        animator.SetTrigger(rastgeleIdleHash);
        VaryasyonSayaciniSifirla();
    }

    private int VaryasyonSec()
    {
        if (idleVaryasyonSayisi <= 1) return 1;

        int secim = Random.Range(1, idleVaryasyonSayisi + 1);
        // İki kez üst üste aynı varyasyonun gelme olasılığını azaltarak daha doğal his ver.
        if (secim == sonSecilenVaryasyon && Random.value < 0.7f)
        {
            secim = (secim % idleVaryasyonSayisi) + 1;
        }
        sonSecilenVaryasyon = secim;
        return secim;
    }

    private void VaryasyonSayaciniSifirla()
    {
        float alt = Mathf.Max(0.5f, Mathf.Min(minRastgeleBekleme, maxRastgeleBekleme));
        float ust = Mathf.Max(alt, maxRastgeleBekleme);
        sonrakiVaryasyonSuresi = Random.Range(alt, ust);
    }

    private void KafaBakisiniGuncelle(float dt)
    {
        if (kafa == null) return;

        Quaternion hedefFark = Quaternion.identity;

        if (oyuncuTransform != null && bakisYaricapi > 0f && yonReferans != null)
        {
            Vector3 kafaKonum = kafa.position;
            Vector3 hedefKonum = oyuncuTransform.position + Vector3.up * oyuncuHedefYuksekligi;
            Vector3 yatayFark = hedefKonum - kafaKonum;
            yatayFark.y = 0f;

            float sqrMesafe = yatayFark.sqrMagnitude;
            if (sqrMesafe > 0.001f && sqrMesafe <= bakisYaricapi * bakisYaricapi)
            {
                Vector3 ileri = yonReferans.forward;
                ileri.y = 0f;
                if (ileri.sqrMagnitude > 0.0001f)
                {
                    ileri.Normalize();
                    Vector3 hedefYon = yatayFark.normalized;
                    float yatayAci = Vector3.SignedAngle(ileri, hedefYon, Vector3.up);
                    yatayAci = Mathf.Clamp(yatayAci, -maksBakisAcisi, maksBakisAcisi);

                    Quaternion yatayDonus = Quaternion.AngleAxis(yatayAci, Vector3.up);

                    if (maksDikeyBakisAcisi > 0.1f)
                    {
                        float yatayMesafe = Mathf.Sqrt(sqrMesafe);
                        float dikeyFark = hedefKonum.y - kafaKonum.y;
                        float hamDikey = Mathf.Atan2(dikeyFark, Mathf.Max(0.25f, yatayMesafe)) * Mathf.Rad2Deg;
                        // Unity sol-el uzayında sağ eksen etrafında negatif açı kafayı yukarı kaldırır.
                        float dikeyAci = -Mathf.Clamp(hamDikey, -maksDikeyBakisAcisi, maksDikeyBakisAcisi);
                        Vector3 sagEksen = Vector3.Cross(Vector3.up, ileri).normalized;
                        hedefFark = yatayDonus * Quaternion.AngleAxis(dikeyAci, sagEksen);
                    }
                    else
                    {
                        hedefFark = yatayDonus;
                    }
                }
            }
        }

        if (dt > 0f)
        {
            float t = 1f - Mathf.Exp(-Mathf.Max(0.01f, bakisHizi) * dt);
            mevcutBakisFarki = Quaternion.Slerp(mevcutBakisFarki, hedefFark, t);
        }

        // Eksen kuralı: animasyonun o karede ürettiği dünya dönüşüne fark olarak uygulanır;
        // Blender FBX düğümlerindeki -90° X yerel dönüş bozulmaz.
        kafa.rotation = mevcutBakisFarki * kafa.rotation;
    }

    private void ProsedurelNefesiGuncelle(float dt)
    {
        if (!prosedurelNefesAcik || nefesHedefi == null || nefesGenligi <= 0f) return;

        nefesFazi += dt * nefesHizi;
        float dalga = Mathf.Sin(nefesFazi) * nefesGenligi;

        float yatay = 1f - dalga * 0.35f;
        float dikey = 1f + dalga;

        // Blender'dan gelen alt düğümlerde yerel Z yukarı (+Y) olabilir; ekseni kontrol et.
        Vector3 mevcut = nefesHedefi.localScale;
        if (Mathf.Abs(Vector3.Dot(nefesHedefi.forward, Vector3.up)) > 0.7f)
        {
            nefesHedefi.localScale = new Vector3(mevcut.x * yatay, mevcut.y * yatay, mevcut.z * dikey);
        }
        else
        {
            nefesHedefi.localScale = new Vector3(mevcut.x * yatay, mevcut.y * dikey, mevcut.z * yatay);
        }
    }

    // =====================================================================
    // Saydamlık katmanı
    // =====================================================================

    private void SaydamlikOnbellegiKur()
    {
        if (!saydamlikNabziAcik && !kaybolmaAcik) return;

        Renderer[] tumu = GetComponentsInChildren<Renderer>(true);
        int say = 0;
        for (int i = 0; i < tumu.Length; i++)
        {
            Material m = tumu[i].sharedMaterial;
            if (m != null && m.HasProperty(AlfaId)) say++;
        }

        ruhRendererlari = new Renderer[say];
        ruhTemelAlfalari = new float[say];
        int k = 0;
        for (int i = 0; i < tumu.Length; i++)
        {
            Material m = tumu[i].sharedMaterial;
            if (m == null || !m.HasProperty(AlfaId)) continue;
            ruhRendererlari[k] = tumu[i];
            ruhTemelAlfalari[k] = m.GetFloat(AlfaId);
            k++;
        }
        alfaBlogu = new MaterialPropertyBlock();
    }

    private void SaydamligiGuncelle(float dt)
    {
        if (ruhRendererlari == null || ruhRendererlari.Length == 0) return;

        float carpan = 1f;
        if (saydamlikNabziAcik)
        {
            saydamlikFazi += dt * saydamlikHizi;
            carpan *= 1f + Mathf.Sin(saydamlikFazi) * saydamlikGenligi;
        }
        if (kaybolmaAcik)
        {
            carpan *= KaybolmaCarpani();
        }

        for (int i = 0; i < ruhRendererlari.Length; i++)
        {
            Renderer r = ruhRendererlari[i];
            if (r == null) continue;
            r.GetPropertyBlock(alfaBlogu);
            alfaBlogu.SetFloat(AlfaId, Mathf.Clamp01(ruhTemelAlfalari[i] * carpan));
            r.SetPropertyBlock(alfaBlogu);
        }
    }

    /// <summary>Kaybolma durumunda normalize zamana göre 1 -> 0 -> 1 alfa çarpanı.</summary>
    private float KaybolmaCarpani()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return 1f;

        AnimatorStateInfo durum = animator.GetCurrentAnimatorStateInfo(0);
        if (durum.shortNameHash != kaybolmaHash) return 1f;

        float t = Mathf.Clamp01(durum.normalizedTime);
        Vector4 z = kaybolmaZamanlari;
        if (t <= z.x) return 1f;
        if (t < z.y) return 1f - Mathf.InverseLerp(z.x, z.y, t);
        if (t < z.z) return 0f;
        if (t < z.w) return Mathf.InverseLerp(z.z, z.w, t);
        return 1f;
    }

    // =====================================================================
    // Zamanlı efektler
    // =====================================================================

    private void EfektOnbellegiKur()
    {
        int n = zamanliEfektler != null ? zamanliEfektler.Length : 0;
        efektDurumHashleri = new int[n];
        for (int i = 0; i < n; i++)
        {
            efektDurumHashleri[i] = Animator.StringToHash(zamanliEfektler[i].durumAdi);
        }
    }

    private void ZamanliEfektleriGuncelle()
    {
        if (efektSistemi == null || efektDurumHashleri == null || efektDurumHashleri.Length == 0) return;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        AnimatorStateInfo durum = animator.GetCurrentAnimatorStateInfo(0);
        float simdiki = durum.normalizedTime;

        // Yeni duruma girildiyse önceki anı sıfırla (döngülerde normalizedTime 1'i aşarak büyür).
        if (durum.shortNameHash != sonEfektDurumHash || simdiki < sonEfektNormalize)
        {
            sonEfektDurumHash = durum.shortNameHash;
            sonEfektNormalize = 0f;
        }

        for (int i = 0; i < efektDurumHashleri.Length; i++)
        {
            if (efektDurumHashleri[i] != durum.shortNameHash) continue;
            float e = zamanliEfektler[i].normalizeZaman;
            // Önceki kareden bu kareye kadar (döngü sayısı dahil) efekt anı geçildiyse patlat.
            if (Mathf.FloorToInt(simdiki - e) > Mathf.FloorToInt(sonEfektNormalize - e))
            {
                efektSistemi.Emit(Mathf.Max(1, zamanliEfektler[i].parcacikSayisi));
            }
        }
        sonEfektNormalize = simdiki;
    }

    private static Transform AltNesneBul(Transform kok, string arananAd)
    {
        if (kok == null || string.IsNullOrEmpty(arananAd)) return null;

        for (int i = 0; i < kok.childCount; i++)
        {
            Transform cocuk = kok.GetChild(i);
            if (cocuk.name == arananAd) return cocuk;

            Transform bulunan = AltNesneBul(cocuk, arananAd);
            if (bulunan != null) return bulunan;
        }

        return null;
    }
}
