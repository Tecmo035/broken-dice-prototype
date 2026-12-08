using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Yan hasar türleri; her biri ayrı renkte ve küçük sayılarla gösterilir.</summary>
public enum SideDamageKind
{
    Blast,
    Chain,
    Burn
}

/// <summary>
/// Tüm "his" efektlerinin tek kapısı: hasar yazıları, parçacık patlamaları,
/// kamera sarsıntısı ve kritikteki kısa zaman yavaşlaması.
/// Prefab referansları burada bir kez bağlanır; zar ve düşmanlar sadece haber verir.
/// </summary>
public class Fx : MonoBehaviour
{
    /// <summary>Sahnedeki tek Fx örneği. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static Fx Instance { get; private set; }

    [Header("Prefablar")]
    [SerializeField, Tooltip("Dünyada süzülen hasar yazısı prefabı.")]
    private GameObject damageTextPrefab;
    [SerializeField, Tooltip("Normal vuruş parçacık patlaması.")]
    private GameObject hitBurstPrefab;
    [SerializeField, Tooltip("Kritik vuruş parçacık patlaması.")]
    private GameObject critBurstPrefab;
    [SerializeField, Tooltip("Düşman ölüm parçacık patlaması.")]
    private GameObject deathBurstPrefab;
    [SerializeField, Tooltip("Yanma alevi (döngülü, düşmana bağlanır).")]
    private GameObject burnFlamePrefab;
    [SerializeField, Tooltip("Patlama buff'ının patlaması.")]
    private GameObject blastBurstPrefab;
    [SerializeField, Tooltip("Boss ölümünün büyük patlaması.")]
    private GameObject bossDeathPrefab;
    [SerializeField, Tooltip("Sandık belirme efekti.")]
    private GameObject chestAppearPrefab;
    [SerializeField, Tooltip("Yere saçılıp oyuncuya çekilen altın Kader Kırıntısı kristali prefabı.")]
    private GameObject shardDropPrefab;

    [Header("Referanslar")]
    [SerializeField, Tooltip("Sarsıntı uygulanacak izometrik kamera. Boş ise otomatik bulunur.")]
    private IsometricCamera targetCamera;
    [SerializeField, Tooltip("Saçılan Kırıntı kristallerinin çekileceği oyuncu (boşsa Awake'te bulunur).")]
    private Transform playerTransform;

    [Header("Hasar Yazısı")]
    [SerializeField, Tooltip("Normal vuruş hasar rengi (beyaz).")]
    private Color hitDamageColor = Color.white;
    [SerializeField, Tooltip("Kritik vuruş hasar rengi (altın #F2B84B).")]
    private Color critDamageColor = new Color(242f / 255f, 184f / 255f, 75f / 255f, 1f);
    [SerializeField, Tooltip("Kombo etiketi (ÇİFT / SERİ / ÜÇLÜ) rengi (altın #F2B84B).")]
    private Color comboTextColor = new Color(242f / 255f, 184f / 255f, 75f / 255f, 1f);
    [SerializeField, Tooltip("Normal vuruş hasar yazısı büyüklüğü.")]
    private float hitTextSize = 1.2f;
    [SerializeField, Tooltip("Kritik vuruş hasar yazısı büyüklüğü.")]
    private float critTextSize = 1.75f;
    [SerializeField, Tooltip("Kombo (ÇİFT / SERİ / ÜÇLÜ) yazısı büyüklüğü.")]
    private float comboTextSize = 1.45f;
    [SerializeField, Tooltip("Yazının çıkacağı dikey kayma.")]
    private float textHeightOffset = 0.45f;

