using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Odanın çıkış kapısı. Oda temizlenene kadar kapalıdır: boşluğu dolduran bir
/// blok durur ve çerçeve koyu kırmızı yanar. Açılınca blok kalkar, çerçeve
/// parlak yeşile döner ve oyuncu boşluğa girdiğinde geçiş haber verilir.
/// Üstünde sonraki odanın kaderini (Lütuf, Kırıntı, Zar, Sığınak) gösteren
/// dönen/süzülen 3B işaret ve etiket bulunabilir.
/// </summary>
public class RoomDoor : MonoBehaviour
{
    [Header("Parçalar")]
    [SerializeField, Tooltip("Kapalıyken boşluğu dolduran blok (collider'ı ile birlikte).")]
    private GameObject blocker;
    [SerializeField, Tooltip("Durum rengini gösterecek çerçeve görselleri.")]
    private Renderer[] frameRenderers;
    [SerializeField, Tooltip("Oyuncunun geçtiğini anlamak için eşik noktası.")]
    private Transform passPoint;

    [Header("Geçiş")]
    [SerializeField, Tooltip("Oyuncu eşik noktasına bu kadar yaklaşınca geçmiş sayılır (birim).")]
    private float passRadius = 2f;

    [Header("Renkler")]
    [SerializeField, Tooltip("Kapalı durum rengi.")]
    private Color closedColor = new Color(0.32f, 0.05f, 0.06f);
    [SerializeField, Tooltip("Kapalı durum parlaması.")]
    private Color closedEmission = new Color(0.22f, 0.02f, 0.03f);
    [SerializeField, Tooltip("Açık durum rengi.")]
    private Color openColor = new Color(0.35f, 0.95f, 0.5f);
    [SerializeField, Tooltip("Açık durum parlaması.")]
    private Color openEmission = new Color(0.3f, 1.3f, 0.5f);

    [Header("Kader İşareti")]
    [SerializeField, Tooltip("Kader işaretinin kapı üzerindeki yerel yüksekliği (birim).")]
    private float signHeight = 4.15f;
    [SerializeField, Tooltip("İşaret şeklinin dönüş hızı (derece/saniye).")]
    private float signSpinSpeed = 55f;
    [SerializeField, Tooltip("İşaretin dikey süzülme genliği (birim).")]
    private float signBobHeight = 0.14f;
    [SerializeField, Tooltip("İşaretin süzülme hızı.")]
    private float signBobSpeed = 2.2f;
    [SerializeField, Tooltip("İşaret malzemelerinin parlama katsayısı.")]
    private float signEmissionStrength = 1.15f;
    [SerializeField, Tooltip("Lütuf işareti ana rengi (mor).")]
    private Color lutufColor = new Color(0.58f, 0.28f, 0.88f);
    [SerializeField, Tooltip("Altın vurgu rengi (Lütuf kenarı, Kırıntı, Zar detayı).")]
    private Color goldColor = new Color(0.91f, 0.72f, 0.29f);
    [SerializeField, Tooltip("Zar işareti ana rengi (beyaz).")]
    private Color diceColor = new Color(0.94f, 0.93f, 0.89f);
    [SerializeField, Tooltip("Sığınak işareti rengi (soluk mavi).")]
    private Color sanctuaryColor = new Color(0.56f, 0.78f, 0.96f);
    [SerializeField, Tooltip("Kapı açıldığında kader işaretinin parlama süresi (saniye).")]
    private float signFlashDuration = 0.85f;
    [SerializeField, Tooltip("Kapı açıldığında kader işaretinin geçici büyüme oranı.")]
    private float signFlashScaleBoost = 0.36f;
    [SerializeField, Tooltip("Kapı açıldığında kader işaretinin ek emisyon çarpanı.")]
    private float signFlashEmissionBoost = 2.6f;
    [SerializeField, Tooltip("Açık kapıdaki kader işaretinin yumuşak nefes alma ölçek genliği.")]
    private float signOpenPulseAmplitude = 0.06f;

