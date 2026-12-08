using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bir zindan odasının çalışma zamanı kurulum parametreleri.
/// </summary>
public class RoomSetup
{
    public RoomKind kind;
    public ChestKind chestKind;
    public int enemyCount;
    public float healthMultiplier = 1f;
    public GameObject meleePrefab, rangedPrefab, elitePrefab, bossPrefab;
    public float rangedRatio;
}

/// <summary>
/// Izgara tabanlı zindan odası. Oda türüne göre düşman, elit, boss veya tuzakları
/// etkinleştirir; temizlendiğinde belirlenen türde Kader Sandığı doğurur ve
/// açılan çıkış kapılarından hangisinin seçildiğini bildirir.
/// </summary>
public class DungeonRoom : MonoBehaviour
{
    [Header("Tanım")]
    [SerializeField, Tooltip("HUD ve mesajlarda görünecek oda adı.")]
    private string roomName = "Oda";
    [SerializeField, Tooltip("Bu oda düzeninin kullanılabileceği oda türleri (boşsa tüm türlere uygun).")]
    private RoomKind[] suitableKinds;
    [SerializeField, Tooltip("Bu oda örneğinin ait olduğu diyar indeksi (0 = Mahzen, 1 = Çürük Orman, -1 = tüm diyarlar).")]
    private int diyar = -1;

    [Header("Görsel ve Yaşam Döngüsü")]
    [SerializeField, Tooltip("Oda etkin değilken kapatılacak ortam, dekor, ışık ve sınır kökleri.")]
    private GameObject[] roomRoots;
    [SerializeField, Tooltip("Boş ve ödül odalarında rastgele belirebilecek Maskeli Yabancı bileşeni.")]
    private MaskeliYabanciGorunumu maskeliYabanci;

    [Header("Noktalar")]
    [SerializeField, Tooltip("Oyuncunun odaya giriş noktası.")]
    private Transform playerEntry;
    [SerializeField, Tooltip("Oda temizlenince sandığın belireceği nokta.")]
    private Transform chestSpawn;
    [SerializeField, Tooltip("Düşmanların doğabileceği noktalar.")]
    private Transform[] enemySpawns;
    [SerializeField, Tooltip("Boss veya elit düşmanın doğma noktası.")]
    private Transform bossSpawn;

    [Header("Kapılar ve Tuzaklar")]
    [SerializeField, Tooltip("Odanın çıkış kapıları (en fazla 2).")]
    private RoomDoor[] doors;
    [SerializeField, Tooltip("Odadaki diken tuzağı karoları.")]
    private TrapTile[] traps;

    [Header("Palet")]
    [SerializeField, Tooltip("Diyar zemin rengi uygulanacak görseller.")]
    private Renderer[] floorRenderers;
    [SerializeField, Tooltip("Diyar duvar/sütun rengi uygulanacak görseller.")]
    private Renderer[] wallRenderers;
    [SerializeField, Tooltip("Diyar ışık rengi uygulanacak oda ışıkları.")]
    private Light[] roomLights;

    [Header("Sandık ve Doğma Ayarları")]
    [SerializeField, Tooltip("Oda temizlenince belirecek sandık prefabı.")]
    private GameObject chestPrefab;
    [SerializeField, Tooltip("Aynı nokta tekrar kullanılırsa uygulanacak rastgele kayma yarıçapı (birim).")]
    private float spawnJitterRadius = 1.4f;
    [SerializeField, Tooltip("Özel elit prefabı yoksa yakın dövüş düşmanına uygulanacak boyut ölçeği.")]
    private float eliteFallbackScale = 1.5f;
    [SerializeField, Tooltip("Elit düşmanların ek can çarpanı.")]
    private float eliteHealthMultiplier = 3f;

    [Header("Kamera Sınırları")]
    [SerializeField, Tooltip("Odanın dünya uzayındaki kamera sınır kutusu (kurucu tarafından doldurulur).")]
    private Bounds roomBounds;
    [SerializeField, Tooltip("Kamera sınır kutusu kurucu tarafından tanımlandı mı?")]
    private bool hasRoomBounds;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    private readonly List<EnemyHealth> alive = new List<EnemyHealth>();
    private readonly List<BossEnemy> trackedBosses = new List<BossEnemy>();

