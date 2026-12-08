using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Düşmanların çalışma zamanındaki hareket, saldırı hazırlığı (telegraph), saldırı anı,
/// hasar alma ve ölüm olaylarını Animator parametrelerine çeviren köprü bileşeni.
/// Ayrıca saldırı hazırlığında palet dokusundaki parlayan bölgelerin (göz/çekirdek)
/// emisyon şiddetini MaterialPropertyBlock ile güçlendirir.
/// </summary>
public class DusmanAnimasyonKoprusu : MonoBehaviour
{
    [Header("Referanslar")]
    [SerializeField, Tooltip("Düşman modelindeki Animator; boşsa Awake'te çocuklarda aranır.")]
    private Animator animator;

    [Header("Hareket")]
    [SerializeField, Tooltip("Yuruyor parametresinin açılması için gereken yatay hız eşiği (birim/sn).")]
    private float yurumeHizEsigi = 0.15f;

    [Header("Göz / Çekirdek Emisyonu")]
    [SerializeField, Tooltip("Saldırı hazırlığında taban _EmissionStrength çarpanı (gözler parlak yanar).")]
    private float hazirlikEmisyonCarpani = 2.8f;
    [SerializeField, Tooltip("Saldırı hazırlığındaki emisyon nabız hızı (rad/sn).")]
    private float hazirlikNabizHizi = 14f;
    [SerializeField, Range(0f, 0.5f), Tooltip("Saldırı hazırlığındaki emisyon nabız genliği.")]
    private float hazirlikNabizGenligi = 0.22f;
    [SerializeField, Tooltip("Ölüm sırasında göz emisyonunun sönme süresi (saniye).")]
    private float olumSonmeSuresi = 0.55f;

    private static readonly int YuruyorHash = Animator.StringToHash("Yuruyor");
    private static readonly int HazirlikHash = Animator.StringToHash("Hazirlik");
    private static readonly int SaldiriHash = Animator.StringToHash("Saldiri");
    private static readonly int VurulmaHash = Animator.StringToHash("Vurulma");
    private static readonly int OlumHash = Animator.StringToHash("Olum");
    private static readonly int IdleDurumHash = Animator.StringToHash("Idle");

    private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");

    private NavMeshAgent ajan;
    private EnemyHealth can;
    private ChaserEnemy yakinDusman;
    private ShooterEnemy menzilliDusman;

    private Renderer[] modelRendererlari;
    private float[] tabanEmisyonSiddetleri;
    private MaterialPropertyBlock emisyonBlogu;

    private Vector3 oncekiKonum;
    private bool yuruyorDurumu;
    private bool hazirlikta;
    private bool oldu;
    private bool animasyonDuraklatildi;
    private float hazirlikGecenSure;
    private float olumGecenSure;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        ajan = GetComponent<NavMeshAgent>();
        can = GetComponent<EnemyHealth>();
        yakinDusman = GetComponent<ChaserEnemy>();
        menzilliDusman = GetComponent<ShooterEnemy>();

