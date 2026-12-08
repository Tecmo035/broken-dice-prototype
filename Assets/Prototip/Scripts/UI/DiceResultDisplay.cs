using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Zarın sonucunu gösteren dünya nesnesi (billboard 3B TextMeshPro).
/// Oyuncunun "hangi zar kaç geldi, hasar da şu oldu" bağını anında okuyabilmesi için dört evreden geçer:
///
///   1. Dönme   : üstünde hızla değişen sayı (slot makinesi), son anlarda yavaşlar
///   2. Asılma  : zarın üstünde büyük dış hatlı sayı + "d8 → 7" etiketi kısa "pop" ile belirir;
///                en yüksek yüz (kritik) gelirse BÜYÜK ve ALTIN (#F2B84B) olup "KRİTİK" yazar
///   3. İniş    : gösterge düşmana doğru küçülerek iner
///   4. Değme   : hasar UYGULANIR ve düşmandan hasar sayısı (varsa kombo etiketiyle) yükselir
/// </summary>
public class DiceResultDisplay : MonoBehaviour
{
    private enum Phase
    {
        Spinning,
        Holding,
        Descending,
        Done
    }

    [Header("Parçalar")]
    [SerializeField, Tooltip("Zarın üstünde beliren büyük sonuç sayısı (3B TextMeshPro).")]
    private TextMeshPro numberText;
    [SerializeField, Tooltip("Sonuç biçimini ('d8 → 7') yazan 3B TextMeshPro etiketi.")]
    private TextMeshPro resultLabel;
    [SerializeField, Tooltip("Kritik (en yüksek yüz) geldiğinde beliren 'KRİTİK' etiketi.")]
    private TextMeshPro critLabel;
    [SerializeField, Tooltip("Zar yüzü görünümü veren arka çerçeve (isteğe bağlı).")]
    private Renderer frameRenderer;
    [SerializeField, Tooltip("Çerçeve ve yazıların ölçekleneceği kök.")]
    private Transform visual;

    [Header("Dönme (slot makinesi)")]
    [SerializeField, Tooltip("Sayının en hızlı değişme aralığı (saniye).")]
    private float spinFastInterval = 0.04f;
    [SerializeField, Tooltip("Sayının en yavaş değişme aralığı (saniye).")]
    private float spinSlowInterval = 0.16f;
    [SerializeField, Tooltip("Dönme sırasındaki ölçek.")]
    private float spinScale = 0.72f;

    [Header("Asılma ve Pop Animasyonu")]
    [SerializeField, Tooltip("Sonucun havada asılı kaldığı süre (saniye).")]
    private float holdDuration = 0.22f;
    [SerializeField, Tooltip("Pop aşımının tepe noktasına ulaşma süresi (saniye).")]
    private float popDuration = 0.09f;
    [SerializeField, Tooltip("Pop sırasında anlık aşılan tepe ölçek.")]
    private float popOvershootScale = 1.52f;
    [SerializeField, Tooltip("Pop sonrası yerleşilen ölçek.")]
    private float holdScale = 1.24f;
    [SerializeField, Tooltip("Kritik (en yüksek yüz) geldiğinde ek ölçek çarpanı.")]
    private float critScaleMultiplier = 1.26f;

    [Header("İniş")]
    [SerializeField, Tooltip("Düşmana inme süresi (saniye).")]
    private float descendDuration = 0.14f;
    [SerializeField, Tooltip("İnişin sonundaki ölçek.")]
    private float landScale = 0.5f;

    [Header("Yazı Boyutları ve Dış Hat")]
    [SerializeField, Tooltip("Dönerken büyük sayı yazı boyutu.")]
    private float spinNumberFontSize = 4.6f;
    [SerializeField, Tooltip("Normal sonuçta büyük sayı yazı boyutu.")]
    private float normalNumberFontSize = 6.0f;
    [SerializeField, Tooltip("Kritik sonuçta büyük sayı yazı boyutu.")]
    private float critNumberFontSize = 7.6f;
    [SerializeField, Tooltip("Normal sonuçta 'd8 → 7' etiketi yazı boyutu.")]
    private float normalLabelFontSize = 3.1f;
    [SerializeField, Tooltip("Kritik sonuçta 'd8 → 7' etiketi yazı boyutu.")]
    private float critLabelFontSize = 4.1f;
    [SerializeField, Tooltip("'KRİTİK' etiketi yazı boyutu.")]
    private float critTagFontSize = 4.2f;
    [SerializeField, Range(0f, 0.5f), Tooltip("TMP dış hat kalınlığı.")]
    private float outlineWidth = 0.24f;