    private MaterialPropertyBlock paletteBlock;
    private GameObject spawnedChest;
    private RoomKind currentKind = RoomKind.Combat;
    private ChestKind pendingChestKind = ChestKind.Lutuf;
    private Action[] doorPassHandlers;
    private Coroutine delayedClearRoutine;
    private bool active;
    private bool exitChosen;
    private bool legacyActivation;
    private bool fallbackBoundsComputed;
    private Bounds cachedFallbackBounds;
    private bool walkableBoundsResolved;
    private Bounds cachedWalkableBounds;

    public string RoomName => roomName;
    public int Realm => diyar;
    public RoomKind CurrentKind => currentKind;
    public RoomDoor[] Doors => doors;
    public RoomDoor Door => doors != null && doors.Length > 0 ? doors[0] : null;
    public Transform PlayerEntry => playerEntry != null ? playerEntry : transform;
    public Transform ChestSpawn => chestSpawn;
    public int AliveCount => alive.Count;
    public bool IsActive => active;
    public bool IsBossRoom => currentKind == RoomKind.BossArena;
    public bool HasRoomBounds => hasRoomBounds;
    public Bounds RoomBounds => TryGetBounds(out Bounds b) ? b : new Bounds(transform.position, new Vector3(30f, 4f, 26f));

    /// <summary>
    /// Odanın yürünebilir alanından türetilmiş kamera sınır kutusunu ve (varsa) bu odaya
    /// ait süzülmüş NavMesh üçgen köşelerini döner. Çalışma zamanında bir kez hesaplanıp
    /// önbelleğe alınır; Update içinde çağrılmaz.
    /// </summary>
    public bool TryGetWalkableBounds(Vector3[] navVertices, List<Vector3> outRoomVertices, out Bounds bounds)
    {
        if (outRoomVertices != null) outRoomVertices.Clear();

        if (!TryGetBounds(out Bounds baseBounds))
        {
            bounds = default;
            return false;
        }

        // Oda kutusunu eşik ve kenar payıyla hafifçe genişleterek sadece bu odanın NavMesh köşelerini süz.
        bool hasNav = navVertices != null && navVertices.Length > 0;
        if (hasNav && (outRoomVertices != null || !walkableBoundsResolved))
        {
            float minX = baseBounds.min.x - 3f;
            float maxX = baseBounds.max.x + 3f;
            float minZ = baseBounds.min.z - 3f;
            float maxZ = baseBounds.max.z + 3f;

            bool navFound = false;
            Bounds navBounds = default;

            for (int i = 0; i < navVertices.Length; i++)
            {
                Vector3 v = navVertices[i];
                if (v.x < minX || v.x > maxX || v.z < minZ || v.z > maxZ) continue;

                if (outRoomVertices != null) outRoomVertices.Add(v);

                if (!navFound)
                {
                    navBounds = new Bounds(new Vector3(v.x, 0f, v.z), new Vector3(1f, 4f, 1f));
                    navFound = true;
                }
                else
                {
                    navBounds.Encapsulate(new Vector3(v.x, 0f, v.z));
                }
            }

            if (!walkableBoundsResolved)
            {
                if (navFound)
                {
                    // NavMesh ajan yarıçapı payını geri ekleyip giriş/kapı noktalarını kapsa.
                    navBounds.Expand(new Vector3(1f, 0f, 1f));
                    if (playerEntry != null) navBounds.Encapsulate(playerEntry.position);
                    if (doors != null)
                    {
                        for (int d = 0; d < doors.Length; d++)
                        {
                            if (doors[d] != null) navBounds.Encapsulate(doors[d].transform.position);
                        }
                    }
                    cachedWalkableBounds = navBounds;
                }
                else
                {
                    cachedWalkableBounds = baseBounds;
                }
                walkableBoundsResolved = true;
            }
        }
        else if (!walkableBoundsResolved)
        {
            cachedWalkableBounds = baseBounds;
            walkableBoundsResolved = true;
        }

        bounds = cachedWalkableBounds;
        return bounds.size.x > 0.01f && bounds.size.z > 0.01f;
    }

