using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// <summary>
/// Mermi atan düşman: oyuncuyla tercih edilen mesafe aralığını korumaya çalışır,
/// düzenli aralıklarla yerdeki uyarı çizgisinin (Single/Spread) ardından kilitli yöne
/// mermi atar. Veri atanmamışsa eski tekli atış davranışını korur.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(EnemyHealth))]
public class ShooterEnemy : MonoBehaviour
{
    [Header("Veri")]
    [SerializeField, Tooltip("Düşman tür verisi. Boş bırakılırsa aşağıdaki yerel değerler kullanılır.")]
    private EnemyData data;

    [Header("Hareket")]
    [SerializeField, Tooltip("Yürüme hızı (birim/saniye).")]
    private float moveSpeed = 3f;
    [SerializeField, Tooltip("Oyuncuya bundan yakınsa geri çekilir (birim).")]
    private float minDistance = 7f;
    [SerializeField, Tooltip("Oyuncuya bundan uzaksa yaklaşır (birim).")]
    private float maxDistance = 10f;
    [SerializeField, Tooltip("Veri dosyasındaki tercih edilen mesafe etrafındaki durma toleransı (birim).")]
    private float preferredRangeTolerance = 1.5f;
    [SerializeField, Tooltip("Geri çekilme alt sınır tabanı (birim).")]
    private float minPreferredFloor = 0.5f;
    [SerializeField, Tooltip("Geri çekilirken bir seferde denenen kaçış mesafesi (birim).")]
    private float retreatStep = 3.5f;

    [Header("Ateş")]
    [SerializeField, Tooltip("İki atış arasındaki süre (saniye).")]
    private float fireInterval = 2f;
    [SerializeField, Tooltip("Atıştan önceki hazırlık işareti süresi (saniye).")]
    private float telegraphDuration = 0.3f;
    [SerializeField, Tooltip("Başlangıç atış gecikmesi için bekleme süresi oranı.")]
    private float initialFireDelayRatio = 0.5f;
    [SerializeField, Tooltip("Elit düşmanlarda hazırlık süresi çarpanı (0.8 = %20 kısa).")]
    private float eliteTelegraphMultiplier = 0.8f;
    [SerializeField, Tooltip("Merminin çıkış yüksekliği (göğüs hizası, birim).")]
    private float muzzleHeight = 1.2f;
    [SerializeField, Tooltip("Merminin gövdeden ileri çıkış kayması (birim).")]
    private float muzzleForward = 0.9f;

    [Header("Uyarı Çizgisi")]
    [SerializeField, Tooltip("Tekli atış uyarı çizgisi genişliği (birim).")]
    private float singleTelegraphWidth = 0.5f;
    [SerializeField, Tooltip("Yelpaze (Spread) atışı uyarı çizgisi genişliği (birim).")]
    private float spreadTelegraphWidth = 0.25f;
    [SerializeField, Tooltip("Uyarı çizgisi uzunluğu (birim).")]
    private float telegraphLength = 10f;

    [Header("Süzülme (Spread)")]
    [SerializeField, Tooltip("Yelpaze türünde Model çocuğunun yerden temel süzülme yüksekliği (birim).")]
    private float hoverHeight = 1.2f;
    [SerializeField, Tooltip("Süzülme sinüs salınım genliği (birim).")]
    private float hoverAmplitude = 0.18f;
    [SerializeField, Tooltip("Süzülme sinüs salınım hızı (radyan/saniye).")]
    private float hoverFrequency = 2.6f;

    [Header("Mermi")]
    [SerializeField, Tooltip("Atılacak mermi prefabı.")]
    private GameObject projectilePrefab;
    [SerializeField, Tooltip("Mermi hızı (birim/saniye).")]
    private float projectileSpeed = 9f;
    [SerializeField, Tooltip("Mermi hasarı.")]
    private int projectileDamage = 1;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    private NavMeshAgent agent;
    private EnemyHealth health;
    private PlayerHealth playerHealth;
    private Transform playerTransform;
    private Transform modelTransform;
    private Vector3 modelBaseLocalPos;

    private readonly List<TelegraphIndicator> telegraphs = new List<TelegraphIndicator>();

    private float fireTimer;
    private float telegraphLeft = -1f;
    private Vector3 lockedAimDir = Vector3.forward;
    private float hoverPhase;

    /// <summary>Atış hazırlığı (telegraph) başladığında süreyi saniye cinsinden bildirir.</summary>
    public event Action<float> OnAttackWindupStarted;
    /// <summary>Atış anında tetiklenir.</summary>
    public event Action OnAttackExecuted;
    /// <summary>Atış hazırlığı iptal edildiğinde tetiklenir.</summary>
    public event Action OnAttackCancelled;

    /// <summary>Düşman şu anda atış hazırlığında mı?</summary>
    public bool IsWindingUp => telegraphLeft >= 0f;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<EnemyHealth>();

        modelTransform = transform.Find("Model");
        if (modelTransform != null) modelBaseLocalPos = modelTransform.localPosition;