    [Header("Renkler")]
    [SerializeField, Tooltip("Dönerken çerçeve rengi.")]
    private Color spinColor = new Color(0.55f, 0.55f, 0.62f, 1f);
    [SerializeField, Tooltip("Normal sonuç çerçeve ve yazı rengi.")]
    private Color resultColor = Color.white;
    [SerializeField, Tooltip("Kritik sonuç rengi (altın #F2B84B).")]
    private Color critColor = new Color(242f / 255f, 184f / 255f, 75f / 255f, 1f);
    [SerializeField, Tooltip("Dönerken sayı rengi.")]
    private Color spinTextColor = new Color(0.84f, 0.84f, 0.90f, 1f);

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    private Material[] frameMaterials;
    private Transform cameraTransform;
    private string arrowSeparator = " → ";

    private Phase phase = Phase.Spinning;
    private Vector3 anchor;
    private Vector3 impactPoint;
    private int faceCount = 6;
    private float phaseTimer;
    private float spinTimer;
    private float spinTotal;
    private float spinElapsed;

    private EnemyHealth target;
    private int damage;
    private bool crit;
    private DiceComboKind combo;
    private bool applied;

    private void Awake()
    {
        if (visual == null)
        {
            Transform foundVisual = transform.Find("Gorsel");
            visual = foundVisual != null ? foundVisual : transform;
        }

        EnsureTmpLabels();

        if (frameRenderer != null) frameMaterials = frameRenderer.materials;

        ApplyFrameColor(spinColor);
        if (numberText != null) numberText.color = spinTextColor;
    }

    private void OnDestroy()
    {
        if (frameMaterials != null)
        {
            for (int i = 0; i < frameMaterials.Length; i++)
            {
                if (frameMaterials[i] != null) Destroy(frameMaterials[i]);
            }
            frameMaterials = null;
        }
    }

    /// <summary>Dönme evresini başlatır. Süre, zarın dönme süresidir.</summary>
    public void Begin(Vector3 anchorPoint, int faces, float rollDuration)
    {
        anchor = anchorPoint;
        faceCount = Mathf.Max(2, faces);
        spinTotal = Mathf.Max(0.05f, rollDuration);
        spinElapsed = 0f;
        spinTimer = 0f;
        combo = DiceComboKind.None;
        crit = false;
        applied = false;
        phase = Phase.Spinning;

        transform.position = anchor;
        if (visual != null) visual.localScale = Vector3.one * spinScale;

        ApplyFrameColor(spinColor);

        if (numberText != null)
        {
            numberText.fontSize = spinNumberFontSize;
            numberText.color = spinTextColor;
            numberText.text = Random.Range(1, faceCount + 1).ToString();
            if (!numberText.gameObject.activeSelf) numberText.gameObject.SetActive(true);
        }

        if (resultLabel != null && resultLabel.gameObject.activeSelf)
        {
            resultLabel.gameObject.SetActive(false);
        }

        if (critLabel != null && critLabel.gameObject.activeSelf)
        {
            critLabel.gameObject.SetActive(false);
        }

        FaceCamera();
    }

    /// <summary>Zar düşmanı takip ettiği için dayanak noktası her kare tazelenir.</summary>
    public void UpdateAnchor(Vector3 anchorPoint)
    {
        anchor = anchorPoint;
    }

    /// <summary>Geriye dönük uyumlu sonuç çağrısı (kombosuz).</summary>
    public void Resolve(int result, bool isCrit, EnemyHealth enemy, int finalDamage, Vector3 landPoint)
    {
        Resolve(result, isCrit, enemy, finalDamage, landPoint, DiceComboKind.None);
    }