    [Header("Hasar Yazısı Dağılım ve Havuz")]
    [SerializeField, Tooltip("Aynı bölgede art arda çıkan yazıların kademeli ofset penceresi (saniye).")]
    private float staggerWindow = 0.45f;
    [SerializeField, Tooltip("Aynı küme sayılacak yarıçap (birim).")]
    private float staggerClusterRadius = 1.6f;
    [SerializeField, Tooltip("Kademeli yatay ayrışma adımı (birim).")]
    private float staggerHorizontalStep = 0.42f;
    [SerializeField, Tooltip("Kademeli dikey yükselme adımı (birim).")]
    private float staggerVerticalStep = 0.28f;
    [SerializeField, Tooltip("Her yeni hasar sayısına eklenen hafif rastgele yatay dağılım (birim).")]
    private float randomHorizontalJitter = 0.22f;
    [SerializeField, Tooltip("Yükselirken yana açılma hızı (birim/saniye).")]
    private float horizontalDriftSpeed = 0.55f;
    [SerializeField, Tooltip("Kombo yazısının hasar sayısına göre dikey ek yüksekliği (birim).")]
    private float comboHeightOffset = 0.68f;
    [SerializeField, Tooltip("Kombo yazısının hasar sayısına göre yatay kayması (birim).")]
    private float comboSideOffset = 0.55f;
    [SerializeField, Tooltip("Başlangıçta önceden hazırlanacak hasar yazısı havuz boyutu.")]
    private int damageTextPoolInitial = 24;
    [SerializeField, Tooltip("Havuzda tutulacak en fazla pasif hasar yazısı sayısı.")]
    private int damageTextPoolMax = 64;

    [Header("Yan Hasar Yazıları")]
    [SerializeField, Tooltip("Patlama hasarı rengi.")]
    private Color blastDamageColor = new Color(1f, 0.72f, 0.3f);
    [SerializeField, Tooltip("Zincir hasarı rengi.")]
    private Color chainDamageColor = new Color(0.45f, 0.95f, 1f);
    [SerializeField, Tooltip("Yanma hasarı rengi.")]
    private Color burnDamageColor = new Color(1f, 0.5f, 0.12f);
    [SerializeField, Tooltip("Yan hasar yazısı büyüklüğü (ana hasardan küçük).")]
    private float sideTextSize = 0.78f;

    [Header("Kader Kırıntısı Yazısı")]
    [SerializeField, Tooltip("Kader Kırıntısı kazanım yazısı rengi (#F2B84B altın).")]
    private Color shardTextColor = new Color(242f / 255f, 184f / 255f, 75f / 255f, 1f);
    [SerializeField, Tooltip("Kader Kırıntısı kazanım yazısı büyüklüğü.")]
    private float shardTextSize = 1.1f;

    [Header("Oyuncu Hasarı")]
    [SerializeField, Tooltip("Oyuncu hasar alınca kamera sarsıntı şiddeti.")]
    private float hurtShake = 0.3f;
    [SerializeField, Tooltip("Oyuncu hasar alınca sarsıntı süresi (saniye).")]
    private float hurtShakeTime = 0.2f;

    [Header("Boss Ölümü")]
    [SerializeField, Tooltip("Boss ölümünde kamera sarsıntı şiddeti.")]
    private float bossDeathShake = 1.1f;
    [SerializeField, Tooltip("Boss ölümünde sarsıntı süresi (saniye).")]
    private float bossDeathShakeTime = 0.7f;

    private struct SpawnCluster
    {
        public Vector3 Position;
        public float LastTime;
        public int Count;
    }

    private readonly Queue<DamageText> damageTextPool = new Queue<DamageText>(32);
    private readonly Queue<KirintiParcaEfekti> shardDropPool = new Queue<KirintiParcaEfekti>(16);
    private readonly List<SpawnCluster> recentSpawns = new List<SpawnCluster>(16);
    private Transform damageTextPoolRoot;
    private Transform shardDropPoolRoot;
    private Transform cameraTransform;
    private System.Action<DamageText> releaseDamageTextAction;
    private System.Action<KirintiParcaEfekti> releaseShardDropAction;
    private Coroutine hitStopRoutine;

    private const int ShardDropPoolMax = 24;

