using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Zindan koşusunun akış yöneticisi. Seçilen <see cref="DungeonData"/> için oda planını
/// üretir, odalar arası geçişi, palet uygulamasını, oda temizleme ödüllerini, kapı kader
/// işaretlerini, zindan tamamlamayı ve ölüm/lobi dönüşünü yönetir.
/// </summary>
public class DungeonManager : MonoBehaviour
{
    private const int SignLutuf = 0;
    private const int SignKirinti = 1;
    private const int SignZar = 2;
    private const int SignSanctuary = 3;
    private const string DemoEndFlag = "demo_sonu";

    private struct PlannedRoom
    {
        public RoomKind Kind;
        public DungeonRoom Room;
    }

    [Header("Odalar ve Diyarlar")]
    [SerializeField, Tooltip("Sahnede kurulu bütün oda düzenleri.")]
    private DungeonRoom[] rooms;
    [SerializeField, Tooltip("Oyundaki diyar verileri (0 = Mahzen, 1 = Çürük Orman).")]
    private RealmData[] realms;

    [Header("Lobi")]
    [SerializeField, Tooltip("Lobideki oyuncu doğma noktası.")]
    private Transform lobbySpawn;
    [SerializeField, Tooltip("Sığınak (lobi) alanı için kamera kenetlenme sınır kutusu.")]
    private Bounds lobbyBounds = new Bounds(Vector3.zero, new Vector3(47f, 4f, 24f));

    [Header("Referanslar")]
    [SerializeField, Tooltip("Işınlanacak oyuncu.")]
    private PlayerController player;
    [SerializeField, Tooltip("Ölüm dinlenecek oyuncu canı.")]
    private PlayerHealth playerHealth;
    [SerializeField, Tooltip("Geçişlerde zarları ele döndüren ve zar durumunu bildiren havuz.")]
    private DiceManager diceManager;
    [SerializeField, Tooltip("Koşu bitince sıfırlanacak koşu durumu (Lütuflar).")]
    private RunState runState;
    [SerializeField, Tooltip("Demo sonu sekansını oynatacak Tanrısal Zar sunağı (boşsa sahnede bulunur).")]
    private FragmentAltar altar;
    [SerializeField, Tooltip("Oda ve Sığınak sınırlarına kenetlenecek izometrik kamera (boşsa sahnede bulunur).")]
    private IsometricCamera isoCamera;
    [SerializeField, Tooltip("Oda/Sığınak geçişinde yüksek dekor önbelleğini güncelleyen saydamlaştırma bileşeni.")]
    private OnuKapatanSaydamlastirma onuKapatan;

    [Header("Ödül ve İşaret Ağırlıkları")]
    [SerializeField, Tooltip("Dövüş odası temizlenince eksikse geri dönen zar sayısı.")]
    private int healPerRoom = 1;
    [SerializeField, Min(0f), Tooltip("Kapı işaretinde Lütuf çıkma ağırlığı.")]
    private float lutufSignWeight = 0.45f;
    [SerializeField, Min(0f), Tooltip("Kapı işaretinde Kırıntı çıkma ağırlığı.")]
    private float kirintiSignWeight = 0.35f;
    [SerializeField, Min(0f), Tooltip("Kapı işaretinde Zar çıkma ağırlığı (zarlar tam değilse).")]
    private float zarSignWeight = 0.20f;

    [Header("Zamanlama ve Mesajlar")]
    [SerializeField, Tooltip("Ölüm ekranı yoksa lobiye dönüş bekleme süresi (saniye).")]
    private float runEndDelay = 2.4f;
    [SerializeField, Tooltip("Odaya giriş mesajının ekranda kalma süresi (saniye).")]
    private float roomIntroDuration = 2.4f;
    [SerializeField, Tooltip("Oda temizleme ödül mesajının ekranda kalma süresi (saniye).")]
    private float roomClearMessageDuration = 2.0f;
    [SerializeField, Tooltip("Zindan tamamlama mesajının ekranda kalma süresi (saniye).")]
    private float dungeonCompleteMessageDuration = 4.0f;

    private static readonly RoomKind[] NonCombatKinds =
    {
        RoomKind.Empty,
        RoomKind.Trap,
        RoomKind.Reward
    };

    private readonly List<PlannedRoom> plan = new List<PlannedRoom>();
    private DungeonData currentDungeon;
    private DungeonRoom currentRoom;
    private DungeonRoom subscribedRoom;
    private int roomIndex = -1;
    private ChestKind nextChestKind = ChestKind.Lutuf;
    private int[] currentExitSigns;
    private bool roomClearedHandled;
    private bool dungeonCompletedThisRun;
    private bool fragmentGrantedThisRun;
    private bool busy;
    private bool handlingDeath;
    private PlayerProgress subscribedProgress;
    private int runShardsEarned;
    private Vector3[] cachedNavVertices;
    private bool navVerticesCached;
    private bool lobbyWalkableResolved;
    private Bounds resolvedLobbyBounds;
    private readonly List<Vector3> walkableVertexBuffer = new List<Vector3>(256);

    /// <summary>Oyuncu şu anda zindanda mı (lobide değil mi)?</summary>
    public bool InDungeon => currentRoom != null;

    /// <summary>Bu zindan koşusunda toplanan toplam Kader Kırıntısı (ölüm ekranı özeti için).</summary>
    public int RunShardsEarned => runShardsEarned;

    /// <summary>HUD için: kaçıncı odadayız (1 tabanlı). Lobide 0.</summary>
    public int CurrentRoomNumber => currentRoom != null ? roomIndex + 1 : 0;

    /// <summary>HUD için: bu koşunun toplam oda sayısı.</summary>
    public int TotalRooms => plan.Count;

