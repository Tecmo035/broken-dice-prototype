using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Yakın dövüş düşmanı: NavMeshAgent ile oyuncuyu kovalar, menzile girince
/// zemin uyarısı (Sweep koni veya Slam daire) gösterir ve dolum bitince vurur.
/// Veri varlığı atanmazsa yerel alanlarla eski davranış çalışır.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(EnemyHealth))]
public class ChaserEnemy : MonoBehaviour
{
    [Header("Veri")]
    [SerializeField, Tooltip("Düşman tanım verisi; boşsa aşağıdaki yerel alanlarla eski davranış çalışır.")]
    private EnemyData data;

    [Header("Hareket")]
    [SerializeField, Tooltip("Kovalama hızı (birim/saniye, veri yoksa kullanılır).")]
    private float moveSpeed = 3.4f;

    [Header("Saldırı (Yedek)")]
    [SerializeField, Tooltip("Bu mesafeye girince saldırı hazırlığı başlar (birim).")]
    private float attackRange = 1.6f;
    [SerializeField, Tooltip("Hazırlanma süresi (saniye). Bu sürede renk değişir.")]
    private float windupDuration = 0.4f;
    [SerializeField, Tooltip("Hazırlık bitince oyuncu bu mesafedeyse vuruş isabet eder (birim).")]
    private float attackReach = 2f;
    [SerializeField, Tooltip("Verilen hasar.")]
    private int damage = 1;
    [SerializeField, Tooltip("Saldırı sonrası bekleme (saniye).")]
    private float attackCooldown = 1f;

    [Header("Uyarı ve Efekt")]
    [SerializeField, Tooltip("Sweep (süpürme) menziline eklenen vuruş payı (birim).")]
    private float sweepRangeBonus = 0.4f;
    [SerializeField, Tooltip("Elit düşmanlarda uyarı süresi çarpanı (0.8 = %20 daha kısa).")]
    private float eliteTelegraphFactor = 0.8f;
    [SerializeField, Tooltip("Slam (ezme) vuruşunda kamera sarsıntı şiddeti.")]
    private float slamShakeAmplitude = 0.25f;
    [SerializeField, Tooltip("Slam (ezme) vuruşunda kamera sarsıntı süresi (saniye).")]
    private float slamShakeDuration = 0.16f;
    [SerializeField, Tooltip("Slam (ezme) vuruşundaki toz efektinin rengi.")]
    private Color slamDustColor = new Color(0.72f, 0.66f, 0.56f, 1f);

    private NavMeshAgent agent;
    private EnemyHealth health;
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private TelegraphIndicator telegraph;

    private float windupLeft = -1f;
    private float cooldownLeft;
    private Vector3 lockedDirection = Vector3.forward;
    private Vector3 lockedSweepOrigin;
    private Vector3 lockedSlamPoint;

    /// <summary>Saldırı hazırlığı (telegraph) başladığında süreyi saniye cinsinden bildirir.</summary>
    public event Action<float> OnAttackWindupStarted;
    /// <summary>Saldırı vuruş anında tetiklenir.</summary>
    public event Action OnAttackExecuted;
    /// <summary>Saldırı hazırlığı sersemleme veya ölümle iptal edilince tetiklenir.</summary>
    public event Action OnAttackCancelled;

    /// <summary>Düşman şu anda saldırı hazırlığında mı?</summary>
    public bool IsWindingUp => windupLeft >= 0f;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<EnemyHealth>();

