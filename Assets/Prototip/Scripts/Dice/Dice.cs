using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Zarın bulunduğu durum.</summary>
public enum DiceState
{
    /// <summary>Elde: atılmaya hazır.</summary>
    Held,
    /// <summary>Uçuyor: düz çizgide ilk düşmana ya da duvara kadar.</summary>
    Flying,
    /// <summary>Düşmanın başında dönüyor: sonuç henüz belli değil.</summary>
    Rolling,
    /// <summary>Zincir sıçraması: başka bir düşmana güdümlü gidiyor.</summary>
    Chaining,
    /// <summary>Geri dönüyor: oyuncuya güdümlü uçuyor.</summary>
    Returning,
    /// <summary>Çatlak: yere düştü, süre bitmeden toplanmazsa kaybolur.</summary>
    Cracked
}

/// <summary>
/// Oyuncunun silahı olan zarın TEK bir tanesi. Birden fazla zar olabilir ve
/// her biri kendi durum makinesini bağımsız yürütür; hepsi ayrı ayrı geri gelir.
///
/// Girdi okumak, menzil çizgisi çizmek ve hasar hesabı bu sınıfın işi değil:
/// DiceManager sol tıkı okur, AimIndicator çizgiyi çizer, CombatModifiers
/// hasarı hesaplar. Hasarın UYGULANMASI da sonuç göstergesi düşmana değdiğinde
/// DiceResultDisplay tarafından yapılır.
/// </summary>
public class Dice : MonoBehaviour
{
    [Header("Fırlatma")]
    [SerializeField, Tooltip("Gidiş hızı (birim/saniye).")]
    private float throwSpeed = 26f;
    [SerializeField, Tooltip("Azami menzil (birim). Bu mesafede düşman yoksa ıskalar.")]
    private float range = 12f;
    [SerializeField, Tooltip("Çarpışma yarıçapı; büyük değer nişanı bağışlayıcı yapar.")]
    private float hitRadius = 0.35f;

    [Header("Dönme")]
    [SerializeField, Tooltip("Düşmanın başında dönme süresi (saniye).")]
    private float rollDuration = 0.8f;
    [SerializeField, Tooltip("Dönerken takla hızı (derece/saniye).")]
    private float rollSpinSpeed = 900f;
    [SerializeField, Tooltip("Aynı düşmanda birden fazla zar varken yana kaçma yarıçapı.")]
    private float rollSpreadRadius = 0.5f;
    [SerializeField, Tooltip("Aynı düşmanda birden fazla zar varken üst üste binmemesi için yükseklik artışı.")]
    private float rollSpreadHeight = 0.34f;

    [Header("Geri Dönüş")]
    [SerializeField, Tooltip("Oyuncuya dönüş hızı (birim/saniye).")]
    private float returnSpeed = 30f;
    [SerializeField, Tooltip("Bu yarıçapa girince zar yakalanır (birim).")]
    private float catchRadius = 1f;

    [Header("Zincir Sıçraması")]
    [SerializeField, Tooltip("Sıçrama hızı (birim/saniye).")]
    private float chainSpeed = 24f;
    [SerializeField, Tooltip("Hedefe bu kadar yaklaşınca dönmeye başlar (birim).")]
    private float chainArriveRadius = 0.8f;

    [Header("His")]
    [SerializeField, Tooltip("Normal vuruşta kamera sarsıntı şiddeti.")]
    private float normalShake = 0.12f;
    [SerializeField, Tooltip("Normal vuruşta sarsıntı süresi (saniye).")]
    private float normalShakeTime = 0.12f;
    [SerializeField, Tooltip("Kritikte kamera sarsıntı şiddeti.")]
    private float critShake = 0.65f;
    [SerializeField, Tooltip("Kritikte sarsıntı süresi (saniye).")]
    private float critShakeTime = 0.3f;
    [SerializeField, Tooltip("Kritikte zaman ölçeği (1 = yavaşlama yok).")]
    private float hitStopScale = 0.04f;
    [SerializeField, Tooltip("Kritikte zaman yavaşlaması süresi (gerçek saniye).")]
    private float hitStopDuration = 0.06f;
    [SerializeField, Min(0.04f), Tooltip("Zar düşman üstünde dönerken altın parıltı aralığı (saniye).")]
    private float rollSparkleInterval = 0.12f;

    [Header("Görsel")]
    [SerializeField, Tooltip("Uçarken takla hızı (derece/saniye).")]
    private float flightSpinSpeed = 540f;
    [SerializeField, Tooltip("Eldeyken yavaş dönüş hızı (derece/saniye).")]
    private float idleSpinSpeed = 60f;
    [SerializeField, Min(0.1f), Tooltip("Dünyadaki zar modelinin görsel ölçek çarpanı (mevcut boyutun ~1,6 katı).")]
    private float modelScale = 1.6f;
    [SerializeField, Range(0.2f, 1f), Tooltip("Eldeyken (Elçi'nin etrafında dönerken) model ölçeğine uygulanan küçültme oranı.")]
    private float heldScaleFactor = 0.5f;
    [SerializeField, Min(0.1f), Tooltip("Elde küçük / uçarken tam boy ölçek geçişinin hızı.")]
    private float scaleBlendSpeed = 14f;
    [SerializeField, Tooltip("Zar modellerinin bulunduğu 'Model' kökü (boşsa Awake'te bulunur).")]
    private Transform modelRoot;
    [SerializeField, Min(1.01f), Tooltip("Altın arka-yüz dış hat kafesinin ölçek çarpanı.")]
    private float outlineScale = 1.07f;
    [SerializeField, Tooltip("URP Unlit altın (#F2B84B) dış hat malzemesi (boşsa çalışma zamanında üretilir).")]
    private Material goldOutlineMaterial;

    [Header("Tip Etiketi ve Sonuç Yüksekliği")]
    [SerializeField, Tooltip("Düşmanın üstünde dönerken zarın yüz tipini ('d8') gösteren 3B TMP etiketi.")]
    private TextMeshPro typeLabel;
    [SerializeField, Tooltip("Dönerken tip etiketinin zarın üstündeki yüksekliği (birim).")]
    private float typeLabelHeight = 0.68f;
    [SerializeField, Tooltip("Sonuç göstergesinin zarın üstündeki yüksekliği (birim).")]
    private float displayHeight = 1.08f;
    [SerializeField, Tooltip("Tip etiketinin TMP yazı boyutu.")]
    private float typeLabelFontSize = 3.4f;

