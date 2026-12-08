using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Son Sığınak'taki etkileşilebilir NPC'ler (Eğitmen, Tüccar, Zar Ustası, Fısıltı Ruhu, Tilki).
/// Etkileşimde başının üstünde dünya-uzayı konuşma balonu çıkarır ve hizmet veren rollerde
/// <see cref="NpcPanel"/> penceresini açar.
/// </summary>
public class SiginakNpc : Interactable
{
    [Header("Veri ve Konum")]
    [SerializeField, Tooltip("NPC kimliği, rolü, rengi ve repliklerini tutan veri varlığı.")]
    private NpcData data;

    [SerializeField, Tooltip("Konuşma balonunun çıkacağı nokta. Boşsa kökün üstünden varsayılan yükseklik kullanılır.")]
    private Transform bubbleAnchor;

    [SerializeField, Tooltip("Fısıltı Ruhu etkileşiminde açılacak kostüm paneli (boşsa KostumPaneli.Instance kullanılır).")]
    private KostumPaneli kostumPaneli;

    [Header("Konuşma Balonu")]
    [SerializeField, Tooltip("bubbleAnchor atanmamışsa balonun yerden yüksekliği (birim).")]
    private float defaultBubbleHeight = 2.4f;

    [SerializeField, Tooltip("Konuşma balonunun ekranda kalma süresi (saniye).")]
    private float bubbleDuration = 3.5f;

    [SerializeField, Tooltip("Balonun kapanırken sönme süresi (saniye).")]
    private float bubbleFadeDuration = 0.4f;

    [SerializeField, Tooltip("Konuşma balonu yazı boyutu (3B TMP).")]
    private float bubbleFontSize = 3.1f;

    [SerializeField, Tooltip("Konuşma balonu en fazla satır genişliği (birim).")]
    private float bubbleMaxWidth = 4.2f;

    [SerializeField, Tooltip("Konuşma balonu arka planı en az genişliği (birim).")]
    private float bubbleMinWidth = 1.4f;

    [SerializeField, Tooltip("Konuşma balonu arka planı en az yüksekliği (birim).")]
    private float bubbleMinHeight = 0.65f;

    [SerializeField, Tooltip("Arka plan quad'ı için yatay iç boşluk (birim).")]
    private float bubblePaddingX = 0.45f;

    [SerializeField, Tooltip("Arka plan quad'ı için dikey iç boşluk (birim).")]
    private float bubblePaddingY = 0.30f;

    [SerializeField, Tooltip("Yazının arka plan quad'ının önünde durma mesafesi (birim).")]
    private float bubbleTextOffsetZ = -0.02f;

    [SerializeField, Tooltip("Konuşma balonu koyu yarı saydam arka plan rengi.")]
    private Color bubbleBgColor = new Color(0.055f, 0.059f, 0.078f, 0.88f);

    [Header("Canlılık ve Bakış")]
    [SerializeField, Tooltip("Nefes alma ölçek genliği.")]
    private float breathAmplitude = 0.025f;

    [SerializeField, Tooltip("Nefes alma hızı (rad/sn).")]
    private float breathSpeed = 2.1f;

    [SerializeField, Tooltip("NPC'nin oyuncuya dönmeye başlayacağı yatay mesafe (birim).")]
    private float lookDistance = 6f;

    [SerializeField, Tooltip("Oyuncuya doğru y ekseninde dönme hızı (derece/sn).")]
    private float turnSpeed = 160f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    private Transform cameraTransform;
    private Transform playerTransform;
    private Transform breathTarget;
    private Vector3 breathBaseScale = Vector3.one;
    private float breathPhase;

    private Transform bubbleRoot;
    private Transform bubbleBgTransform;
    private Renderer bubbleBgRenderer;
    private Material bubbleBgMaterial;
    private MaterialPropertyBlock bubbleBgBlock;
    private TextMeshPro bubbleText;

    private float bubbleTimeLeft;
    private bool bubbleVisible;
    private int sequentialLineIndex;
    private bool hasNpcAnimasyon;

    /// <summary>Oyuncu bu NPC ile etkileştiğinde tetiklenir (ör. NpcAnimasyon Talk klibi).</summary>
    public event Action OnInteracted;

    /// <summary>Bu NPC'ye bağlı veri varlığı.</summary>
    public NpcData Data => data;

    public override string Prompt
    {
        get
        {
            string nameText = data != null ? data.NpcName : string.Empty;
            if (data != null && data.Role == NpcRole.FisiltiRuhu)
            {
                return string.IsNullOrEmpty(nameText) ? "Kostümler" : "Kostümler — " + nameText;
            }
            return string.IsNullOrEmpty(nameText) ? "Konuş" : "Konuş — " + nameText;
        }
    }

    public override bool CanInteract =>
        (NpcPanel.Instance == null || !NpcPanel.Instance.IsOpen)
        && (KostumPaneli.Instance == null || !KostumPaneli.Instance.Acik);