        ApplyDataInAwake();
        CreateTelegraphIndicator();
    }

    private void Start()
    {
        agent.speed = data != null ? data.MoveSpeed : moveSpeed;
        if (playerHealth == null) SetTarget(FindFirstObjectByType<PlayerHealth>());
    }

    private void OnDisable()
    {
        CancelAttack();
    }

    private void OnDestroy()
    {
        if (telegraph != null)
        {
            Destroy(telegraph.gameObject);
            telegraph = null;
        }
    }

    /// <summary>Oda yöneticisi düşmanı doğurduğunda hedefi buradan verir.</summary>
    public void SetTarget(PlayerHealth target)
    {
        playerHealth = target;
        playerTransform = target != null ? target.transform : null;
    }

    private void Update()
    {
        if (GamePause.Paused) return;

        if (health == null || !health.IsAlive)
        {
            CancelAttack();
            return;
        }

        if (health.IsStunned)
        {
            CancelAttack();
            StopAgent(true);
            return;
        }

        if (playerTransform == null) return;

        if (cooldownLeft > 0f) cooldownLeft -= Time.deltaTime;

        float distance = HorizontalDistanceToPlayer();

        // Hazırlık sürüyor: yerinde dur, yönü koru, süre bitince vur.
        if (windupLeft >= 0f)
        {
            StopAgent(true);

            // Eski davranışta hedefe dönmeye devam eder; veriyle Sweep/Slam'de yön kilitlidir.
            if (data == null) FacePlayer();

            windupLeft -= Time.deltaTime;
            if (windupLeft > 0f) return;

            ExecuteAttack(distance);
            return;
        }

        float effectiveRange = data != null ? data.AttackRange : attackRange;

        // Menzile girdi ve bekleme bitti: saldırı hazırlığını başlat.
        if (distance <= effectiveRange && cooldownLeft <= 0f)
        {
            BeginAttack();
            return;
        }

        StopAgent(false);
        if (agent.enabled && agent.isOnNavMesh) agent.SetDestination(playerTransform.position);
    }

    private void ApplyDataInAwake()
    {
        if (data == null) return;

        if (agent != null) agent.speed = data.MoveSpeed;

        if (health != null)
        {
            // DungeonRoom ScaleHealth'i Instantiate sonrası çağırır; taban can Awake'te verilmeli.
            health.SetMaxHealth(data.MaxHealth);
            if (data.ShardReward >= 0) health.SetShardReward(data.ShardReward);
            if (data.BodyColor.a > 0.001f) health.SetBaseColor(data.BodyColor);
        }
    }

    private void CreateTelegraphIndicator()
    {
        GameObject go = new GameObject(name + "_Telegraph");
        telegraph = go.AddComponent<TelegraphIndicator>();
    }

    private void BeginAttack()
    {
        StopAgent(true);

        Vector3 toPlayer = playerTransform.position - transform.position;
        toPlayer.y = 0f;
        lockedDirection = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : transform.forward;
        transform.rotation = Quaternion.LookRotation(lockedDirection, Vector3.up);

        float baseDuration = data != null ? data.TelegraphTime : windupDuration;
        if (health.IsElite) baseDuration *= eliteTelegraphFactor;
        float duration = Mathf.Max(0.05f, baseDuration);

        windupLeft = duration;
        health.SetTelegraph(true);
        OnAttackWindupStarted?.Invoke(duration);

        if (data == null || telegraph == null) return;

        if (data.AttackKind == EnemyAttackKind.Slam)
        {
            // Slam: oyuncunun o anki konumu kilitlenir ve yerde daire uyarısı açılır.
            lockedSlamPoint = new Vector3(playerTransform.position.x, 0f, playerTransform.position.z);
            telegraph.ShowCircle(lockedSlamPoint, data.AoeRadius, duration, data.TelegraphColor);
        }
        else
        {
            // Sweep: kilitli yönde koni uyarısı açılır.
            lockedSweepOrigin = transform.position;
            float sweepRadius = data.AttackRange + sweepRangeBonus;
            telegraph.ShowCone(lockedSweepOrigin, lockedDirection, sweepRadius, data.SweepAngle, duration, data.TelegraphColor);
        }
    }

    private void ExecuteAttack(float currentDistance)
    {
        windupLeft = -1f;
        health.SetTelegraph(false);
        if (telegraph != null) telegraph.Hide();
        OnAttackExecuted?.Invoke();

        cooldownLeft = data != null ? data.AttackCooldown : attackCooldown;

        if (data == null)
        {
            if (currentDistance <= attackReach && playerHealth != null) playerHealth.TakeDamage(damage);
            return;
        }

        if (data.AttackKind == EnemyAttackKind.Slam)
        {
            ExecuteSlam();
        }
        else
        {
            ExecuteSweep();
        }
    }

    private void ExecuteSweep()
    {
        if (playerHealth == null || playerTransform == null) return;

        float sweepRadius = data.AttackRange + sweepRangeBonus;
        Vector3 toPlayer = playerTransform.position - lockedSweepOrigin;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;

        if (dist > sweepRadius) return;

        float halfAngle = data.SweepAngle * 0.5f;
        if (dist < 0.001f || Vector3.Angle(lockedDirection, toPlayer) <= halfAngle)
        {
            playerHealth.TakeDamage(1);
        }
    }

    private void ExecuteSlam()
    {
        if (Fx.Instance != null)
        {
            Fx.Instance.DeathBurst(lockedSlamPoint + Vector3.up * 0.25f, slamDustColor);
            Fx.Instance.ShakeCamera(slamShakeAmplitude, slamShakeDuration);
        }

        if (playerHealth == null || playerTransform == null) return;

        Vector3 delta = playerTransform.position - lockedSlamPoint;
        delta.y = 0f;

        if (delta.magnitude <= data.AoeRadius)
        {
            playerHealth.TakeDamage(1);
        }
    }

    private void CancelAttack()
    {
        if (windupLeft >= 0f)
        {
            windupLeft = -1f;
            if (health != null && health.IsAlive) health.SetTelegraph(false);
            OnAttackCancelled?.Invoke();
        }

        if (telegraph != null) telegraph.Hide();
    }

    private float HorizontalDistanceToPlayer()
    {
        Vector3 d = playerTransform.position - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    private void FacePlayer()
    {
        Vector3 d = playerTransform.position - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
    }

    /// <summary>NavMesh üzerinde olmayan bir ajana komut vermek uyarı ürettiği için korumalı.</summary>
    private void StopAgent(bool stopped)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
        if (stopped && !agent.isStopped) agent.ResetPath();
        agent.isStopped = stopped;
    }
}
