using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Zindan boss'u. Veri varlığı (<see cref="BossData"/>) atanmazsa eski Zindan
/// Bekçisi davranışını (Hücum + Mermi çemberi + Öfke) birebir korur.
///
/// Veri atandığında:
///   - Etkin saldırıları seçer: Hücum, Mermi çemberi, Yelpaze (kilitli uyarı çizgili)
///     ve Çağırma (yer daireli, sahnede aynı anda en fazla 4 çağrılan).
///   - Faz eşiğinde Enrage (öfke), Flee (kaçış) veya ScriptedEscape (senaryolu kaçış)
///     davranışını uygular.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(EnemyHealth))]
public class BossEnemy : MonoBehaviour
{
    /// <summary>Boss davranış evresi (animasyon köprüsü okur; davranışı yalnızca BossEnemy değiştirir).</summary>
    public enum Phase
    {
        Approach,
        ChargeTelegraph,
        Charging,
        Stunned,
        BurstTelegraph,
        SpreadTelegraph,
        SummonTelegraph,
        Recover,
        Fleeing,
        EscapeStunned
    }

    private enum AttackType
    {
        None,
        Charge,
        Ring,
        Spread,
        Summon
    }

    /// <summary>Sahnede yaşayan boss; HUD can çubuğu bunu okur.</summary>
    public static BossEnemy Active { get; private set; }

    /// <summary>ScriptedEscape fazı başladığında tetiklenir (ör. Sahte Peygamber kaçış akışı).</summary>
    public static event Action<BossEnemy> OnEscapePhaseStarted;

    /// <summary>Bir boss kaçmadan gerçekten yenilip öldüğünde tetiklenir (ör. kostüm açılma kontrolü).</summary>
    public static event Action<BossEnemy> OnBossDefeated;

    /// <summary>Flee modundaki boss kaçış koşusunu tamamlayıp ayrılırken tetiklenir.</summary>
    public event Action<BossEnemy> OnFled;

    /// <summary>İkinci faz görsel olarak başladığında tetiklenir (öfke ya da sahneli kaçışın sersemlemesi bitince).</summary>
    public event Action<BossEnemy> OnPhase2Started;

    /// <summary>Patlama, yelpaze ya da çağırma hazırlığı tamamlanıp saldırı çıktığında tetiklenir (animasyon için).</summary>
    public event Action<BossEnemy> OnAttackFired;

    [Header("Veri")]
    [SerializeField, Tooltip("Boss tanım verisi; boş bırakılırsa aşağıdaki yerel alanlarla eski davranış çalışır.")]
    private BossData data;
    [SerializeField, Tooltip("Boss giriş kartı gösterilirken saldırmadan bekleme süresi (saniye).")]
    private float introDelay = 2.6f;

    [Header("Tanım")]
    [SerializeField, Tooltip("HUD'da görünecek ad (veri yoksa kullanılır).")]
    private string bossName = "Zindan Bekçisi";

    [Header("Hareket")]
    [SerializeField, Tooltip("Normal yürüme hızı (birim/saniye).")]
    private float moveSpeed = 2.6f;
    [SerializeField, Tooltip("Oyuncuya bu mesafeye gelince saldırı seçer (birim).")]
    private float engageRange = 12f;

    [Header("Saldırı Döngüsü")]
    [SerializeField, Tooltip("İki saldırı arasındaki bekleme (saniye, veri yoksa kullanılır).")]
    private float attackInterval = 2.6f;
    [SerializeField, Tooltip("Öfkeliyken bekleme çarpanı (veri yoksa). 0.6 = %40 daha sık.")]
    private float enragedIntervalFactor = 0.6f;
    [SerializeField, Tooltip("Veri tabanlı faz 2'de saldırı aralığı çarpanı. 0.75 = %25 daha kısa.")]
    private float phase2IntervalFactor = 0.75f;
    [SerializeField, Tooltip("Saldırı sonrası toparlanma süresi (saniye).")]
    private float recoverDuration = 0.35f;

    [Header("Hücum")]
    [SerializeField, Tooltip("Yön çizgisinin ekranda kaldığı uyarı süresi (saniye, veri yoksa).")]
    private float chargeTelegraph = 0.8f;
    [SerializeField, Tooltip("Hücum hızı (birim/saniye).")]
    private float chargeSpeed = 22f;
    [SerializeField, Tooltip("Hücumun azami mesafesi (birim).")]
    private float chargeDistance = 18f;
    [SerializeField, Tooltip("Hücumun oyuncuya değme yarıçapı (birim).")]
    private float chargeHitRadius = 1.6f;
    [SerializeField, Tooltip("Hücum hasarı (can).")]
    private int chargeDamage = 1;
    [SerializeField, Tooltip("Duvara çarpınca sersemleme süresi (saniye).")]
    private float stunDuration = 1.6f;

    [Header("Mermi Çemberi")]
    [SerializeField, Tooltip("Parlama uyarısının süresi (saniye, veri yoksa).")]
    private float burstTelegraph = 0.6f;
    [SerializeField, Tooltip("Her yöne atılan mermi sayısı (veri yoksa).")]
    private int burstCount = 10;
    [SerializeField, Tooltip("Mermi hızı (birim/saniye). Aralarından geçilebilmeli.")]
    private float burstProjectileSpeed = 8f;
    [SerializeField, Tooltip("Mermi hasarı (can).")]
    private int burstProjectileDamage = 1;
    [SerializeField, Tooltip("Mermilerin çıkış yüksekliği (birim).")]
    private float muzzleHeight = 1.8f;