    private void Awake()
    {
        Camera mainCam = Camera.main;
        if (mainCam != null) cameraTransform = mainCam.transform;

        Transform modelChild = transform.Find("Model");
        breathTarget = modelChild != null ? modelChild : transform;
        breathBaseScale = breathTarget.localScale;
        hasNpcAnimasyon = GetComponentInChildren<NpcAnimasyon>(true) != null;

        // Tüm NPC'ler aynı anda nefes alıp vermesin diye konum tabanlı başlangıç fazı.
        breathPhase = (transform.position.x * 0.73f + transform.position.z * 1.19f) * 1.5f;

        BuildBubble();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        NpcPanel.OnSpeak += HandlePanelSpeak;
    }

    private void Start()
    {
        if (cameraTransform == null)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null) cameraTransform = mainCam.transform;
        }

        if (playerTransform == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTransform = pc.transform;
        }
    }

    protected override void OnDisable()
    {
        NpcPanel.OnSpeak -= HandlePanelSpeak;
        base.OnDisable();
    }

    private void OnDestroy()
    {
        NpcPanel.OnSpeak -= HandlePanelSpeak;

        if (bubbleBgMaterial != null)
        {
            Destroy(bubbleBgMaterial);
            bubbleBgMaterial = null;
        }
    }

    private void Update()
    {
        UpdateBubbleTimer(Time.unscaledDeltaTime);

        if (GamePause.Paused) return;

        float dt = Time.deltaTime;
        if (!hasNpcAnimasyon)
        {
            UpdateBreathing(dt);
            UpdateLookAtPlayer(dt);
        }
    }

    private void LateUpdate()
    {
        if (!bubbleVisible || bubbleRoot == null) return;

        bubbleRoot.position = bubbleAnchor != null
            ? bubbleAnchor.position
            : transform.position + Vector3.up * defaultBubbleHeight;

        if (cameraTransform != null)
        {
            bubbleRoot.rotation = cameraTransform.rotation;
        }
    }

    public override void Interact(PlayerController player)
    {
        if (player != null && playerTransform == null)
        {
            playerTransform = player.transform;
        }

        if (data == null) return;

        OnInteracted?.Invoke();

        bool sequentialGreet = data.Role == NpcRole.FisiltiRuhu || data.Role == NpcRole.Tilki;
        string line = sequentialGreet ? GetNextSequentialGreet() : data.RandomGreet();

        if (!string.IsNullOrEmpty(line))
        {
            Say(line);
        }

        if (data.Role == NpcRole.FisiltiRuhu)
        {
            KostumPaneli hedefPanel = kostumPaneli != null ? kostumPaneli : KostumPaneli.Instance;
            if (hedefPanel != null)
            {
                hedefPanel.Ac(data);
            }
            return;
        }

        if (data.Role == NpcRole.Tilki) return;

        if (NpcPanel.Instance != null)
        {
            NpcPanel.Instance.Open(data);
        }
    }

    /// <summary>NPC'nin başının üstündeki dünya-uzayı konuşma balonunda verilen repliği gösterir.</summary>
    public void Say(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        if (bubbleRoot == null) BuildBubble();
        if (bubbleRoot == null || bubbleText == null) return;

        bubbleText.text = line;
        bubbleText.ForceMeshUpdate();

        float maxW = Mathf.Max(0.5f, bubbleMaxWidth);
        Vector2 preferred = bubbleText.GetPreferredValues(line, maxW, 100f);
        float textW = Mathf.Clamp(preferred.x, 0.2f, maxW);
        float textH = Mathf.Max(0.25f, preferred.y);

        bubbleText.rectTransform.sizeDelta = new Vector2(maxW, textH + bubblePaddingY);

        float quadW = Mathf.Max(bubbleMinWidth, textW + bubblePaddingX);
        float quadH = Mathf.Max(bubbleMinHeight, textH + bubblePaddingY);
        if (bubbleBgTransform != null)
        {
            bubbleBgTransform.localScale = new Vector3(quadW, quadH, 1f);
        }

        bubbleTimeLeft = Mathf.Max(0.2f, bubbleDuration);
        bubbleVisible = true;

        ApplyBubbleAlpha(1f);

        bubbleRoot.position = bubbleAnchor != null
            ? bubbleAnchor.position
            : transform.position + Vector3.up * defaultBubbleHeight;

        if (cameraTransform != null)
        {
            bubbleRoot.rotation = cameraTransform.rotation;
        }

        if (!bubbleRoot.gameObject.activeSelf)
        {
            bubbleRoot.gameObject.SetActive(true);
        }

        if (data != null)
        {
            AudioManager.NpcMiriltiCal(data.Role, transform.position);
        }
    }

    private void HandlePanelSpeak(string line)
    {
        if (data == null || string.IsNullOrEmpty(line)) return;

        NpcPanel panel = NpcPanel.Instance;
        if (panel == null || !panel.IsOpen || panel.CurrentNpc != data) return;

        Say(line);
    }

    private string GetNextSequentialGreet()
    {
        if (data == null) return string.Empty;

        IReadOnlyList<string> lines = data.GreetLines;
        if (lines == null || lines.Count == 0)
        {
            return data.RandomGreet();
        }

        int count = lines.Count;
        for (int attempt = 0; attempt < count; attempt++)
        {
            int idx = sequentialLineIndex % count;
            sequentialLineIndex = (idx + 1) % count;

            string candidate = lines[idx];
            if (!string.IsNullOrEmpty(candidate))
            {
                return candidate;
            }
        }

        return data.RandomGreet();
    }

    private void UpdateBreathing(float dt)
    {
        if (breathTarget == null || breathAmplitude <= 0f) return;

        breathPhase += dt * breathSpeed;
        float wave = Mathf.Sin(breathPhase) * breathAmplitude;

        float xzFactor = 1f - wave * 0.35f;
        float yFactor = 1f + wave;

        breathTarget.localScale = new Vector3(
            breathBaseScale.x * xzFactor,
            breathBaseScale.y * yFactor,
            breathBaseScale.z * xzFactor);
    }

    private void UpdateLookAtPlayer(float dt)
    {
        if (playerTransform == null || lookDistance <= 0f) return;

        Vector3 delta = playerTransform.position - transform.position;
        delta.y = 0f;

        float sqrDist = delta.sqrMagnitude;
        if (sqrDist < 0.001f || sqrDist > lookDistance * lookDistance) return;

        Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * dt);
    }

    private void UpdateBubbleTimer(float dt)
    {
        if (!bubbleVisible) return;

        bubbleTimeLeft -= dt;
        if (bubbleTimeLeft <= 0f)
        {
            bubbleVisible = false;
            bubbleTimeLeft = 0f;
            if (bubbleRoot != null && bubbleRoot.gameObject.activeSelf)
            {
                bubbleRoot.gameObject.SetActive(false);
            }
            return;
        }

        float fade = Mathf.Max(0.01f, bubbleFadeDuration);
        float alpha = bubbleTimeLeft < fade ? Mathf.Clamp01(bubbleTimeLeft / fade) : 1f;
        ApplyBubbleAlpha(alpha);
    }

    private void ApplyBubbleAlpha(float alpha)
    {
        if (bubbleText != null)
        {
            Color tc = UiKit.Text;
            tc.a = alpha;
            bubbleText.color = tc;
        }

        if (bubbleBgRenderer != null && bubbleBgBlock != null)
        {
            Color bg = bubbleBgColor;
            bg.a = bubbleBgColor.a * alpha;

            bubbleBgRenderer.GetPropertyBlock(bubbleBgBlock);
            bubbleBgBlock.SetColor(BaseColorId, bg);
            bubbleBgBlock.SetColor(LegacyColorId, bg);
            bubbleBgRenderer.SetPropertyBlock(bubbleBgBlock);
        }
    }

    private void BuildBubble()
    {
        if (bubbleRoot != null) return;

        GameObject rootGo = new GameObject("KonusmaBalonu");
        bubbleRoot = rootGo.transform;
        bubbleRoot.SetParent(transform, false);
        bubbleRoot.position = bubbleAnchor != null
            ? bubbleAnchor.position
            : transform.position + Vector3.up * defaultBubbleHeight;

        // Koyu yarı saydam arka plan quad'ı (çarpıştırıcısı kaldırılır).
        GameObject quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quadGo.name = "ArkaPlan";
        quadGo.transform.SetParent(bubbleRoot, false);
        quadGo.transform.localPosition = Vector3.zero;
        quadGo.transform.localRotation = Quaternion.identity;

        Collider col = quadGo.GetComponent<Collider>();
        if (col != null) Destroy(col);

        bubbleBgTransform = quadGo.transform;
        bubbleBgRenderer = quadGo.GetComponent<Renderer>();
        bubbleBgBlock = new MaterialPropertyBlock();

        if (bubbleBgRenderer != null)
        {
            bubbleBgMaterial = CreateBubbleMaterial();
            if (bubbleBgMaterial != null)
            {
                bubbleBgRenderer.sharedMaterial = bubbleBgMaterial;
            }
            bubbleBgRenderer.shadowCastingMode = ShadowCastingMode.Off;
            bubbleBgRenderer.receiveShadows = false;
        }

        // Dünya-uzayı 3B TextMeshPro yazısı (quad'ın hafifçe önünde).
        GameObject textGo = new GameObject("Metin");
        textGo.transform.SetParent(bubbleRoot, false);
        textGo.transform.localPosition = new Vector3(0f, 0f, bubbleTextOffsetZ);
        textGo.transform.localRotation = Quaternion.identity;

        bubbleText = textGo.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null)
        {
            bubbleText.font = TMP_Settings.defaultFontAsset;
        }

        bubbleText.fontSize = bubbleFontSize;
        bubbleText.color = UiKit.Text;
        bubbleText.alignment = TextAlignmentOptions.Center;
        bubbleText.textWrappingMode = TextWrappingModes.Normal;
        bubbleText.rectTransform.sizeDelta = new Vector2(bubbleMaxWidth, bubbleMinHeight);

        bubbleRoot.gameObject.SetActive(false);
    }

    private Material CreateBubbleMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) return null;

        Material mat = new Material(shader) { name = "KonusmaBalonuArkaPlan" };

        if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, bubbleBgColor);
        if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, bubbleBgColor);

        // URP Unlit saydam (Alpha blend) kurulumu.
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        return mat;
    }
}