    /// <summary>HUD için: içinde bulunulan odanın adı.</summary>
    public string CurrentRoomName => currentRoom != null ? currentRoom.RoomName : "Lobi";

    /// <summary>HUD için: boss arenasında mıyız?</summary>
    public bool InBossRoom => currentRoom != null && currentRoom.IsBossRoom;

    /// <summary>Şu anda oynanan zindanın verisi; lobide null.</summary>
    public DungeonData CurrentDungeon => currentDungeon;

    /// <summary>Şu anda aktif olan zindan odası; lobide null.</summary>
    public DungeonRoom CurrentRoom => currentRoom;

    /// <summary>Tanımlı diyar listesi (Zindan Kapısı paneli buradan okur).</summary>
    public RealmData[] Realms => realms;

    /// <summary>Hata ayıklama: sahnedeki tüm zindan odaları.</summary>
    public DungeonRoom[] DebugRooms => rooms;

    /// <summary>Sığınak (lobi) alanı için kamera kenetlenme sınırı.</summary>
    public Bounds LobbyBounds => lobbyBounds;

    /// <summary>Bir zindan koşusunun ardından Sığınak'a (lobiye) dönüldüğünde tetiklenir.</summary>
    public event System.Action OnReturnedToLobby;

    /// <summary>Şu anda aktif olan oda veya Sığınak için kamera sınır kutusunu döner.</summary>
    public bool TryGetActiveBounds(out Bounds bounds)
    {
        EnsureNavVerticesCached();

        if (currentRoom != null && currentRoom.TryGetWalkableBounds(cachedNavVertices, null, out bounds))
        {
            return true;
        }

        if (TryGetLobbyWalkableBounds(null, out bounds))
        {
            return true;
        }

        bounds = default;
        return false;
    }

    private void Start()
    {
        if (diceManager == null) diceManager = DiceManager.Instance;
        if (runState == null) runState = RunState.Instance;
        if (altar == null) altar = FindFirstObjectByType<FragmentAltar>();
        if (isoCamera == null) isoCamera = FindFirstObjectByType<IsometricCamera>();
        if (onuKapatan == null) onuKapatan = isoCamera != null ? isoCamera.GetComponent<OnuKapatanSaydamlastirma>() : FindFirstObjectByType<OnuKapatanSaydamlastirma>();
        if (playerHealth != null) playerHealth.OnDeath += HandlePlayerDeath;
        EnsureNavVerticesCached();
        SubscribeProgress();
        GoToLobby();
    }

    private void OnDestroy()
    {
        if (playerHealth != null) playerHealth.OnDeath -= HandlePlayerDeath;
        UnsubscribeProgress();
        UnsubscribeRoom();
    }

    private void SubscribeProgress()
    {
        PlayerProgress p = PlayerProgress.Instance;
        if (p == null || subscribedProgress == p) return;

        UnsubscribeProgress();
        subscribedProgress = p;
        subscribedProgress.OnShardsChanged += HandleShardsChanged;
    }

    private void UnsubscribeProgress()
    {
        if (subscribedProgress == null) return;
        subscribedProgress.OnShardsChanged -= HandleShardsChanged;
        subscribedProgress = null;
    }

    private void HandleShardsChanged(int delta)
    {
        if (delta > 0 && InDungeon)
        {
            runShardsEarned += delta;
        }
    }

    /// <summary>Verilen zindan için yeni bir koşu başlatır.</summary>
    public void StartRun(DungeonData d)
    {
        if (busy || InDungeon) return;

        if (d == null)
        {
            Say("Seçilen zindan verisi boş.", 2.5f);
            return;
        }

        if (!HasAnyValidRoom())
        {
            Say("Zindanda oda yok (odalar bağlanmamış).", 3f);
            return;
        }

        BuildRunPlan(d);
        if (plan.Count == 0)
        {
            Say("Bu zindan için uygun oda bulunamadı.", 3f);
            return;
        }

        currentDungeon = d;
        dungeonCompletedThisRun = false;
        fragmentGrantedThisRun = false;
        runShardsEarned = 0;
        SubscribeProgress();

        if (runState != null) runState.ClearRun();
        ResetDiceAndHealth();

        // İlk odanın sandığı rastgele Lütuf ya da Kırıntı olur.
        nextChestKind = Random.value < 0.5f ? ChestKind.Lutuf : ChestKind.Kirinti;

        roomIndex = -1;
        EnterRoom(0);
    }

    /// <summary>Uyumluluk: ilk diyarda açık olan en yüksek indeksli zindanı başlatır.</summary>
    public void StartRun()
    {
        if (busy || InDungeon) return;

        DungeonData fallback = FindHighestUnlockedDungeon(0);
        if (fallback == null)
        {
            Say("Başlatılacak zindan bulunamadı (diyarlar bağlanmamış).", 3f);
            return;
        }

        StartRun(fallback);
    }

