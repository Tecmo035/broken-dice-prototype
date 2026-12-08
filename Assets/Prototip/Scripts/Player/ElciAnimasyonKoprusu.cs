using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Elçi oyuncu modelinin Animator parametrelerini çalışma zamanı olaylarına bağlayan köprü bileşeni.
/// - PlayerController yatay hızından Speed, kaçınma olayından Dash tetiklenir.
/// - DiceManager atış ve geri çağırma olaylarından üst gövde Throw/Recall tetiklenir.
/// - PlayerHealth hasar, ölüm ve sıfırlama olaylarından Hit/Dead yönetilir; ölümde OlumZeminKorumasi açılır.
/// - PlayerInteractor etkileşiminden Interact, DungeonManager Sığınak dönüşünden Return tetiklenir.
/// - Idle durumundayken 6-12 sn rastgele aralıklarla Idle_Var1 / Idle_Var2 (IdleVar = 1 veya 2) oynatılır.
/// </summary>
public class ElciAnimasyonKoprusu : MonoBehaviour
{
    [Header("Referanslar")]
    [SerializeField, Tooltip("Elçi FBX örneğindeki Animator bileşeni; boşsa Awake'te çocuklarda bulunur.")]
    private Animator animator;
    [SerializeField, Tooltip("Elçi görselinin bulunduğu 'Model' kökü; boşsa Awake'te bulunur.")]
    private Transform modelKok;
    [SerializeField, Tooltip("Hareket hızı ve kaçınma olayı okunan oyuncu kontrolcüsü.")]
    private PlayerController playerController;
    [SerializeField, Tooltip("Hasar, ölüm ve sıfırlama olayları dinlenen oyuncu can bileşeni.")]
    private PlayerHealth playerHealth;
    [SerializeField, Tooltip("Etkileşim olayı dinlenen etkileşim bileşeni.")]
    private PlayerInteractor playerInteractor;
    [SerializeField, Tooltip("Zar atış ve geri çağırma olayları dinlenen zar yöneticisi.")]
    private DiceManager diceManager;
    [SerializeField, Tooltip("Sığınak'a dönüş olayı dinlenen zindan yöneticisi.")]
    private DungeonManager dungeonManager;

    [Header("Hareket ve Boşta Varyasyon")]
    [SerializeField, Min(1f), Tooltip("Animator Speed parametresinin yumuşatma hızı.")]
    private float hizYumusatma = 14f;
    [SerializeField, Min(0.5f), Tooltip("Rastgele Idle_Var1/Idle_Var2 arasındaki en kısa süre (saniye).")]
    private float minIdleVaryasyonSuresi = 6f;
    [SerializeField, Min(0.5f), Tooltip("Rastgele Idle_Var1/Idle_Var2 arasındaki en uzun süre (saniye).")]
    private float maxIdleVaryasyonSuresi = 12f;

    // Animator parametre hash önbellekleri (Update içinde string tahsisi yapılmaz)
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int DashHash = Animator.StringToHash("Dash");
    private static readonly int ThrowHash = Animator.StringToHash("Throw");
    private static readonly int RecallHash = Animator.StringToHash("Recall");
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int InteractHash = Animator.StringToHash("Interact");
    private static readonly int ReturnHash = Animator.StringToHash("Return");
    private static readonly int DeadHash = Animator.StringToHash("Dead");
    private static readonly int IdleVarHash = Animator.StringToHash("IdleVar");

    private static readonly int IdleDurumHash = Animator.StringToHash("Idle");
    private static readonly int UstBosDurumHash = Animator.StringToHash("Bos");

    private DiceManager aboneDiceManager;
    private DungeonManager aboneDungeonManager;
    private OlumZeminKorumasi olumZeminKorumasi;
    private Renderer[] modelRendererlari;
    private Vector3 baslangicModelYerelKonum;