    [Header("Diyar Kapı ve İşaret Modelleri")]
    [SerializeField, Tooltip("Mahzen kapı FBX örneği (Kapi_Mahzen).")]
    private GameObject mahzenModel;
    [SerializeField, Tooltip("Çürük Orman kapı FBX örneği (Kapi_Orman).")]
    private GameObject ormanModel;
    [SerializeField, Tooltip("Mahzen kapı animatörü.")]
    private Animator mahzenAnimator;
    [SerializeField, Tooltip("Çürük Orman kapı animatörü.")]
    private Animator ormanAnimator;
    [SerializeField, Tooltip("Kapı üstü kader işareti FBX prefabları (0=Lütuf, 1=Kırıntı, 2=Zar, 3=Sığınak).")]
    private GameObject[] signIconPrefabs;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
    private static readonly int ParamAcik = Animator.StringToHash("Acik");

    private readonly List<Material> ownedMaterials = new List<Material>();

    private Renderer[] activeFrameRenderers;
    private MaterialPropertyBlock frameColorBlock;
    private MaterialPropertyBlock signColorBlock;
    private Renderer[][] signIconRenderers;
    private bool[][] signIconToonFlags;
    private Transform playerTransform;
    private Transform cameraTransform;
    private bool initialized;
    private bool open;
    private bool passed;
    private int currentRealmIndex;

    private GameObject signRoot;
    private Transform signIconPivot;
    private Transform signLabelTransform;
    private TextMeshPro signLabel;
    private GameObject[] signIcons;
    private Vector3 signIconBaseLocalPos;
    private float signBobTimer;
    private float signFlashTimer;
    private int currentSign = -1;

    public bool IsOpen => open;

