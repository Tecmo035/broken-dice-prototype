using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Oyuncunun zar havuzunun sahibi. Zar sayısı değiştikçe zarları doğurur/yok eder,
/// sol tıkı tek yerden okuyup ELDEKİ BİR zarı atar ve eldeki zarları göğüs
/// noktası çevresinde bir yüzük hâlinde dizer.
///
/// Tüm zarlar havadaysa oyuncu silahsızdır: atış yapılamaz. Oyunun ana gerilimi bu.
/// </summary>
public class DiceManager : MonoBehaviour
{
    /// <summary>Sahnedeki tek örnek. Kullanmadan önce null kontrolü yapılmalı.</summary>
    public static DiceManager Instance { get; private set; }

    [Header("Havuz")]
    [SerializeField, Tooltip("Zar prefabı.")]
    private GameObject dicePrefab;
    [SerializeField, Tooltip("Hiçbir eşya/stat bonusu yokken sahip olunan başlangıç zar sayısı.")]
    private int baseDiceCount = 3;
    [SerializeField, Tooltip("Zar sayısının mutlak üst sınırı.")]
    private int maxDiceCount = 5;
    [SerializeField, Tooltip("Kaç Dayanıklılık seviyesinde +1 azami zar kazanılır.")]
    private int dicePerEnduranceLevels = 5;

    [Header("Elde Dizilim")]
    // 0.42'de küçültülmüş zarlar bile kol/gövdeye ~0,17 giriyordu; 0.75 her açıda ~0,08 boşluk bırakır
    [SerializeField, Tooltip("Eldeki zarların göğüs noktası çevresindeki yüzük yarıçapı.")]
    private float holdOrbitRadius = 0.75f;
    [SerializeField, Tooltip("Yüzüğün dönme hızı (derece/saniye).")]
    private float holdOrbitSpeed = 35f;

    [Header("Çatlama Düşüşü")]
    [SerializeField, Tooltip("Eldeki zar çatladığında vuruş yönünün tersine savrulma mesafesi (birim).")]
    private float crackedDropDistance = 2.2f;
    [SerializeField, Tooltip("Savrulan çatlak zarın duvardan uzak kalma payı (birim).")]
    private float crackedWallMargin = 0.45f;

    [Header("Referanslar")]
    [SerializeField, Tooltip("Zarları atan oyuncu.")]
    private PlayerController player;
    [SerializeField, Tooltip("Eldeki zarların çevresinde döndüğü göğüs noktası (Elçi'deki Gogus_Zar).")]
    private Transform chestPoint;
    [SerializeField, Tooltip("Zar fırlatıldığında çıkış konumu (Elçi'deki El_R_Zar).")]
    private Transform throwOrigin;

    private readonly List<Dice> dice = new List<Dice>();
    private readonly RaycastHit[] dropHitBuffer = new RaycastHit[16];
    private int debugDiceOverride;

    /// <summary>Sahip olunan toplam zar sayısı (sağlam + çatlak).</summary>
    public int TotalDice => dice.Count;

    /// <summary>Havuzdaki etkin zarların salt-okunur listesi (HUD zar tepsisi buradan okur).</summary>
    public IReadOnlyList<Dice> ActiveDice => dice;