    /// <summary>
    /// Koşuyu bitirip lobiye döner: aktif ve diğer odaları boşaltır, çatlak zarları temizleyip
    /// havuzu tam doldurur, koşu Lütuflarını sıfırlar. Kırıntı ve kalıcı ilerleme etkilenmez.
    /// </summary>
    public void GoToLobby()
    {
        bool returningFromRun = currentRoom != null || currentDungeon != null || handlingDeath;
        bool triggerDemoEnding = fragmentGrantedThisRun;
        fragmentGrantedThisRun = false;

        GamePause.ForceResume();

        UnsubscribeRoom();
        currentRoom = null;
        currentDungeon = null;
        currentExitSigns = null;
        roomIndex = -1;
        roomClearedHandled = false;
        dungeonCompletedThisRun = false;
        runShardsEarned = 0;

        DeactivateAllRooms();
        ClearProjectiles();

        if (runState != null) runState.ClearRun();
        // Önce sınırları Sığınak'a çevir, oyuncuyu ışınla, ardından kamerayı yeni sınırla anında oturt.
        ApplyCameraBoundsForLobby(false);
        if (player != null && lobbySpawn != null) player.Teleport(lobbySpawn.position);
        SnapCameraAndRefreshOcclusion(null);

        ResetDiceAndHealth();
        plan.Clear();

        if (YeraltiAtmosferi.Instance != null) YeraltiAtmosferi.Instance.SiginakUygula();
        AudioManager.AmbiyansDegistir(AmbiyansTuru.Siginak);

        SetPlayerInputEnabled(true);

        // Sığınak'a dönüş ("tanrının nefesi"): oyuncunun çevresinde altın toz girdabı ve dönüş sesi.
        if (returningFromRun)
        {
            AudioManager.Cal(SesId.SiginagaDonus);
            if (player != null && VfxHavuzu.Instance != null)
            {
                VfxHavuzu.Instance.OynatSiginakDonus(player.transform);
            }
            OnReturnedToLobby?.Invoke();
        }

        if (triggerDemoEnding)
        {
            PlayerProgress progress = PlayerProgress.Instance;
            if (altar == null) altar = FindFirstObjectByType<FragmentAltar>();

            if (progress != null && !progress.HasFlag(DemoEndFlag))
            {
                progress.SetFlag(DemoEndFlag);
                if (altar != null) altar.PlayDemoEnding();
            }
            else if (altar != null)
            {
                altar.OynatSonParcaPatlamasi();
            }
        }
    }

    /// <summary>
    /// Hata ayıklama kısayolu (F5): koşudaysa plandaki son odaya geçer;
    /// değilse belirtilen diyarın 9. (boss) zindanını başlatıp doğrudan son odasına atlar.
    /// </summary>
    public void DebugJumpToBoss(int realmSlot = 0)
    {
        if (!HasAnyValidRoom())
        {
            Say("Zindanda oda yok (odalar bağlanmamış).", 2.5f);
            return;
        }

        StopAllCoroutines();
        busy = false;
        handlingDeath = false;
        SetPlayerInputEnabled(true);

        if (InDungeon && plan.Count > 0)
        {
            EnterRoom(plan.Count - 1);
            return;
        }

        DungeonData bossDungeon = FindBossDungeon(realmSlot);
        if (bossDungeon == null) bossDungeon = FindBossDungeon(0);
        if (bossDungeon == null)
        {
            Say("Boss zindanı bulunamadı (diyarlar bağlanmamış).", 2.5f);
            return;
        }

        BuildRunPlan(bossDungeon);
        if (plan.Count == 0)
        {
            Say("Boss zindanı için oda planı üretilemedi.", 2.5f);
            return;
        }

        currentDungeon = bossDungeon;
        dungeonCompletedThisRun = false;
        fragmentGrantedThisRun = false;

        DeactivateAllRooms();
        ClearProjectiles();

        if (runState != null) runState.ClearRun();
        ResetDiceAndHealth();

        nextChestKind = ChestKind.Lutuf;
        EnterRoom(plan.Count - 1);
    }

    /// <summary>
    /// Hata ayıklama: seçilen zindanı kilit kontrolü olmadan başlatıp istenen odaya ışınlar.
    /// Hedef oda null verilirse planın ilk odasına girer.
    /// </summary>
    public void DebugTeleportToRoom(DungeonData dungeonData, DungeonRoom targetRoom = null)
    {
        if (!HasAnyValidRoom())
        {
            Say("Zindanda oda yok (odalar bağlanmamış).", 2.5f);
            return;
        }

        if (dungeonData == null)
        {
            Say("Seçilen zindan verisi boş.", 2.5f);
            return;
        }

        bool wasInDungeon = InDungeon;

        StopAllCoroutines();
        busy = false;
        handlingDeath = false;
        SetPlayerInputEnabled(true);

        BuildRunPlan(dungeonData);
        if (plan.Count == 0 && targetRoom == null)
        {
            Say("Bu zindan için oda planı üretilemedi.", 2.5f);
            return;
        }

        int targetIndex = 0;
        if (targetRoom != null)
        {
            int foundIndex = -1;
            for (int i = 0; i < plan.Count; i++)
            {
                if (plan[i].Room == targetRoom)
                {
                    foundIndex = i;
                    break;
                }
            }

            if (foundIndex >= 0)
            {
                targetIndex = foundIndex;
            }
            else
            {
                RoomKind kind = ResolveDebugRoomKind(targetRoom, dungeonData);
                PlannedRoom custom = new PlannedRoom { Kind = kind, Room = targetRoom };
                if (plan.Count == 0)
                {
                    plan.Add(custom);
                    targetIndex = 0;
                }
                else if (kind == RoomKind.BossArena || kind == RoomKind.Elite)
                {
                    targetIndex = plan.Count - 1;
                    plan[targetIndex] = custom;
                }
                else
                {
                    targetIndex = 0;
                    plan[0] = custom;
                }
            }
        }

        currentDungeon = dungeonData;
        dungeonCompletedThisRun = false;
        fragmentGrantedThisRun = false;

        DeactivateAllRooms();
        ClearProjectiles();

        if (!wasInDungeon)
        {
            if (runState != null) runState.ClearRun();
            ResetDiceAndHealth();
        }

        nextChestKind = ChestKind.Lutuf;
        EnterRoom(targetIndex);
    }