    [Header("Çatlama")]
    [SerializeField, Tooltip("Çatlak zarın yerde kalma süresi (saniye).")]
    private float crackedLifetime = 3f;
    [SerializeField, Tooltip("Oyuncu bu yarıçapa girince çatlak zar toplanır (birim).")]
    private float pickupRadius = 1.3f;
    [SerializeField, Tooltip("Çatlak zarın yere düştükten sonra toplanabilir olması için kısa bekleme (saniye).")]
    private float crackedPickupDelay = 0.25f;
    [SerializeField, Tooltip("Çatlak zarın gövde rengi (koyu kırmızımsı/gri).")]
    private Color crackedColor = new Color(0.45f, 0.22f, 0.22f, 1f);
    [SerializeField, Tooltip("Yerdeki çatlak zarın zemin üstü yüksekliği (ışın zemin bulamazsa da bu Y kullanılır).")]
    private float crackedGroundHeight = 0.25f;
    [SerializeField, Tooltip("Zemin arayan ışının zarın üstünden başlama payı (birim).")]
    private float crackedGroundRayOffset = 1.5f;
    [SerializeField, Tooltip("Zemin arayan ışının azami uzunluğu (birim).")]
    private float crackedGroundRayDistance = 12f;
    [SerializeField, Tooltip("Yerdeki çatlak zarın zıplama genliği (birim).")]
    private float crackedBobAmplitude = 0.08f;
    [SerializeField, Tooltip("Yerdeki çatlak zarın zıplama hızı (radyan/saniye).")]
    private float crackedBobFrequency = 4.5f;
    [SerializeField, Tooltip("Yerdeki çatlak zarın dönme hızı (derece/saniye).")]
    private float crackedSpinSpeed = 90f;
    [SerializeField, Tooltip("Kalan süre bu değerin altına inince zar yanıp söner (saniye).")]
    private float crackedBlinkThreshold = 1f;
    [SerializeField, Tooltip("Son saniyedeki yanıp sönme frekansı (Hz).")]
    private float crackedBlinkFrequency = 8f;

    [Header("Referanslar")]
    [SerializeField, Tooltip("Zarı fırlatan oyuncu.")]
    private PlayerController player;
    [SerializeField, Tooltip("Zarın arkasındaki iz.")]
    private TrailRenderer trail;
    [SerializeField, Tooltip("Sonucu gösteren çerçeve prefabı (slot makinesi).")]
    private GameObject resultDisplayPrefab;

    [Header("Zar Modelleri (d4, d6, d8, d10, d12, d20)")]
    [SerializeField, Tooltip("Yüz sayısına göre sağlam zar FBX alt nesneleri (sırayla d4, d6, d8, d10, d12, d20).")]
    private GameObject[] faceModels;
    [SerializeField, Tooltip("Yüz sayısına göre çatlak zar FBX alt nesneleri (sırayla d4, d6, d8, d10, d12, d20).")]
    private GameObject[] crackedFaceModels;

    private const string OutlineObjectName = "DisHat";
    private const string TypeLabelObjectName = "TipEtiketi";

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int CullId = Shader.PropertyToID("_Cull");

    private static Material runtimeOutlineMaterial;

    private readonly RaycastHit[] hitBuffer = new RaycastHit[24];

    private Renderer[] bodyRenderers;
    private Renderer[] outlineRenderers;
    private Color[] originalColors;
    private MaterialPropertyBlock colorBlock;
    private PlayerProgress subscribedProgress;
    private Transform cameraTransform;
    private int cachedTypeLabelFaces = -1;
    private int activeFaceIndex = -1;
    private bool activeModelCracked;
    private bool renderersVisible = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeAssets()
    {
        runtimeOutlineMaterial = null;
    }

    private DiceState state = DiceState.Held;
    private EnemyHealth targetEnemy;
    private DiceResultDisplay display;
    private Vector3 flightDirection = Vector3.forward;
    private Vector3 crackedBasePosition;
    private float travelled;
    private float rollTimer;
    private float rollSparkleTimer;
    private float currentRollDuration;
    private float crackedTimer;
    private float currentCrackedDuration;
    private float crackedElapsed;
    private int bouncesLeft;
    private int chainsLeft;
    private int rollSlot;
    private int lastResult;
    private bool lastResultWasCrit;
    private int rollSequence;
    private bool secondChanceUsed;
    private bool crackedExpired;

    /// <summary>Zarın mevcut durumu.</summary>
    public DiceState State => state;

    /// <summary>Elde mi? (atılabilir mi)</summary>
    public bool IsHeld => state == DiceState.Held;

    /// <summary>Zar sağlam mı? (çatlak değilse true; Elçi'nin canına sayılır)</summary>
    public bool IsIntact => state != DiceState.Cracked;

    /// <summary>Zarın mevcut yüz sayısı (4, 6, 8, 10, 12, 20).</summary>
    public int FaceCount => ResolveCurrentFaceCount();

    /// <summary>En son gelen zar sonucu.</summary>
    public int LastResult => lastResult;

    /// <summary>En son gelen zar sonucu kritik (veya en yüksek yüz) müydü?</summary>
    public bool LastResultWasCrit => lastResultWasCrit;

    /// <summary>Her tamamlanan atışta artan sıra numarası (aynı sayı üst üste gelse de değişimi bildirir).</summary>
    public int RollSequence => rollSequence;

    /// <summary>Çatlak zarın yerde kalan süresi (saniye). Çatlak değilse 0 döner.</summary>
    public float CrackedTimeRemaining => state == DiceState.Cracked ? Mathf.Max(0f, crackedTimer) : 0f;

    /// <summary>Mevcut çatlama olayının toplam süresi (saniye; lütuf bonusu dâhil).</summary>
    public float CrackedDuration => currentCrackedDuration > 0f ? currentCrackedDuration : Mathf.Max(0.01f, crackedLifetime);

    /// <summary>Çatlak geri sayımının 1→0 arası doluluk oranı (radyal halka için).</summary>
    public float CrackedProgress01 => state == DiceState.Cracked ? Mathf.Clamp01(crackedTimer / CrackedDuration) : 0f;

    /// <summary>Menzil; menzil göstergesi bu değeri okur.</summary>
    public float Range => range;

    /// <summary>Dönerken üstünde durduğu düşman; dönmüyorsa null.</summary>
    public EnemyHealth RollingTarget => state == DiceState.Rolling ? targetEnemy : null;

    /// <summary>
    /// Eldeyken göğüs noktasına eklenen kayma. DiceManager her kare atar;
    /// böylece birden fazla zar üst üste binmez.
    /// </summary>
    public Vector3 HoldOffset { get; set; }

    /// <summary>Zarın durumu değiştiğinde yeni durumuyla tetiklenir.</summary>
    public event System.Action<Dice, DiceState> StateChanged;

