using UnityEngine;

/// <summary>
/// Sabit açılı ortografik takip kamerası. Oyuncuyu oyun zamanıyla (<see cref="Time.deltaTime"/>)
/// SmoothDamp üzerinden yumuşak takip eder, aktif oda veya Sığınak'ın yürünebilir alan
/// sınırlarına kamera ekran eksenlerinde kenetlenir (oda küçükse ortalar), oyuncu
/// görünürlüğünü her zaman [0.15, 0.85] viewport aralığında tutarak sınırdan öncelikli
/// kılar ve isabetlerde geçici sarsıntı uygular.
/// </summary>
[RequireComponent(typeof(Camera))]
public class IsometricCamera : MonoBehaviour
{
    private const float MinZoom = 3f;
    private const float MaxZoom = 18f;

    /// <summary>
    /// Varsayılan ortografik boyut (1080p'de Elçi yaklaşık 120 px; ölçülerek belirlendi).
    /// Bütün sahnelerde ve ayarlarda tek kaynak bu değerdir.
    /// </summary>
    public const float VarsayilanZoom = 5.6f;
    private const float MinDeltaTime = 0.00001f;

    [Header("Hedef")]
    [SerializeField, Tooltip("Takip edilen nesne (genelde oyuncu).")]
    private Transform target;

    [Header("Açı ve Mesafe")]
    [SerializeField, Tooltip("Yukarıdan bakış açısı (derece).")]
    private float pitch = 50f;
    [SerializeField, Tooltip("Yatay dönüş açısı (derece).")]
    private float yaw = 45f;
    [SerializeField, Tooltip("Hedefe olan uzaklık.")]
    private float distance = 30f;

    [Header("Yakınlaştırma")]
    [SerializeField, Range(MinZoom, MaxZoom), Tooltip("Varsayılan ortografik yakınlaştırma boyutu (küçük değer daha yakın).")]
    private float defaultZoom = VarsayilanZoom;

    [Header("Yumuşatma")]
    [SerializeField, Tooltip("Takip yumuşaklığı (saniye; Hades benzeri akış için ~0.12-0.16). 0 = anında.")]
    private float smoothTime = 0.14f;

    [Header("Oda Sınırları")]
    [SerializeField, Tooltip("Açıkken kamera aktif oda/sığınak yürünebilir sınırlarının dışındaki boşluğa kaymaz; oda küçükse ortalar.")]
    private bool clampToBounds = true;
    [SerializeField, Tooltip("Aktif oda veya Sığınak için dünya uzayı yürünebilir sınır kutusu (DungeonManager tarafından güncellenir).")]
    private Bounds roomBounds = new Bounds(Vector3.zero, new Vector3(47f, 4f, 24f));
    [SerializeField, Min(0f), Tooltip("Yürünebilir kenar çevresindeki duvar/dekorların görünmesi için kenar payı (birim; ~1.5-2).")]
    private float boundsPadding = 1.8f;
    [SerializeField, Range(0.05f, 0.35f), Tooltip("Oyuncunun viewport kenarlarından korunacak güvenli payı (0.16 => [0.16, 0.84], HUD panelleri için [0.15, 0.85] içi).")]
    private float viewportMargin = 0.16f;

    private Camera cam;
    private OnuKapatanSaydamlastirma onuKapatan;
    private float currentZoom;
    private bool zoomInitialized;
    private bool hasBounds;
    private bool boundsAssignedAtRuntime;

    // Kamera yatay ekran eksenleri (camRight, horizForward) ve yürünebilir alan iz düşümü (Update'te hesaplanmaz).
    private Vector3 basisRight;
    private Vector3 basisForwardXZ;
    private float basisSinPitch;
    private float cachedBasisPitch = float.NaN;
    private float cachedBasisYaw = float.NaN;
    private float walkableMinU;
    private float walkableMaxU;
    private float walkableMinV;
    private float walkableMaxV;
    private bool hasWalkableUV;

    private Vector3 focus;
    private Vector3 focusVelocity;
    private Vector3 shakeOffset;
    private float shakeAmplitude;
    private float shakeDuration;
    private float shakeTimeLeft;
    private float shakePhase;
    private bool focusInitialized;

    private float sinematikZoomHedef;
    private float sinematikZoomGiris;
    private float sinematikZoomBekleme;
    private float sinematikZoomCikis;
    private float sinematikZoomZaman;
    private float sinematikZoomOfset;
    private bool sinematikZoomAktif;