        RendererlariOnbellekle();
        oncekiKonum = transform.position;
    }

    private void OnEnable()
    {
        if (yakinDusman != null)
        {
            yakinDusman.OnAttackWindupStarted += HazirlikBasladi;
            yakinDusman.OnAttackExecuted += SaldiriGerceklesti;
            yakinDusman.OnAttackCancelled += HazirlikIptalEdildi;
        }

        if (menzilliDusman != null)
        {
            menzilliDusman.OnAttackWindupStarted += HazirlikBasladi;
            menzilliDusman.OnAttackExecuted += SaldiriGerceklesti;
            menzilliDusman.OnAttackCancelled += HazirlikIptalEdildi;
        }

        if (can != null)
        {
            can.OnDamaged += HasarAlindi;
            can.OnDeath += OlumGerceklesti;
        }
    }

    private void OnDisable()
    {
        if (yakinDusman != null)
        {
            yakinDusman.OnAttackWindupStarted -= HazirlikBasladi;
            yakinDusman.OnAttackExecuted -= SaldiriGerceklesti;
            yakinDusman.OnAttackCancelled -= HazirlikIptalEdildi;
        }

        if (menzilliDusman != null)
        {
            menzilliDusman.OnAttackWindupStarted -= HazirlikBasladi;
            menzilliDusman.OnAttackExecuted -= SaldiriGerceklesti;
            menzilliDusman.OnAttackCancelled -= HazirlikIptalEdildi;
        }

        if (can != null)
        {
            can.OnDamaged -= HasarAlindi;
            can.OnDeath -= OlumGerceklesti;
        }
    }

    private void Update()
    {
        if (animator == null) return;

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

        if (oldu)
        {
            OlumEmisyonunuSondur();
            return;
        }

        if (can != null && !can.IsAlive)
        {
            OlumGerceklesti(can);
            return;
        }

        YurumeDurumunuGuncelle();

        if (hazirlikta)
        {
            hazirlikGecenSure += Time.deltaTime;
            float nabiz = 1f + Mathf.Sin(hazirlikGecenSure * hazirlikNabizHizi) * hazirlikNabizGenligi;
            EmisyonCarpaniUygula(hazirlikEmisyonCarpani * nabiz);
        }
    }

    private void YurumeDurumunuGuncelle()
    {
        float yatayHizKare;

        if (ajan != null && ajan.enabled && ajan.isOnNavMesh)
        {
            Vector3 v = ajan.velocity;
            yatayHizKare = v.x * v.x + v.z * v.z;
        }
        else
        {
            float dt = Time.deltaTime;
            if (dt > 0.0001f)
            {
                Vector3 fark = transform.position - oncekiKonum;
                fark.y = 0f;
                yatayHizKare = fark.sqrMagnitude / (dt * dt);
            }
            else
            {
                yatayHizKare = 0f;
            }
        }

        oncekiKonum = transform.position;

        bool yuruyor = !hazirlikta && yatayHizKare > yurumeHizEsigi * yurumeHizEsigi;
        if (yuruyor != yuruyorDurumu)
        {
            yuruyorDurumu = yuruyor;
            animator.SetBool(YuruyorHash, yuruyorDurumu);
        }
    }

    private void HazirlikBasladi(float _)
    {
        if (oldu || animator == null) return;

        hazirlikta = true;
        hazirlikGecenSure = 0f;

        if (yuruyorDurumu)
        {
            yuruyorDurumu = false;
            animator.SetBool(YuruyorHash, false);
        }

        animator.ResetTrigger(SaldiriHash);
        animator.ResetTrigger(VurulmaHash);
        animator.SetTrigger(HazirlikHash);
        EmisyonCarpaniUygula(hazirlikEmisyonCarpani);
    }

    private void SaldiriGerceklesti()
    {
        if (oldu || animator == null) return;

        hazirlikta = false;
        EmisyonCarpaniUygula(1f);

        animator.ResetTrigger(HazirlikHash);
        animator.SetTrigger(SaldiriHash);
    }

    private void HazirlikIptalEdildi()
    {
        if (oldu || animator == null) return;

        hazirlikta = false;
        EmisyonCarpaniUygula(1f);

        animator.ResetTrigger(HazirlikHash);
        animator.ResetTrigger(SaldiriHash);
        animator.CrossFade(IdleDurumHash, 0.1f, 0);
    }

    private void HasarAlindi(int _)
    {
        if (oldu || animator == null) return;

        // Saldırı hazırlığındaki düşmanın uyarı pozu bozulmasın (telegraph dürüstlüğü korunur).
        if (hazirlikta) return;

        animator.SetTrigger(VurulmaHash);
    }

    private void OlumGerceklesti(EnemyHealth _)
    {
        if (oldu) return;
        oldu = true;
        hazirlikta = false;
        olumGecenSure = 0f;

        // Ölüm animasyonunda parçalar zeminin altına inmesin (bir kez eklenir).
        Transform zeminModeli = transform.Find("Model");
        if (zeminModeli != null && modelRendererlari != null && GetComponent<OlumZeminKorumasi>() == null)
            gameObject.AddComponent<OlumZeminKorumasi>().Kur(zeminModeli, modelRendererlari);

        if (animator == null) return;

        animator.speed = 1f;
        animasyonDuraklatildi = false;
        animator.SetBool(YuruyorHash, false);
        animator.ResetTrigger(HazirlikHash);
        animator.ResetTrigger(SaldiriHash);
        animator.ResetTrigger(VurulmaHash);
        animator.SetTrigger(OlumHash);
    }

    private void OlumEmisyonunuSondur()
    {
        if (olumSonmeSuresi <= 0.001f)
        {
            EmisyonCarpaniUygula(0f);
            return;
        }

        if (olumGecenSure >= olumSonmeSuresi) return;

        olumGecenSure += Time.deltaTime;
        float t = Mathf.Clamp01(olumGecenSure / olumSonmeSuresi);
        EmisyonCarpaniUygula(Mathf.Lerp(1f, 0f, t));
    }

    private void RendererlariOnbellekle()
    {
        Transform model = transform.Find("Model");
        Renderer[] ham = model != null
            ? model.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);

        int adet = 0;
        for (int i = 0; i < ham.Length; i++)
        {
            if (ModelRendereriMi(ham[i])) adet++;
        }

        modelRendererlari = new Renderer[adet];
        tabanEmisyonSiddetleri = new float[adet];
        int indeks = 0;

        for (int i = 0; i < ham.Length; i++)
        {
            if (!ModelRendereriMi(ham[i])) continue;

            Renderer r = ham[i];
            modelRendererlari[indeks] = r;

            Material mat = r.sharedMaterial;
            tabanEmisyonSiddetleri[indeks] = (mat != null && mat.HasProperty(EmissionStrengthId))
                ? mat.GetFloat(EmissionStrengthId)
                : 2.4f;
            indeks++;
        }

        emisyonBlogu = new MaterialPropertyBlock();
    }

    private static bool ModelRendereriMi(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null
            || r.GetComponentInParent<EnemyHealthBar>() != null
            || r.GetComponentInParent<AyakAltiGostergesi>() != null) return false;
        return true;
    }

    private void EmisyonCarpaniUygula(float carpan)
    {
        if (modelRendererlari == null || modelRendererlari.Length == 0) return;
        if (emisyonBlogu == null) emisyonBlogu = new MaterialPropertyBlock();

        for (int i = 0; i < modelRendererlari.Length; i++)
        {
            Renderer r = modelRendererlari[i];
            if (r == null) continue;

            r.GetPropertyBlock(emisyonBlogu);
            emisyonBlogu.SetFloat(EmissionStrengthId, tabanEmisyonSiddetleri[i] * carpan);
            r.SetPropertyBlock(emisyonBlogu);
        }
    }
}