    /// <summary>Zar dönmeyi bitirip sonuca ulaştığında (zar, sonuç, kritik mi) tetiklenir.</summary>
    public event System.Action<Dice, int, bool> Rolled;

    /// <summary>Çatlak zarın yerde kalma süresi dolduğunda tetiklenir (yönetici yok eder).</summary>
    public event System.Action<Dice> Expired;

    /// <summary>Çatlak zar oyuncu tarafından toplanıp ele döndüğünde tetiklenir.</summary>
    public event System.Action<Dice> Restored;

    /// <summary>Oyuncuyu bağlar (havuz zarı doğurduğunda çağrılır).</summary>
    public void SetPlayer(PlayerController owner)
    {
        player = owner;
    }

    private void Awake()
    {
        if (trail == null) trail = GetComponent<TrailRenderer>();
        EnsureGoldTrail();
        if (modelRoot == null) modelRoot = transform.Find("Model");

        ApplyModelScale();
        SyncFaceModel(state == DiceState.Cracked, true);
        EnsureGoldOutlines();
        RefreshModelRenderers();
        EnsureTypeLabel();
        UpdateTypeLabelVisibility();
    }

    private void OnEnable()
    {
        SubscribeProgress();
    }

    private void OnDisable()
    {
        UnsubscribeProgress();
    }