    /// <summary>
    /// Odanın dünya uzayındaki kamera sınır kutusunu döner. Kurucu tarafından atanmadıysa
    /// sırasıyla zemin görsellerinden/çarpıştırıcılarından, yoksa odadaki giriş, sandık,
    /// doğma ve kapı noktalarından bir kez yedek bir sınır hesaplar.
    /// </summary>
    public bool TryGetBounds(out Bounds bounds)
    {
        if (hasRoomBounds && roomBounds.size.x > 0.01f && roomBounds.size.z > 0.01f)
        {
            bounds = roomBounds;
            return true;
        }

        if (!fallbackBoundsComputed)
        {
            fallbackBoundsComputed = true;
            Bounds b = new Bounds(transform.position, Vector3.zero);
            bool hasPoint = false;

            void IncludeBounds(Bounds part)
            {
                if (part.size.x <= 0.01f && part.size.z <= 0.01f) return;
                if (!hasPoint)
                {
                    b = part;
                    hasPoint = true;
                }
                else
                {
                    b.Encapsulate(part);
                }
            }

            void IncludePoint(Vector3 pt)
            {
                if (!hasPoint)
                {
                    b = new Bounds(pt, Vector3.one * 4f);
                    hasPoint = true;
                }
                else
                {
                    b.Encapsulate(pt);
                }
            }

            // 1) Öncelik: odanın zemin Renderer veya zemin MeshCollider sınırları.
            if (floorRenderers != null)
            {
                for (int i = 0; i < floorRenderers.Length; i++)
                {
                    if (floorRenderers[i] != null) IncludeBounds(floorRenderers[i].bounds);
                }
            }

            if (!hasPoint && roomRoots != null && roomRoots.Length > 0 && roomRoots[0] != null)
            {
                MeshCollider[] zeminColliderlar = roomRoots[0].GetComponentsInChildren<MeshCollider>(true);
                for (int i = 0; i < zeminColliderlar.Length; i++)
                {
                    if (zeminColliderlar[i] != null) IncludeBounds(zeminColliderlar[i].bounds);
                }
            }

            if (!hasPoint)
            {
                if (playerEntry != null) IncludePoint(playerEntry.position);
                if (chestSpawn != null) IncludePoint(chestSpawn.position);
                if (bossSpawn != null) IncludePoint(bossSpawn.position);

                if (enemySpawns != null)
                {
                    for (int i = 0; i < enemySpawns.Length; i++)
                    {
                        if (enemySpawns[i] != null) IncludePoint(enemySpawns[i].position);
                    }
                }

                if (doors != null)
                {
                    for (int i = 0; i < doors.Length; i++)
                    {
                        if (doors[i] != null) IncludePoint(doors[i].transform.position);
                    }
                }

                if (traps != null)
                {
                    for (int i = 0; i < traps.Length; i++)
                    {
                        if (traps[i] != null) IncludePoint(traps[i].transform.position);
                    }
                }

                if (hasPoint)
                {
                    b.Expand(new Vector3(6f, 2f, 6f));
                }
            }

            cachedFallbackBounds = hasPoint
                ? b
                : new Bounds(transform.position, new Vector3(30f, 4f, 26f));
        }

        bounds = cachedFallbackBounds;
        return bounds.size.x > 0.01f && bounds.size.z > 0.01f;
    }

    /// <summary>Oda temizlendiğinde bir kez tetiklenir.</summary>
    public event Action<DungeonRoom> OnCleared;

    /// <summary>Oyuncu açılan çıkış kapılarından birinden geçtiğinde (oda, kapı indeksi) ile tetiklenir.</summary>
    public event Action<DungeonRoom, int> OnExitChosen;

    private void OnDestroy()
    {
        UnsubscribeDoorExits();
        UnsubscribeTrackedBosses();

        for (int i = alive.Count - 1; i >= 0; i--)
        {
            if (alive[i] != null) alive[i].OnDeath -= HandleEnemyDeath;
        }
        alive.Clear();
    }