    [Header("Yelpaze (Spread)")]
    [SerializeField, Tooltip("Yelpaze mermisi hızı (birim/saniye).")]
    private float spreadProjectileSpeed = 9.5f;
    [SerializeField, Tooltip("Yelpaze mermisi hasarı (can).")]
    private int spreadProjectileDamage = 1;
    [SerializeField, Tooltip("Yelpaze uyarı çizgisi uzunluğu (birim).")]
    private float spreadTelegraphLength = 14f;
    [SerializeField, Tooltip("Yelpaze uyarı çizgisi genişliği (birim).")]
    private float spreadTelegraphWidth = 0.25f;
    [SerializeField, Tooltip("Yelpaze zemin uyarı çizgisi rengi.")]
    private Color spreadTelegraphColor = new Color(1f, 0.28f, 0.2f, 0.6f);

    [Header("Öfke ve Çağırma")]
    [SerializeField, Range(0f, 1f), Tooltip("Bu can oranının altına inince öfkelenir (veri yoksa).")]
    private float enrageThreshold = 0.5f;
    [SerializeField, Tooltip("Öfkelenince bir kez çağrılan Kovalayan sayısı (veri yoksa).")]
    private int summonCount = 2;
    [SerializeField, Tooltip("Çağrılan düşmanların boss'tan uzaklığı (birim).")]
    private float summonRadius = 4f;
    [SerializeField, Tooltip("Bu boss'un sahnede aynı anda sahip olabileceği en fazla çağrılan düşman sayısı.")]
    private int maxActiveSummons = 4;
    [SerializeField, Tooltip("Çağırma zemin uyarı dairelerinin yarıçapı (birim).")]
    private float summonTelegraphRadius = 1.25f;
    [SerializeField, Tooltip("Çağırma zemin uyarı dairelerinin rengi.")]
    private Color summonTelegraphColor = new Color(0.85f, 0.22f, 0.58f, 0.6f);

    [Header("Faz Geçişi ve Kaçış")]
    [SerializeField, Tooltip("Faz geçiş sözünün HUD'da görünme süresi (saniye).")]
    private float phaseMessageDuration = 3f;
    [SerializeField, Tooltip("Flee modunda oyuncudan uzaklaşma koşu süresi (saniye).")]
    private float fleeDuration = 2f;
    [SerializeField, Tooltip("Flee modunda hedef nokta arama mesafesi (birim).")]
    private float fleeSampleDistance = 10f;
    [SerializeField, Tooltip("Flee modunda kaçış hedefini yenileme aralığı (saniye).")]
    private float fleeRepathInterval = 0.25f;
    [SerializeField, Tooltip("Flee sonunda çıkan duman/parçacık efekti rengi.")]
    private Color fleeSmokeColor = new Color(0.72f, 0.72f, 0.78f, 1f);

    [Header("Referanslar")]
    [SerializeField, Tooltip("Hücum yönünü gösteren yer çizgisi.")]
    private LineRenderer chargeLine;
    [SerializeField, Tooltip("Atılacak mermi prefabı.")]
    private GameObject projectilePrefab;
    [SerializeField, Tooltip("Öfkelenince çağrılacak Kovalayan prefabı (veri yoksa veya boşsa).")]
    private GameObject summonPrefab;

    private static readonly float[] FleeCandidateAngles = { 0f, 35f, -35f, 70f, -70f, 110f, -110f };

    private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
    private readonly List<EnemyHealth> summoned = new List<EnemyHealth>();
    private readonly List<TelegraphIndicator> spreadTelegraphs = new List<TelegraphIndicator>();
    private readonly List<TelegraphIndicator> summonTelegraphs = new List<TelegraphIndicator>();
    private readonly List<Vector3> pendingSummonPoints = new List<Vector3>();
    private readonly List<AttackType> availableAttacks = new List<AttackType>(4);

    private NavMeshAgent agent;
    private EnemyHealth health;
    private PlayerHealth playerHealth;
    private Transform playerTransform;

    private Phase phase = Phase.Approach;
    private float phaseTimer;
    private float attackTimer;
    private float introTimer;
    private float fleeRepathTimer;
    private float baseMoveSpeed;
    private Vector3 chargeDirection = Vector3.forward;
    private Vector3 spreadAimDirection = Vector3.forward;
    private float chargeTravelled;
    private bool enraged;
    private bool phaseTriggered;
    private bool isEscapePhase;
    private bool fleeCompleted;
    private bool chargeHitPlayer;
    private AttackType lastAttack = AttackType.None;
    private int consecutiveAttackCount;

    public string BossName => data != null && !string.IsNullOrEmpty(data.BossName) ? data.BossName : bossName;
    public EnemyHealth Health => health;
    public bool IsEnraged => enraged;
    public BossData Data => data;
    public bool IsEscapePhase => isEscapePhase;
    /// <summary>Şu anki davranış evresi (yalnızca okuma).</summary>
    public Phase CurrentPhase => phase;
    /// <summary>Giriş kartı beklemesi sürüyor mu?</summary>
    public bool IsInIntro => introTimer > 0f;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<EnemyHealth>();