    /// <summary>
    /// Kamera bileşeni. Editörde Awake çalışmadan da çağrılabildiği için
    /// referans gerektiğinde yeniden bulunur.
    /// </summary>
    public Camera Cam
    {
        get
        {
            if (cam == null) cam = GetComponent<Camera>();
            return cam;
        }
    }

    public Transform Target => target;

    /// <summary>Kameranın sabit bakış dönüşü.</summary>
    public Quaternion ViewRotation => Quaternion.Euler(pitch, yaw, 0f);

    /// <summary>
    /// Test ve doğrulama yardımcısı: oyuncunun (hedefin) kamera viewport konumunu (0..1 arası X, Y ve derinlik Z) döner.
    /// Kamera veya hedef yoksa (-1, -1, -1) döner.
    /// </summary>
    public Vector3 PlayerViewportPos
    {
        get
        {
            Camera c = Cam;
            if (c == null || target == null) return new Vector3(-1f, -1f, -1f);
            return c.WorldToViewportPoint(target.position);
        }
    }

    /// <summary>Kameranın ortografik yakınlaştırma boyutu (küçük değer daha yakın, 4..18).</summary>
    public float Zoom
    {
        get => zoomInitialized ? currentZoom : Mathf.Clamp(defaultZoom, MinZoom, MaxZoom);
        set
        {
            currentZoom = Mathf.Clamp(value, MinZoom, MaxZoom);
            zoomInitialized = true;

            Camera c = Cam;
            if (c != null)
            {
                c.orthographic = true;
                c.orthographicSize = AktifEfektifZoom();
            }

            // Zoom değişince görünür alan yeniden hesaplanır ve odak anında yeniden kenetlenir.
            if (target != null)
            {
                Vector3 basePos = focusInitialized ? focus : target.position;
                focus = ClampFocusToBounds(basePos, target.position);
                focusVelocity = Vector3.zero;
                focusInitialized = true;
                ApplyTransform();
            }
            else if (focusInitialized)
            {
                focus = ClampFocusToBounds(focus, focus);
                ApplyTransform();
            }
        }
    }

    /// <summary>Aktif kamera kenetlenme sınır kutusu (dünya uzayı).</summary>
    public Bounds RoomBounds
    {
        get => roomBounds;
        set => SetBounds(value, false);
    }

    private void Awake()
    {
        cam = GetComponent<Camera>();
        onuKapatan = GetComponent<OnuKapatanSaydamlastirma>();
        // Oyun modunda kaydedilmiş kamera yakınlığı ayarı uygulanır; sahneye gömülü eski değer ezilir.
        currentZoom = Mathf.Clamp(Application.isPlaying ? OyunAyarlari.AyarliKameraZoom : VarsayilanZoom, MinZoom, MaxZoom);
        zoomInitialized = true;
        hasBounds = HasValidBounds(roomBounds);

        EnsureBasisUpToDate();
        if (hasBounds) ComputeWalkableUVFromBounds(roomBounds);

        ApplySettings();
        if (target != null) SnapToTarget();
    }

    private void Start()
    {
        // Sahne başında DungeonManager henüz sınır atamadıysa aktif oda/sığınak sınırını çek.
        if (!boundsAssignedAtRuntime)
        {
            DungeonManager dungeon = FindFirstObjectByType<DungeonManager>();
            if (dungeon != null && dungeon.TryGetActiveBounds(out Bounds activeBounds))
            {
                SetBounds(activeBounds, target != null);
            }
        }
    }