    private float mevcutHiz;
    private float sonrakiIdleVarSuresi;
    private int sonIdleVarSecimi;
    private int aktifIdleVarDegeri;
    private bool oldu;
    private bool animasyonDuraklatildi;

    private void Awake()
    {
        if (modelKok == null) modelKok = transform.Find("Model");
        baslangicModelYerelKonum = modelKok != null ? modelKok.localPosition : Vector3.zero;

        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (playerController == null) playerController = GetComponent<PlayerController>();
        if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
        if (playerInteractor == null) playerInteractor = GetComponent<PlayerInteractor>();

        olumZeminKorumasi = GetComponent<OlumZeminKorumasi>();
        if (olumZeminKorumasi != null) olumZeminKorumasi.enabled = false;

        RendererlariOnbellekle();
        IdleVaryasyonSayaciniSifirla();
    }

    private void OnEnable()
    {
        YerelOlaylaraAboneOl();
        YoneticiOlaylarinaAboneOl();
    }

    private void Start()
    {
        // Yöneticiler bizden sonra uyanmış olabilir; eksik referansları yaşam döngüsünde bir kez çöz.
        if (diceManager == null) diceManager = DiceManager.Instance != null ? DiceManager.Instance : FindFirstObjectByType<DiceManager>();
        if (dungeonManager == null) dungeonManager = FindFirstObjectByType<DungeonManager>();
        if (isActiveAndEnabled) YoneticiOlaylarinaAboneOl();
    }

    private void OnDisable()
    {
        YerelOlaylardanAyril();
        YoneticiOlaylarindanAyril();
    }

    private void Update()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        // Oyun duraklatıldığında Animator'ı dondur, devam edince aç.
        if (GamePause.Paused)
        {
            if (!animasyonDuraklatildi)
            {
                animator.speed = 0f;
                animasyonDuraklatildi = true;
            }
            return;
        }

        if (animasyonDuraklatildi)
        {
            animator.speed = 1f;
            animasyonDuraklatildi = false;
        }

        if (oldu) return;

        float dt = Time.deltaTime;
        float hedefHiz = playerController != null ? playerController.HorizontalSpeed : 0f;
        float t = 1f - Mathf.Exp(-Mathf.Max(1f, hizYumusatma) * dt);
        mevcutHiz = Mathf.Lerp(mevcutHiz, hedefHiz, t);
        if (mevcutHiz < 0.01f && hedefHiz < 0.01f) mevcutHiz = 0f;