    /// <summary>Oyuncu kapıdan geçtiğinde bir açılış başına bir kez tetiklenir.</summary>
    public event Action OnPassed;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        CacheCamera();
        BuildSignVisuals();
        ResolveFrameRenderers(true);
        SetSign(-1);
        SetOpen(false);
    }

    /// <summary>
    /// Model görsellerini yeniden tarar (çalışma zamanında model değiştiğinde çağrılabilir)
    /// ve kapının açık/kapalı durum rengini uygular.
    /// </summary>
    public void RefreshModelRenderers()
    {
        if (!initialized)
        {
            EnsureInitialized();
            return;
        }

        ResolveFrameRenderers(false);
        ApplyColor();
    }

    private void Start()
    {
        if (cameraTransform == null) CacheCamera();
    }

    private void OnDestroy()
    {
        for (int i = 0; i < ownedMaterials.Count; i++)
        {
            if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
        }
        ownedMaterials.Clear();
    }

    private void CacheCamera()
    {
        Camera cam = Camera.main;
        if (cam != null) cameraTransform = cam.transform;
    }

    private void ResolveFrameRenderers(bool preferSerialized)
    {
        Transform model = transform.Find("Model");
        bool validSerialized = HasValidSerializedRenderers(frameRenderers);

        Renderer[] source;
        if ((preferSerialized && validSerialized) || (!preferSerialized && model == null && validSerialized))
        {
            source = frameRenderers;
        }
        else
        {
            source = model != null
                ? model.GetComponentsInChildren<Renderer>(true)
                : GetComponentsInChildren<Renderer>(true);
        }

        int count = 0;
        for (int i = 0; i < source.Length; i++)
        {
            if (IsFrameModelRenderer(source[i])) count++;
        }

        activeFrameRenderers = new Renderer[count];
        int index = 0;
        for (int i = 0; i < source.Length; i++)
        {
            if (IsFrameModelRenderer(source[i]))
            {
                activeFrameRenderers[index++] = source[i];
            }
        }

        if (frameColorBlock == null) frameColorBlock = new MaterialPropertyBlock();
    }

    private static bool HasValidSerializedRenderers(Renderer[] renderers)
    {
        if (renderers == null || renderers.Length == 0) return false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) return false;
        }
        return true;
    }

    private bool IsFrameModelRenderer(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null || r.GetComponentInParent<EnemyHealthBar>() != null) return false;
        if (signRoot != null && r.transform.IsChildOf(signRoot.transform)) return false;
        if (blocker != null && r.transform.IsChildOf(blocker.transform)) return false;
        return true;
    }

    /// <summary>Odaya girildiğinde oyuncu referansı buradan verilir.</summary>
    public void SetPlayer(Transform player)
    {
        playerTransform = player;
    }

    /// <summary>Aktif diyara göre Mahzen (0) veya Çürük Orman (1) kapı modelini gösterir.</summary>
    public void SetRealm(int realmIndex)
    {
        EnsureInitialized();
        currentRealmIndex = realmIndex;

        if (!HasRealmDoorModels()) return;

        bool isOrman = realmIndex == 1 && ormanModel != null;
        if (mahzenModel != null) mahzenModel.SetActive(!isOrman);
        if (ormanModel != null) ormanModel.SetActive(isOrman);
        SyncDoorAnimator();
    }

    /// <summary>Kapıyı açar veya kapatır; açıldığında tek seferlik geçiş tetikleyicisini yeniler.</summary>
    public void SetOpen(bool value)
    {
        EnsureInitialized();
        bool wasOpen = open;
        open = value;
        passed = false;

        if (blocker != null) blocker.SetActive(!value);
        SyncDoorAnimator();
        ApplyColor();

        if (!wasOpen && value)
        {
            Vector3 kapiKonum = passPoint != null ? passPoint.position : transform.position;
            Vector3 isaretKonum = signIconPivot != null ? signIconPivot.position : (transform.position + Vector3.up * signHeight);

            AudioManager.Cal(SesId.KapiAcilis, kapiKonum);
            if (currentSign >= 0)
            {
                signFlashTimer = Mathf.Max(0.1f, signFlashDuration);
                AudioManager.Cal(SesId.KaderIsaretiParilti, isaretKonum, 0.85f);
            }

            if (VfxHavuzu.Instance != null)
            {
                VfxHavuzu.Instance.OynatKapiAcilis(kapiKonum, isaretKonum, AktifIsaretRengi(), currentSign >= 0);
            }
        }
        else if (!value)
        {
            signFlashTimer = 0f;
            ResetSignGlow();
        }
    }

    private bool HasRealmDoorModels()
    {
        return mahzenModel != null || ormanModel != null;
    }

    private void SyncDoorAnimator()
    {
        if (!HasRealmDoorModels()) return;

        bool isOrman = currentRealmIndex == 1 && ormanModel != null;
        Animator activeAnim = isOrman ? ormanAnimator : mahzenAnimator;
        if (activeAnim != null && activeAnim.isActiveAndEnabled && activeAnim.runtimeAnimatorController != null)
        {
            activeAnim.SetBool(ParamAcik, open);
        }
    }

    /// <summary>
    /// Kapı üzerindeki kader işaretini ayarlar:
    /// -1 = gizli, 0 = Lütuf, 1 = Kırıntı, 2 = Zar, 3 = Sığınak (lobiye dönüş).
    /// </summary>
    public void SetSign(int sign)
    {
        EnsureInitialized();
        currentSign = sign;
        if (signRoot == null) return;

        bool visible = sign >= 0 && sign <= 3;
        signRoot.SetActive(visible);
        if (!visible) return;

        for (int i = 0; i < signIcons.Length; i++)
        {
            if (signIcons[i] != null) signIcons[i].SetActive(i == sign);
        }

        if (signLabel != null)
        {
            switch (sign)
            {
                case 0:
                    signLabel.text = "LÜTUF";
                    signLabel.color = new Color(0.92f, 0.80f, 1f, 1f);
                    break;
                case 1:
                    signLabel.text = "KIRINTI";
                    signLabel.color = goldColor;
                    break;
                case 2:
                    signLabel.text = "ZAR";
                    signLabel.color = diceColor;
                    break;
                case 3:
                    signLabel.text = "SIĞINAK";
                    signLabel.color = sanctuaryColor;
                    break;
            }
        }
    }

    private void Update()
    {
        if (GamePause.Paused) return;

        UpdateSignAnimation(Time.deltaTime);

        if (!open || passed || playerTransform == null || passPoint == null) return;

        Vector3 d = playerTransform.position - passPoint.position;
        d.y = 0f;

        if (d.sqrMagnitude > passRadius * passRadius) return;

        passed = true;
        OnPassed?.Invoke();
    }

    private void LateUpdate()
    {
        if (currentSign < 0 || signLabelTransform == null || cameraTransform == null) return;
        signLabelTransform.rotation = cameraTransform.rotation;
    }

    private void UpdateSignAnimation(float dt)
    {
        if (currentSign < 0 || signIconPivot == null) return;

        signIconPivot.Rotate(Vector3.up, signSpinSpeed * dt, Space.Self);
        signBobTimer += dt * signBobSpeed;
        signIconPivot.localPosition = signIconBaseLocalPos + Vector3.up * (Mathf.Sin(signBobTimer) * signBobHeight);

        // Kapı açılışında kader işaretinin güçlü parlaması + açıkken yumuşak canlı parıltı.
        float flashNorm = 0f;
        if (signFlashTimer > 0f)
        {
            signFlashTimer = Mathf.Max(0f, signFlashTimer - dt);
            float sure = Mathf.Max(0.1f, signFlashDuration);
            float t = Mathf.Clamp01(signFlashTimer / sure);
            flashNorm = t * t;
        }

        float openPulse = open ? (0.5f + 0.5f * Mathf.Sin(signBobTimer * 1.9f)) : 0f;
        float scale = 1f + flashNorm * signFlashScaleBoost + openPulse * signOpenPulseAmplitude;
        signIconPivot.localScale = new Vector3(scale, scale, scale);

        ApplySignGlow(currentSign, flashNorm, openPulse);
    }

    private Color AktifIsaretRengi()
    {
        switch (currentSign)
        {
            case 0: return lutufColor;
            case 1: return goldColor;
            case 2: return diceColor;
            case 3: return sanctuaryColor;
            default: return openColor;
        }
    }

    private void CacheSignIconRenderers()
    {
        if (signIcons == null) return;

        signIconRenderers = new Renderer[signIcons.Length][];
        signIconToonFlags = new bool[signIcons.Length][];
        if (signColorBlock == null) signColorBlock = new MaterialPropertyBlock();

        for (int i = 0; i < signIcons.Length; i++)
        {
            if (signIcons[i] == null)
            {
                signIconRenderers[i] = Array.Empty<Renderer>();
                signIconToonFlags[i] = Array.Empty<bool>();
                continue;
            }

            Renderer[] list = signIcons[i].GetComponentsInChildren<Renderer>(true);
            signIconRenderers[i] = list;
            signIconToonFlags[i] = new bool[list.Length];

            for (int j = 0; j < list.Length; j++)
            {
                Renderer r = list[j];
                Material mat = r != null ? r.sharedMaterial : null;
                signIconToonFlags[i][j] = mat != null && mat.shader != null &&
                                          mat.shader.name.StartsWith("BrokenDice/", StringComparison.Ordinal);
            }
        }
    }

    private void ApplySignGlow(int signIndex, float flashNorm, float openPulse)
    {
        if (signIconRenderers == null || signIndex < 0 || signIndex >= signIconRenderers.Length) return;

        Renderer[] list = signIconRenderers[signIndex];
        bool[] toonFlags = signIconToonFlags != null && signIndex < signIconToonFlags.Length ? signIconToonFlags[signIndex] : null;
        if (list == null || list.Length == 0) return;

        if (signColorBlock == null) signColorBlock = new MaterialPropertyBlock();
        Color renk = AktifIsaretRengi();
        float emisyonCarpan = signEmissionStrength + flashNorm * signFlashEmissionBoost + openPulse * 0.45f;

        for (int i = 0; i < list.Length; i++)
        {
            Renderer r = list[i];
            if (r == null) continue;

            bool toon = toonFlags != null && i < toonFlags.Length && toonFlags[i];
            r.GetPropertyBlock(signColorBlock);
            if (toon)
            {
                signColorBlock.SetColor(EmissionColorId, renk);
                signColorBlock.SetFloat(EmissionStrengthId, 1.4f + flashNorm * signFlashEmissionBoost * 1.4f + openPulse * 0.55f);
                signColorBlock.SetColor(RimColorId, Color.Lerp(renk, Color.white, flashNorm * 0.6f));
                signColorBlock.SetFloat(RimStrengthId, 0.75f + flashNorm * 1.15f + openPulse * 0.25f);
            }
            else
            {
                signColorBlock.SetColor(EmissionColorId, renk * emisyonCarpan);
            }
            r.SetPropertyBlock(signColorBlock);
        }
    }

    private void ResetSignGlow()
    {
        if (signIconPivot != null) signIconPivot.localScale = Vector3.one;
        if (currentSign >= 0) ApplySignGlow(currentSign, 0f, 0f);
    }

    private void BuildSignVisuals()
    {
        signRoot = new GameObject("KaderIsareti");
        signRoot.transform.SetParent(transform, false);

        Vector3 anchor = blocker != null
            ? new Vector3(blocker.transform.localPosition.x, signHeight, blocker.transform.localPosition.z)
            : new Vector3(0f, signHeight, 0f);
        signRoot.transform.localPosition = anchor;

        GameObject iconPivotGo = new GameObject("SekilPivot");
        iconPivotGo.transform.SetParent(signRoot.transform, false);
        signIconBaseLocalPos = new Vector3(0f, 0.32f, 0f);
        iconPivotGo.transform.localPosition = signIconBaseLocalPos;
        signIconPivot = iconPivotGo.transform;

        signIcons = new GameObject[4];
        signIcons[0] = BuildSignIcon(0, signIconPivot, BuildLutufIcon);
        signIcons[1] = BuildSignIcon(1, signIconPivot, BuildKirintiIcon);
        signIcons[2] = BuildSignIcon(2, signIconPivot, BuildZarIcon);
        signIcons[3] = BuildSignIcon(3, signIconPivot, BuildSanctuaryIcon);
        CacheSignIconRenderers();

        // 3B TextMeshPro etiketi
        GameObject labelGo = new GameObject("Etiket");
        labelGo.transform.SetParent(signRoot.transform, false);
        labelGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        signLabelTransform = labelGo.transform;

        signLabel = labelGo.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null)
        {
            signLabel.font = TMP_Settings.defaultFontAsset;
        }
        signLabel.alignment = TextAlignmentOptions.Center;
        signLabel.fontSize = 4.2f;
        signLabel.fontStyle = FontStyles.Bold;
        signLabel.textWrappingMode = TextWrappingModes.NoWrap;
        signLabel.rectTransform.sizeDelta = new Vector2(6f, 1.5f);
    }

    /// <summary>0 — Lütuf: mor-altın elmas.</summary>
    private GameObject BuildLutufIcon(Transform parent)
    {
        GameObject root = new GameObject("LutufElmas");
        root.transform.SetParent(parent, false);

        CreateSignPrimitive(root.transform, PrimitiveType.Cube, Vector3.zero,
            new Vector3(0.46f, 0.46f, 0.46f), Quaternion.Euler(45f, 0f, 45f), lutufColor);
        CreateSignPrimitive(root.transform, PrimitiveType.Cube, Vector3.zero,
            new Vector3(0.56f, 0.12f, 0.56f), Quaternion.Euler(0f, 45f, 0f), goldColor);

        return root;
    }

    /// <summary>1 — Kırıntı: altın küçük küre kümesi.</summary>
    private GameObject BuildKirintiIcon(Transform parent)
    {
        GameObject root = new GameObject("KirintiKume");
        root.transform.SetParent(parent, false);

        CreateSignPrimitive(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.18f, 0f),
            Vector3.one * 0.28f, Quaternion.identity, goldColor);
        CreateSignPrimitive(root.transform, PrimitiveType.Sphere, new Vector3(-0.18f, -0.06f, 0.11f),
            Vector3.one * 0.24f, Quaternion.identity, goldColor);
        CreateSignPrimitive(root.transform, PrimitiveType.Sphere, new Vector3(0.18f, -0.05f, 0.08f),
            Vector3.one * 0.24f, Quaternion.identity, goldColor);
        CreateSignPrimitive(root.transform, PrimitiveType.Sphere, new Vector3(0f, -0.08f, -0.17f),
            Vector3.one * 0.22f, Quaternion.identity, goldColor);

        return root;
    }

    /// <summary>2 — Zar: beyaz-altın küp.</summary>
    private GameObject BuildZarIcon(Transform parent)
    {
        GameObject root = new GameObject("ZarKupu");
        root.transform.SetParent(parent, false);
        root.transform.localRotation = Quaternion.Euler(18f, 0f, 14f);

        CreateSignPrimitive(root.transform, PrimitiveType.Cube, Vector3.zero,
            new Vector3(0.46f, 0.46f, 0.46f), Quaternion.identity, diceColor);
        CreateSignPrimitive(root.transform, PrimitiveType.Cube, Vector3.zero,
            new Vector3(0.50f, 0.10f, 0.50f), Quaternion.identity, goldColor);
        CreateSignPrimitive(root.transform, PrimitiveType.Cube, Vector3.zero,
            new Vector3(0.10f, 0.50f, 0.50f), Quaternion.identity, goldColor);

        return root;
    }

    /// <summary>3 — Sığınak: soluk mavi kristal.</summary>
    private GameObject BuildSanctuaryIcon(Transform parent)
    {
        GameObject root = new GameObject("SiginakKristal");
        root.transform.SetParent(parent, false);

        CreateSignPrimitive(root.transform, PrimitiveType.Cube, Vector3.zero,
            new Vector3(0.34f, 0.60f, 0.34f), Quaternion.Euler(0f, 45f, 0f), sanctuaryColor);
        CreateSignPrimitive(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.36f, 0f),
            Vector3.one * 0.18f, Quaternion.identity, sanctuaryColor);

        return root;
    }

    private void CreateSignPrimitive(
        Transform parent,
        PrimitiveType type,
        Vector3 localPos,
        Vector3 localScale,
        Quaternion localRot,
        Color color)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.transform.localRotation = localRot;

        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;

        Material mat = r.material;
        mat.EnableKeyword("_EMISSION");
        mat.color = color;
        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
        if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, color);
        if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, color * signEmissionStrength);

        ownedMaterials.Add(mat);
    }

    /// <summary>Kader işareti FBX prefabı bağlıysa onu kurar (kök dönüşünü korur), yoksa ilkel yedeğe düşer.</summary>
    private GameObject BuildSignIcon(int index, Transform parent, Func<Transform, GameObject> fallbackBuilder)
    {
        if (signIconPrefabs != null && index >= 0 && index < signIconPrefabs.Length && signIconPrefabs[index] != null)
        {
            GameObject prefab = signIconPrefabs[index];
            GameObject holder = new GameObject("Isaret_" + index);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;

            GameObject instance = Instantiate(prefab, holder.transform);
            instance.name = prefab.name;
            instance.transform.localPosition = Vector3.zero;
            // FBX kök eksen dönüşünü koru (-90° X sıfırlanırsa model yan yatar)
            instance.transform.localRotation = prefab.transform.localRotation;
            instance.transform.localScale = Vector3.one;

            Collider[] cols = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) Destroy(cols[i]);
            }

            return holder;
        }

        return fallbackBuilder(parent);
    }

    private void ApplyColor()
    {
        // Diyar FBX kapı modelleri kendi palet dokusunu kullanır; çerçeveyi kırmızı/yeşile boyama.
        if (HasRealmDoorModels()) return;
        if (activeFrameRenderers == null || activeFrameRenderers.Length == 0) return;
        if (frameColorBlock == null) frameColorBlock = new MaterialPropertyBlock();

        Color c = open ? openColor : closedColor;
        Color e = open ? openEmission : closedEmission;

        for (int i = 0; i < activeFrameRenderers.Length; i++)
        {
            Renderer r = activeFrameRenderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(frameColorBlock);
            frameColorBlock.SetColor(BaseColorId, c);
            frameColorBlock.SetColor(LegacyColorId, c);
            frameColorBlock.SetColor(EmissionColorId, e);
            r.SetPropertyBlock(frameColorBlock);
        }
    }
}