    /// <summary>Bu oda düzeninin verilen oda türüne uygun olup olmadığını döner (boşsa tüm türler).</summary>
    public bool Suits(RoomKind k)
    {
        if (suitableKinds == null || suitableKinds.Length == 0) return true;

        for (int i = 0; i < suitableKinds.Length; i++)
        {
            if (suitableKinds[i] == k) return true;
        }

        return false;
    }

    /// <summary>
    /// Odanın ortam, dekor, ışık, sınır ve kapı köklerini açar veya kapatır.
    /// Aktif olmayan odaların ışıkları ve efektleri kapatılarak performans korunur.
    /// </summary>
    public void SetRoomObjectsActive(bool on)
    {
        if (roomRoots != null)
        {
            for (int i = 0; i < roomRoots.Length; i++)
            {
                GameObject root = roomRoots[i];
                if (root != null && root != gameObject && root.activeSelf != on)
                {
                    root.SetActive(on);
                }
            }
        }

        if (doors != null)
        {
            for (int i = 0; i < doors.Length; i++)
            {
                RoomDoor d = doors[i];
                if (d != null && d.gameObject.activeSelf != on)
                {
                    d.gameObject.SetActive(on);
                }
            }
        }
    }

    /// <summary>
    /// Eski sürüm uyumluluğu: dövüş odası olarak canlandırır.
    /// </summary>
    public void Activate(PlayerHealth target, int extraEnemies)
    {
        RoomSetup setup = new RoomSetup
        {
            kind = RoomKind.Combat,
            chestKind = ChestKind.Lutuf,
            enemyCount = Mathf.Max(0, extraEnemies),
            healthMultiplier = 1f
        };

        Activate(target, setup);
        legacyActivation = true;
    }

    /// <summary>
    /// Odayı verilen kuruluma göre sıfırdan canlandırır: eski nesneleri siler,
    /// tüm kapıları kapatıp işaretlerini gizler, tuzakları ve düşmanları kurar.
    /// </summary>
    public void Activate(PlayerHealth target, RoomSetup setup)
    {
        DeactivateInternal(false);
        SetRoomObjectsActive(true);

        if (setup == null)
        {
            setup = new RoomSetup
            {
                kind = RoomKind.Empty,
                chestKind = ChestKind.Lutuf
            };
        }

        currentKind = setup.kind;
        pendingChestKind = setup.chestKind;
        active = true;
        exitChosen = false;

        Transform playerTransform = target != null ? target.transform : null;
        ResetDoors(playerTransform);
        SetTrapsActive(currentKind == RoomKind.Trap, true);
        if (maskeliYabanci != null) maskeliYabanci.OdaAcildi(currentKind, playerTransform);

        switch (currentKind)
        {
            case RoomKind.Combat:
                SpawnCombatEnemies(target, setup, Mathf.Max(0, setup.enemyCount));
                if (alive.Count == 0) ScheduleDelayedClear();
                break;

            case RoomKind.Elite:
                SpawnEliteEncounter(target, setup);
                if (alive.Count == 0) ScheduleDelayedClear();
                break;

            case RoomKind.BossArena:
                SpawnBossEncounter(target, setup);
                if (alive.Count == 0) ScheduleDelayedClear();
                break;

            case RoomKind.Empty:
            case RoomKind.Trap:
            case RoomKind.Reward:
                ScheduleDelayedClear();
                break;
        }
    }

    /// <summary>Odayı boşaltır: kalan düşmanları ve alınmamış sandığı yok eder, tuzak ve kapıları kapatır.</summary>
    public void Deactivate()
    {
        DeactivateInternal(true);
    }

    private void DeactivateInternal(bool hideRoomObjects)
    {
        active = false;
        exitChosen = false;
        legacyActivation = false;

        if (delayedClearRoutine != null)
        {
            StopCoroutine(delayedClearRoutine);
            delayedClearRoutine = null;
        }

        UnsubscribeDoorExits();
        UnsubscribeTrackedBosses();
        if (maskeliYabanci != null) maskeliYabanci.Gizle();
        SetTrapsActive(false);
        ResetDoors(null);

        if (spawnedChest != null)
        {
            Destroy(spawnedChest);
            spawnedChest = null;
        }

        for (int i = alive.Count - 1; i >= 0; i--)
        {
            EnemyHealth health = alive[i];
            if (health == null) continue;

            health.OnDeath -= HandleEnemyDeath;
            Destroy(health.gameObject);
        }

        alive.Clear();
        if (hideRoomObjects) SetRoomObjectsActive(false);
    }