        animator.SetFloat(SpeedHash, mevcutHiz);
        RastgeleIdleGuncelle(dt);
    }

    /// <summary>Model veya kostüm parçaları değiştiğinde önbellekli renderer listesini yeniler.</summary>
    public void RendererlariYenile()
    {
        if (modelKok == null) modelKok = transform.Find("Model");
        RendererlariOnbellekle();
    }

    // =====================================================================
    // Olay Dinleyicileri
    // =====================================================================

    private void DashTetikle()
    {
        if (oldu || animator == null) return;

        IdleVarTemizle();
        animator.ResetTrigger(HitHash);
        animator.SetTrigger(DashHash);
        IdleVaryasyonSayaciniSifirla();
    }

    private void AtisTetikle()
    {
        if (oldu || animator == null) return;

        animator.ResetTrigger(RecallHash);
        animator.SetTrigger(ThrowHash);
    }

    private void GeriCagirmaTetikle()
    {
        if (oldu || animator == null) return;

        animator.SetTrigger(RecallHash);
    }

    private void HasarTetikle()
    {
        if (oldu || animator == null) return;
        if (playerHealth != null && !playerHealth.IsAlive) return;

        IdleVarTemizle();
        animator.SetTrigger(HitHash);
    }

    private void EtkilesimTetikle()
    {
        if (oldu || animator == null) return;

        IdleVarTemizle();
        animator.SetTrigger(InteractHash);
        IdleVaryasyonSayaciniSifirla();
    }

    private void SiginakDonusTetikle()
    {
        if (oldu || animator == null) return;

        IdleVarTemizle();
        animator.ResetTrigger(DashHash);
        animator.ResetTrigger(HitHash);
        animator.SetTrigger(ReturnHash);
        IdleVaryasyonSayaciniSifirla();
    }

    private void OlumTetikle()
    {
        if (oldu) return;
        oldu = true;
        mevcutHiz = 0f;

        // Ölüm animasyonu sırasında Elçi modelinin zemin altına inmesini engelle.
        if (modelKok != null && modelRendererlari != null && modelRendererlari.Length > 0)
        {
            if (olumZeminKorumasi == null) olumZeminKorumasi = gameObject.AddComponent<OlumZeminKorumasi>();
            olumZeminKorumasi.enabled = true;
            olumZeminKorumasi.Kur(modelKok, modelRendererlari);
        }

        if (animator == null) return;

        animator.speed = 1f;
        animasyonDuraklatildi = false;
        TumTetikleriSifirla();
        IdleVarTemizle();
        animator.SetFloat(SpeedHash, 0f);
        animator.SetBool(DeadHash, true);
    }

    private void Sifirla()
    {
        oldu = false;
        mevcutHiz = 0f;

        // Sığınak'a dönüşte zemin korumasını kapat ve modelin yerel yüksekliğini tabana (y = 0) geri al.
        if (olumZeminKorumasi != null) olumZeminKorumasi.enabled = false;
        if (modelKok != null) modelKok.localPosition = baslangicModelYerelKonum;

        IdleVaryasyonSayaciniSifirla();

        if (animator == null || animator.runtimeAnimatorController == null) return;

        animator.speed = 1f;
        animasyonDuraklatildi = false;
        TumTetikleriSifirla();
        IdleVarTemizle();
        animator.SetFloat(SpeedHash, 0f);
        animator.SetBool(DeadHash, false);

        // Death durumundan çıkış geçişi yoktur; sıfırlamada doğrudan Idle ve üst gövde Bos durumuna dönülür.
        animator.Play(IdleDurumHash, 0, 0f);
        if (animator.layerCount > 1)
        {
            animator.Play(UstBosDurumHash, 1, 0f);
        }
    }

    // =====================================================================
    // Rastgele Idle Varyasyonu (6-12 sn aralıkla Idle_Var1 / Idle_Var2)
    // =====================================================================

    private void RastgeleIdleGuncelle(float dt)
    {
        bool geciste = animator.IsInTransition(0);
        AnimatorStateInfo durum = animator.GetCurrentAnimatorStateInfo(0);
        bool idleDurumunda = !geciste && durum.shortNameHash == IdleDurumHash && mevcutHiz < 0.1f;

        if (!idleDurumunda)
        {
            // Idle'dan çıkıldığında (Idle_Var1/2 veya Run'a girilince) IdleVar'ı sıfırla ki tekrar tetiklenmesin.
            IdleVarTemizle();
            return;
        }

        sonrakiIdleVarSuresi -= dt;
        if (sonrakiIdleVarSuresi > 0f) return;

        int secim = UnityEngine.Random.Range(1, 3);
        if (secim == sonIdleVarSecimi && UnityEngine.Random.value < 0.7f)
        {
            secim = secim == 1 ? 2 : 1;
        }

        sonIdleVarSecimi = secim;
        aktifIdleVarDegeri = secim;
        animator.SetInteger(IdleVarHash, secim);
        IdleVaryasyonSayaciniSifirla();
    }

    private void IdleVarTemizle()
    {
        if (aktifIdleVarDegeri == 0) return;
        aktifIdleVarDegeri = 0;
        if (animator != null) animator.SetInteger(IdleVarHash, 0);
    }

    private void IdleVaryasyonSayaciniSifirla()
    {
        float alt = Mathf.Max(0.5f, Mathf.Min(minIdleVaryasyonSuresi, maxIdleVaryasyonSuresi));
        float ust = Mathf.Max(alt, maxIdleVaryasyonSuresi);
        sonrakiIdleVarSuresi = UnityEngine.Random.Range(alt, ust);
    }

    private void TumTetikleriSifirla()
    {
        if (animator == null) return;
        animator.ResetTrigger(DashHash);
        animator.ResetTrigger(ThrowHash);
        animator.ResetTrigger(RecallHash);
        animator.ResetTrigger(HitHash);
        animator.ResetTrigger(InteractHash);
        animator.ResetTrigger(ReturnHash);
    }

    // =====================================================================
    // Abonelikler ve Renderer Önbelleği
    // =====================================================================

    private void YerelOlaylaraAboneOl()
    {
        if (playerController != null) playerController.OnDash += DashTetikle;
        if (playerInteractor != null) playerInteractor.OnInteracted += EtkilesimTetikle;
        if (playerHealth != null)
        {
            playerHealth.OnDamaged += HasarTetikle;
            playerHealth.OnDeath += OlumTetikle;
            playerHealth.OnReset += Sifirla;
        }
    }

    private void YerelOlaylardanAyril()
    {
        if (playerController != null) playerController.OnDash -= DashTetikle;
        if (playerInteractor != null) playerInteractor.OnInteracted -= EtkilesimTetikle;
        if (playerHealth != null)
        {
            playerHealth.OnDamaged -= HasarTetikle;
            playerHealth.OnDeath -= OlumTetikle;
            playerHealth.OnReset -= Sifirla;
        }
    }

    private void YoneticiOlaylarinaAboneOl()
    {
        if (diceManager == null) diceManager = DiceManager.Instance;
        if (diceManager != null && aboneDiceManager != diceManager)
        {
            if (aboneDiceManager != null)
            {
                aboneDiceManager.OnThrow -= AtisTetikle;
                aboneDiceManager.OnRecall -= GeriCagirmaTetikle;
            }
            diceManager.OnThrow += AtisTetikle;
            diceManager.OnRecall += GeriCagirmaTetikle;
            aboneDiceManager = diceManager;
        }

        if (dungeonManager != null && aboneDungeonManager != dungeonManager)
        {
            if (aboneDungeonManager != null) aboneDungeonManager.OnReturnedToLobby -= SiginakDonusTetikle;
            dungeonManager.OnReturnedToLobby += SiginakDonusTetikle;
            aboneDungeonManager = dungeonManager;
        }
    }

    private void YoneticiOlaylarindanAyril()
    {
        if (aboneDiceManager != null)
        {
            aboneDiceManager.OnThrow -= AtisTetikle;
            aboneDiceManager.OnRecall -= GeriCagirmaTetikle;
            aboneDiceManager = null;
        }

        if (aboneDungeonManager != null)
        {
            aboneDungeonManager.OnReturnedToLobby -= SiginakDonusTetikle;
            aboneDungeonManager = null;
        }
    }

    private void RendererlariOnbellekle()
    {
        Transform hedef = modelKok != null ? modelKok : transform;
        Renderer[] ham = hedef.GetComponentsInChildren<Renderer>(true);

        int adet = 0;
        for (int i = 0; i < ham.Length; i++)
        {
            if (ModelRendereriMi(ham[i])) adet++;
        }

        modelRendererlari = adet > 0 ? new Renderer[adet] : Array.Empty<Renderer>();
        int indeks = 0;
        for (int i = 0; i < ham.Length; i++)
        {
            if (ModelRendereriMi(ham[i])) modelRendererlari[indeks++] = ham[i];
        }
    }

    private static bool ModelRendereriMi(Renderer r)
    {
        if (r == null) return false;
        if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<AyakAltiGostergesi>() != null
            || r.GetComponentInParent<EnemyHealthBar>() != null
            || r.GetComponentInParent<TelegraphIndicator>() != null)
        {
            return false;
        }
        return true;
    }
}