    private void Start()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (trail == null) trail = GetComponent<TrailRenderer>();
        SubscribeProgress();
        SyncFaceModel(state == DiceState.Cracked, true);
        if (state == DiceState.Held) ResetToHand();
    }

    private void OnDestroy()
    {
        UnsubscribeProgress();
        CancelDisplay();
    }

    private void SubscribeProgress()
    {
        PlayerProgress current = PlayerProgress.Instance;
        if (current == subscribedProgress) return;

        UnsubscribeProgress();
        if (current != null)
        {
            current.OnProgressChanged += HandleProgressChanged;
            subscribedProgress = current;
        }
    }

    private void UnsubscribeProgress()
    {
        if (subscribedProgress == null) return;
        subscribedProgress.OnProgressChanged -= HandleProgressChanged;
        subscribedProgress = null;
    }

    private void HandleProgressChanged()
    {
        SyncFaceModel(state == DiceState.Cracked, false);
        RefreshTypeLabelText();
    }

    private void LateUpdate()
    {
        if (GamePause.Paused) return;
        if (state != DiceState.Rolling || typeLabel == null || !typeLabel.gameObject.activeSelf) return;

        // Zar takla atarken tip etiketi ('d8') zarın üstünde düz ve kameraya dönük kalır.
        Transform labelTransform = typeLabel.transform;
        labelTransform.position = transform.position + Vector3.up * typeLabelHeight;

        if (cameraTransform == null)
        {
            Camera cam = Camera.main;
            if (cam != null) cameraTransform = cam.transform;
        }
        if (cameraTransform != null)
        {
            labelTransform.rotation = cameraTransform.rotation;
        }

        RefreshTypeLabelText();
    }

    private void Update()
    {
        if (GamePause.Paused) return;

        switch (state)
        {
            case DiceState.Held:
                UpdateHeld();
                break;
            case DiceState.Flying:
                UpdateFlying();
                break;
            case DiceState.Rolling:
                UpdateRolling();
                break;
            case DiceState.Chaining:
                UpdateChaining();
                break;
            case DiceState.Returning:
                UpdateReturning();
                break;
            case DiceState.Cracked:
                UpdateCracked();
                break;
        }

        UpdateHeldScale();
    }

    /// <summary>
    /// Eldeki zarlar Elçi'nin gövdesine girmesin diye küçük durur; atılınca
    /// yumuşak bir geçişle tam boya (modelScale) büyür, geri dönünce yine küçülür.
    /// </summary>
    private void UpdateHeldScale()
    {
        if (modelRoot == null) return;

        float hedef = Mathf.Max(0.1f, modelScale) * (state == DiceState.Held ? heldScaleFactor : 1f);
        float mevcut = modelRoot.localScale.x;
        if (Mathf.Approximately(mevcut, hedef)) return;

        float yeni = Mathf.MoveTowards(mevcut, hedef, scaleBlendSpeed * Mathf.Max(0.1f, modelScale) * Time.deltaTime);
        modelRoot.localScale = Vector3.one * yeni;
    }

    // --- Durumlar -------------------------------------------------------

    private void UpdateHeld()
    {
        transform.position = HoldPoint().position + HoldOffset;
        transform.Rotate(Vector3.up, idleSpinSpeed * Time.deltaTime, Space.Self);
    }

    private void UpdateFlying()
    {
        float dt = Time.deltaTime;

        ApplyHoming(dt);

        float step = CurrentThrowSpeed * dt;

        if (TryCast(transform.position, flightDirection, step,
                out EnemyHealth enemy, out Vector3 point, out Vector3 normal))
        {
            if (enemy != null)
            {
                BeginRoll(enemy);
                return;
            }

            // Duvara çarptı. Sekme buff'ı varsa bir kez yansıyıp yoluna devam eder.
            if (bouncesLeft > 0 && TryBounce(point, normal)) return;

            transform.position = point;
            BeginReturn();
            return;
        }

        transform.position += flightDirection * step;
        travelled += step;
        Tumble(flightSpinSpeed);

        // Menzil bitti: ıskaladı.
        if (travelled >= range) BeginReturn();
    }

    private void UpdateRolling()
    {
        // Dönme sırasında düşman ölürse zar hemen geri döner.
        if (targetEnemy == null || !targetEnemy.IsAlive)
        {
            CancelDisplay();
            BeginReturn();
            return;
        }

        // Düşman hareket etse de zar başının üstünü takip eder.
        Vector3 anchor = targetEnemy.HeadPoint + RollOffset();
        transform.position = anchor;
        Tumble(rollSpinSpeed);

        if (display != null) display.UpdateAnchor(anchor + Vector3.up * displayHeight);

        rollSparkleTimer -= Time.deltaTime;
        if (rollSparkleTimer <= 0f)
        {
            rollSparkleTimer = Mathf.Max(0.05f, rollSparkleInterval);
            if (VfxHavuzu.Instance != null) VfxHavuzu.Instance.OynatZarDonmeParilti(anchor);
            // Dönme tıkırtısı fırlatma sesini bastırmasın diye kısık çalınır
            AudioManager.Cal(SesId.ZarDonus, anchor, 0.35f);
        }

        rollTimer += Time.deltaTime;
        if (rollTimer >= currentRollDuration) Resolve();
    }

    private void UpdateChaining()
    {
        if (targetEnemy == null || !targetEnemy.IsAlive)
        {
            BeginReturn();
            return;
        }

        Vector3 destination = targetEnemy.HeadPoint;
        Vector3 toTarget = destination - transform.position;
        float distance = toTarget.magnitude;

        if (distance <= chainArriveRadius)
        {
            BeginRoll(targetEnemy);
            return;
        }

        Vector3 dir = toTarget / Mathf.Max(distance, 0.0001f);
        transform.position += dir * (chainSpeed * Time.deltaTime);
        Tumble(flightSpinSpeed);
    }

    private void UpdateReturning()
    {
        Vector3 holdPosition = HoldPoint().position + HoldOffset;
        Vector3 toHand = holdPosition - transform.position;
        float distance = toHand.magnitude;

        if (distance <= catchRadius)
        {
            Catch();
            return;
        }

        Vector3 dir = toHand / Mathf.Max(distance, 0.0001f);
        transform.position += dir * (CurrentReturnSpeed * Time.deltaTime);
        Tumble(flightSpinSpeed);
    }

    private void UpdateCracked()
    {
        if (crackedExpired) return;

        float dt = Time.deltaTime;
        crackedTimer -= dt;
        crackedElapsed += dt;

        // Yerde hafif zıplama ve dönme.
        float bob = Mathf.Abs(Mathf.Sin(crackedElapsed * crackedBobFrequency)) * crackedBobAmplitude;
        transform.position = crackedBasePosition + Vector3.up * bob;
        transform.Rotate(Vector3.up, crackedSpinSpeed * dt, Space.Self);

        // Oyuncu üstünden geçerse zar sağlam hâle gelip ele döner.
        if (player != null && crackedElapsed >= crackedPickupDelay)
        {
            Vector3 delta = player.transform.position - crackedBasePosition;
            delta.y = 0f;
            float radius = Mathf.Max(0.05f, pickupRadius);
            if (delta.sqrMagnitude < radius * radius)
            {
                Restore();
                return;
            }
        }

        // Süre bitti: yönetici zarı yok edecek.
        if (crackedTimer <= 0f)
        {
            crackedExpired = true;
            SetRenderersEnabled(false);
            Expired?.Invoke(this);
            return;
        }

        // Son saniyede uyarı olarak hızlıca yanıp söner.
        if (crackedTimer <= crackedBlinkThreshold)
        {
            float freq = Mathf.Max(1f, crackedBlinkFrequency);
            bool visible = Mathf.FloorToInt(crackedTimer * freq * 2f) % 2 == 0;
            SetRenderersEnabled(visible);
        }
        else
        {
            SetRenderersEnabled(true);
        }
    }

    // --- Geçişler -------------------------------------------------------

    /// <summary>
    /// Zarı verilen yöne fırlatır. Yalnızca zar eldeyken çalışır.
    /// DiceManager çağırır; her sol tık yalnızca BİR zarı atar.
    /// </summary>
    public bool Throw(Vector3 direction)
    {
        return Throw(direction, HoldPoint().position + HoldOffset);
    }

    /// <summary>
    /// Zarı belirtilen çıkış konumundan (ör. Elçi'nin El_R_Zar düğümü) verilen yöne anında fırlatır.
    /// </summary>
    public bool Throw(Vector3 direction, Vector3 spawnPosition)
    {
        if (state != DiceState.Held) return false;

        transform.position = spawnPosition;

        Vector3 dir = direction;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;

        flightDirection = dir.normalized;
        travelled = 0f;
        targetEnemy = null;
        secondChanceUsed = false;

        CombatModifiers mods = CombatModifiers.Instance;
        bouncesLeft = mods != null ? mods.BounceAllowance : 0;
        chainsLeft = mods != null ? mods.ChainAllowance : 0;

        SyncFaceModel(false, false);
        SetState(DiceState.Flying);
        SetTrail(true);
        if (VfxHavuzu.Instance != null) VfxHavuzu.Instance.OynatZarAtis(transform.position, flightDirection);
        // İmza sesi: her zar atışında hafif perde çeşitliliğiyle tıkırtı çalınır
        AudioManager.Cal(SesId.ZarTikirti, transform.position);
        return true;
    }

    /// <summary>Sekme: duvar normalinden yansıyıp kalan menzille yoluna devam eder.</summary>
    private bool TryBounce(Vector3 point, Vector3 normal)
    {
        Vector3 flat = normal;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.0001f) return false;
        flat.Normalize();

        Vector3 reflected = Vector3.Reflect(flightDirection, flat);
        reflected.y = 0f;
        if (reflected.sqrMagnitude < 0.0001f) return false;

        bouncesLeft--;
        flightDirection = reflected.normalized;

        // Duvarın içine gömülüp aynı yerde tekrar çarpmasın diye biraz dışarı alınıyor.
        transform.position = point + flat * (hitRadius + 0.05f);

        if (VfxHavuzu.Instance != null) VfxHavuzu.Instance.OynatZarSonuc(transform.position, false);
        else if (Fx.Instance != null) Fx.Instance.HitBurst(transform.position, false);
        return true;
    }

    private void BeginRoll(EnemyHealth enemy)
    {
        targetEnemy = enemy;
        rollTimer = 0f;
        secondChanceUsed = false;

        // Aynı düşmanda zaten dönen zar varsa yana ve yukarı kayarak ayrışır.
        rollSlot = DiceManager.Instance != null ? DiceManager.Instance.CountRollingOn(enemy, this) : 0;

        CombatModifiers mods = CombatModifiers.Instance;
        float factor = mods != null ? mods.RollDurationMultiplier : 1f;
        currentRollDuration = Mathf.Max(0.05f, rollDuration * factor);

        SetState(DiceState.Rolling);
        SetTrail(false);

        rollSparkleTimer = Mathf.Max(0.05f, rollSparkleInterval);
        Vector3 ilkPariltiKonum = enemy != null ? enemy.HeadPoint + RollOffset() : transform.position;
        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatZarDonmeParilti(ilkPariltiKonum);
        }
        AudioManager.Cal(SesId.ZarDonus, ilkPariltiKonum, 0.45f);

        SpawnDisplay();
    }

    private void BeginReturn()
    {
        targetEnemy = null;
        SetState(DiceState.Returning);
        SetTrail(true);
    }

    /// <summary>
    /// Zarı çatlatıp bulunduğu x/z konumunda yere düşürür. Zaten çatlaksa false döner.
    /// </summary>
    public bool Crack()
    {
        if (state == DiceState.Cracked) return false;

        CancelDisplay();

        targetEnemy = null;
        travelled = 0f;
        rollTimer = 0f;
        rollSlot = 0;
        bouncesLeft = 0;
        chainsLeft = 0;
        secondChanceUsed = false;

        Vector3 pos = transform.position;
        float groundY = FindGroundHeight(pos);
        crackedBasePosition = new Vector3(pos.x, groundY, pos.z);
        transform.position = crackedBasePosition;

        SetTrail(false);
        if (trail != null) trail.Clear();

        SetCrackedVisual(true);
        SetRenderersEnabled(true);

        RunState run = RunState.Instance;
        float lifetimeBonus = run != null ? run.Sum(BuffId.CrackedLifetimePlus) : 0f;
        currentCrackedDuration = Mathf.Max(0.01f, crackedLifetime + lifetimeBonus);
        crackedTimer = currentCrackedDuration;
        crackedElapsed = 0f;
        crackedExpired = false;
        SetState(DiceState.Cracked);

        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatZarCatlama(crackedBasePosition);
        }

        // İmza sesi: her zar çatlamasında hafif perde çeşitliliğiyle çatlama sesi çalınır
        AudioManager.Cal(SesId.ZarCatlama, crackedBasePosition);

        return true;
    }

    private void Restore()
    {
        Vector3 toplamaKonumu = transform.position;

        SetCrackedVisual(false);
        SetRenderersEnabled(true);
        crackedTimer = 0f;
        currentCrackedDuration = 0f;
        crackedElapsed = 0f;
        crackedExpired = false;

        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatZarEmilme(toplamaKonumu, player != null ? player.ChestPoint : null);
        }

        AudioManager.Cal(SesId.ZarCatlakToplama, toplamaKonumu);

        Catch();
        Restored?.Invoke(this);
    }

    private void Catch()
    {
        targetEnemy = null;
        transform.position = HoldPoint().position + HoldOffset;
        SetTrail(false);
        SetState(DiceState.Held);
    }

    /// <summary>Zarı zorla sağlam hâle getirip ele döndürür (oda geçişlerinde kullanılır).</summary>
    public void ResetToHand()
    {
        CancelDisplay();

        targetEnemy = null;
        travelled = 0f;
        rollTimer = 0f;
        rollSlot = 0;
        bouncesLeft = 0;
        chainsLeft = 0;
        secondChanceUsed = false;
        crackedTimer = 0f;
        currentCrackedDuration = 0f;
        crackedElapsed = 0f;
        crackedExpired = false;

        SetCrackedVisual(false);
        SetRenderersEnabled(true);

        transform.position = HoldPoint().position + HoldOffset;
        SetTrail(false);
        if (trail != null) trail.Clear();
        SetState(DiceState.Held);
    }