    /// <summary>Hata ayıklama: içinde bulunulan zindan odasını baştan başlatır.</summary>
    public bool DebugRestartCurrentRoom()
    {
        if (!InDungeon || roomIndex < 0 || roomIndex >= plan.Count)
        {
            Say("Odayı yeniden başlatmak için zindanda olmalısın.", 2f);
            return false;
        }

        StopAllCoroutines();
        busy = false;
        handlingDeath = false;
        dungeonCompletedThisRun = false;
        SetPlayerInputEnabled(true);

        EnterRoom(roomIndex);
        return true;
    }

    private static RoomKind ResolveDebugRoomKind(DungeonRoom room, DungeonData dungeonData)
    {
        if (room.Suits(RoomKind.BossArena)) return RoomKind.BossArena;
        if (room.Suits(RoomKind.Elite)) return RoomKind.Elite;
        if (room.Suits(RoomKind.Combat)) return RoomKind.Combat;
        if (room.Suits(RoomKind.Trap)) return RoomKind.Trap;
        if (room.Suits(RoomKind.Reward)) return RoomKind.Reward;
        if (room.Suits(RoomKind.Empty)) return RoomKind.Empty;
        return dungeonData != null && dungeonData.IsBossDungeon ? RoomKind.BossArena : RoomKind.Combat;
    }

    // =====================================================================
    // Oda Planı Üretimi
    // =====================================================================

    private void BuildRunPlan(DungeonData d)
    {
        plan.Clear();

        int targetRealm = d != null && d.Realm != null ? d.Realm.RealmIndex : -1;
        int preRooms = Mathf.Max(0, d.CombatRooms);
        float nonCombatChance = Mathf.Clamp01(d.NonCombatChance);
        bool previousWasNonCombat = false;
        DungeonRoom previousRoom = null;
        HashSet<DungeonRoom> usedInRun = new HashSet<DungeonRoom>();

        for (int i = 0; i < preRooms; i++)
        {
            RoomKind kind = RoomKind.Combat;

            // İlk oda her zaman dövüş odasıdır; art arda iki dövüşsüz oda gelmez.
            if (i > 0 && !previousWasNonCombat && Random.value < nonCombatChance)
            {
                if (TryPickNonCombatKind(targetRealm, out RoomKind nonCombatKind))
                {
                    kind = nonCombatKind;
                    previousWasNonCombat = true;
                }
                else
                {
                    previousWasNonCombat = false;
                }
            }
            else
            {
                previousWasNonCombat = false;
            }

            DungeonRoom picked = PickRoomForKind(kind, previousRoom, targetRealm, usedInRun);
            if (picked == null) continue;

            plan.Add(new PlannedRoom { Kind = kind, Room = picked });
            usedInRun.Add(picked);
            previousRoom = picked;
        }

        RoomKind finalKind = d.IsBossDungeon ? RoomKind.BossArena : RoomKind.Elite;
        DungeonRoom finalRoom = PickRoomForKind(finalKind, previousRoom, targetRealm, usedInRun);
        if (finalRoom != null)
        {
            plan.Add(new PlannedRoom { Kind = finalKind, Room = finalRoom });
        }
    }

    private bool TryPickNonCombatKind(int targetRealm, out RoomKind kind)
    {
        List<RoomKind> available = new List<RoomKind>(NonCombatKinds.Length);
        for (int i = 0; i < NonCombatKinds.Length; i++)
        {
            if (HasSuitableRoom(NonCombatKinds[i], targetRealm))
            {
                available.Add(NonCombatKinds[i]);
            }
        }

        if (available.Count == 0)
        {
            kind = RoomKind.Combat;
            return false;
        }

        kind = available[Random.Range(0, available.Count)];
        return true;
    }