        if (chargeLine != null)
        {
            chargeLine.useWorldSpace = true;
            chargeLine.positionCount = 2;
            chargeLine.enabled = false;
        }

        ApplyDataInAwake();

        // Kaçan / sahneli bosslarda can, faz eşiğinin altına tek vuruşla inemez (eşik atlanıp ölmesin).
        if (data != null && data.PhaseMode != BossPhaseMode.Enrage && health != null)
            health.SetDamageFloor(Mathf.FloorToInt(health.Max * data.PhaseThreshold));
    }

    private void OnEnable()
    {
        Active = this;
        if (health != null) health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        if (Active == this) Active = null;
        if (health != null) health.OnDeath -= HandleDeath;

        DrawChargeLine(false);
        HideAllTelegraphs();
    }

    private void OnDestroy()
    {
        // Boss ölünce ya da oda boşalınca çağrılan düşmanlar ve yer uyarıları temizlenir.
        KillSummoned();
        DestroyTelegraphs(spreadTelegraphs);
        DestroyTelegraphs(summonTelegraphs);
    }

    private void Start()
    {
        baseMoveSpeed = data != null ? Mathf.Max(0.1f, data.MoveSpeed) : moveSpeed;
        agent.speed = baseMoveSpeed;
        agent.updateRotation = false;

        attackTimer = CurrentAttackInterval * 0.5f;

        if (data != null && !string.IsNullOrEmpty(data.Title))
        {
            introTimer = Mathf.Max(0f, introDelay);
        }

        if (playerHealth == null) SetTarget(FindFirstObjectByType<PlayerHealth>());
    }

    /// <summary>Oda boss'u doğururken hedefi buradan verir.</summary>
    public void SetTarget(PlayerHealth target)
    {
        playerHealth = target;
        playerTransform = target != null ? target.transform : null;
    }

    private void Update()
    {
        if (GamePause.Paused) return;
        if (health == null || !health.IsAlive) return;
        if (playerTransform == null) return;

        CheckPhaseTransition();
        if (!health.IsAlive) return;

        // Giriş kartı sürerken boss saldırmaz; yalnızca oyuncuya dönüp bekler.
        if (introTimer > 0f && phase == Phase.Approach)
        {
            introTimer -= Time.deltaTime;
            FacePlayer();
            SetAgentStopped(true);
            return;
        }

        switch (phase)
        {
            case Phase.Approach:
                UpdateApproach();
                break;
            case Phase.ChargeTelegraph:
                UpdateChargeTelegraph();
                break;
            case Phase.Charging:
                UpdateCharging();
                break;
            case Phase.Stunned:
                UpdateStunned();
                break;
            case Phase.BurstTelegraph:
                UpdateBurstTelegraph();
                break;
            case Phase.SpreadTelegraph:
                UpdateSpreadTelegraph();
                break;
            case Phase.SummonTelegraph:
                UpdateSummonTelegraph();
                break;
            case Phase.Recover:
                UpdateRecover();
                break;
            case Phase.Fleeing:
                UpdateFleeing();
                break;
            case Phase.EscapeStunned:
                UpdateEscapeStunned();
                break;
        }
    }

    // --- Veri Uygulama ---------------------------------------------------

    private void ApplyDataInAwake()
    {
        if (data == null) return;

        baseMoveSpeed = Mathf.Max(0.1f, data.MoveSpeed);
        if (agent != null) agent.speed = baseMoveSpeed;

        if (health != null)
        {
            // Can ayarı Awake'te yapılır ki oda ölçeklemesi bunun üstüne çarpsın.
            health.SetMaxHealth(data.MaxHealth);
            if (data.BodyColor.a > 0.001f) health.SetBaseColor(data.BodyColor);
            if (data.ShardReward >= 0) health.SetShardReward(data.ShardReward);
        }

        if (data.UseSpread) EnsureTelegraphPool(spreadTelegraphs, Mathf.Max(1, data.SpreadCount), "_YelpazeUyari_");
        if (data.UseSummon) EnsureTelegraphPool(summonTelegraphs, Mathf.Clamp(data.SummonCount, 1, Mathf.Max(1, maxActiveSummons)), "_CagirmaUyari_");
    }

    // --- Evreler ---------------------------------------------------------

    private void UpdateApproach()
    {
        FacePlayer();
        SetAgentStopped(false);

        if (agent.enabled && agent.isOnNavMesh) agent.SetDestination(playerTransform.position);

        attackTimer -= Time.deltaTime;
        if (attackTimer > 0f) return;

        if (HorizontalDistanceToPlayer() > engageRange) return;

        if (data == null)
        {
            // Veri yoksa eski Zindan Bekçisi davranışı aynen korunur.
            if (UnityEngine.Random.value < 0.55f) BeginChargeTelegraph();
            else BeginBurstTelegraph();
            return;
        }

        ChooseAndStartDataAttack();
    }

    private void ChooseAndStartDataAttack()
    {
        availableAttacks.Clear();

        if (data.UseCharge) availableAttacks.Add(AttackType.Charge);
        if (data.UseRing) availableAttacks.Add(AttackType.Ring);
        if (data.UseSpread) availableAttacks.Add(AttackType.Spread);

        if (data.UseSummon && ResolveSummonPrefab() != null && GetAliveSummonedCount() < Mathf.Max(1, maxActiveSummons))
        {
            availableAttacks.Add(AttackType.Summon);
        }

        // Hiçbir saldırı işaretlenmemişse güvenli yedek olarak Hücum/Çember kullanılır.
        if (!data.UseCharge && !data.UseRing && !data.UseSpread && !data.UseSummon)
        {
            availableAttacks.Add(AttackType.Charge);
            availableAttacks.Add(AttackType.Ring);
        }

        if (availableAttacks.Count == 0)
        {
            attackTimer = 0.5f;
            return;
        }

        // Aynı saldırı art arda en fazla 2 kez seçilebilir.
        if (consecutiveAttackCount >= 2 && availableAttacks.Count > 1)
        {
            availableAttacks.Remove(lastAttack);
        }

        AttackType chosen = availableAttacks[UnityEngine.Random.Range(0, availableAttacks.Count)];
        if (chosen == lastAttack) consecutiveAttackCount++;
        else
        {
            lastAttack = chosen;
            consecutiveAttackCount = 1;
        }

        switch (chosen)
        {
            case AttackType.Charge:
                BeginChargeTelegraph();
                break;
            case AttackType.Ring:
                BeginBurstTelegraph();
                break;
            case AttackType.Spread:
                BeginSpreadTelegraph();
                break;
            case AttackType.Summon:
                BeginSummonTelegraph();
                break;
        }
    }

    private void BeginChargeTelegraph()
    {
        phase = Phase.ChargeTelegraph;
        phaseTimer = 0f;

        SetAgentStopped(true);
        if (health != null) health.SetTelegraph(true);
        AudioManager.Cal(SesId.DusmanSaldiriUyari, transform.position, 0.85f);
    }

    private void UpdateChargeTelegraph()
    {
        FacePlayer();

        // Uyarı boyunca yön oyuncuyu takip eder, son anda kilitlenir.
        Vector3 d = playerTransform.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.0001f) chargeDirection = d.normalized;

        DrawChargeLine(true);

        float duration = data != null ? Mathf.Max(0.1f, data.TelegraphTime) : chargeTelegraph;
        phaseTimer += Time.deltaTime;
        if (phaseTimer < duration) return;

        phase = Phase.Charging;
        chargeTravelled = 0f;
        chargeHitPlayer = false;

        DrawChargeLine(false);
        if (health != null) health.SetTelegraph(false);

        // Hücum sırasında konumu kendimiz sürüyoruz.
        if (agent.enabled) agent.enabled = false;
        AudioManager.Cal(SesId.BossSaldiri, transform.position);
    }

    private void UpdateCharging()
    {
        float step = chargeSpeed * Time.deltaTime;

        // Oyuncuya değdi mi?
        if (!chargeHitPlayer && HorizontalDistanceToPlayer() <= chargeHitRadius)
        {
            chargeHitPlayer = true;
            if (playerHealth != null) playerHealth.TakeDamage(chargeDamage);
        }

        // Duvara çarptı mı?
        if (HitsWall(step))
        {
            BeginStun();
            return;
        }

        transform.position += chargeDirection * step;
        chargeTravelled += step;

        if (chargeTravelled >= chargeDistance) EndCharge();
    }

    private bool HitsWall(float distance)
    {
        int count = Physics.SphereCastNonAlloc(
            transform.position + Vector3.up, 1.1f, chargeDirection, hitBuffer, distance,
            ~0, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider c = hitBuffer[i].collider;
            if (c == null) continue;
            if (c.transform.IsChildOf(transform)) continue;

            // Düşman ve oyuncu duvar sayılmaz.
            if (c.GetComponentInParent<EnemyHealth>() != null) continue;
            if (c.GetComponentInParent<PlayerHealth>() != null) continue;

            return true;
        }

        return false;
    }

    private void BeginStun()
    {
        phase = Phase.Stunned;
        phaseTimer = 0f;

        if (health != null) health.SetStunned(true);
        if (Fx.Instance != null) Fx.Instance.HitBurst(transform.position + Vector3.up * muzzleHeight, true);
        if (Fx.Instance != null) Fx.Instance.ShakeCamera(0.45f, 0.25f);
        AudioManager.Cal(SesId.BossSaldiri, transform.position, 0.9f);
    }

    private void UpdateStunned()
    {
        phaseTimer += Time.deltaTime;
        if (phaseTimer < stunDuration) return;

        if (health != null) health.SetStunned(false);
        EndCharge();
    }

    private void EndCharge()
    {
        RestoreAgent();

        phase = Phase.Recover;
        phaseTimer = 0f;
    }

    private void BeginBurstTelegraph()
    {
        phase = Phase.BurstTelegraph;
        phaseTimer = 0f;

        SetAgentStopped(true);
        if (health != null) health.SetTelegraph(true);
        AudioManager.Cal(SesId.DusmanSaldiriUyari, transform.position, 0.85f);
    }

    private void UpdateBurstTelegraph()
    {
        FacePlayer();

        float duration = data != null ? Mathf.Max(0.1f, data.TelegraphTime) : burstTelegraph;
        phaseTimer += Time.deltaTime;
        if (phaseTimer < duration) return;

        if (health != null) health.SetTelegraph(false);
        FireBurst();
        OnAttackFired?.Invoke(this);

        phase = Phase.Recover;
        phaseTimer = 0f;
    }

    private void BeginSpreadTelegraph()
    {
        phase = Phase.SpreadTelegraph;
        phaseTimer = 0f;

        SetAgentStopped(true);
        spreadAimDirection = DirectionToPlayer();
        FaceDirection(spreadAimDirection);

        if (health != null) health.SetTelegraph(true);

        int count = Mathf.Max(1, data.SpreadCount);
        float spread = data.SpreadAngle;
        float duration = Mathf.Max(0.1f, data.TelegraphTime);

        EnsureTelegraphPool(spreadTelegraphs, count, "_YelpazeUyari_");

        for (int i = 0; i < spreadTelegraphs.Count; i++)
        {
            TelegraphIndicator indicator = spreadTelegraphs[i];
            if (indicator == null) continue;

            if (i < count)
            {
                Vector3 dir = ComputeSpreadDirection(spreadAimDirection, i, count, spread);
                indicator.ShowLine(transform.position, dir, spreadTelegraphLength, spreadTelegraphWidth, duration, spreadTelegraphColor);
            }
            else
            {
                indicator.Hide();
            }
        }
    }

    private void UpdateSpreadTelegraph()
    {
        // Yön kilitlidir; oyuncu çizgileri okuyup kaçabilir.
        FaceDirection(spreadAimDirection);

        float duration = Mathf.Max(0.1f, data.TelegraphTime);
        phaseTimer += Time.deltaTime;
        if (phaseTimer < duration) return;

        HideTelegraphPool(spreadTelegraphs);
        if (health != null) health.SetTelegraph(false);
        FireSpread();
        OnAttackFired?.Invoke(this);

        phase = Phase.Recover;
        phaseTimer = 0f;
    }

    private void BeginSummonTelegraph()
    {
        phase = Phase.SummonTelegraph;
        phaseTimer = 0f;

        SetAgentStopped(true);
        FacePlayer();

        if (health != null) health.SetTelegraph(true);

        int alive = GetAliveSummonedCount();
        int roomLeft = Mathf.Max(0, Mathf.Max(1, maxActiveSummons) - alive);
        int requested = Mathf.Max(1, data.SummonCount);
        int toSpawn = Mathf.Min(requested, roomLeft);

        pendingSummonPoints.Clear();
        float baseAngle = UnityEngine.Random.Range(0f, 360f);

        for (int i = 0; i < toSpawn; i++)
        {
            float angle = baseAngle + (360f / Mathf.Max(1, toSpawn)) * i;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * summonRadius;
            Vector3 candidate = transform.position + offset;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, summonRadius, NavMesh.AllAreas))
            {
                candidate = hit.position;
            }

            pendingSummonPoints.Add(candidate);
        }

        float duration = Mathf.Max(0.1f, data.TelegraphTime);
        EnsureTelegraphPool(summonTelegraphs, pendingSummonPoints.Count, "_CagirmaUyari_");

        for (int i = 0; i < summonTelegraphs.Count; i++)
        {
            TelegraphIndicator indicator = summonTelegraphs[i];
            if (indicator == null) continue;

            if (i < pendingSummonPoints.Count)
            {
                indicator.ShowCircle(pendingSummonPoints[i], summonTelegraphRadius, duration, summonTelegraphColor);
            }
            else
            {
                indicator.Hide();
            }
        }
    }

    private void UpdateSummonTelegraph()
    {
        FacePlayer();

        float duration = Mathf.Max(0.1f, data.TelegraphTime);
        phaseTimer += Time.deltaTime;
        if (phaseTimer < duration) return;

        HideTelegraphPool(summonTelegraphs);
        if (health != null) health.SetTelegraph(false);
        SpawnPendingSummons();
        OnAttackFired?.Invoke(this);

        phase = Phase.Recover;
        phaseTimer = 0f;
    }

    private void UpdateRecover()
    {
        SetAgentStopped(true);
        FacePlayer();

        phaseTimer += Time.deltaTime;
        if (phaseTimer < recoverDuration) return;

        phase = Phase.Approach;
        attackTimer = CurrentAttackInterval;
    }

    private void UpdateFleeing()
    {
        if (fleeCompleted) return;

        phaseTimer += Time.deltaTime;
        fleeRepathTimer -= Time.deltaTime;

        if (fleeRepathTimer <= 0f)
        {
            fleeRepathTimer = Mathf.Max(0.05f, fleeRepathInterval);
            SetFleeDestination();
        }

        if (agent != null && agent.enabled && agent.velocity.sqrMagnitude > 0.04f)
        {
            FaceDirection(agent.velocity);
        }
        else
        {
            FaceDirection(-DirectionToPlayer());
        }

        if (phaseTimer < Mathf.Max(0.2f, fleeDuration)) return;

        CompleteFlee();
    }

    private void UpdateEscapeStunned()
    {
        SetAgentStopped(true);

        phaseTimer += Time.deltaTime;
        float delay = data != null ? Mathf.Max(0.1f, data.EscapeRecoverDelay) : 4f;
        if (phaseTimer < delay) return;

        // Sersemleme bitti: faz 2 başlar (öfkeli, hızlı, dokunulmazlık sürer).
        if (health != null)
        {
            health.SetStunned(false);
            health.SetEnraged(true);
        }

        enraged = true;
        ApplyPhase2Speed();
        OnPhase2Started?.Invoke(this);

        PlayPhaseShockwave(health != null ? health.BaseColor : spreadTelegraphColor);

        phase = Phase.Approach;
        attackTimer = CurrentAttackInterval * 0.5f;
    }

    // --- Saldırılar ------------------------------------------------------

    private void FireBurst()
    {
        if (projectilePrefab == null) return;

        int rawCount = data != null ? data.RingCount : burstCount;
        int count = Mathf.Max(3, rawCount);
        Vector3 muzzle = transform.position + Vector3.up * muzzleHeight;

        // Çember her seferinde biraz kaysın, desen tahmin edilemesin.
        float offset = UnityEngine.Random.Range(0f, 360f / count);

        for (int i = 0; i < count; i++)
        {
            float angle = (360f / count) * i + offset;
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;

            GameObject go = Instantiate(projectilePrefab, muzzle + dir * 1.4f, Quaternion.LookRotation(dir, Vector3.up));
            if (go.TryGetComponent(out EnemyProjectile projectile))
            {
                projectile.Setup(dir, burstProjectileSpeed, burstProjectileDamage);
            }
        }

        if (Fx.Instance != null) Fx.Instance.HitBurst(muzzle, true);
        AudioManager.Cal(SesId.BossSaldiri, transform.position);
    }

    private void FireSpread()
    {
        if (projectilePrefab == null || data == null) return;

        int count = Mathf.Max(1, data.SpreadCount);
        float spread = data.SpreadAngle;
        Vector3 muzzle = transform.position + Vector3.up * muzzleHeight;

        for (int i = 0; i < count; i++)
        {
            Vector3 dir = ComputeSpreadDirection(spreadAimDirection, i, count, spread);
            GameObject go = Instantiate(projectilePrefab, muzzle + dir * 1.4f, Quaternion.LookRotation(dir, Vector3.up));
            if (go.TryGetComponent(out EnemyProjectile projectile))
            {
                projectile.Setup(dir, spreadProjectileSpeed, spreadProjectileDamage);
            }
        }

        if (Fx.Instance != null) Fx.Instance.HitBurst(muzzle, false);
        AudioManager.Cal(SesId.BossSaldiri, transform.position);
    }

    private void SpawnPendingSummons()
    {
        GameObject prefab = ResolveSummonPrefab();
        if (prefab == null)
        {
            pendingSummonPoints.Clear();
            return;
        }

        int cap = Mathf.Max(1, maxActiveSummons);
        int alive = GetAliveSummonedCount();

        int dogan = 0;
        for (int i = 0; i < pendingSummonPoints.Count && alive < cap; i++)
        {
            Vector3 pos = pendingSummonPoints[i];
            if (SpawnSingleSummon(prefab, pos))
            {
                alive++;
                dogan++;
                if (Fx.Instance != null) Fx.Instance.HitBurst(pos + Vector3.up * 0.5f, false);
            }
        }

        if (dogan > 0) AudioManager.Cal(SesId.BossSaldiri, transform.position, 0.85f);

        pendingSummonPoints.Clear();
    }

    // --- Faz Geçişi ------------------------------------------------------

    private void CheckPhaseTransition()
    {
        if (data == null)
        {
            CheckEnrage();
            return;
        }

        if (phaseTriggered || health == null) return;

        float fraction = health.Max > 0 ? (float)health.Current / health.Max : 1f;
        if (fraction > data.PhaseThreshold) return;

        phaseTriggered = true;
        introTimer = 0f;
        health.SetDamageFloor(0); // faz başladı: taban kalkar (Flee ölümle kaçışı tamamlar)

        switch (data.PhaseMode)
        {
            case BossPhaseMode.Enrage:
                TriggerDataEnrage();
                break;
            case BossPhaseMode.Flee:
                TriggerFlee();
                break;
            case BossPhaseMode.ScriptedEscape:
                TriggerScriptedEscape();
                break;
        }
    }

    private void CheckEnrage()
    {
        if (enraged || health == null) return;

        float fraction = health.Max > 0 ? (float)health.Current / health.Max : 1f;
        if (fraction > enrageThreshold) return;

        enraged = true;

        health.SetEnraged(true);
        OnPhase2Started?.Invoke(this);
        Summon();

        PlayPhaseShockwave(health != null ? health.BaseColor : spreadTelegraphColor);

        if (PrototipHud.Instance != null) PrototipHud.Instance.ShowMessage(bossName + " öfkelendi!", 2f);
    }

    private void TriggerDataEnrage()
    {
        enraged = true;

        health.SetEnraged(true);
        ApplyPhase2Speed();
        OnPhase2Started?.Invoke(this);

        if (data.UseSummon)
        {
            SummonCapped(Mathf.Max(1, data.SummonCount));
        }

        PlayPhaseShockwave(data != null && data.BodyColor.a > 0.01f ? data.BodyColor : spreadTelegraphColor);

        string msg = !string.IsNullOrEmpty(data.PhaseLine) ? data.PhaseLine : (BossName + " öfkelendi!");
        if (PrototipHud.Instance != null) PrototipHud.Instance.ShowMessage(msg, phaseMessageDuration);
    }

    private void TriggerFlee()
    {
        CancelActiveAttack();

        health.SetInvulnerable(true);
        ApplyPhase2Speed();

        phase = Phase.Fleeing;
        phaseTimer = 0f;
        fleeRepathTimer = 0f;

        PlayPhaseShockwave(fleeSmokeColor);

        string msg = !string.IsNullOrEmpty(data.PhaseLine) ? data.PhaseLine : (BossName + " kaçıyor!");
        if (PrototipHud.Instance != null) PrototipHud.Instance.ShowMessage(msg, phaseMessageDuration);

        SetFleeDestination();
    }

    private void CompleteFlee()
    {
        fleeCompleted = true;
        SetAgentStopped(true);
        KillSummoned();

        if (Fx.Instance != null)
        {
            Vector3 fxPos = transform.position + Vector3.up * (muzzleHeight * 0.6f);
            Fx.Instance.DeathBurst(fxPos, fleeSmokeColor);
            Fx.Instance.HitBurst(fxPos, false);
        }

        OnFled?.Invoke(this);

        if (health != null && health.IsAlive)
        {
            health.SetInvulnerable(false);
            health.TakeDamage(health.Current + 1);
        }
    }

    private void TriggerScriptedEscape()
    {
        CancelActiveAttack();
        SetAgentStopped(true);

        health.SetInvulnerable(true);
        health.SetStunned(true);

        isEscapePhase = true;
        phase = Phase.EscapeStunned;
        phaseTimer = 0f;

        PlayPhaseShockwave(data != null && data.BodyColor.a > 0.01f ? data.BodyColor : spreadTelegraphColor);

        string msg = !string.IsNullOrEmpty(data.PhaseLine) ? data.PhaseLine : (BossName + " sersemledi!");
        if (PrototipHud.Instance != null) PrototipHud.Instance.ShowMessage(msg, phaseMessageDuration);

        OnEscapePhaseStarted?.Invoke(this);
    }

    /// <summary>Boss faz geçişinde havuzdan genişleyen şok dalgası, ses ve kamera sarsıntısı oynatır.</summary>
    private void PlayPhaseShockwave(Color renk)
    {
        AudioManager.Cal(SesId.BossSaldiri, transform.position, 1.05f);

        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatBossFazGecisi(transform.position, renk);
            return;
        }

        if (Fx.Instance != null)
        {
            Fx.Instance.ShakeCamera(0.6f, 0.4f);
            Fx.Instance.HitBurst(transform.position + Vector3.up * muzzleHeight, true);
        }
    }

    private void SetFleeDestination()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh || playerTransform == null) return;

        Vector3 away = transform.position - playerTransform.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f) away = -transform.forward;
        else away.Normalize();

        Vector3 bestPoint = transform.position;
        float bestDistSq = HorizontalDistanceSq(transform.position, playerTransform.position);

        for (int i = 0; i < FleeCandidateAngles.Length; i++)
        {
            Vector3 dir = Quaternion.AngleAxis(FleeCandidateAngles[i], Vector3.up) * away;
            Vector3 candidate = transform.position + dir * fleeSampleDistance;

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, fleeSampleDistance * 0.5f, NavMesh.AllAreas)) continue;

            float distSq = HorizontalDistanceSq(hit.position, playerTransform.position);
            if (distSq > bestDistSq)
            {
                bestDistSq = distSq;
                bestPoint = hit.position;
            }
        }

        agent.isStopped = false;
        agent.SetDestination(bestPoint);
    }

    private void CancelActiveAttack()
    {
        DrawChargeLine(false);
        HideAllTelegraphs();
        pendingSummonPoints.Clear();

        if (health != null && health.IsAlive)
        {
            health.SetTelegraph(false);
            health.SetStunned(false);
        }

        if (agent != null && !agent.enabled) RestoreAgent();
    }

    private void Summon()
    {
        if (summonPrefab == null || summonCount <= 0) return;

        for (int i = 0; i < summonCount; i++)
        {
            float angle = (360f / summonCount) * i + 45f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * summonRadius;
            Vector3 position = transform.position + offset;

            if (NavMesh.SamplePosition(position, out NavMeshHit hit, summonRadius, NavMesh.AllAreas))
            {
                position = hit.position;
            }

            SpawnSingleSummon(summonPrefab, position);
        }
    }

    private void SummonCapped(int count)
    {
        GameObject prefab = ResolveSummonPrefab();
        if (prefab == null || count <= 0) return;

        int cap = Mathf.Max(1, maxActiveSummons);
        int alive = GetAliveSummonedCount();
        int toSpawn = Mathf.Min(count, Mathf.Max(0, cap - alive));
        if (toSpawn <= 0) return;

        for (int i = 0; i < toSpawn; i++)
        {
            float angle = (360f / toSpawn) * i + 45f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * summonRadius;
            Vector3 position = transform.position + offset;

            if (NavMesh.SamplePosition(position, out NavMeshHit hit, summonRadius, NavMesh.AllAreas))
            {
                position = hit.position;
            }

            SpawnSingleSummon(prefab, position);
        }
    }

    private bool SpawnSingleSummon(GameObject prefab, Vector3 position)
    {
        if (prefab == null) return false;

        GameObject go = Instantiate(prefab, position, Quaternion.identity);
        if (go.TryGetComponent(out ChaserEnemy chase)) chase.SetTarget(playerHealth);
        if (go.TryGetComponent(out ShooterEnemy shooter)) shooter.SetTarget(playerHealth);
        if (go.TryGetComponent(out EnemyHealth summonHealth)) summoned.Add(summonHealth);
        return true;
    }

    /// <summary>Boss gidince çağrılan düşmanlar da ölür.</summary>
    private void KillSummoned()
    {
        for (int i = summoned.Count - 1; i >= 0; i--)
        {
            EnemyHealth e = summoned[i];
            if (e == null) continue;

            if (Fx.Instance != null) Fx.Instance.DeathBurst(e.HeadPoint, e.BaseColor);
            Destroy(e.gameObject);
        }

        summoned.Clear();
    }

    private int GetAliveSummonedCount()
    {
        for (int i = summoned.Count - 1; i >= 0; i--)
        {
            EnemyHealth e = summoned[i];
            if (e == null || !e.IsAlive) summoned.RemoveAt(i);
        }

        return summoned.Count;
    }

    private GameObject ResolveSummonPrefab()
    {
        if (data == null) return summonPrefab;
        if (data.SummonPrefab != null) return data.SummonPrefab;
        return data.UseSummon ? summonPrefab : null;
    }

    // --- Yardımcılar -----------------------------------------------------

    private float CurrentAttackInterval
    {
        get
        {
            float baseInterval = data != null ? data.AttackInterval : attackInterval;
            float interval = Mathf.Max(0.3f, baseInterval);
            if (enraged)
            {
                float factor = data != null ? phase2IntervalFactor : enragedIntervalFactor;
                interval *= Mathf.Clamp(factor, 0.2f, 1f);
            }
            return interval;
        }
    }

    private void ApplyPhase2Speed()
    {
        if (agent == null || data == null) return;
        agent.speed = baseMoveSpeed * Mathf.Max(0.1f, data.Phase2SpeedMultiplier);
    }

    private void HandleDeath(EnemyHealth _)
    {
        DrawChargeLine(false);
        HideAllTelegraphs();

        // Flee modunda kaçan boss (ör. Zar Ustası 1-8) yenilmiş sayılmaz.
        if (!fleeCompleted)
        {
            OnBossDefeated?.Invoke(this);
        }
    }

    private void EnsureTelegraphPool(List<TelegraphIndicator> pool, int required, string suffix)
    {
        while (pool.Count < required)
        {
            // Ebeveynsiz ayrı nesne: dünya uzayında sabit kalır ve düşman renk dizisine karışmaz.
            GameObject indicatorGo = new GameObject(name + suffix + pool.Count);
            TelegraphIndicator indicator = indicatorGo.AddComponent<TelegraphIndicator>();
            indicator.Hide();
            pool.Add(indicator);
        }
    }

    private void HideAllTelegraphs()
    {
        HideTelegraphPool(spreadTelegraphs);
        HideTelegraphPool(summonTelegraphs);
    }

    private static void HideTelegraphPool(List<TelegraphIndicator> pool)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null) pool[i].Hide();
        }
    }

    private static void DestroyTelegraphs(List<TelegraphIndicator> pool)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null) Destroy(pool[i].gameObject);
        }

        pool.Clear();
    }

    private static Vector3 ComputeSpreadDirection(Vector3 centerDir, int index, int count, float spreadAngle)
    {
        if (count <= 1 || Mathf.Approximately(spreadAngle, 0f)) return centerDir;

        float t = (float)index / (count - 1);
        float angle = Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, t);
        Vector3 rotated = Quaternion.AngleAxis(angle, Vector3.up) * centerDir;
        rotated.y = 0f;
        return rotated.sqrMagnitude > 0.0001f ? rotated.normalized : centerDir;
    }

    private void DrawChargeLine(bool visible)
    {
        if (chargeLine == null) return;

        if (!visible)
        {
            chargeLine.enabled = false;
            return;
        }

        Vector3 start = transform.position + Vector3.up * 0.1f;
        Vector3 end = start + chargeDirection * chargeDistance;

        chargeLine.enabled = true;
        chargeLine.positionCount = 2;
        chargeLine.SetPosition(0, start);
        chargeLine.SetPosition(1, end);
    }

    private Vector3 DirectionToPlayer()
    {
        if (playerTransform == null) return transform.forward;

        Vector3 d = playerTransform.position - transform.position;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
    }

    private float HorizontalDistanceToPlayer()
    {
        Vector3 d = playerTransform.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    private static float HorizontalDistanceSq(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private void FacePlayer()
    {
        FaceDirection(DirectionToPlayer());
    }

    private void FaceDirection(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    private void SetAgentStopped(bool stopped)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        if (stopped && !agent.isStopped) agent.ResetPath();
        agent.isStopped = stopped;
    }

    /// <summary>Hücum bitti: ajanı NavMesh üzerinde güvenle geri açar.</summary>
    private void RestoreAgent()
    {
        if (agent == null) return;

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 4f, NavMesh.AllAreas))
        {
            transform.position = hit.position;
        }

        agent.enabled = true;
        if (agent.isOnNavMesh) agent.ResetPath();
    }
}