#if UNITY_EDITOR
    /// <summary>Fragman botu için: uçan veya sıçrayan zarı oyuncuya geri döndürür.</summary>
    public bool FragmanGeriCagir()
    {
        if (state != DiceState.Flying && state != DiceState.Chaining) return false;
        BeginReturn();
        return true;
    }
#endif

    private void SetState(DiceState next)
    {
        if (state == next) return;
        state = next;
        UpdateTypeLabelVisibility();
        StateChanged?.Invoke(this, state);
    }

    // --- Sonuç ----------------------------------------------------------

    /// <summary>
    /// Dönme bitti: sonuç belirlenir ve göstergeye verilir.
    /// Hasar burada UYGULANMAZ; gösterge düşmana indiğinde uygulanır.
    /// </summary>
    private void Resolve()
    {
        EnemyHealth enemy = targetEnemy;
        CombatModifiers mods = CombatModifiers.Instance;

        int faces = mods != null ? mods.FaceCount : 6;
        int lowest = mods != null ? mods.LowestFace : 1;

        int result = mods != null ? mods.RollFace() : Random.Range(1, faces + 1);
        lastResult = result;

        Vector3 anchor = enemy != null ? enemy.HeadPoint + RollOffset() : transform.position;

        // İkinci Şans: en DÜŞÜK yüz geldiyse zar yerinde bir kez daha döner.
        if (result == lowest && mods != null && mods.HasSecondChance && !secondChanceUsed)
        {
            secondChanceUsed = true;
            rollTimer = 0f;

            if (Fx.Instance != null)
            {
                Fx.Instance.ShowText(anchor + Vector3.up * 0.9f, result + " — tekrar!",
                    new Color(0.85f, 0.6f, 1f), 1.1f);
            }

            if (display != null) display.Begin(anchor + Vector3.up * displayHeight, faces, currentRollDuration);
            return;
        }

        ShotBreakdown shot = mods != null ? mods.Resolve(result) : null;
        int damage = shot != null ? shot.Total : result * 10;
        bool crit = shot != null && shot.Crit;
        bool critVisual = crit || result >= faces;
        DiceComboKind combo = mods != null ? mods.EvaluateCombo(enemy, result) : DiceComboKind.None;
        if (shot != null) shot.Combo = combo;

        lastResultWasCrit = critVisual;
        rollSequence++;
        Rolled?.Invoke(this, result, critVisual);

        AudioManager.Cal(SesId.ZarSonucTik, anchor);
        if (critVisual)
        {
            AudioManager.Cal(SesId.Kritik, anchor);
        }
        if (combo != DiceComboKind.None)
        {
            Vector3 sesKomboKonum = enemy != null ? enemy.transform.position : anchor;
            AudioManager.Cal(SesId.Kombo, sesKomboKonum);
        }

        if (VfxHavuzu.Instance != null)
        {
            if (critVisual)
            {
                VfxHavuzu.Instance.OynatKritik(anchor);
            }
            else
            {
                VfxHavuzu.Instance.OynatZarSonuc(anchor, false);
                if (Fx.Instance != null) Fx.Instance.ShakeCamera(normalShake, normalShakeTime);
            }

            if (combo != DiceComboKind.None)
            {
                Vector3 komboKonum = enemy != null ? enemy.transform.position : anchor;
                VfxHavuzu.Instance.OynatKombo(komboKonum, combo);
            }
        }
        else if (Fx.Instance != null)
        {
            Fx.Instance.HitBurst(anchor, critVisual);
            Fx.Instance.ShakeCamera(critVisual ? critShake : normalShake, critVisual ? critShakeTime : normalShakeTime);
            if (critVisual) Fx.Instance.HitStop(hitStopScale, hitStopDuration);
        }

        // Gösterge sonucu asılı tutar, düşmana iner ve hasarı değdiği anda uygular.
        if (display != null)
        {
            display.Resolve(result, critVisual, enemy, damage, anchor, combo);
            display = null;
        }
        else if (enemy != null && enemy.IsAlive)
        {
            // Gösterge prefabı bağlanmamışsa hasar doğrudan uygulanır.
            if (Fx.Instance != null)
            {
                Fx.Instance.ShowHitDamage(enemy.HeadPoint, damage, critVisual, CombatModifiers.ComboLabel(combo));
            }
            enemy.TakeDamage(damage);
            if (mods != null) mods.ApplySideEffects(enemy, damage, anchor);
        }

        // Zincir: hasardan sonra menzildeki başka bir düşmana sıçra.
        if (chainsLeft > 0 && mods != null)
        {
            EnemyHealth next = mods.FindChainTarget(transform.position, enemy);
            if (next != null)
            {
                chainsLeft--;
                targetEnemy = next;
                SetState(DiceState.Chaining);
                SetTrail(true);

                if (Fx.Instance != null)
                {
                    Fx.Instance.ShowText(anchor + Vector3.up * 0.4f, "ZİNCİR",
                        new Color(0.45f, 0.95f, 1f), 0.8f);
                }
                return;
            }
        }

        BeginReturn();
    }

    private void SpawnDisplay()
    {
        CancelDisplay();

        if (resultDisplayPrefab == null) return;

        CombatModifiers mods = CombatModifiers.Instance;
        int faces = mods != null ? mods.FaceCount : 6;

        Vector3 anchor = (targetEnemy != null ? targetEnemy.HeadPoint + RollOffset() : transform.position)
                         + Vector3.up * displayHeight;

        GameObject go = Instantiate(resultDisplayPrefab, anchor, Quaternion.identity);
        if (!go.TryGetComponent(out display))
        {
            Destroy(go);
            return;
        }

        display.Begin(anchor, faces, currentRollDuration);
    }

    private void CancelDisplay()
    {
        if (display == null) return;

        display.Cancel();
        display = null;
    }

    // --- Güdüm ----------------------------------------------------------

    /// <summary>
    /// Güdüm buff'ı: dar bir koni içindeki en yakın düşmana doğru sınırlı hızda döner.
    /// Dönüş hızı düşük tutulduğu için köşeyi dönemez.
    /// </summary>
    private void ApplyHoming(float dt)
    {
        CombatModifiers mods = CombatModifiers.Instance;
        if (mods == null || !mods.HasHoming) return;

        EnemyHealth target = FindHomingTarget(mods.HomingRange, mods.HomingAngle);
        if (target == null) return;

        Vector3 want = target.HeadPoint - transform.position;
        want.y = 0f;
        if (want.sqrMagnitude < 0.0001f) return;

        float maxRadians = mods.HomingTurnSpeed * Mathf.Deg2Rad * dt;
        Vector3 turned = Vector3.RotateTowards(flightDirection, want.normalized, maxRadians, 0f);
        turned.y = 0f;
        if (turned.sqrMagnitude < 0.0001f) return;

        flightDirection = turned.normalized;
    }

    private EnemyHealth FindHomingTarget(float maxRange, float maxAngle)
    {
        EnemyHealth best = null;
        float bestSqr = maxRange * maxRange;

        for (int i = 0; i < EnemyHealth.All.Count; i++)
        {
            EnemyHealth candidate = EnemyHealth.All[i];
            if (candidate == null || !candidate.IsAlive) continue;

            Vector3 d = candidate.transform.position - transform.position;
            d.y = 0f;

            float sqr = d.sqrMagnitude;
            if (sqr > bestSqr || sqr < 0.0001f) continue;
            if (Vector3.Angle(flightDirection, d) > maxAngle) continue;

            bestSqr = sqr;
            best = candidate;
        }

        return best;
    }

    // --- Yardımcılar ----------------------------------------------------

    private float CurrentThrowSpeed
    {
        get
        {
            CombatModifiers mods = CombatModifiers.Instance;
            return throwSpeed * (mods != null ? Mathf.Max(0.1f, mods.SpeedMultiplier) : 1f);
        }
    }

    private float CurrentReturnSpeed
    {
        get
        {
            CombatModifiers mods = CombatModifiers.Instance;
            return returnSpeed * (mods != null ? Mathf.Max(0.1f, mods.SpeedMultiplier) : 1f);
        }
    }

    private Transform HoldPoint()
    {
        DiceManager dm = DiceManager.Instance;
        if (dm != null && dm.ChestPoint != null) return dm.ChestPoint;
        if (player != null && player.ChestPoint != null) return player.ChestPoint;
        return transform;
    }

    /// <summary>Aynı düşmanda dönen zarların üst üste binmemesi için kayma.</summary>
    private Vector3 RollOffset()
    {
        if (rollSlot <= 0) return Vector3.zero;

        float angle = 55f * rollSlot;
        Vector3 side = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * rollSpreadRadius;
        return side + Vector3.up * (rollSpreadHeight * rollSlot);
    }

    private void Tumble(float speed)
    {
        transform.Rotate(new Vector3(1f, 0.8f, 0.35f), speed * Time.deltaTime, Space.Self);
    }

    private void SetTrail(bool emitting)
    {
        if (trail == null) return;
        trail.emitting = emitting;
    }

    /// <summary>Zar arkasındaki izin altın (#F2B84B) geçişini garantiler.</summary>
    private void EnsureGoldTrail()
    {
        if (trail == null) return;

        Gradient altinIz = new Gradient();
        Color bas = new Color(1f, 0.90f, 0.62f, 1f);
        Color orta = UiKit.Gold;
        altinIz.SetKeys(
            new[]
            {
                new GradientColorKey(bas, 0f),
                new GradientColorKey(orta, 0.35f),
                new GradientColorKey(orta, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.55f, 0.45f),
                new GradientAlphaKey(0f, 1f)
            });
        trail.colorGradient = altinIz;
    }

    /// <summary>Zar model köküne dünya ölçeğini uygular.</summary>
    private void ApplyModelScale()
    {
        if (modelRoot == null) modelRoot = transform.Find("Model");
        if (modelRoot == null) return;

        float scale = Mathf.Max(0.1f, modelScale);
        modelRoot.localScale = Vector3.one * scale;
    }

    /// <summary>
    /// Mevcut zar mesh'ini ve materyalini bozmadan her zar mesh'ine hafif büyük,
    /// ters-yüzlü (Cull Front) URP Unlit altın (#F2B84B) dış hat kafesi ekler veya günceller.
    /// </summary>
    private void EnsureGoldOutlines()
    {
        Transform root = modelRoot != null ? modelRoot : transform.Find("Model");
        if (root == null) return;

        Material mat = ResolveOutlineMaterial();
        if (mat == null) return;

        float scale = Mathf.Max(1.01f, outlineScale);
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);

        for (int i = 0; i < filters.Length; i++)
        {
            MeshFilter mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.gameObject.name == OutlineObjectName) continue;
            if (mf.GetComponent<TMP_Text>() != null || mf.GetComponent<TextMesh>() != null) continue;

            Transform existing = mf.transform.Find(OutlineObjectName);
            GameObject hullGo;
            MeshFilter hullFilter;
            MeshRenderer hullRenderer;

            if (existing != null)
            {
                hullGo = existing.gameObject;
                hullFilter = hullGo.GetComponent<MeshFilter>();
                if (hullFilter == null) hullFilter = hullGo.AddComponent<MeshFilter>();
                hullRenderer = hullGo.GetComponent<MeshRenderer>();
                if (hullRenderer == null) hullRenderer = hullGo.AddComponent<MeshRenderer>();
            }
            else
            {
                hullGo = new GameObject(OutlineObjectName);
                hullGo.transform.SetParent(mf.transform, false);
                hullFilter = hullGo.AddComponent<MeshFilter>();
                hullRenderer = hullGo.AddComponent<MeshRenderer>();
            }

            // Orijinal mesh'i değiştirmeden geometrik merkez etrafında eşit büyütme.
            Vector3 center = mf.sharedMesh.bounds.center;
            hullGo.transform.localPosition = center * (1f - scale);
            hullGo.transform.localRotation = Quaternion.identity;
            hullGo.transform.localScale = Vector3.one * scale;

            hullFilter.sharedMesh = mf.sharedMesh;
            hullRenderer.sharedMaterial = mat;
            hullRenderer.shadowCastingMode = ShadowCastingMode.Off;
            hullRenderer.receiveShadows = false;
            hullRenderer.lightProbeUsage = LightProbeUsage.Off;
            hullRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }

    private Material ResolveOutlineMaterial()
    {
        if (goldOutlineMaterial != null) return goldOutlineMaterial;
        if (runtimeOutlineMaterial != null) return runtimeOutlineMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) return null;

        Material mat = new Material(shader) { name = "M_ZarDisHat_CalismaZamani" };
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, UiKit.Gold);
        if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, UiKit.Gold);
        if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 0f);
        if (mat.HasProperty(ZWriteId)) mat.SetFloat(ZWriteId, 1f);
        if (mat.HasProperty(CullId)) mat.SetFloat(CullId, (float)CullMode.Front);
        mat.renderQueue = (int)RenderQueue.Geometry;

        runtimeOutlineMaterial = mat;
        return runtimeOutlineMaterial;
    }

    /// <summary>Düşmanın üstünde dönerken zarın yüz tipini ("d8") gösteren TMP etiketini hazırlar.</summary>
    private void EnsureTypeLabel()
    {
        if (typeLabel == null)
        {
            Transform existing = transform.Find(TypeLabelObjectName);
            if (existing != null) typeLabel = existing.GetComponent<TextMeshPro>();
        }

        if (typeLabel == null)
        {
            GameObject go = new GameObject(TypeLabelObjectName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * typeLabelHeight;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            typeLabel = go.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null) typeLabel.font = TMP_Settings.defaultFontAsset;
            typeLabel.alignment = TextAlignmentOptions.Center;
            typeLabel.fontStyle = FontStyles.Bold;
            typeLabel.textWrappingMode = TextWrappingModes.NoWrap;
            typeLabel.rectTransform.sizeDelta = new Vector2(3f, 1f);
        }

        typeLabel.fontSize = typeLabelFontSize;
        typeLabel.color = UiKit.Gold;
        if (typeLabel.TryGetComponent(out MeshRenderer mr))
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
        UiKit.ApplyOutline(typeLabel, 0.24f);
        RefreshTypeLabelText();
    }

    private void RefreshTypeLabelText()
    {
        if (typeLabel == null) return;

        int faces = ResolveCurrentFaceCount();
        if (faces == cachedTypeLabelFaces) return;

        cachedTypeLabelFaces = faces;
        typeLabel.text = "d" + faces;
    }

    private void UpdateTypeLabelVisibility()
    {
        if (typeLabel == null) return;

        bool visible = state == DiceState.Rolling;
        if (typeLabel.gameObject.activeSelf != visible)
        {
            typeLabel.gameObject.SetActive(visible);
        }

        if (visible)
        {
            RefreshTypeLabelText();
            typeLabel.transform.position = transform.position + Vector3.up * typeLabelHeight;
        }
    }

    /// <summary>
    /// Model görsellerini yeniden tarar (çalışma zamanında model değiştiğinde çağrılabilir)
    /// ve mevcut çatlak/görünürlük durumunu yeni görsellere uygular.
    /// </summary>
    public void RefreshModelRenderers()
    {
        Transform model = modelRoot != null ? modelRoot : transform.Find("Model");
        Renderer[] all = model != null
            ? model.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);

        int bodyCount = 0;
        int outlineCount = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (IsOutlineRenderer(all[i])) outlineCount++;
            else if (IsModelRenderer(all[i])) bodyCount++;
        }

        bodyRenderers = new Renderer[bodyCount];
        outlineRenderers = new Renderer[outlineCount];
        originalColors = new Color[bodyCount];
        if (colorBlock == null) colorBlock = new MaterialPropertyBlock();

        int bodyIndex = 0;
        int outlineIndex = 0;
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (IsOutlineRenderer(r))
            {
                outlineRenderers[outlineIndex++] = r;
                continue;
            }
            if (!IsModelRenderer(r)) continue;

            bodyRenderers[bodyIndex] = r;
            originalColors[bodyIndex] = ReadMaterialColor(r.sharedMaterial);
            bodyIndex++;
        }

        SetCrackedVisual(state == DiceState.Cracked);
        SetRenderersEnabled(renderersVisible);
    }

    private static bool IsOutlineRenderer(Renderer r)
    {
        return r != null && r.gameObject.name == OutlineObjectName;
    }

    private static bool IsModelRenderer(Renderer r)
    {
        if (r == null) return false;
        if (r.gameObject.name == OutlineObjectName) return false;
        if (r is TrailRenderer || r is ParticleSystemRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null || r.GetComponentInParent<EnemyHealthBar>() != null) return false;
        return true;
    }

    private static Color ReadMaterialColor(Material mat)
    {
        if (mat == null) return Color.white;
        if (mat.HasProperty(BaseColorId)) return mat.GetColor(BaseColorId);
        if (mat.HasProperty(LegacyColorId)) return mat.GetColor(LegacyColorId);
        return Color.white;
    }

    private bool HasFaceModels()
    {
        if (faceModels == null || faceModels.Length == 0) return false;
        for (int i = 0; i < faceModels.Length; i++)
        {
            if (faceModels[i] != null) return true;
        }
        return false;
    }

    private static int FaceCountToModelIndex(int faceCount)
    {
        if (faceCount <= 4) return 0;
        if (faceCount <= 6) return 1;
        if (faceCount <= 8) return 2;
        if (faceCount <= 10) return 3;
        if (faceCount <= 12) return 4;
        return 5;
    }

    private int ResolveCurrentFaceCount()
    {
        CombatModifiers mods = CombatModifiers.Instance;
        if (mods != null) return mods.FaceCount;
        PlayerProgress progress = PlayerProgress.Instance;
        return progress != null ? progress.FaceCount : 6;
    }

    /// <summary>
    /// Mevcut zar yüz sayısına (4/6/8/10/12/20) ve çatlak durumuna uygun FBX modelini
    /// etkinleştirir; değişim yoksa işlem yapmaz.
    /// </summary>
    public void SyncFaceModel(bool cracked, bool force = false)
    {
        if (!HasFaceModels()) return;

        int index = FaceCountToModelIndex(ResolveCurrentFaceCount());
        if (!force && index == activeFaceIndex && cracked == activeModelCracked) return;

        activeFaceIndex = index;
        activeModelCracked = cracked;

        bool useCrackedModel = cracked
            && crackedFaceModels != null
            && index < crackedFaceModels.Length
            && crackedFaceModels[index] != null;

        if (faceModels != null)
        {
            for (int i = 0; i < faceModels.Length; i++)
            {
                if (faceModels[i] != null)
                {
                    faceModels[i].SetActive(!useCrackedModel && i == index);
                }
            }
        }

        if (crackedFaceModels != null)
        {
            for (int i = 0; i < crackedFaceModels.Length; i++)
            {
                if (crackedFaceModels[i] != null)
                {
                    crackedFaceModels[i].SetActive(useCrackedModel && i == index);
                }
            }
        }
    }

    private void SetCrackedVisual(bool cracked)
    {
        bool hasModels = HasFaceModels();
        if (hasModels)
        {
            SyncFaceModel(cracked, false);
        }

        // Çatlak FBX modeli varsa palet renklerini bozmamak için renk tonlaması uygulanmaz.
        bool usingDedicatedCrackedModel = cracked
            && hasModels
            && crackedFaceModels != null
            && activeFaceIndex >= 0
            && activeFaceIndex < crackedFaceModels.Length
            && crackedFaceModels[activeFaceIndex] != null;

        if (bodyRenderers == null || bodyRenderers.Length == 0) return;
        if (colorBlock == null) colorBlock = new MaterialPropertyBlock();

        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            Renderer r = bodyRenderers[i];
            if (r == null) continue;

            if (hasModels)
            {
                // Toon palet dokulu FBX modellerinde sağlam ve çatlak modeller kendi rengini taşır.
                if (usingDedicatedCrackedModel || !cracked)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
            }

            Color fallback = originalColors != null && i < originalColors.Length ? originalColors[i] : Color.white;
            Color c = cracked ? crackedColor : fallback;
            r.GetPropertyBlock(colorBlock);
            colorBlock.SetColor(BaseColorId, c);
            colorBlock.SetColor(LegacyColorId, c);
            r.SetPropertyBlock(colorBlock);
        }
    }

    private void SetRenderersEnabled(bool visible)
    {
        renderersVisible = visible;
        if (bodyRenderers != null)
        {
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                if (bodyRenderers[i] != null) bodyRenderers[i].enabled = visible;
            }
        }

        if (outlineRenderers != null)
        {
            for (int i = 0; i < outlineRenderers.Length; i++)
            {
                if (outlineRenderers[i] != null) outlineRenderers[i].enabled = visible;
            }
        }
    }

    /// <summary>Bulunulan x/z konumundan aşağı ışın atıp zemin yüksekliğini bulur; bulamazsa varsayılan Y döner.</summary>
    private float FindGroundHeight(Vector3 from)
    {
        Vector3 origin = new Vector3(from.x, Mathf.Max(from.y, 0f) + crackedGroundRayOffset, from.z);
        int count = Physics.RaycastNonAlloc(
            origin, Vector3.down, hitBuffer, Mathf.Max(0.5f, crackedGroundRayDistance),
            ~0, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        float groundY = crackedGroundHeight;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hitBuffer[i];
            if (hit.collider == null) continue;
            if (IsSelfOrPlayer(hit.collider)) continue;
            if (hit.collider.GetComponentInParent<EnemyHealth>() != null) continue;
            if (hit.distance >= nearest) continue;

            nearest = hit.distance;
            groundY = hit.point.y + crackedGroundHeight;
            found = true;
        }

        return found ? groundY : crackedGroundHeight;
    }

    /// <summary>
    /// Uçuş yolundaki ilk engeli bulur. Tag ve layer kullanılmaz:
    /// isabet eden collider'ın ebeveynlerinde EnemyHealth var mı diye bakılır.
    /// Düşman bulunursa enemy dolu döner, duvar ise enemy null döner.
    ///
    /// Hayalet Zar buff'ı varsa düşman olmayan hiçbir şey engel saymaz.
    /// </summary>
    private bool TryCast(Vector3 origin, Vector3 direction, float distance,
        out EnemyHealth enemy, out Vector3 point, out Vector3 normal)
    {
        enemy = null;
        point = origin;
        normal = Vector3.zero;

        if (distance <= 0f) return false;

        CombatModifiers mods = CombatModifiers.Instance;
        bool ghost = mods != null && mods.HasGhost;

        int count = Physics.SphereCastNonAlloc(
            origin, hitRadius, direction, hitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hitBuffer[i];
            if (hit.collider == null) continue;
            if (IsSelfOrPlayer(hit.collider)) continue;
            if (hit.distance > nearest) continue;

            EnemyHealth health = hit.collider.GetComponentInParent<EnemyHealth>();
            if (health != null && !health.IsAlive) continue;

            // Hayalet Zar: duvarları yok say, sadece düşmana çarp.
            if (ghost && health == null) continue;

            nearest = hit.distance;
            enemy = health;
            point = origin + direction * hit.distance;
            normal = hit.normal;
            found = true;
        }

        return found;
    }

    private bool IsSelfOrPlayer(Collider collider)
    {
        Transform t = collider.transform;
        if (t.IsChildOf(transform)) return true;
        if (player != null && t.IsChildOf(player.transform)) return true;
        return false;
    }
}