    private bool HasSuitableRoom(RoomKind kind, int targetRealm = -1)
    {
        if (rooms == null) return false;

        // Önce aktif diyarda uygun oda ara; yoksa diyar filtresiz eski davranışa düş.
        if (targetRealm >= 0)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i] != null && rooms[i].Suits(kind) && RoomMatchesRealm(rooms[i], targetRealm))
                {
                    return true;
                }
            }
        }

        for (int i = 0; i < rooms.Length; i++)
        {
            if (rooms[i] != null && rooms[i].Suits(kind)) return true;
        }

        return false;
    }

    private bool HasAnyValidRoom()
    {
        if (rooms == null) return false;

        for (int i = 0; i < rooms.Length; i++)
        {
            if (rooms[i] != null) return true;
        }

        return false;
    }

    private DungeonRoom PickRoomForKind(
        RoomKind kind,
        DungeonRoom previous,
        int targetRealm = -1,
        HashSet<DungeonRoom> usedInRun = null)
    {
        if (rooms == null || rooms.Length == 0) return null;

        int realm = targetRealm >= 0
            ? targetRealm
            : (currentDungeon != null && currentDungeon.Realm != null ? currentDungeon.Realm.RealmIndex : -1);

        List<DungeonRoom> candidates = new List<DungeonRoom>(rooms.Length);

        // 1) Tür + diyar eşleşen odalar
        if (realm >= 0)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                DungeonRoom r = rooms[i];
                if (r != null && r.Suits(kind) && RoomMatchesRealm(r, realm)) candidates.Add(r);
            }
        }

        // 2) Uygun diyarda oda yoksa eski davranışa düş: yalnızca türe göre seç
        if (candidates.Count == 0)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                DungeonRoom r = rooms[i];
                if (r != null && r.Suits(kind)) candidates.Add(r);
            }
        }

        // 3) Uygun türde oda da yoksa diyardaki herhangi bir geçerli oda, o da yoksa tüm odalar
        if (candidates.Count == 0 && realm >= 0)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i] != null && RoomMatchesRealm(rooms[i], realm)) candidates.Add(rooms[i]);
            }
        }

        if (candidates.Count == 0)
        {
            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i] != null) candidates.Add(rooms[i]);
            }
        }

        if (candidates.Count == 0) return null;

        // Aynı koşuda kullanılmamış odaları önceliklendir.
        if (usedInRun != null && usedInRun.Count > 0 && candidates.Count > 1)
        {
            List<DungeonRoom> unused = new List<DungeonRoom>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                if (!usedInRun.Contains(candidates[i])) unused.Add(candidates[i]);
            }
            if (unused.Count > 0) candidates = unused;
        }

        return PickDifferent(candidates, previous);
    }

    private static bool RoomMatchesRealm(DungeonRoom room, int targetRealm)
    {
        return room != null && (room.Realm < 0 || room.Realm == targetRealm);
    }

    /// <summary>Aynı oda düzeni mümkünse art arda gelmesin diye öncekinden farklı seçer.</summary>
    private static DungeonRoom PickDifferent(List<DungeonRoom> pool, DungeonRoom previous)
    {
        if (pool.Count == 1) return pool[0];

        if (previous != null)
        {
            List<DungeonRoom> filtered = new List<DungeonRoom>(pool.Count);
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != previous) filtered.Add(pool[i]);
            }

            if (filtered.Count > 0)
            {
                return filtered[Random.Range(0, filtered.Count)];
            }
        }

        return pool[Random.Range(0, pool.Count)];
    }

    // =====================================================================
    // Odaya Giriş ve Oda Olayları
    // =====================================================================

    private void EnterRoom(int index)
    {
        if (index < 0 || index >= plan.Count)
        {
            GoToLobby();
            return;
        }

        DungeonRoom previous = currentRoom;
        UnsubscribeRoom();
        if (previous != null) previous.Deactivate();
        ClearProjectiles();

        roomIndex = index;
        PlannedRoom step = plan[index];
        currentRoom = step.Room;
        currentExitSigns = null;
        roomClearedHandled = false;

        GamePause.ForceResume();

        // Işınlama öncesinde odanın zemin, sınır ve dekor köklerini aç.
        currentRoom.SetRoomObjectsActive(true);

        RealmData realm = currentDungeon != null ? currentDungeon.Realm : null;
        if (realm != null)
        {
            currentRoom.ApplyPalette(realm.FloorColor, realm.WallColor, realm.LightColor);
            currentRoom.SetRealmVisuals(realm.RealmIndex);
        }
        else
        {
            currentRoom.SetRealmVisuals(0);
        }
        if (YeraltiAtmosferi.Instance != null) YeraltiAtmosferi.Instance.DiyarUygula(realm);
        AudioManager.AmbiyansDegistir(realm);

        // Önce yeni oda sınırlarını ata, oyuncuyu ışınla, ardından kamerayı yeni sınırla anında SNAP et.
        ApplyCameraBoundsForRoom(currentRoom, false);

        if (player != null && currentRoom.PlayerEntry != null)
        {
            player.Teleport(currentRoom.PlayerEntry.position);
        }

        SnapCameraAndRefreshOcclusion(currentRoom);

        if (diceManager != null) diceManager.ResetAll();

        BindDoorsPlayer(currentRoom);
        SubscribeRoom(currentRoom);

        RoomSetup setup = BuildRoomSetup(step.Kind, realm);
        currentRoom.Activate(playerHealth, setup);

        // Oda anında tamamlanıp zindanı bitirmediyse giriş başlığını veya boss kartını göster.
        if (!dungeonCompletedThisRun)
        {
            if (!TryShowBossIntroCard(step.Kind))
            {
                Say(BuildRoomIntroMessage(step.Kind), roomIntroDuration);
            }
        }
    }

    private bool TryShowBossIntroCard(RoomKind kind)
    {
        if (BossIntroCard.Instance == null) return false;

        DungeonData d = currentDungeon;
        bool hasDungeonTitle = d != null && !string.IsNullOrEmpty(d.BossTitle);

        if (kind == RoomKind.BossArena)
        {
            string title = hasDungeonTitle ? d.BossTitle : null;
            string subtitle = hasDungeonTitle ? d.BossSubtitle : null;

            if (string.IsNullOrEmpty(title))
            {
                BossEnemy activeBoss = BossEnemy.Active;
                if (activeBoss != null && activeBoss.Data != null && !string.IsNullOrEmpty(activeBoss.Data.Title))
                {
                    title = activeBoss.Data.Title;
                    subtitle = activeBoss.Data.Subtitle;
                }
                else if (activeBoss != null && !string.IsNullOrEmpty(activeBoss.BossName))
                {
                    title = activeBoss.BossName;
                }
                else if (currentRoom != null)
                {
                    title = currentRoom.RoomName;
                }
            }

            if (string.IsNullOrEmpty(title)) return false;

            BossIntroCard.Instance.Show(title, subtitle);
            return true;
        }

        if (kind == RoomKind.Elite && hasDungeonTitle)
        {
            BossIntroCard.Instance.Show(d.BossTitle, d.BossSubtitle);
            return true;
        }

        return false;
    }

    private RoomSetup BuildRoomSetup(RoomKind kind, RealmData realm)
    {
        int minEnemies = currentDungeon != null ? Mathf.Max(0, currentDungeon.EnemiesMin) : 1;
        int maxEnemies = currentDungeon != null ? Mathf.Max(minEnemies, currentDungeon.EnemiesMax) : minEnemies;
        int enemyCount = Random.Range(minEnemies, maxEnemies + 1);

        GameObject elitePrefab = null;
        if (currentDungeon != null && currentDungeon.EliteOverridePrefab != null)
        {
            elitePrefab = currentDungeon.EliteOverridePrefab;
        }
        else if (realm != null)
        {
            elitePrefab = realm.EliteEnemy;
        }

        return new RoomSetup
        {
            kind = kind,
            chestKind = nextChestKind,
            enemyCount = enemyCount,
            healthMultiplier = currentDungeon != null ? currentDungeon.EnemyHealthMultiplier : 1f,
            meleePrefab = realm != null ? realm.MeleeEnemy : null,
            rangedPrefab = realm != null ? realm.RangedEnemy : null,
            elitePrefab = elitePrefab,
            bossPrefab = currentDungeon != null ? currentDungeon.BossPrefab : null,
            rangedRatio = realm != null ? realm.RangedRatio : 0.35f
        };
    }

    private string BuildRoomIntroMessage(RoomKind kind)
    {
        string displayName = currentDungeon != null ? currentDungeon.DisplayName : "Zindan";
        int number = CurrentRoomNumber;
        int total = TotalRooms;

        if (kind == RoomKind.BossArena)
        {
            if (currentDungeon != null && !string.IsNullOrEmpty(currentDungeon.BossTitle))
            {
                return displayName + " — " + currentDungeon.BossTitle;
            }
            return displayName + " — Oda " + number + "/" + total + " — BOSS ARENASI";
        }

        if (kind == RoomKind.Elite)
        {
            return displayName + " — Oda " + number + "/" + total + " — ELİT ODA";
        }

        return displayName + " — Oda " + number + "/" + total;
    }

    private void BindDoorsPlayer(DungeonRoom room)
    {
        if (room == null || player == null) return;

        RoomDoor[] doors = room.Doors;
        if (doors == null) return;

        Transform playerTransform = player.transform;
        for (int i = 0; i < doors.Length; i++)
        {
            if (doors[i] != null) doors[i].SetPlayer(playerTransform);
        }
    }

    private void HandleRoomCleared(DungeonRoom room)
    {
        if (room == null || room != currentRoom || roomClearedHandled) return;
        roomClearedHandled = true;

        RoomKind kind = room.CurrentKind;
        bool isLastRoom = roomIndex >= plan.Count - 1;
        bool isCombatRoom = kind == RoomKind.Combat || kind == RoomKind.Elite || kind == RoomKind.BossArena;

        if (isCombatRoom)
        {
            GrantCombatClearReward(!isLastRoom);
        }

        if (isLastRoom)
        {
            CompleteCurrentDungeon();
            return;
        }

        RoomKind nextKind = plan[roomIndex + 1].Kind;
        int doorCount = (nextKind == RoomKind.Elite || nextKind == RoomKind.BossArena) ? 1 : 2;
        if (room.Doors != null && room.Doors.Length > 0)
        {
            doorCount = Mathf.Min(doorCount, room.Doors.Length);
        }

        currentExitSigns = PickExitSigns(doorCount);
        room.OpenExits(currentExitSigns);
    }

    private void GrantCombatClearReward(bool showToast)
    {
        bool diceFull = diceManager != null && diceManager.TotalDice >= diceManager.MaxDice;

        if (!diceFull && playerHealth != null && healPerRoom > 0)
        {
            int healed = playerHealth.Heal(healPerRoom);
            if (healed > 0)
            {
                if (showToast) Say("Bir zar geri döndü", roomClearMessageDuration);
                return;
            }
        }

        int shards = GameBalance.Get().ShardsRoomClearFullDice;
        if (shards <= 0) return;

        if (PlayerProgress.Instance != null)
        {
            PlayerProgress.Instance.AddShards(shards);
        }

        if (showToast) Say("+" + shards + " Kırıntı", roomClearMessageDuration);
    }

    /// <summary>
    /// Aktif zindanı tamamlar: Kırıntı ödülünü verir, ilerlemeyi kaydeder,
    /// gerekiyorsa Tanrısal Zar parçasını ekler, tamamlama mesajını gösterir ve
    /// aktif odanın 0. kapısını SIĞINAK işaretiyle açar. Aynı koşuda iki kez çalışmaz.
    /// </summary>
    public void CompleteCurrentDungeon()
    {
        if (dungeonCompletedThisRun) return;
        dungeonCompletedThisRun = true;

        DungeonData d = currentDungeon;
        RealmData realm = d != null ? d.Realm : null;
        PlayerProgress progress = PlayerProgress.Instance;

        int reward = d != null ? d.ShardReward : 0;
        bool unlockedNextDungeon = false;
        bool unlockedNextRealm = false;

        if (d != null && progress != null)
        {
            int realmIndex = realm != null ? realm.RealmIndex : 0;
            int dungeonIndex = d.Index;

            bool hasNextInRealm = realm != null && realm.Dungeons != null && dungeonIndex + 1 < realm.Dungeons.Length;
            bool nextWasUnlocked = hasNextInRealm && progress.IsDungeonUnlocked(realmIndex, dungeonIndex + 1);
            bool nextRealmWasUnlocked = progress.IsRealmUnlocked(realmIndex + 1);

            if (reward > 0) progress.AddShards(reward);
            progress.MarkDungeonCompleted(realmIndex, dungeonIndex);

            if (d.GrantsFragment)
            {
                if (realm != null) progress.AddFragment(realm.FragmentIndex);
                fragmentGrantedThisRun = true;
            }

            bool nextNowUnlocked = hasNextInRealm && progress.IsDungeonUnlocked(realmIndex, dungeonIndex + 1);
            unlockedNextDungeon = !nextWasUnlocked && nextNowUnlocked;
            unlockedNextRealm = !nextRealmWasUnlocked && progress.IsRealmUnlocked(realmIndex + 1);
        }

        string displayName = d != null ? d.DisplayName : "Zindan";
        string message = displayName + " tamamlandı! +" + reward + " Kırıntı";
        if (d != null && d.GrantsFragment)
        {
            message += " — Tanrısal Zar'ın bir parçası döndü!";
        }
        if (unlockedNextDungeon)
        {
            message += " — Sıradaki zindan açıldı.";
        }
        else if (unlockedNextRealm)
        {
            message += " — Sıradaki diyar açıldı.";
        }

        Say(message, dungeonCompleteMessageDuration);

        currentExitSigns = new[] { SignSanctuary };
        if (currentRoom != null) currentRoom.OpenExits(currentExitSigns);
    }

    private int[] PickExitSigns(int count)
    {
        int clampedCount = Mathf.Max(1, count);
        bool canOfferDice = diceManager != null && diceManager.TotalDice < diceManager.MaxDice;

        List<int> pool = new List<int>(3) { SignLutuf, SignKirinti };
        List<float> weights = new List<float>(3)
        {
            Mathf.Max(0.001f, lutufSignWeight),
            Mathf.Max(0.001f, kirintiSignWeight)
        };

        if (canOfferDice)
        {
            pool.Add(SignZar);
            weights.Add(Mathf.Max(0.001f, zarSignWeight));
        }

        int[] result = new int[clampedCount];
        for (int i = 0; i < clampedCount; i++)
        {
            int pickedIndex = PickWeightedIndex(weights);
            result[i] = pool[pickedIndex];

            // İki kapıda mümkünse farklı işaret çıksın.
            if (pool.Count > 1)
            {
                pool.RemoveAt(pickedIndex);
                weights.RemoveAt(pickedIndex);
            }
        }

        return result;
    }

    private static int PickWeightedIndex(List<float> weights)
    {
        float total = 0f;
        for (int i = 0; i < weights.Count; i++) total += weights[i];

        float roll = Random.value * total;
        float cumulative = 0f;
        for (int i = 0; i < weights.Count; i++)
        {
            cumulative += weights[i];
            if (roll <= cumulative) return i;
        }

        return weights.Count - 1;
    }

    private void HandleExitChosen(DungeonRoom room, int doorIndex)
    {
        if (busy || room == null || room != currentRoom) return;

        int sign = SignLutuf;
        if (currentExitSigns != null && doorIndex >= 0 && doorIndex < currentExitSigns.Length)
        {
            sign = currentExitSigns[doorIndex];
        }
        else if (roomIndex >= plan.Count - 1)
        {
            sign = SignSanctuary;
        }

        if (sign == SignSanctuary)
        {
            GoToLobby();
            return;
        }

        nextChestKind = SignToChestKind(sign);
        int nextIndex = roomIndex + 1;
        if (nextIndex >= plan.Count)
        {
            GoToLobby();
            return;
        }

        EnterRoom(nextIndex);
    }

    private static ChestKind SignToChestKind(int sign)
    {
        switch (sign)
        {
            case SignKirinti: return ChestKind.Kirinti;
            case SignZar: return ChestKind.Zar;
            default: return ChestKind.Lutuf;
        }
    }

    // =====================================================================
    // Ölüm Akışı (korunur)
    // =====================================================================

    private void HandlePlayerDeath()
    {
        if (busy || handlingDeath) return;
        if (DeathScreen.Instance != null && DeathScreen.Instance.IsPlaying) return;
        StartCoroutine(LoseRunRoutine());
    }

    private IEnumerator LoseRunRoutine()
    {
        busy = true;
        handlingDeath = true;
        GamePause.ForceResume();

        // Ölüm geçişi süresince hareket ve zar atışı kapalı kalır; GoToLobby sonunda açılır.
        SetPlayerInputEnabled(false);

        DeathScreen deathScreen = DeathScreen.Instance;
        if (deathScreen != null)
        {
            yield return StartCoroutine(deathScreen.Play(GoToLobby));
        }
        else
        {
            Say("Zindanı kaybettin — ödül yok", runEndDelay);
            yield return new WaitForSecondsRealtime(runEndDelay);
            GoToLobby();
        }

        busy = false;
        handlingDeath = false;
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    private DungeonData FindHighestUnlockedDungeon(int realmSlot)
    {
        if (realms == null || realmSlot < 0 || realmSlot >= realms.Length) return null;

        RealmData realm = realms[realmSlot];
        if (realm == null || realm.Dungeons == null || realm.Dungeons.Length == 0) return null;

        PlayerProgress progress = PlayerProgress.Instance;
        DungeonData[] list = realm.Dungeons;

        for (int i = list.Length - 1; i >= 0; i--)
        {
            DungeonData d = list[i];
            if (d == null) continue;
            if (progress == null || progress.IsDungeonUnlocked(realm.RealmIndex, d.Index))
            {
                return d;
            }
        }

        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] != null) return list[i];
        }

        return null;
    }

    private DungeonData FindBossDungeon(int realmSlot)
    {
        if (realms == null || realmSlot < 0 || realmSlot >= realms.Length) return null;

        RealmData realm = realms[realmSlot];
        if (realm == null || realm.Dungeons == null || realm.Dungeons.Length == 0) return null;

        DungeonData[] list = realm.Dungeons;
        if (list.Length > 8 && list[8] != null) return list[8];

        for (int i = list.Length - 1; i >= 0; i--)
        {
            if (list[i] != null && list[i].IsBossDungeon) return list[i];
        }

        for (int i = list.Length - 1; i >= 0; i--)
        {
            if (list[i] != null) return list[i];
        }

        return null;
    }

    private void SubscribeRoom(DungeonRoom room)
    {
        UnsubscribeRoom();
        if (room == null) return;

        room.OnCleared += HandleRoomCleared;
        room.OnExitChosen += HandleExitChosen;
        subscribedRoom = room;
    }

    private void UnsubscribeRoom()
    {
        if (subscribedRoom == null) return;

        subscribedRoom.OnCleared -= HandleRoomCleared;
        subscribedRoom.OnExitChosen -= HandleExitChosen;
        subscribedRoom = null;
    }

    private void DeactivateAllRooms()
    {
        if (rooms == null) return;

        for (int i = 0; i < rooms.Length; i++)
        {
            if (rooms[i] != null) rooms[i].Deactivate();
        }
    }

    /// <summary>Çatlak zarları temizler ve oyuncu canını/zar havuzunu tek seferde tam doldurur.</summary>
    private void ResetDiceAndHealth()
    {
        if (diceManager != null) diceManager.ClearCracked();

        if (playerHealth != null)
        {
            playerHealth.ResetHealth();
        }
        else if (diceManager != null)
        {
            diceManager.RefillToMax();
        }
    }

    /// <summary>Ölüm ekranı sırasında oyuncu hareketi ve zar atışını kapatıp açar.</summary>
    private void SetPlayerInputEnabled(bool enabled)
    {
        if (player != null) player.enabled = enabled;
        if (diceManager != null) diceManager.enabled = enabled;
    }

    private static void ClearProjectiles()
    {
        EnemyProjectile[] projectiles = FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None);
        for (int i = 0; i < projectiles.Length; i++)
        {
            if (projectiles[i] != null) Destroy(projectiles[i].gameObject);
        }
    }

    private void EnsureNavVerticesCached()
    {
        if (navVerticesCached) return;

        NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
        if (tri.vertices != null && tri.vertices.Length > 0)
        {
            cachedNavVertices = tri.vertices;
            navVerticesCached = true;
        }
    }

    private bool TryGetLobbyWalkableBounds(List<Vector3> outVertices, out Bounds bounds)
    {
        if (outVertices != null) outVertices.Clear();

        if (lobbyBounds.size.x <= 0.01f || lobbyBounds.size.z <= 0.01f)
        {
            bounds = default;
            return false;
        }

        bool hasNav = cachedNavVertices != null && cachedNavVertices.Length > 0;
        if (hasNav && (outVertices != null || !lobbyWalkableResolved))
        {
            float minX = lobbyBounds.min.x - 3f;
            float maxX = lobbyBounds.max.x + 3f;
            float minZ = lobbyBounds.min.z - 3f;
            float maxZ = lobbyBounds.max.z + 3f;

            bool navFound = false;
            Bounds navBounds = default;

            for (int i = 0; i < cachedNavVertices.Length; i++)
            {
                Vector3 v = cachedNavVertices[i];
                if (v.x < minX || v.x > maxX || v.z < minZ || v.z > maxZ) continue;

                if (outVertices != null) outVertices.Add(v);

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

            if (!lobbyWalkableResolved)
            {
                if (navFound)
                {
                    navBounds.Expand(new Vector3(1f, 0f, 1f));
                    if (lobbySpawn != null) navBounds.Encapsulate(lobbySpawn.position);
                    resolvedLobbyBounds = navBounds;
                }
                else
                {
                    resolvedLobbyBounds = lobbyBounds;
                }
                lobbyWalkableResolved = true;
            }
        }
        else if (!lobbyWalkableResolved)
        {
            resolvedLobbyBounds = lobbyBounds;
            lobbyWalkableResolved = true;
        }

        bounds = resolvedLobbyBounds;
        return bounds.size.x > 0.01f && bounds.size.z > 0.01f;
    }

    private void ApplyCameraBoundsForLobby(bool snap)
    {
        EnsureNavVerticesCached();
        if (TryGetLobbyWalkableBounds(walkableVertexBuffer, out Bounds activeLobbyBounds))
        {
            ApplyCameraWalkableBounds(activeLobbyBounds, walkableVertexBuffer, snap);
        }
    }

    private void ApplyCameraBoundsForRoom(DungeonRoom room, bool snap = false)
    {
        EnsureNavVerticesCached();
        if (room != null && room.TryGetWalkableBounds(cachedNavVertices, walkableVertexBuffer, out Bounds roomBounds))
        {
            ApplyCameraWalkableBounds(roomBounds, walkableVertexBuffer, snap);
        }
    }

    private void ApplyCameraWalkableBounds(Bounds bounds, List<Vector3> walkableVertices, bool snap)
    {
        if (isoCamera == null) isoCamera = FindFirstObjectByType<IsometricCamera>();
        if (isoCamera == null) return;
        if (bounds.size.x <= 0.01f || bounds.size.z <= 0.01f) return;

        if (walkableVertices != null && walkableVertices.Count > 0)
        {
            isoCamera.SetWalkableBounds(bounds, walkableVertices, snap);
        }
        else
        {
            isoCamera.SetBounds(bounds, snap);
        }
    }

    private void SnapCameraAndRefreshOcclusion(DungeonRoom activeRoom)
    {
        if (isoCamera == null) isoCamera = FindFirstObjectByType<IsometricCamera>();
        if (isoCamera != null) isoCamera.SnapToTarget();

        if (onuKapatan == null && isoCamera != null)
        {
            onuKapatan = isoCamera.GetComponent<OnuKapatanSaydamlastirma>();
        }
        if (onuKapatan != null)
        {
            onuKapatan.AlaniYenile(activeRoom);
            onuKapatan.HemenTara();
        }
    }

    private static void Say(string message, float duration)
    {
        if (PrototipHud.Instance != null) PrototipHud.Instance.ShowMessage(message, duration);
    }
}