    /// <summary>Sağlam zar sayısı (Elçi'nin canı).</summary>
    public int IntactCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < dice.Count; i++)
            {
                if (dice[i] != null && dice[i].IsIntact) count++;
            }
            return count;
        }
    }

    /// <summary>Kalıcı zar tavanı: hata ayıklama zorlaması varsa o, yoksa taban + Dayanıklılık + eşya katkısı.</summary>
    public int MaxDice
    {
        get
        {
            int upper = Mathf.Max(1, maxDiceCount);
            if (debugDiceOverride > 0) return Mathf.Clamp(debugDiceOverride, 1, upper);
            PlayerProgress progress = PlayerProgress.Instance;
            int endurance = progress != null ? Mathf.Max(0, progress.Endurance) : 0;
            bool hasBag = ItemDiceBonus > 0;
            return AzamiZarHesapla(endurance, hasBag, baseDiceCount, dicePerEnduranceLevels, upper);
        }
    }

    /// <summary>Verilen Dayanıklılık seviyesi ve Yedek Zar Kesesi durumu için azami zar sayısını hesaplar.</summary>
    public static int AzamiZarHesapla(
        int dayaniklilikSeviyesi,
        bool yedekZarKesesiVar,
        int tabanZar,
        int seviyeBasinaZar,
        int ustSinir)
    {
        int adim = Mathf.Max(1, seviyeBasinaZar);
        int tavan = Mathf.Max(1, ustSinir);
        int dayaniklilikBonus = Mathf.Max(0, dayaniklilikSeviyesi) / adim;
        int esyaBonus = yedekZarKesesiVar ? 1 : 0;
        return Mathf.Clamp(Mathf.Max(1, tabanZar) + dayaniklilikBonus + esyaBonus, 1, tavan);
    }

    /// <summary>Sahnedeki etkin DiceManager (veya GameBalance) ayarlarıyla azami zar sayısını önizler.</summary>
    public static int AzamiZarOnizle(int dayaniklilikSeviyesi, bool yedekZarKesesiVar, GameBalance balance = null)
    {
        if (Instance != null)
        {
            return AzamiZarHesapla(
                dayaniklilikSeviyesi,
                yedekZarKesesiVar,
                Instance.baseDiceCount,
                Instance.dicePerEnduranceLevels,
                Instance.maxDiceCount);
        }

        GameBalance b = balance != null ? balance : GameBalance.Get();
        return AzamiZarHesapla(
            dayaniklilikSeviyesi,
            yedekZarKesesiVar,
            b.BaseDice,
            b.EnduranceLevelsPerDice,
            b.MaxDice);
    }

    /// <summary>Azami zar sayısını artıran Dayanıklılık adımını döner.</summary>
    public static int EtkinDayaniklilikAdimi(GameBalance balance = null)
    {
        if (Instance != null) return Mathf.Max(1, Instance.dicePerEnduranceLevels);
        GameBalance b = balance != null ? balance : GameBalance.Get();
        return Mathf.Max(1, b.EnduranceLevelsPerDice);
    }

    /// <summary>Zar sayısının mutlak üst sınırını döner.</summary>
    public static int EtkinZarUstSiniri(GameBalance balance = null)
    {
        if (Instance != null) return Mathf.Max(1, Instance.maxDiceCount);
        GameBalance b = balance != null ? balance : GameBalance.Get();
        return Mathf.Max(1, b.MaxDice);
    }

    /// <summary>Hata ayıklama: zar sayısını doğrudan 1..maxDiceCount arası sabitler (0 = normal hesap) ve havuzu yeniler.</summary>
    public void DebugSetDiceCount(int count)
    {
        int upper = Mathf.Max(1, maxDiceCount);
        debugDiceOverride = count <= 0 ? 0 : Mathf.Clamp(count, 1, upper);
        RefillToMax();
    }

    public int MaxDiceCount => maxDiceCount;

    /// <summary>Şu anda elde kaç zar var?</summary>
    public int HeldCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < dice.Count; i++)
            {
                if (dice[i] != null && dice[i].IsHeld) count++;
            }
            return count;
        }
    }

    /// <summary>Atış yapılabilir mi? (elde en az bir zar varsa)</summary>
    public bool CanThrow => HeldCount > 0;

    /// <summary>Zarların menzili (göstergeyi çizen AimIndicator bunu okur).</summary>
    public float Range => dice.Count > 0 && dice[0] != null ? dice[0].Range : 12f;

    /// <summary>Eski çağrılarla uyum: kalıcı zar tavanını döner.</summary>
    public int DesiredCount => MaxDice;

    /// <summary>Sahip olunan zar sayısı kalıcı tavanın altındaysa yeni zar eklenebilir.</summary>
    public bool CanAddDice => dice.Count < MaxDice;

    /// <summary>Eldeki zarların toplandığı göğüs noktası; atanmamışsa oyuncunun ChestPoint'i kullanılır.</summary>
    public Transform ChestPoint
    {
        get => chestPoint != null ? chestPoint : (player != null ? player.ChestPoint : null);
        set => chestPoint = value;
    }

    /// <summary>Zar fırlatıldığında çıkış konumu (El_R_Zar); atanmamışsa ChestPoint kullanılır.</summary>
    public Transform ThrowOrigin
    {
        get => throwOrigin;
        set => throwOrigin = value;
    }

    /// <summary>Zar havuzu değiştiğinde (eklenme, çatlama, toparlanma, yok olma) tetiklenir.</summary>
    public event System.Action OnDiceChanged;

    /// <summary>Son sağlam zar da çatladığında (IntactCount == 0) tetiklenir.</summary>
    public event System.Action OnAllDiceBroken;

    /// <summary>Elden bir zar fırlatıldığında tetiklenir.</summary>
    public event System.Action OnThrow;

    /// <summary>Bir zar oyuncuya geri dönmeye başladığında veya çatlak zar toplandığında tetiklenir.</summary>
    public event System.Action OnRecall;

    /// <summary>Dayanıklılık statının kalıcı zar tavanına katkısı.</summary>
    private int EnduranceBonus
    {
        get
        {
            PlayerProgress progress = PlayerProgress.Instance;
            if (progress == null) return 0;

            int step = Mathf.Max(1, dicePerEnduranceLevels);
            return Mathf.Max(0, progress.Endurance) / step;
        }
    }

    /// <summary>Yedek Zar Kesesi eşyasının katkısı.</summary>
    private int ItemDiceBonus
    {
        get
        {
            PlayerLoadout loadout = PlayerLoadout.Instance;
            return loadout != null && loadout.Has(ItemId.SpareDiceBag) ? 1 : 0;
        }
    }

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < dice.Count; i++)
        {
            Dice d = dice[i];
            if (d == null) continue;
            d.StateChanged -= HandleDieStateChanged;
            d.Expired -= HandleDieExpired;
            d.Restored -= HandleDieRestored;
        }

        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        RefillToMax();
    }

    private void Update()
    {
        // Menüden "Devam" tıklaması aynı karede zar fırlatmasın
        if (GamePause.Paused || GamePause.ChangedThisFrame) return;

        LayoutHeldDice();

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;

        ThrowOne();
    }

    /// <summary>Her sol tık eldeki BİR zarı atar.</summary>
    public bool ThrowOne()
    {
        if (player == null) return false;

        for (int i = 0; i < dice.Count; i++)
        {
            Dice d = dice[i];
            if (d == null || !d.IsHeld) continue;

            // Atış gecikmesiz başlar; ThrowOrigin (El_R_Zar) bağlıysa zar oradan çıkar.
            bool atildi = throwOrigin != null
                ? d.Throw(player.AimDirection, throwOrigin.position)
                : d.Throw(player.AimDirection);
            if (atildi) OnThrow?.Invoke();
            return atildi;
        }

        return false;
    }

    /// <summary>Mevcut zar sayısı kalıcı tavanın altındaysa elde yeni bir zar doğurur.</summary>
    public bool AddDie()
    {
        PruneNullDice();
        if (dice.Count >= MaxDice) return false;

        Dice spawned = SpawnDie();
        if (spawned == null) return false;

        LayoutHeldDice();
        OnDiceChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Bütün mevcut zarları yok edip kalıcı tavan (MaxDice) kadar yeni zar ele doğurur.
    /// Lobide ve koşu başında kullanılır.
    /// </summary>
    public void RefillToMax()
    {
        // DungeonManager.Start bizden önce çağırabilir; oyuncu referansı hazır olmalı.
        if (player == null) player = FindFirstObjectByType<PlayerController>();

        for (int i = dice.Count - 1; i >= 0; i--)
        {
            DestroyDie(dice[i]);
        }
        dice.Clear();

        if (dicePrefab == null)
        {
            Debug.LogWarning("[Zar Prototip] Zar prefabı bağlanmamış, havuz kurulamadı.");
            OnDiceChanged?.Invoke();
            return;
        }

        int target = MaxDice;
        for (int i = 0; i < target; i++)
        {
            if (SpawnDie() == null) break;
        }

        LayoutHeldDice();
        OnDiceChanged?.Invoke();
    }

    /// <summary>
    /// Havuzu kalıcı tavana göre yeniler. Eski çağrılarla uyum için RefillToMax'i çağırır.
    /// </summary>
    public void Rebuild()
    {
        RefillToMax();
    }

    /// <summary>
    /// Bir sağlam zarı çatlatıp yere düşürür: önce eldekilere, yoksa havadaki
    /// oyuncuya en yakın sağlam zara öncelik verir. Son sağlam zar çatladıysa
    /// OnAllDiceBroken olayını tetikler.
    /// </summary>
    public bool CrackOne(Vector3 hitFrom)
    {
        PruneNullDice();

        Dice candidate = null;

        // 1) Öncelik eldeki sağlam zarlarda.
        for (int i = 0; i < dice.Count; i++)
        {
            Dice d = dice[i];
            if (d != null && d.IsHeld)
            {
                candidate = d;
                break;
            }
        }

        // 2) Elde zar yoksa, sağlam ve havada olanlardan oyuncuya en yakınını seç.
        if (candidate == null)
        {
            Vector3 origin = player != null ? player.transform.position : hitFrom;
            float bestSqr = float.MaxValue;

            for (int i = 0; i < dice.Count; i++)
            {
                Dice d = dice[i];
                if (d == null || !d.IsIntact || d.IsHeld) continue;

                float sqr = (d.transform.position - origin).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    candidate = d;
                }
            }
        }

        if (candidate == null) return false;

        // Eldeki zar oyuncunun tam üstüne düşüp anında toplanmasın diye vuruş yönünün tersine savrulur.
        if (candidate.IsHeld && player != null)
        {
            candidate.transform.position = ComputeHeldDropPosition(hitFrom);
        }

        if (!candidate.Crack()) return false;

        LayoutHeldDice();
        OnDiceChanged?.Invoke();

        if (IntactCount == 0) OnAllDiceBroken?.Invoke();

        return true;
    }

    /// <summary>Eldeki zarın çatlayınca düşeceği duvar-duyarlı konumu hesaplar.</summary>
    private Vector3 ComputeHeldDropPosition(Vector3 hitFrom)
    {
        Transform gogus = ChestPoint;
        Vector3 origin = gogus != null ? gogus.position : player.transform.position;
        Vector3 away = player.transform.position - hitFrom;
        away.y = 0f;
        if (away.sqrMagnitude < 0.0001f)
        {
            away = -player.AimDirection;
            away.y = 0f;
        }
        if (away.sqrMagnitude < 0.0001f) away = Vector3.back;
        away.Normalize();

        float targetDist = Mathf.Max(0f, crackedDropDistance);
        if (targetDist <= 0.001f) return origin;

        Vector3 right = new Vector3(away.z, 0f, -away.x);
        Vector3 bestDir = away;
        float bestDist = -1f;

        // Önce vuruştan uzağa, duvar engelliyorsa yanlara ya da karşıya bak.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            Vector3 dir;
            if (attempt == 0) dir = away;
            else if (attempt == 1) dir = right;
            else if (attempt == 2) dir = -right;
            else dir = -away;

            float clearDist = ClearDropDistance(origin, dir, targetDist);
            if (clearDist >= targetDist - 0.001f)
            {
                return origin + dir * targetDist;
            }

            if (clearDist > bestDist)
            {
                bestDist = clearDist;
                bestDir = dir;
            }
        }

        return origin + bestDir * Mathf.Max(0f, bestDist);
    }

    private float ClearDropDistance(Vector3 origin, Vector3 direction, float maxDistance)
    {
        float margin = Mathf.Max(0f, crackedWallMargin);
        int count = Physics.RaycastNonAlloc(
            origin, direction, dropHitBuffer, maxDistance + margin,
            ~0, QueryTriggerInteraction.Ignore);

        float nearest = maxDistance;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = dropHitBuffer[i];
            if (hit.collider == null) continue;
            if (player != null && hit.collider.transform.IsChildOf(player.transform)) continue;
            if (hit.collider.GetComponentInParent<EnemyHealth>() != null) continue;

            float usable = Mathf.Max(0f, hit.distance - margin);
            if (usable < nearest) nearest = usable;
        }

        return nearest;
    }

    /// <summary>Yerdeki bütün çatlak zarları hemen yok eder (ölüm veya lobi dönüşünde).</summary>
    public void ClearCracked()
    {
        bool removed = false;

        for (int i = dice.Count - 1; i >= 0; i--)
        {
            Dice d = dice[i];
            if (d == null)
            {
                dice.RemoveAt(i);
                removed = true;
                continue;
            }

            if (!d.IsIntact)
            {
                dice.RemoveAt(i);
                DestroyDie(d);
                removed = true;
            }
        }

        if (removed)
        {
            LayoutHeldDice();
            OnDiceChanged?.Invoke();
        }
    }

    /// <summary>Bütün zarları ele döndürür (oda ve koşu geçişlerinde).</summary>
    public void ResetAll()
    {
        bool anyRestored = false;

        for (int i = 0; i < dice.Count; i++)
        {
            Dice d = dice[i];
            if (d == null) continue;
            if (!d.IsIntact) anyRestored = true;
            d.ResetToHand();
        }

        LayoutHeldDice();
        if (anyRestored) OnDiceChanged?.Invoke();
    }

    /// <summary>
    /// Verilen düşmanın başında, bu zar dışında kaç zar dönüyor?
    /// Zar kendi kayma yuvasını buradan öğrenir, üst üste binmesinler diye.
    /// </summary>
    public int CountRollingOn(EnemyHealth enemy, Dice except)
    {
        if (enemy == null) return 0;

        int count = 0;
        for (int i = 0; i < dice.Count; i++)
        {
            Dice d = dice[i];
            if (d == null || d == except) continue;
            if (d.RollingTarget == enemy) count++;
        }

        return count;
    }

    private Dice SpawnDie()
    {
        if (dicePrefab == null)
        {
            Debug.LogWarning("[Zar Prototip] Zar prefabı bağlanmamış, zar doğurulamadı.");
            return null;
        }

        if (player == null) player = FindFirstObjectByType<PlayerController>();

        GameObject go = Instantiate(dicePrefab, transform);
        go.name = "Zar" + (dice.Count + 1);

        if (!go.TryGetComponent(out Dice d))
        {
            Debug.LogError("[Zar Prototip] Zar prefabında Dice bileşeni yok.");
            Destroy(go);
            return null;
        }

        d.SetPlayer(player);
        d.ResetToHand();
        d.StateChanged += HandleDieStateChanged;
        d.Expired += HandleDieExpired;
        d.Restored += HandleDieRestored;
        dice.Add(d);
        return d;
    }

    private void DestroyDie(Dice d)
    {
        if (d == null) return;
        d.StateChanged -= HandleDieStateChanged;
        d.Expired -= HandleDieExpired;
        d.Restored -= HandleDieRestored;
        Destroy(d.gameObject);
    }

    private void PruneNullDice()
    {
        for (int i = dice.Count - 1; i >= 0; i--)
        {
            if (dice[i] == null) dice.RemoveAt(i);
        }
    }

    private void HandleDieStateChanged(Dice die, DiceState next)
    {
        if (next == DiceState.Returning)
        {
            OnRecall?.Invoke();
        }
    }

    private void HandleDieExpired(Dice die)
    {
        if (die == null) return;

        dice.Remove(die);
        DestroyDie(die);
        LayoutHeldDice();
        OnDiceChanged?.Invoke();
    }

    private void HandleDieRestored(Dice die)
    {
        LayoutHeldDice();
        OnDiceChanged?.Invoke();
        OnRecall?.Invoke();
    }

    /// <summary>Yalnızca eldeki zarları göğüs noktası çevresinde yavaşça dönen bir yüzüğe dizer.</summary>
    private void LayoutHeldDice()
    {
        int heldTotal = 0;
        for (int i = 0; i < dice.Count; i++)
        {
            if (dice[i] != null && dice[i].IsHeld) heldTotal++;
        }

        if (heldTotal == 0) return;

        float spin = Time.time * holdOrbitSpeed;
        int slot = 0;

        for (int i = 0; i < dice.Count; i++)
        {
            Dice d = dice[i];
            if (d == null || !d.IsHeld) continue;

            if (heldTotal <= 1)
            {
                d.HoldOffset = Vector3.zero;
                return;
            }

            float angle = (360f / heldTotal) * slot + spin;
            d.HoldOffset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * holdOrbitRadius;
            slot++;
        }
    }
}