    private void Awake()
    {
        Instance = this;
        releaseDamageTextAction = ReleaseDamageText;
        releaseShardDropAction = ReleaseShardDrop;

        // Önceki oyundan takılı kalmış bir zaman yavaşlaması olmasın.
        GamePause.ForceResume();

        if (targetCamera == null) targetCamera = FindFirstObjectByType<IsometricCamera>();
        if (targetCamera != null && targetCamera.Cam != null) cameraTransform = targetCamera.Cam.transform;
        if (playerTransform == null)
        {
            PlayerController p = FindFirstObjectByType<PlayerController>();
            if (p != null) playerTransform = p.transform;
        }

        // Eski sahnede VfxHavuzu henüz kurulmadıysa çalışma zamanında güvenli olarak üret.
        if (VfxHavuzu.Instance == null && FindFirstObjectByType<VfxHavuzu>() == null)
        {
            new GameObject("VfxHavuzu").AddComponent<VfxHavuzu>();
        }

        WarmupDamageTextPool();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        damageTextPool.Clear();
        shardDropPool.Clear();
        recentSpawns.Clear();
        GamePause.ForceResume();
    }

    // --- Yazılar ---------------------------------------------------------

    /// <summary>
    /// Vuruşun ana hasar sayısı: normalde beyaz, kritikte altın (#F2B84B) ve büyük.
    /// </summary>
    public void ShowHitDamage(Vector3 position, int amount, bool crit)
    {
        ShowHitDamage(position, amount, crit, null);
    }

    /// <summary>
    /// Vuruşun ana hasar sayısını ve varsa kombo etiketini (ÇİFT / SERİ / ÜÇLÜ)
    /// üst üste binmeden, havuzlanmış 3B TMP yazılarıyla gösterir.
    /// </summary>
    public void ShowHitDamage(Vector3 position, int amount, bool crit, string comboLabel)
    {
        Vector3 spawnedPos = SpawnPooledText(
            position,
            "-" + amount,
            crit ? critDamageColor : hitDamageColor,
            crit ? critTextSize : hitTextSize,
            true);

        if (!string.IsNullOrEmpty(comboLabel))
        {
            Vector3 right = CameraRight();
            float sideSign = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            Vector3 comboPos = spawnedPos + Vector3.up * comboHeightOffset + right * (comboSideOffset * sideSign);
            Vector3 comboDrift = right * (horizontalDriftSpeed * 0.65f * sideSign);
            SpawnPooledTextExact(comboPos, comboLabel, comboTextColor, comboTextSize, comboDrift);
        }
    }

    /// <summary>Patlama, Zincir ve yanma gibi yan hasarlar: ayrı renk, küçük sayı.</summary>
    public void ShowSideDamage(Vector3 position, int amount, SideDamageKind kind)
    {
        Color color;
        switch (kind)
        {
            case SideDamageKind.Blast: color = blastDamageColor; break;
            case SideDamageKind.Chain: color = chainDamageColor; break;
            default: color = burnDamageColor; break;
        }

        ShowText(position, "-" + amount, color, sideTextSize);
    }

    /// <summary>Geriye dönük uyumluluk: ana hasar yazısı.</summary>
    public void ShowDamage(Vector3 position, int amount, bool crit)
    {
        ShowHitDamage(position, amount, crit, null);
    }

    /// <summary>Dünyada serbest yazı (ör. "1 — tekrar!" ya da "ETKİSİZ"); havuzdan ve çakışmasız çıkar.</summary>
    public void ShowText(Vector3 position, string value, Color color, float size)
    {
        SpawnPooledText(position, value, color, size, true);
    }

    private Vector3 SpawnPooledText(Vector3 position, string value, Color color, float size, bool applyStagger)
    {
        Vector3 basePos = position + Vector3.up * textHeightOffset;
        Vector3 drift = Vector3.zero;

        if (applyStagger)
        {
            basePos += ComputeNonOverlappingOffset(basePos, out drift);
        }

        SpawnPooledTextExact(basePos, value, color, size, drift);
        return basePos;
    }

    private void SpawnPooledTextExact(Vector3 worldPos, string value, Color color, float size, Vector3 drift)
    {
        DamageText text = AcquireDamageText(worldPos);
        if (text == null) return;

        text.Setup(value, color, size, drift, releaseDamageTextAction);
    }