    private void OnValidate()
    {
        defaultZoom = VarsayilanZoom;
        boundsPadding = Mathf.Max(0f, boundsPadding);
        viewportMargin = Mathf.Clamp(viewportMargin, 0.05f, 0.35f);
        cachedBasisPitch = float.NaN;
        cachedBasisYaw = float.NaN;

        if (!Application.isPlaying)
        {
            currentZoom = defaultZoom;
            zoomInitialized = true;
            ApplySettings();
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // İlk karede odak henüz kurulmadıysa zaman 0 olsa bile hedefe otur.
        if (!focusInitialized)
        {
            SnapToTarget();
            return;
        }

        // Duraklatma veya Time.deltaTime == 0 anında SmoothDamp/sarsıntı sıçraması olmasın.
        float dt = Time.deltaTime;
        if (dt <= MinDeltaTime) return;

        UpdateCinematicZoom(dt);

        Vector3 playerPos = target.position;
        Vector3 desiredFocus = ClampFocusToBounds(playerPos, playerPos);

        if (smoothTime <= 0f)
        {
            focus = desiredFocus;
            focusVelocity = Vector3.zero;
        }
        else
        {
            focus = Vector3.SmoothDamp(focus, desiredFocus, ref focusVelocity, smoothTime, Mathf.Infinity, dt);
            // Hızlı kaçınma (dash) sırasında bile oyuncu [0.15, 0.85] aralığından taşmasın.
            focus = EnsurePlayerInViewport(focus, playerPos);
        }

        UpdateShake(dt);
        ApplyTransform();
    }

    private void OnDisable()
    {
        SinematikYakinlastirSifirla();
    }

    /// <summary>Kamera ayarlarını uygular. Editör kurulum scriptinden de çağrılabilir.</summary>
    public void ApplySettings()
    {
        Camera c = Cam;
        if (c == null) return;

        float activeZoom = zoomInitialized ? currentZoom : Mathf.Clamp(defaultZoom, MinZoom, MaxZoom);
        c.orthographic = true;
        c.orthographicSize = activeZoom;
        c.nearClipPlane = 0.1f;
        c.farClipPlane = 200f;
    }

    public void SetTarget(Transform newTarget, bool snap = true)
    {
        target = newTarget;
        if (snap) SnapToTarget();
    }

    /// <summary>
    /// Kameranın kenetleneceği aktif oda veya sığınak sınırını günceller.
    /// <paramref name="snap"/> açık ise odak anında oyuncuya kilitlenir.
    /// </summary>
    public void SetBounds(Bounds bounds, bool snap = false)
    {
        roomBounds = bounds;
        hasBounds = HasValidBounds(bounds);
        boundsAssignedAtRuntime = true;

        EnsureBasisUpToDate();
        if (hasBounds)
        {
            ComputeWalkableUVFromBounds(bounds);
        }
        else
        {
            hasWalkableUV = false;
        }

        if (snap)
        {
            SnapToTarget();
        }
        else if (focusInitialized)
        {
            Vector3 refPlayer = target != null ? target.position : focus;
            focus = ClampFocusToBounds(focus, refPlayer);
            ApplyTransform();
        }
    }

    /// <summary>
    /// Düzensiz şekilli (L, U, ada+köprü, halka) odalarda NavMesh/zemin yürünebilir noktalarından
    /// kamera ekran eksenlerinde tam kapsayan sınırları bir kez hesaplayarak ayarlar.
    /// Hiçbir yürünebilir köşe kesilmez; boş kesik köşelerde gereksiz kayma engellenir.
    /// </summary>
    public void SetWalkableBounds(Bounds bounds, System.Collections.Generic.IReadOnlyList<Vector3> walkableVertices, bool snap = true)
    {
        roomBounds = bounds;
        hasBounds = HasValidBounds(bounds);
        boundsAssignedAtRuntime = true;

        EnsureBasisUpToDate();
        if (hasBounds)
        {
            if (walkableVertices != null && walkableVertices.Count > 0)
            {
                ComputeWalkableUVFromVertices(walkableVertices, bounds);
            }
            else
            {
                ComputeWalkableUVFromBounds(bounds);
            }
        }
        else
        {
            hasWalkableUV = false;
        }

        if (snap)
        {
            SnapToTarget();
        }
        else if (focusInitialized)
        {
            Vector3 refPlayer = target != null ? target.position : focus;
            focus = ClampFocusToBounds(focus, refPlayer);
            ApplyTransform();
        }
    }

    /// <summary>Oda sınırı kenetlenmesini geçici olarak temizler.</summary>
    public void ClearBounds()
    {
        hasBounds = false;
        hasWalkableUV = false;
        boundsAssignedAtRuntime = true;
    }

    /// <summary>
    /// Yumuşatmayı atlayarak odağı hedefe (aktif oda sınırı ve oyuncu görünürlük aralığı
    /// içinde kalacak şekilde) anında oturtur. Oda geçişi, ışınlama ve MCP testleri için kullanılır.
    /// </summary>
    public void SnapToTarget()
    {
        if (target == null) return;

        EnsureBasisUpToDate();
        Vector3 playerPos = target.position;
        focus = ClampFocusToBounds(playerPos, playerPos);
        focusVelocity = Vector3.zero;
        focusInitialized = true;
        shakeTimeLeft = 0f;
        shakeOffset = Vector3.zero;
        ApplyTransform();

        if (onuKapatan != null)
        {
            onuKapatan.HemenTara();
        }
    }

    /// <summary>
    /// Geçici kamera sarsıntısı. Şiddet süre boyunca azalır.
    /// Aynı anda birden fazla çağrı gelirse en güçlüsü kazanır.
    /// </summary>
    public void Shake(float amplitude, float duration)
    {
        if (amplitude <= 0f || duration <= 0f) return;

        float activeAmplitude = shakeTimeLeft > 0f ? shakeAmplitude : 0f;
        float activeDuration = shakeTimeLeft > 0f ? shakeDuration : 0f;

        shakeAmplitude = Mathf.Max(activeAmplitude, amplitude);
        shakeDuration = Mathf.Max(activeDuration, duration);
        shakeTimeLeft = Mathf.Max(shakeTimeLeft, duration);
    }

    /// <summary>Geçici kamera sarsıntısı uygular.</summary>
    public void Sars(float siddet, float sure)
    {
        Shake(siddet, sure);
    }

    /// <summary>
    /// Boss giriş kartı gibi sinematik anlarda kamerayı oyun zamanıyla geçici olarak
    /// yakınlaştırır, kısa süre tutar ve başlangıç yakınlaştırmasına yumuşakça geri döndürür.
    /// </summary>
    public void SinematikYakinlastir(float miktar, float girisSure, float beklemeSure, float cikisSure)
    {
        if (miktar <= 0.001f) return;

        sinematikZoomHedef = Mathf.Clamp(miktar, 0f, 3.5f);
        sinematikZoomGiris = Mathf.Max(0.05f, girisSure);
        sinematikZoomBekleme = Mathf.Max(0f, beklemeSure);
        sinematikZoomCikis = Mathf.Max(0.05f, cikisSure);
        sinematikZoomZaman = 0f;
        sinematikZoomAktif = true;
    }

    /// <summary>Aktif geçici sinematik yakınlaştırmayı anında sıfırlar.</summary>
    public void SinematikYakinlastirSifirla()
    {
        sinematikZoomAktif = false;
        sinematikZoomOfset = 0f;
        sinematikZoomZaman = 0f;
    }

    private float AktifEfektifZoom()
    {
        float taban = zoomInitialized ? currentZoom : Mathf.Clamp(defaultZoom, MinZoom, MaxZoom);
        return Mathf.Clamp(taban - sinematikZoomOfset, MinZoom, MaxZoom);
    }

    private void UpdateCinematicZoom(float dt)
    {
        if (!sinematikZoomAktif)
        {
            sinematikZoomOfset = 0f;
            return;
        }

        sinematikZoomZaman += dt;

        float toplam = sinematikZoomGiris + sinematikZoomBekleme + sinematikZoomCikis;
        if (sinematikZoomZaman >= toplam)
        {
            sinematikZoomAktif = false;
            sinematikZoomOfset = 0f;
            return;
        }

        if (sinematikZoomZaman < sinematikZoomGiris)
        {
            float t = Mathf.Clamp01(sinematikZoomZaman / sinematikZoomGiris);
            float easeOut = 1f - (1f - t) * (1f - t) * (1f - t);
            sinematikZoomOfset = sinematikZoomHedef * easeOut;
        }
        else if (sinematikZoomZaman < sinematikZoomGiris + sinematikZoomBekleme)
        {
            sinematikZoomOfset = sinematikZoomHedef;
        }
        else
        {
            float cikisGecen = sinematikZoomZaman - (sinematikZoomGiris + sinematikZoomBekleme);
            float t = Mathf.Clamp01(cikisGecen / sinematikZoomCikis);
            float easeInOut = t * t * (3f - 2f * t);
            sinematikZoomOfset = Mathf.Lerp(sinematikZoomHedef, 0f, easeInOut);
        }
    }

    private void EnsureBasisUpToDate()
    {
        if (Mathf.Approximately(cachedBasisPitch, pitch) && Mathf.Approximately(cachedBasisYaw, yaw))
        {
            return;
        }

        cachedBasisPitch = pitch;
        cachedBasisYaw = yaw;

        Quaternion rot = ViewRotation;
        Vector3 right = rot * Vector3.right;
        right.y = 0f;
        basisRight = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

        Vector3 forward = rot * Vector3.forward;
        forward.y = 0f;
        basisForwardXZ = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;

        basisSinPitch = Mathf.Max(0.15f, Mathf.Abs(Mathf.Sin(pitch * Mathf.Deg2Rad)));

        if (hasBounds)
        {
            ComputeWalkableUVFromBounds(roomBounds);
        }
    }

    private void ComputeWalkableUVFromBounds(Bounds b)
    {
        Vector3 c0 = new Vector3(b.min.x, 0f, b.min.z);
        Vector3 c1 = new Vector3(b.min.x, 0f, b.max.z);
        Vector3 c2 = new Vector3(b.max.x, 0f, b.min.z);
        Vector3 c3 = new Vector3(b.max.x, 0f, b.max.z);

        float u0 = ProjectU(c0);
        float u1 = ProjectU(c1);
        float u2 = ProjectU(c2);
        float u3 = ProjectU(c3);

        float v0 = ProjectV(c0);
        float v1 = ProjectV(c1);
        float v2 = ProjectV(c2);
        float v3 = ProjectV(c3);

        walkableMinU = Mathf.Min(Mathf.Min(u0, u1), Mathf.Min(u2, u3));
        walkableMaxU = Mathf.Max(Mathf.Max(u0, u1), Mathf.Max(u2, u3));
        walkableMinV = Mathf.Min(Mathf.Min(v0, v1), Mathf.Min(v2, v3));
        walkableMaxV = Mathf.Max(Mathf.Max(v0, v1), Mathf.Max(v2, v3));
        hasWalkableUV = true;
    }

    private void ComputeWalkableUVFromVertices(System.Collections.Generic.IReadOnlyList<Vector3> vertices, Bounds fallbackBounds)
    {
        float minU = float.PositiveInfinity;
        float maxU = float.NegativeInfinity;
        float minV = float.PositiveInfinity;
        float maxV = float.NegativeInfinity;

        int count = vertices.Count;
        for (int i = 0; i < count; i++)
        {
            Vector3 p = vertices[i];
            float u = ProjectU(p);
            float v = ProjectV(p);
            if (u < minU) minU = u;
            if (u > maxU) maxU = u;
            if (v < minV) minV = v;
            if (v > maxV) maxV = v;
        }

        if (minU > maxU || minV > maxV)
        {
            ComputeWalkableUVFromBounds(fallbackBounds);
            return;
        }

        // NavMesh kenarları ajan yarıçapı kadar (~0.5) içeriden geçer; yürünebilir kenar kesilmesin.
        const float navMeshKenarPayi = 0.5f;
        walkableMinU = minU - navMeshKenarPayi;
        walkableMaxU = maxU + navMeshKenarPayi;
        walkableMinV = minV - navMeshKenarPayi;
        walkableMaxV = maxV + navMeshKenarPayi;
        hasWalkableUV = true;
    }

    private float ProjectU(Vector3 p)
    {
        return p.x * basisRight.x + p.z * basisRight.z;
    }

    private float ProjectV(Vector3 p)
    {
        return p.x * basisForwardXZ.x + p.z * basisForwardXZ.z;
    }

    private void GetScreenGroundHalfExtents(out float screenHalfU, out float screenHalfV)
    {
        float activeZoom = AktifEfektifZoom();
        float aspect = cam != null && cam.aspect > 0.01f ? cam.aspect : (16f / 9f);
        screenHalfU = activeZoom * aspect;
        screenHalfV = activeZoom / basisSinPitch;
    }

    /// <summary>
    /// Odağı önce kamera ekran eksenlerinde yürünebilir oda sınırlarına kenetler (oda
    /// kameradan küçükse ortalar), ardından oyuncu görünürlüğünü [viewportMargin, 1-viewportMargin]
    /// aralığında zorunlu kılar (oyuncu görünürlüğü sınırdan ÖNCE gelir).
    /// </summary>
    private Vector3 ClampFocusToBounds(Vector3 desiredPos, Vector3 playerPos)
    {
        EnsureBasisUpToDate();
        GetScreenGroundHalfExtents(out float screenHalfU, out float screenHalfV);

        float u = ProjectU(desiredPos);
        float v = ProjectV(desiredPos);

        if (clampToBounds && hasBounds && hasWalkableUV)
        {
            float padding = Mathf.Max(0f, boundsPadding);
            float minU = walkableMinU - padding + screenHalfU;
            float maxU = walkableMaxU + padding - screenHalfU;
            float minV = walkableMinV - padding + screenHalfV;
            float maxV = walkableMaxV + padding - screenHalfV;

            // Oda görüş alanından küçükse o eksende odayı ortala; büyükse sınırlara yumuşak kenetle.
            u = minU <= maxU ? Mathf.Clamp(u, minU, maxU) : (walkableMinU + walkableMaxU) * 0.5f;
            v = minV <= maxV ? Mathf.Clamp(v, minV, maxV) : (walkableMinV + walkableMaxV) * 0.5f;
        }

        // OYUNCU HER ZAMAN EKRANDA: [0.15, 0.85] güvenli viewport aralığı oda sınırından önceliklidir.
        ApplyPlayerVisibilityClamp(ref u, ref v, playerPos, screenHalfU, screenHalfV);

        Vector3 result = basisRight * u + basisForwardXZ * v;
        result.y = playerPos.y;
        return result;
    }

    /// <summary>
    /// Yumuşatılmış odağın oyuncuyu [0.15, 0.85] viewport aralığı dışına bırakmamasını garantiler.
    /// </summary>
    private Vector3 EnsurePlayerInViewport(Vector3 candidateFocus, Vector3 playerPos)
    {
        EnsureBasisUpToDate();
        GetScreenGroundHalfExtents(out float screenHalfU, out float screenHalfV);

        float u = ProjectU(candidateFocus);
        float v = ProjectV(candidateFocus);
        ApplyPlayerVisibilityClamp(ref u, ref v, playerPos, screenHalfU, screenHalfV);

        Vector3 result = basisRight * u + basisForwardXZ * v;
        result.y = playerPos.y;
        return result;
    }

    private void ApplyPlayerVisibilityClamp(ref float focusU, ref float focusV, Vector3 playerPos, float screenHalfU, float screenHalfV)
    {
        float margin = Mathf.Clamp(viewportMargin, 0.05f, 0.40f);
        float maxOffsetFactor = Mathf.Max(0f, 1f - 2f * margin);
        float maxOffU = screenHalfU * maxOffsetFactor;
        float maxOffV = screenHalfV * maxOffsetFactor;

        float playerU = ProjectU(playerPos);
        float playerV = ProjectV(playerPos);

        focusU = Mathf.Clamp(focusU, playerU - maxOffU, playerU + maxOffU);
        focusV = Mathf.Clamp(focusV, playerV - maxOffV, playerV + maxOffV);
    }

    private static bool HasValidBounds(Bounds b)
    {
        return b.size.x > 0.01f && b.size.z > 0.01f;
    }

    private void UpdateShake(float dt)
    {
        if (shakeTimeLeft <= 0f)
        {
            shakeOffset = Vector3.zero;
            return;
        }

        // Hitstop gibi aşırı yavaşlamalarda rastgele titreme (jitter) oluşmaması için pürüzsüz sinüs tabanlı sarsıntı.
        shakeTimeLeft = Mathf.Max(0f, shakeTimeLeft - dt);
        shakePhase += dt * 42f;

        float t = shakeDuration <= 0f ? 0f : Mathf.Clamp01(shakeTimeLeft / shakeDuration);
        float a = shakeAmplitude * t * t;

        shakeOffset = new Vector3(
            Mathf.Sin(shakePhase * 1.13f) * 0.7f + Mathf.Cos(shakePhase * 2.37f) * 0.3f,
            Mathf.Sin(shakePhase * 1.71f) * 0.5f,
            Mathf.Cos(shakePhase * 1.49f) * 0.7f + Mathf.Sin(shakePhase * 2.11f) * 0.3f) * a;
    }

    private void ApplyTransform()
    {
        Quaternion rot = ViewRotation;
        Vector3 pos = focus - rot * Vector3.forward * distance + shakeOffset;
        transform.SetPositionAndRotation(pos, rot);

        if (cam != null)
        {
            float activeZoom = AktifEfektifZoom();
            cam.orthographic = true;
            cam.orthographicSize = activeZoom;
        }
    }
}