    /// <summary>
    /// Sonuç belli oldu: büyük sayı + "d8 → 7" (ve kritikse BÜYÜK ALTIN "KRİTİK") pop ile belirir.
    /// Hasar, iniş bittiğinde gösterge düşmana değdiği anda uygulanır.
    /// </summary>
    public void Resolve(
        int result,
        bool isCrit,
        EnemyHealth enemy,
        int finalDamage,
        Vector3 landPoint,
        DiceComboKind comboKind)
    {
        phase = Phase.Holding;
        phaseTimer = 0f;

        // En yüksek yüz her zaman kritik görseli alır.
        crit = isCrit || result >= faceCount;
        combo = comboKind;
        target = enemy;
        damage = finalDamage;
        impactPoint = landPoint;

        Color activeColor = crit ? critColor : resultColor;

        if (numberText != null)
        {
            numberText.text = result.ToString();
            numberText.fontSize = crit ? critNumberFontSize : normalNumberFontSize;
            numberText.color = activeColor;
            if (!numberText.gameObject.activeSelf) numberText.gameObject.SetActive(true);
        }

        if (resultLabel != null)
        {
            resultLabel.text = "d" + faceCount + arrowSeparator + result;
            resultLabel.fontSize = crit ? critLabelFontSize : normalLabelFontSize;
            resultLabel.color = activeColor;
            if (!resultLabel.gameObject.activeSelf) resultLabel.gameObject.SetActive(true);
        }

        if (critLabel != null)
        {
            critLabel.text = "KRİTİK";
            critLabel.fontSize = critTagFontSize;
            critLabel.color = critColor;
            critLabel.gameObject.SetActive(crit);
        }

        ApplyFrameColor(activeColor);

        if (visual != null) visual.localScale = Vector3.one * (spinScale * 0.65f);
        FaceCamera();
    }

    /// <summary>Düşman öldü ya da atış iptal oldu: sessizce kaybolur.</summary>
    public void Cancel()
    {
        phase = Phase.Done;
        Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (GamePause.Paused) return;

        float dt = Time.deltaTime;

        switch (phase)
        {
            case Phase.Spinning:
                UpdateSpinning(dt);
                break;
            case Phase.Holding:
                UpdateHolding(dt);
                break;
            case Phase.Descending:
                UpdateDescending(dt);
                break;
        }

        FaceCamera();
    }

    private void UpdateSpinning(float dt)
    {
        transform.position = anchor;

        spinElapsed += dt;
        spinTimer -= dt;

        if (spinTimer > 0f) return;

        // Dönme sonuna yaklaştıkça sayı daha yavaş değişir.
        float t = Mathf.Clamp01(spinElapsed / spinTotal);
        spinTimer = Mathf.Lerp(spinFastInterval, spinSlowInterval, t * t);

        if (numberText != null) numberText.text = Random.Range(1, faceCount + 1).ToString();
    }

    private void UpdateHolding(float dt)
    {
        transform.position = anchor;
        phaseTimer += dt;

        float critMult = crit ? Mathf.Max(1f, critScaleMultiplier) : 1f;
        float pop = Mathf.Max(0.01f, popDuration);
        float peak = popOvershootScale * critMult;
        float settled = holdScale * critMult;

        float scale;
        if (phaseTimer < pop)
        {
            // Hızlı pop açılışı (0.65 -> tepe aşım).
            float p = Mathf.Clamp01(phaseTimer / pop);
            float eased = 1f - (1f - p) * (1f - p);
            scale = Mathf.Lerp(spinScale * 0.65f, peak, eased);
        }
        else
        {
            // Tepe aşımdan yerleşim ölçeğine kısa geri oturma.
            float settleT = Mathf.Clamp01((phaseTimer - pop) / Mathf.Max(0.04f, holdDuration * 0.55f));
            scale = Mathf.Lerp(peak, settled, settleT);
        }

        if (visual != null) visual.localScale = Vector3.one * scale;

        if (phaseTimer < holdDuration + pop) return;

        phase = Phase.Descending;
        phaseTimer = 0f;
    }

    private void UpdateDescending(float dt)
    {
        phaseTimer += dt;

        float duration = Mathf.Max(0.01f, descendDuration);
        float t = Mathf.Clamp01(phaseTimer / duration);

        // Hedef hareket ediyorsa iniş noktası da onu takip etsin.
        Vector3 destination = target != null && target.IsAlive ? target.HeadPoint : impactPoint;

        transform.position = Vector3.Lerp(anchor, destination, t * t);

        float startScale = holdScale * (crit ? Mathf.Max(1f, critScaleMultiplier) : 1f);
        if (visual != null) visual.localScale = Vector3.one * Mathf.Lerp(startScale, landScale, t);

        if (t < 1f) return;

        Impact(destination);
    }

