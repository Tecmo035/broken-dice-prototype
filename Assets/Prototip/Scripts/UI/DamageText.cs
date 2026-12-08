using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dünyada süzülen büyük, dış hatlı (TMP outline) hasar ve kombo yazısı.
/// Havuzlama (pooling) destekler: ömrü dolunca yok edilmek yerine Fx havuzuna döner.
/// Her yeni sayı hafif yatay dağılımla ve yukarı kademeli yükselir, her zaman kameraya bakar.
/// </summary>
public class DamageText : MonoBehaviour
{
    [Header("TMP Metin")]
    [SerializeField, Tooltip("Hasar veya kombo metnini gösteren 3B TextMeshPro bileşeni.")]
    private TextMeshPro label;
    [SerializeField, Tooltip("Temel TMP yazı boyutu.")]
    private float baseFontSize = 6.2f;
    [SerializeField, Range(0f, 0.5f), Tooltip("TMP koyu dış hat kalınlığı.")]
    private float outlineWidth = 0.24f;
    [SerializeField, Tooltip("TMP dış hat rengi.")]
    private Color32 outlineColor = new Color32(10, 10, 14, 255);

    [Header("Süzülme")]
    [SerializeField, Tooltip("Yazının ekranda kalma süresi (saniye).")]
    private float lifetime = 0.95f;
    [SerializeField, Tooltip("Yukarı doğru süzülme hızı (birim/saniye).")]
    private float riseSpeed = 1.9f;
    [SerializeField, Tooltip("Dışarıdan hız verilmediğinde kullanılan hafif rastgele yatay savrulma hızı.")]
    private float defaultHorizontalDrift = 0.45f;

    [Header("Ölçek")]
    [SerializeField, Tooltip("Başlangıç ölçeği.")]
    private float startScale = 1f;
    [SerializeField, Tooltip("Bitiş ölçeği.")]
    private float endScale = 0.55f;
    [SerializeField, Tooltip("Doğarken aşılan ölçek çarpanı (vurgu için).")]
    private float popScale = 1.55f;
    [SerializeField, Tooltip("Aşırı büyüme süresi (saniye).")]
    private float popDuration = 0.11f;

    private Transform cameraTransform;
    private Color baseColor = Color.white;
    private Vector3 horizontalVelocity;
    private float sizeMultiplier = 1f;
    private float age;
    private bool active;
    private Action<DamageText> onRelease;

    private void Awake()
    {
        EnsureLabel();
    }

    /// <summary>Yazıyı, rengini ve büyüklük çarpanını ayarlar (havuzsuz veya varsayılan dağılımla).</summary>
    public void Setup(string value, Color color, float size)
    {
        Setup(value, color, size, Vector3.zero, null);
    }

    /// <summary>
    /// Yazıyı, rengini, büyüklük çarpanını, yatay dağılım hızını ve havuz iade geri çağrısını ayarlar.
    /// </summary>
    public void Setup(
        string value,
        Color color,
        float size,
        Vector3 initialHorizontalVelocity,
        Action<DamageText> releaseCallback)
    {
        EnsureLabel();

        baseColor = color;
        sizeMultiplier = Mathf.Max(0.01f, size);
        age = 0f;
        active = true;
        onRelease = releaseCallback;

        if (initialHorizontalVelocity.sqrMagnitude > 0.0001f)
        {
            horizontalVelocity = initialHorizontalVelocity;
        }
        else
        {
            // Yatayda hafif rastgele dağılım (aynı noktada üst üste binmeyi önler).
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float speed = UnityEngine.Random.Range(0.25f, 1f) * defaultHorizontalDrift;
            horizontalVelocity = new Vector3(Mathf.Cos(angle) * speed, 0f, Mathf.Sin(angle) * speed);
        }

        if (label != null)
        {
            label.fontSize = baseFontSize;
            label.text = value;
            label.color = baseColor;
        }

        transform.localScale = Vector3.one * (startScale * 0.4f * sizeMultiplier);
        FaceCamera();
    }

    private void LateUpdate()
    {
        if (!active) return;

        // Kritikte zaman yavaşladığı için yazı unscaled süreyle akıyor.
        float dt = Time.unscaledDeltaTime;
        age += dt;

        float t = lifetime <= 0f ? 1f : Mathf.Clamp01(age / lifetime);

        // Yukarı yükselirken yatay dağılım yumuşakça yavaşlar.
        float driftFade = 1f - t;
        transform.position += (Vector3.up * riseSpeed + horizontalVelocity * driftFade) * dt;

        float s = CurrentScale() * sizeMultiplier;
        transform.localScale = new Vector3(s, s, s);

        if (label != null)
        {
            Color c = baseColor;
            c.a = 1f - t * t;
            label.color = c;
        }

        FaceCamera();

        if (age >= lifetime) Release();
    }

    private void Release()
    {
        active = false;
        Action<DamageText> callback = onRelease;
        onRelease = null;

        if (callback != null)
        {
            callback(this);
            return;
        }

        Destroy(gameObject);
    }

    private void EnsureLabel()
    {
        if (label == null) label = GetComponent<TextMeshPro>();
        if (label == null) label = GetComponentInChildren<TextMeshPro>(true);

        if (label == null)
        {
            // Eski TextMesh prefabı kullanılıyorsa bileşen çakışmasını önlemek için eskiyi gizleyip TMP çocuk ekle.
            TextMesh legacy = GetComponent<TextMesh>();
            if (legacy != null)
            {
                if (TryGetComponent(out MeshRenderer legacyMr)) legacyMr.enabled = false;
                GameObject tmpGo = new GameObject("TmpMetin");
                tmpGo.transform.SetParent(transform, false);
                tmpGo.transform.localPosition = Vector3.zero;
                tmpGo.transform.localRotation = Quaternion.identity;
                tmpGo.transform.localScale = Vector3.one;
                label = tmpGo.AddComponent<TextMeshPro>();
            }
            else
            {
                label = gameObject.AddComponent<TextMeshPro>();
            }
        }

        if (label.font == null && TMP_Settings.defaultFontAsset != null)
        {
            label.font = TMP_Settings.defaultFontAsset;
        }

        label.fontSize = baseFontSize;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(6f, 2f);

        if (label.TryGetComponent(out MeshRenderer mr))
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        UiKit.ApplyOutline(label, outlineWidth, outlineColor);
    }

    /// <summary>
    /// Yazı önce hedef boyutunu aşarak "patlar", sonra süzülürken küçülür.
    /// Vuruşun vurgusu bu kısa aşırı büyümeden geliyor.
    /// </summary>
    private float CurrentScale()
    {
        float pop = Mathf.Max(0.01f, popDuration);
        float peak = startScale * Mathf.Max(1f, popScale);

        if (age < pop) return Mathf.Lerp(startScale * 0.4f, peak, age / pop);

        float after = Mathf.Clamp01((age - pop) / Mathf.Max(0.01f, lifetime - pop));
        return Mathf.Lerp(peak, endScale, after);
    }

    private void FaceCamera()
    {
        if (cameraTransform == null)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            cameraTransform = cam.transform;
        }

        transform.rotation = cameraTransform.rotation;
    }
}