    /// <summary>
    /// Verilen işaret dizisi uzunluğu kadar çıkış kapısını (doors[0], doors[1]) açar ve
    /// işaretlerini ayarlar (0=Lütuf, 1=Kırıntı, 2=Zar, 3=Sığınak). Diğer kapılar kapalı kalır.
    /// </summary>
    public void OpenExits(int[] signs)
    {
        UnsubscribeDoorExits();
        exitChosen = false;

        if (doors == null || doors.Length == 0) return;

        int openCount = signs != null ? Mathf.Min(signs.Length, doors.Length) : 0;
        doorPassHandlers = new Action[doors.Length];

        for (int i = 0; i < doors.Length; i++)
        {
            RoomDoor d = doors[i];
            if (d == null) continue;

            if (i < openCount)
            {
                d.SetSign(signs[i]);
                d.SetOpen(true);

                int doorIndex = i;
                Action handler = () => HandleDoorPassed(doorIndex);
                doorPassHandlers[i] = handler;
                d.OnPassed += handler;
            }
            else
            {
                d.SetOpen(false);
                d.SetSign(-1);
            }
        }
    }

    /// <summary>Diyar renk paletini zemin/duvar görsellerine ve oda ışıklarına uygular.</summary>
    public void ApplyPalette(Color floor, Color wall, Color light)
    {
        ApplyRendererColor(floorRenderers, floor);
        ApplyRendererColor(wallRenderers, wall);

        if (roomLights != null)
        {
            for (int i = 0; i < roomLights.Length; i++)
            {
                if (roomLights[i] != null) roomLights[i].color = light;
            }
        }
    }