    private void WarmupDamageTextPool()
    {
        if (damageTextPrefab == null) return;

        EnsurePoolRoot();
        int initial = Mathf.Clamp(damageTextPoolInitial, 0, Mathf.Max(1, damageTextPoolMax));
        for (int i = 0; i < initial; i++)
        {
            DamageText created = CreatePooledInstance();
            if (created == null) break;
            created.gameObject.SetActive(false);
            damageTextPool.Enqueue(created);
        }
    }

    private void EnsurePoolRoot()
    {
        if (damageTextPoolRoot != null) return;
        GameObject rootGo = new GameObject("HasarYazisiHavuzu");
        rootGo.transform.SetParent(transform, false);
        damageTextPoolRoot = rootGo.transform;
    }

    private DamageText AcquireDamageText(Vector3 worldPos)
    {
        if (damageTextPrefab == null) return null;

        DamageText item = null;
        while (damageTextPool.Count > 0)
        {
            DamageText candidate = damageTextPool.Dequeue();
            if (candidate != null)
            {
                item = candidate;
                break;
            }
        }

        if (item == null)
        {
            item = CreatePooledInstance();
            if (item == null) return null;
        }

        Transform t = item.transform;
        t.SetParent(null, false);
        t.position = worldPos;
        t.rotation = Quaternion.identity;
        item.gameObject.SetActive(true);
        return item;
    }

    private DamageText CreatePooledInstance()
    {
        EnsurePoolRoot();
        GameObject go = Instantiate(damageTextPrefab, damageTextPoolRoot);
        if (!go.TryGetComponent(out DamageText text))
        {
            text = go.AddComponent<DamageText>();
        }
        return text;
    }

    private void ReleaseDamageText(DamageText item)
    {
        if (item == null) return;

        if (damageTextPool.Count >= Mathf.Max(1, damageTextPoolMax))
        {
            Destroy(item.gameObject);
            return;
        }

        EnsurePoolRoot();
        item.gameObject.SetActive(false);
        item.transform.SetParent(damageTextPoolRoot, false);
        damageTextPool.Enqueue(item);
    }

    /// <summary>
    /// Aynı konumda art arda doğan hasar sayılarının üst üste binmemesi için
    /// kademeli yatay/dikey ofset ve hafif rastgele dağılım hesaplar.
    /// </summary>
    private Vector3 ComputeNonOverlappingOffset(Vector3 position, out Vector3 drift)
    {
        float now = Time.unscaledTime;
        float window = Mathf.Max(0.05f, staggerWindow);
        float radiusSqr = staggerClusterRadius * staggerClusterRadius;

        int matchIndex = -1;
        for (int i = recentSpawns.Count - 1; i >= 0; i--)
        {
            SpawnCluster slot = recentSpawns[i];
            if ((now - slot.LastTime) > window)
            {
                recentSpawns.RemoveAt(i);
                continue;
            }

            if (matchIndex < 0 && (slot.Position - position).sqrMagnitude <= radiusSqr)
            {
                matchIndex = i;
            }
        }

        int slotIndex;
        if (matchIndex >= 0)
        {
            SpawnCluster slot = recentSpawns[matchIndex];
            slotIndex = slot.Count;
            slot.Count++;
            slot.LastTime = now;
            slot.Position = position;
            recentSpawns[matchIndex] = slot;
        }
        else
        {
            slotIndex = 0;
            recentSpawns.Add(new SpawnCluster
            {
                Position = position,
                LastTime = now,
                Count = 1
            });
        }

        Vector3 right = CameraRight();
        Vector3 forward = Vector3.Cross(right, Vector3.up).normalized;

        // Kademeli sağ-sol dağılım (0, +1, -1, +2, -2, ...) + hafif rastgele yatay sapma.
        int ring = (slotIndex + 1) / 2;
        float sideSign = (slotIndex % 2 == 1) ? 1f : -1f;
        float lateral = (slotIndex == 0 ? 0f : sideSign * ring * staggerHorizontalStep)
                        + UnityEngine.Random.Range(-randomHorizontalJitter, randomHorizontalJitter);
        float vertical = (slotIndex % 4) * staggerVerticalStep;
        float depthJitter = UnityEngine.Random.Range(-randomHorizontalJitter * 0.5f, randomHorizontalJitter * 0.5f);

        float driftSign = slotIndex == 0
            ? (UnityEngine.Random.value < 0.5f ? 1f : -1f)
            : sideSign;
        drift = right * (driftSign * horizontalDriftSpeed * UnityEngine.Random.Range(0.55f, 1.15f));

        return right * lateral + Vector3.up * vertical + forward * depthJitter;
    }