    /// <summary>Gösterge düşmana değdi: hasar burada uygulanır.</summary>
    private void Impact(Vector3 point)
    {
        phase = Phase.Done;

        if (applied)
        {
            Destroy(gameObject);
            return;
        }

        applied = true;

        if (target != null && target.IsAlive)
        {
            if (Fx.Instance != null)
            {
                Fx.Instance.ShowHitDamage(target.HeadPoint, damage, crit, CombatModifiers.ComboLabel(combo));
            }

            target.TakeDamage(damage);

            CombatModifiers mods = CombatModifiers.Instance;
            if (mods != null) mods.ApplySideEffects(target, damage, point);
        }

        Destroy(gameObject);
    }

    private void EnsureTmpLabels()
    {
        // Eski TextMesh prefabıyla karşılaşılırsa çakışmaması için eski yazıyı gizle.
        TextMesh legacy = GetComponentInChildren<TextMesh>(true);
        if (legacy != null)
        {
            if (legacy.TryGetComponent(out Renderer legacyMr)) legacyMr.enabled = false;
            legacy.gameObject.SetActive(false);
        }

        if (numberText == null)
        {
            Transform t = visual.Find("Sayi");
            if (t != null) numberText = t.GetComponent<TextMeshPro>();
            if (numberText == null)
            {
                numberText = CreateTmpChild(visual, "Sayi", new Vector3(0f, 0f, -0.02f), normalNumberFontSize, new Vector2(4f, 1.8f));
            }
        }

        if (resultLabel == null)
        {
            Transform t = visual.Find("SonucEtiketi");
            if (t != null) resultLabel = t.GetComponent<TextMeshPro>();
            if (resultLabel == null)
            {
                resultLabel = CreateTmpChild(visual, "SonucEtiketi", new Vector3(0f, 0.62f, -0.02f), normalLabelFontSize, new Vector2(5.5f, 1.2f));
            }
        }

        if (critLabel == null)
        {
            Transform t = visual.Find("KritikEtiketi");
            if (t != null) critLabel = t.GetComponent<TextMeshPro>();
            if (critLabel == null)
            {
                critLabel = CreateTmpChild(visual, "KritikEtiketi", new Vector3(0f, 1.12f, -0.02f), critTagFontSize, new Vector2(5.5f, 1.2f));
            }
        }

        ConfigureTmp(numberText);
        ConfigureTmp(resultLabel);
        ConfigureTmp(critLabel);

        // Font ok karakterini (→) desteklemiyorsa güvenli " -> " ayırıcısına düş.
        TMP_FontAsset font = resultLabel != null ? resultLabel.font : TMP_Settings.defaultFontAsset;
        arrowSeparator = (font != null && font.HasCharacter('\u2192', true)) ? " → " : " -> ";

        if (resultLabel != null) resultLabel.gameObject.SetActive(false);
        if (critLabel != null) critLabel.gameObject.SetActive(false);
    }

    private static TextMeshPro CreateTmpChild(Transform parent, string name, Vector3 localPos, float fontSize, Vector2 sizeDelta)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
        tmp.fontSize = fontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = sizeDelta;
        return tmp;
    }

    private void ConfigureTmp(TextMeshPro tmp)
    {
        if (tmp == null) return;

        if (tmp.font == null && TMP_Settings.defaultFontAsset != null)
        {
            tmp.font = TMP_Settings.defaultFontAsset;
        }
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;

        if (tmp.TryGetComponent(out MeshRenderer mr))
        {
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        UiKit.ApplyOutline(tmp, outlineWidth);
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

    private void ApplyFrameColor(Color color)
    {
        if (frameMaterials == null) return;

        for (int i = 0; i < frameMaterials.Length; i++)
        {
            Material m = frameMaterials[i];
            if (m == null) continue;

            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
            if (m.HasProperty(LegacyColorId)) m.SetColor(LegacyColorId, color);
            if (m.HasProperty(EmissionColorId)) m.SetColor(EmissionColorId, color * 1.4f);
        }
    }
}