    /// <summary>Odadaki kapı ve tuzak görsellerini aktif diyara (0=Mahzen, 1=Çürük Orman) çevirir.</summary>
    public void SetRealmVisuals(int realmIndex)
    {
        if (doors != null)
        {
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] != null) doors[i].SetRealm(realmIndex);
            }
        }

        if (traps != null)
        {
            for (int i = 0; i < traps.Length; i++)
            {
                if (traps[i] != null && !traps[i].IsContinuousHazard)
                {
                    traps[i].SetRealm(realmIndex);
                }
            }
        }
    }

    private void SpawnCombatEnemies(PlayerHealth target, RoomSetup setup, int count)
    {
        if (count <= 0) return;

        List<Transform> points = ShuffledSpawnPoints();
        float healthMult = setup.healthMultiplier > 0f ? setup.healthMultiplier : 1f;

        for (int i = 0; i < count; i++)
        {
            bool useRanged = UnityEngine.Random.value < setup.rangedRatio;
            GameObject prefab = useRanged ? setup.rangedPrefab : setup.meleePrefab;
            if (prefab == null) prefab = useRanged ? setup.meleePrefab : setup.rangedPrefab;
            if (prefab == null) continue;

            Vector3 position = points.Count > 0 ? points[i % points.Count].position : transform.position;

            // Nokta sayısı yetmezse düşmanlar üst üste binmesin.
            if (points.Count > 0 && i >= points.Count)
            {
                Vector2 jitter = UnityEngine.Random.insideUnitCircle * spawnJitterRadius;
                position += new Vector3(jitter.x, 0f, jitter.y);
            }

            GameObject spawned = Instantiate(prefab, position, Quaternion.identity);
            RegisterEnemy(spawned, target, healthMult, false);
        }
    }

    private void SpawnEliteEncounter(PlayerHealth target, RoomSetup setup)
    {
        float healthMult = setup.healthMultiplier > 0f ? setup.healthMultiplier : 1f;
        SpawnEliteUnit(target, setup, healthMult * eliteHealthMultiplier);

        int escortCount = Mathf.Max(0, setup.enemyCount - 2);
        SpawnCombatEnemies(target, setup, escortCount);
    }

    private void SpawnBossEncounter(PlayerHealth target, RoomSetup setup)
    {
        float healthMult = setup.healthMultiplier > 0f ? setup.healthMultiplier : 1f;

        if (setup.bossPrefab != null)
        {
            GameObject boss = Instantiate(setup.bossPrefab, ResolveBossSpawnPosition(), Quaternion.identity);
            // Boss canı BossData'dan gelir; zindan çarpanı uygulanmaz.
            RegisterEnemy(boss, target, healthMult, false, false);
            return;
        }

        // Boss prefabı yoksa elit doğma kuralına düşer.
        SpawnEliteUnit(target, setup, healthMult);
    }

    private void SpawnEliteUnit(PlayerHealth target, RoomSetup setup, float totalHealthMultiplier)
    {
        GameObject prefab = setup.elitePrefab;
        bool scaleFallback = false;

        if (prefab == null)
        {
            prefab = setup.meleePrefab;
            scaleFallback = true;
        }

        if (prefab == null) return;

        GameObject elite = Instantiate(prefab, ResolveBossSpawnPosition(), Quaternion.identity);
        if (scaleFallback)
        {
            elite.transform.localScale *= eliteFallbackScale;
        }

        RegisterEnemy(elite, target, totalHealthMultiplier, true);
    }

    private Vector3 ResolveBossSpawnPosition()
    {
        if (bossSpawn != null) return bossSpawn.position;
        if (enemySpawns != null && enemySpawns.Length > 0 && enemySpawns[0] != null) return enemySpawns[0].position;
        return transform.position;
    }

    /// <summary>Hata ayıklama: verilen düşman prefabını odada belirtilen konumda doğurur ve hedefini bağlar.</summary>
    public GameObject DebugSpawnEnemy(GameObject prefab, PlayerHealth target, Vector3 position)
    {
        if (prefab == null) return null;

        GameObject spawned = Instantiate(prefab, position, Quaternion.identity);
        RegisterEnemy(spawned, target, 1f, false, false);
        return spawned;
    }

    private void RegisterEnemy(
        GameObject go,
        PlayerHealth target,
        float healthMultiplier,
        bool isElite,
        bool applyHealthScale = true)
    {
        if (go == null) return;

        // Elit odasında doğan BossEnemy (ör. Zar Ustası) elit etiketi ve can çarpanı almaz.
        bool isBossUnit = go.TryGetComponent(out BossEnemy boss);
        if (isBossUnit)
        {
            isElite = false;
            applyHealthScale = false;
        }

        if (go.TryGetComponent(out EnemyHealth health))
        {
            if (isElite) health.IsElite = true;
            if (applyHealthScale) health.ScaleHealth(healthMultiplier);
            health.OnDeath += HandleEnemyDeath;
            alive.Add(health);
        }

        if (go.TryGetComponent(out ChaserEnemy chase)) chase.SetTarget(target);
        if (go.TryGetComponent(out ShooterEnemy shoot)) shoot.SetTarget(target);
        if (isBossUnit)
        {
            boss.SetTarget(target);
            boss.OnFled += HandleBossFled;
            trackedBosses.Add(boss);
        }
    }

    private List<Transform> ShuffledSpawnPoints()
    {
        List<Transform> points = new List<Transform>();
        if (enemySpawns == null) return points;

        for (int i = 0; i < enemySpawns.Length; i++)
        {
            if (enemySpawns[i] != null) points.Add(enemySpawns[i]);
        }

        for (int i = points.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            Transform tmp = points[i];
            points[i] = points[j];
            points[j] = tmp;
        }

        return points;
    }

    private void HandleEnemyDeath(EnemyHealth health)
    {
        if (health != null)
        {
            health.OnDeath -= HandleEnemyDeath;
            if (health.TryGetComponent(out BossEnemy boss))
            {
                boss.OnFled -= HandleBossFled;
                trackedBosses.Remove(boss);
            }
        }
        alive.Remove(health);

        if (!active || alive.Count > 0) return;
        Clear();
    }

    private void HandleBossFled(BossEnemy boss)
    {
        if (boss != null)
        {
            boss.OnFled -= HandleBossFled;
            trackedBosses.Remove(boss);

            EnemyHealth health = boss.Health != null ? boss.Health : boss.GetComponent<EnemyHealth>();
            if (health != null)
            {
                health.OnDeath -= HandleEnemyDeath;
                alive.Remove(health);
            }
        }

        for (int i = alive.Count - 1; i >= 0; i--)
        {
            if (alive[i] == null) alive.RemoveAt(i);
        }

        if (!active || alive.Count > 0) return;
        Clear();
    }

    private void UnsubscribeTrackedBosses()
    {
        for (int i = trackedBosses.Count - 1; i >= 0; i--)
        {
            if (trackedBosses[i] != null) trackedBosses[i].OnFled -= HandleBossFled;
        }
        trackedBosses.Clear();
    }

    private void ScheduleDelayedClear()
    {
        if (!isActiveAndEnabled)
        {
            Clear();
            return;
        }

        if (delayedClearRoutine != null) StopCoroutine(delayedClearRoutine);
        delayedClearRoutine = StartCoroutine(DelayedClearRoutine());
    }

    private IEnumerator DelayedClearRoutine()
    {
        yield return null;
        delayedClearRoutine = null;
        if (active) Clear();
    }

    /// <summary>Oda temizlendi: sandık belirir ve temizlenme olayı tetiklenir.</summary>
    private void Clear()
    {
        active = false;

        if (legacyActivation && Door != null)
        {
            Door.SetOpen(true);
        }

        SpawnChest();

        bool hadCombat = currentKind == RoomKind.Combat
            || currentKind == RoomKind.Elite
            || currentKind == RoomKind.BossArena;

        if (hadCombat && PrototipHud.Instance != null)
        {
            PrototipHud.Instance.ShowMessage("Oda temizlendi — sandık belirdi, kapılar açıldı", 2.2f);
        }

        OnCleared?.Invoke(this);
    }

    /// <summary>Sandığı belirlenen türle ve belirme efektiyle ortaya çıkarır.</summary>
    private void SpawnChest()
    {
        if (chestPrefab == null || chestSpawn == null) return;
        if (spawnedChest != null) return;

        spawnedChest = Instantiate(chestPrefab, chestSpawn.position, Quaternion.identity);

        if (spawnedChest.TryGetComponent(out TreasureChest chest))
        {
            chest.Kind = pendingChestKind;
        }

        if (Fx.Instance != null) Fx.Instance.ChestAppear(chestSpawn.position);
    }

    private void HandleDoorPassed(int doorIndex)
    {
        if (exitChosen) return;

        exitChosen = true;
        UnsubscribeDoorExits();
        OnExitChosen?.Invoke(this, doorIndex);
    }

    private void UnsubscribeDoorExits()
    {
        if (doors == null || doorPassHandlers == null) return;

        int count = Mathf.Min(doors.Length, doorPassHandlers.Length);
        for (int i = 0; i < count; i++)
        {
            if (doors[i] != null && doorPassHandlers[i] != null)
            {
                doors[i].OnPassed -= doorPassHandlers[i];
            }
            doorPassHandlers[i] = null;
        }
    }

    private void ResetDoors(Transform playerTransform)
    {
        if (doors == null) return;

        for (int i = 0; i < doors.Length; i++)
        {
            RoomDoor d = doors[i];
            if (d == null) continue;

            if (playerTransform != null) d.SetPlayer(playerTransform);
            d.SetOpen(false);
            d.SetSign(-1);
        }
    }

    private void SetTrapsActive(bool on)
    {
        SetTrapsActive(on, on);
    }

    private void SetTrapsActive(bool spikeOn, bool hazardOn)
    {
        if (traps == null) return;

        for (int i = 0; i < traps.Length; i++)
        {
            TrapTile t = traps[i];
            if (t == null) continue;
            t.SetActive(t.IsContinuousHazard ? hazardOn : spikeOn);
        }
    }

    private void ApplyRendererColor(Renderer[] renderers, Color color)
    {
        if (renderers == null || renderers.Length == 0) return;
        if (paletteBlock == null) paletteBlock = new MaterialPropertyBlock();

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(paletteBlock);
            paletteBlock.SetColor(BaseColorId, color);
            paletteBlock.SetColor(LegacyColorId, color);
            r.SetPropertyBlock(paletteBlock);
        }
    }
}