    private Vector3 CameraRight()
    {
        if (cameraTransform == null)
        {
            Camera cam = targetCamera != null && targetCamera.Cam != null ? targetCamera.Cam : Camera.main;
            if (cam != null) cameraTransform = cam.transform;
        }

        if (cameraTransform == null) return Vector3.right;

        Vector3 right = cameraTransform.right;
        right.y = 0f;
        return right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;
    }

    /// <summary>Ölüm/ödül noktasında altın renkli (#E8B84A) "+N" yazısı ve altın Kırıntı kristalleri çıkarır.</summary>
    public static void ShardText(Vector3 at, int amount)
    {
        if (Instance == null || amount <= 0) return;
        Instance.ShowText(at, "+" + amount, Instance.shardTextColor, Instance.shardTextSize);
        Instance.SpawnShardDrops(at, amount);
    }

    private void SpawnShardDrops(Vector3 at, int amount)
    {
        int count = Mathf.Clamp(amount >= 20 ? 4 : (amount >= 10 ? 3 : (amount >= 4 ? 2 : 1)), 1, 4);

        if (shardDropPrefab == null)
        {
            if (VfxHavuzu.Instance != null) VfxHavuzu.Instance.OynatKirintiHudUcus(at, count * 2);
            AudioManager.Cal(SesId.KirintiToplama, at);
            return;
        }

        float baseAngle = Random.Range(0f, 360f);

        for (int i = 0; i < count; i++)
        {
            float angle = (baseAngle + (360f / count) * i + Random.Range(-22f, 22f)) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float dist = Random.Range(0.75f, 1.45f);

            KirintiParcaEfekti efekt = AcquireShardDrop(at);
            if (efekt != null)
            {
                efekt.Baslat(at, dir, dist, playerTransform, releaseShardDropAction);
            }
        }
    }

    private void EnsureShardDropPoolRoot()
    {
        if (shardDropPoolRoot != null) return;
        GameObject rootGo = new GameObject("KirintiParcaHavuzu");
        rootGo.transform.SetParent(transform, false);
        shardDropPoolRoot = rootGo.transform;
    }

    private KirintiParcaEfekti AcquireShardDrop(Vector3 at)
    {
        KirintiParcaEfekti item = null;
        while (shardDropPool.Count > 0)
        {
            KirintiParcaEfekti candidate = shardDropPool.Dequeue();
            if (candidate != null)
            {
                item = candidate;
                break;
            }
        }

        if (item == null)
        {
            EnsureShardDropPoolRoot();
            GameObject go = Instantiate(shardDropPrefab, shardDropPoolRoot);
            if (!go.TryGetComponent(out item))
            {
                Destroy(go);
                return null;
            }
        }

        Transform t = item.transform;
        t.SetParent(null, false);
        t.SetPositionAndRotation(at, Quaternion.identity);
        item.gameObject.SetActive(true);
        return item;
    }

    private void ReleaseShardDrop(KirintiParcaEfekti item)
    {
        if (item == null) return;

        if (shardDropPool.Count >= ShardDropPoolMax)
        {
            Destroy(item.gameObject);
            return;
        }

        EnsureShardDropPoolRoot();
        item.gameObject.SetActive(false);
        item.transform.SetParent(shardDropPoolRoot, false);
        shardDropPool.Enqueue(item);
    }

    // --- Parçacıklar -----------------------------------------------------