        hoverPhase = Random.Range(0f, Mathf.PI * 2f);

        if (data != null)
        {
            // Can ayarı Awake'te yapılır ki DungeonRoom'un ScaleHealth çağrısı bunun üstüne çarpsın.
            health.SetMaxHealth(data.MaxHealth);
            if (data.ShardReward >= 0) health.SetShardReward(data.ShardReward);
            agent.speed = data.MoveSpeed;

            EnsureTelegraphIndicators(GetShotCount());
        }
    }

    private void OnEnable()
    {
        if (health != null) health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        if (health != null) health.OnDeath -= HandleDeath;
        CancelTelegraph();
    }

    private void OnDestroy()
    {
        for (int i = 0; i < telegraphs.Count; i++)
        {
            if (telegraphs[i] != null) Destroy(telegraphs[i].gameObject);
        }

        telegraphs.Clear();
    }

    private void Start()
    {
        agent.speed = data != null ? data.MoveSpeed : moveSpeed;
        // Dönüşü kendimiz yönetiyoruz; geri çekilirken de oyuncuya bakmalı.
        agent.updateRotation = false;

        fireTimer = Random.Range(0f, GetAttackCooldown() * initialFireDelayRatio);
        if (playerHealth == null) SetTarget(FindFirstObjectByType<PlayerHealth>());

        ApplyBodyColor();
        UpdateHover();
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
        if (health == null || !health.IsAlive) return;

        UpdateHover();

        if (health.IsStunned)
        {
            CancelTelegraph();
            StopAgent(true);
            return;
        }

        if (playerTransform == null) return;

        // Veri tabanlı uyarı sırasında yön ve konum kilitlenir; oyuncu çizgiyi görüp kaçabilir.
        if (telegraphLeft >= 0f && data != null)
        {
            StopAgent(true);
            FaceDirection(lockedAimDir);
        }
        else
        {
            FacePlayer();
            UpdatePositioning();
        }

        UpdateFiring();
    }

    /// <summary>Mesafe koruma: çok uzaksa yaklaş, çok yakınsa uzaklaş, aradaysa dur.</summary>
    private void UpdatePositioning()
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        float minDist = data != null
            ? Mathf.Max(minPreferredFloor, data.PreferredRange - preferredRangeTolerance)
            : minDistance;
        float maxDist = data != null
            ? data.PreferredRange + preferredRangeTolerance
            : maxDistance;

        float distance = HorizontalDistanceToPlayer();

        if (distance > maxDist)
        {
            agent.isStopped = false;
            agent.SetDestination(playerTransform.position);
            return;
        }

        if (distance < minDist)
        {
            Vector3 away = transform.position - playerTransform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) away = transform.forward;

            Vector3 goal = transform.position + away.normalized * retreatStep;
            if (NavMesh.SamplePosition(goal, out NavMeshHit hit, retreatStep, NavMesh.AllAreas))
            {
                agent.isStopped = false;
                agent.SetDestination(hit.position);
            }
            return;
        }

        StopAgent(true);
    }

    private void UpdateFiring()
    {
        // Hazırlık işareti sürüyor.
        if (telegraphLeft >= 0f)
        {
            telegraphLeft -= Time.deltaTime;
            if (telegraphLeft > 0f) return;

            telegraphLeft = -1f;
            HideTelegraphs();
            health.SetTelegraph(false);
            OnAttackExecuted?.Invoke();
            Fire();
            return;
        }

        fireTimer += Time.deltaTime;
        if (fireTimer < GetAttackCooldown()) return;

        fireTimer = 0f;
        BeginTelegraph();
    }

    private void BeginTelegraph()
    {
        lockedAimDir = DirectionToPlayer();

        float duration = GetTelegraphDuration();
        telegraphLeft = duration;
        health.SetTelegraph(true);
        OnAttackWindupStarted?.Invoke(duration);

        if (data == null) return;

        StopAgent(true);
        FaceDirection(lockedAimDir);
        ShowTelegraphs(duration);
    }

    private void ShowTelegraphs(float duration)
    {
        int count = GetShotCount();
        bool isSpread = data.AttackKind == EnemyAttackKind.Spread;
        float width = isSpread ? spreadTelegraphWidth : singleTelegraphWidth;
        float spread = isSpread ? data.SpreadAngle : 0f;

        EnsureTelegraphIndicators(count);

        for (int i = 0; i < telegraphs.Count; i++)
        {
            TelegraphIndicator indicator = telegraphs[i];
            if (indicator == null) continue;

            if (i < count)
            {
                Vector3 shotDir = ComputeShotDirection(lockedAimDir, i, count, spread);
                indicator.ShowLine(transform.position, shotDir, telegraphLength, width, duration, data.TelegraphColor);
            }
            else
            {
                indicator.Hide();
            }
        }
    }

    private void Fire()
    {
        if (projectilePrefab == null) return;

        if (data == null)
        {
            if (playerTransform == null) return;
            SpawnProjectile(DirectionToPlayer(), projectileSpeed);
            return;
        }

        int count = GetShotCount();
        bool isSpread = data.AttackKind == EnemyAttackKind.Spread;
        float spread = isSpread ? data.SpreadAngle : 0f;
        float speed = data.ProjectileSpeed;

        for (int i = 0; i < count; i++)
        {
            Vector3 shotDir = ComputeShotDirection(lockedAimDir, i, count, spread);
            SpawnProjectile(shotDir, speed);
        }
    }

    private void SpawnProjectile(Vector3 dir, float speed)
    {
        Vector3 muzzle = transform.position + Vector3.up * muzzleHeight + dir * muzzleForward;

        GameObject go = Instantiate(projectilePrefab, muzzle, Quaternion.LookRotation(dir, Vector3.up));
        if (go.TryGetComponent(out EnemyProjectile projectile)) projectile.Setup(dir, speed, projectileDamage);
    }

    /// <summary>Spread türünde yalnızca Model çocuğunu yerden yukarıda hafifçe süzülüyormuş gibi oynatır.</summary>
    private void UpdateHover()
    {
        if (modelTransform == null || data == null || data.AttackKind != EnemyAttackKind.Spread) return;

        float offsetY = hoverHeight + Mathf.Sin(Time.time * hoverFrequency + hoverPhase) * hoverAmplitude;
        Vector3 pos = modelBaseLocalPos;
        pos.y = modelBaseLocalPos.y + offsetY;
        modelTransform.localPosition = pos;
    }

    /// <summary>Model altındaki görsellere veri dosyasındaki gövde rengini uygular.</summary>
    private void ApplyBodyColor()
    {
        if (data == null || modelTransform == null || data.BodyColor.a <= 0f) return;

        Renderer[] renderers = modelTransform.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            Material[] mats = r.materials;
            for (int j = 0; j < mats.Length; j++)
            {
                Material m = mats[j];
                if (m == null) continue;
                // Palet dokulu Toon malzemelerde gövde rengi dokudan gelir; üstüne boyama yapılmaz.
                if (m.shader != null && m.shader.name.StartsWith("BrokenDice/", StringComparison.Ordinal)) continue;

                if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, data.BodyColor);
                if (m.HasProperty(LegacyColorId)) m.SetColor(LegacyColorId, data.BodyColor);
            }
        }
    }

    private void EnsureTelegraphIndicators(int count)
    {
        while (telegraphs.Count < count)
        {
            // Ebeveynsiz ayrı nesne: dünya uzayında sabit kalır ve düşmanın renk dizisine karışmaz.
            GameObject indicatorGo = new GameObject(name + "_Uyari_" + telegraphs.Count);
            TelegraphIndicator indicator = indicatorGo.AddComponent<TelegraphIndicator>();
            indicator.Hide();
            telegraphs.Add(indicator);
        }
    }

    private void HideTelegraphs()
    {
        for (int i = 0; i < telegraphs.Count; i++)
        {
            if (telegraphs[i] != null) telegraphs[i].Hide();
        }
    }

    private void CancelTelegraph()
    {
        if (telegraphLeft >= 0f)
        {
            telegraphLeft = -1f;
            if (health != null && health.IsAlive) health.SetTelegraph(false);
            OnAttackCancelled?.Invoke();
        }

        HideTelegraphs();
    }

    private void HandleDeath(EnemyHealth _)
    {
        telegraphLeft = -1f;
        HideTelegraphs();
    }

    private int GetShotCount()
    {
        if (data == null || data.AttackKind != EnemyAttackKind.Spread) return 1;
        return Mathf.Max(1, data.ProjectileCount);
    }

    private float GetAttackCooldown()
    {
        return data != null ? data.AttackCooldown : fireInterval;
    }

    private float GetTelegraphDuration()
    {
        float baseTime = data != null ? data.TelegraphTime : telegraphDuration;
        if (health != null && health.IsElite) baseTime *= eliteTelegraphMultiplier;
        return Mathf.Max(0.05f, baseTime);
    }

    private static Vector3 ComputeShotDirection(Vector3 centerDir, int index, int count, float spreadAngle)
    {
        if (count <= 1 || Mathf.Approximately(spreadAngle, 0f)) return centerDir;

        float t = (float)index / (count - 1);
        float angle = Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, t);
        Vector3 rotated = Quaternion.AngleAxis(angle, Vector3.up) * centerDir;
        rotated.y = 0f;
        return rotated.sqrMagnitude > 0.0001f ? rotated.normalized : centerDir;
    }

    private Vector3 DirectionToPlayer()
    {
        if (playerTransform == null) return transform.forward;

        Vector3 dir = playerTransform.position - transform.position;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
    }

    private float HorizontalDistanceToPlayer()
    {
        Vector3 d = playerTransform.position - transform.position;
        d.y = 0f;
        return d.magnitude;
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

    /// <summary>NavMesh üzerinde olmayan bir ajana komut vermek uyarı ürettiği için korumalı.</summary>
    private void StopAgent(bool stopped)
    {
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;
        if (stopped && !agent.isStopped) agent.ResetPath();
        agent.isStopped = stopped;
    }
}