    /// <summary>Zar sonucu belirlendiğinde ya da bir şey çarptığında çıkan kıvılcım.</summary>
    public void HitBurst(Vector3 position, bool crit)
    {
        GameObject prefab = crit ? critBurstPrefab : hitBurstPrefab;
        Spawn(prefab, position, null);
    }

    /// <summary>Düşman öldüğünde çıkan küçük patlama; düşmanın rengini alır.</summary>
    public void DeathBurst(Vector3 position, Color color)
    {
        Spawn(deathBurstPrefab, position, color);
    }

    /// <summary>Boss ölümünün büyük patlaması.</summary>
    public void BossDeath(Vector3 position, Color color)
    {
        GameObject prefab = bossDeathPrefab != null ? bossDeathPrefab : critBurstPrefab;
        Spawn(prefab, position, color);

        ShakeCamera(bossDeathShake, bossDeathShakeTime);
    }

    /// <summary>Oda temizlenince sandığın belirme efekti.</summary>
    public void ChestAppear(Vector3 position)
    {
        GameObject prefab = chestAppearPrefab != null ? chestAppearPrefab : hitBurstPrefab;
        Spawn(prefab, position + Vector3.up * 0.3f, new Color(1f, 0.85f, 0.4f));
    }

    /// <summary>Patlama buff'ının patlaması. Yarıçap görsel ölçeğe yansıtılır.</summary>
    public void BlastBurst(Vector3 position, float radius)
    {
        if (blastBurstPrefab == null) return;

        GameObject go = Instantiate(blastBurstPrefab, position, Quaternion.identity);
        go.transform.localScale = Vector3.one * Mathf.Max(0.2f, radius / 3f);
    }

    /// <summary>
    /// Yanan düşmanın üzerine bağlanan döngülü alev. Yanma bitince çağıran
    /// nesne döndürülen örneği yok eder.
    /// </summary>
    public GameObject SpawnFlame(Transform parent, Vector3 localOffset)
    {
        if (burnFlamePrefab == null || parent == null) return null;

        GameObject go = Instantiate(burnFlamePrefab, parent);
        go.transform.localPosition = localOffset;
        go.transform.localRotation = Quaternion.identity;
        return go;
    }

    // --- Kamera ve zaman -------------------------------------------------

    /// <summary>Oyuncu hasar aldığında: kamera sarsıntısı ve ekran kenarı kırmızı parlaması.</summary>
    public void PlayerHurt()
    {
        ShakeCamera(hurtShake, hurtShakeTime);
        if (PrototipHud.Instance != null) PrototipHud.Instance.FlashHurt();
    }

    public void ShakeCamera(float amplitude, float duration)
    {
        if (targetCamera == null) targetCamera = FindFirstObjectByType<IsometricCamera>();
        if (targetCamera != null) targetCamera.Sars(amplitude, duration);
    }

    /// <summary>Kritikte ve boss ölümünde kısa zaman yavaşlaması (hit-stop).</summary>
    public void HitStop(float scale, float duration)
    {
        if (duration <= 0f) return;

        // Sandık ya da NPC paneli oyunu durdurmuşsa hit-stop hiç başlamaz.
        if (GamePause.Paused) return;

        if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
        hitStopRoutine = StartCoroutine(HitStopRoutine(scale, duration));
    }

    private IEnumerator HitStopRoutine(float scale, float duration)
    {
        Time.timeScale = Mathf.Clamp(scale, 0.01f, 1f);
        yield return new WaitForSecondsRealtime(duration);

        // Bu arada oyun duraklatıldıysa timeScale'e dokunmuyoruz; yoksa panel
        // açıkken oyun kendiliğinden devam ederdi.
        if (!GamePause.Paused) Time.timeScale = GamePause.UnpausedTimeScale;
        hitStopRoutine = null;
    }

    private void Spawn(GameObject prefab, Vector3 position, Color? color)
    {
        if (prefab == null) return;

        GameObject go = Instantiate(prefab, position, Quaternion.identity);
        if (color.HasValue && go.TryGetComponent(out OneShotParticle burst)) burst.SetColor(color.Value);
    }
}
