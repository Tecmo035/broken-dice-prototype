using System.Collections;
using UnityEngine;

/// <summary>
/// Diken tuzağı veya sürekli tehlike bölgesi karosu.
/// Diken modunda döngüsel olarak bekler, kırmızı yanıp sönerek uyarır ve dikenleri
/// çıkararak hasar verir. Sürekli tehlike modunda ('H' karoları: çukur / zehirli su)
/// oda etkinken üzerinde duran oyuncuya belirli aralıklarla sürekli hasar verir.
/// </summary>
public class TrapTile : MonoBehaviour
{
    [Header("Mod")]
    [SerializeField, Tooltip("Açık ise diken döngüsü yerine sürekli hasar veren tehlike bölgesi olarak çalışır.")]
    private bool continuousHazard;
    [SerializeField, Tooltip("Sürekli tehlike modunda hasar denetimleri arasındaki süre (saniye).")]
    private float continuousTickInterval = 0.65f;
    [SerializeField, Tooltip("Açık ise tehlike görseli OdaGiydirici tarafından sağlanır; yedek plaka küpü üretilmez.")]
    private bool externalVisual;

    [Header("Zamanlama")]
    [SerializeField, Tooltip("Dikenlerin pasif beklediği süre (saniye).")]
    private float idleDuration = 1.6f;
    [SerializeField, Tooltip("Diken çıkmadan önce kırmızı uyarı süresi (saniye).")]
    private float warnDuration = 0.6f;
    [SerializeField, Tooltip("Dikenlerin dışarıda kalıp hasar verdiği süre (saniye).")]
    private float activeDuration = 0.5f;
    [SerializeField, Tooltip("Diken fazında oyuncu tarama aralığı (saniye).")]
    private float damageCheckInterval = 0.08f;
    [SerializeField, Tooltip("Uyarı fazında yanıp sönme frekansı.")]
    private float warnBlinkFrequency = 14f;

    [Header("Hasar")]
    [SerializeField, Tooltip("Dikenlerin oyuncuya verdiği hasar (zar).")]
    private int damage = 1;
    [SerializeField, Tooltip("Hasar kutusunun karo merkezine göre konumu (dünya birimi).")]
    private Vector3 hitBoxCenter = new Vector3(0f, 0.5f, 0f);
    [SerializeField, Tooltip("Hasar kutusunun yarı boyutları (dünya birimi).")]
    private Vector3 hitBoxHalfExtents = new Vector3(0.42f, 0.5f, 0.42f);

    [Header("Görsel")]
    [SerializeField, Tooltip("Diken grubunun kökü; boşsa 'Model' çocuğu aranır veya kodla 4 diken kurulur.")]
    private Transform spikesRoot;
    [SerializeField, Tooltip("Uyarı rengini gösterecek taban plakası görseli.")]
    private Renderer plateRenderer;
    [SerializeField, Tooltip("Dikenler içerideyken dikey ofset (dünya birimi).")]
    private float retractedOffsetY = -0.35f;
    [SerializeField, Tooltip("Dikenler dışarıdayken dikey ofset (dünya birimi).")]
    private float extendedOffsetY = 0.28f;
    [SerializeField, Tooltip("Bekleme fazındaki plaka rengi.")]
    private Color idleColor = new Color(0.22f, 0.22f, 0.26f, 1f);
    [SerializeField, Tooltip("Uyarı fazındaki kırmızı plaka rengi.")]
    private Color warnColor = new Color(0.88f, 0.16f, 0.14f, 1f);
    [SerializeField, Tooltip("Uyarı fazındaki parlama rengi.")]
    private Color warnEmission = new Color(1.35f, 0.18f, 0.12f, 1f);
    [SerializeField, Tooltip("Dikenler dışarıdayken plaka rengi.")]
    private Color activeColor = new Color(0.72f, 0.10f, 0.10f, 1f);
    [SerializeField, Tooltip("Dikenler dışarıdayken parlama rengi.")]
    private Color activeEmission = new Color(0.75f, 0.08f, 0.08f, 1f);
    [SerializeField, Tooltip("Kodla oluşturulan dikenlerin metalik rengi.")]
    private Color spikeColor = new Color(0.76f, 0.76f, 0.82f, 1f);

    [Header("Diyar Tuzak Modelleri")]
    [SerializeField, Tooltip("Mahzen diken tuzağı FBX örneği (Tuzak_Diken_Mahzen).")]
    private GameObject mahzenModel;
    [SerializeField, Tooltip("Çürük Orman spor tuzağı FBX örneği (Tuzak_Spor_Orman).")]
    private GameObject ormanModel;
    [SerializeField, Tooltip("Mahzen diken tuzağı animatörü.")]
    private Animator mahzenAnimator;
    [SerializeField, Tooltip("Çürük Orman spor tuzağı animatörü.")]
    private Animator ormanAnimator;
    [SerializeField, Tooltip("Mahzen tuzak görselleri (uyarı parıltısı için).")]
    private Renderer[] mahzenRenderers;
    [SerializeField, Tooltip("Orman tuzak görselleri (uyarı parıltısı için).")]
    private Renderer[] ormanRenderers;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
    private static readonly int ParamAcik = Animator.StringToHash("Acik");

    private static readonly Vector3[] ProceduralSpikeOffsets =
    {
        new Vector3(-0.24f, 0f, -0.24f),
        new Vector3(0.24f, 0f, -0.24f),
        new Vector3(-0.24f, 0f, 0.24f),
        new Vector3(0.24f, 0f, 0.24f)
    };

    private static readonly Vector3 ProceduralSpikeScale = new Vector3(0.11f, 0.56f, 0.11f);

    private readonly Collider[] overlapBuffer = new Collider[16];

    private Material plateMaterial;
    private Material spikeMaterial;
    private MaterialPropertyBlock trapColorBlock;
    private Vector3 spikesBaseLocalPos;
    private float invScaleY = 1f;
    private bool initialized;
    private bool trapActive;
    private bool spikesExtended;
    private int currentRealmIndex;
    private Coroutine cycleRoutine;

    /// <summary>Sürekli hasar veren tehlike bölgesi ('H' karosu) ise true döner.</summary>
    public bool IsContinuousHazard => continuousHazard;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        Vector3 lossy = transform.lossyScale;
        invScaleY = Mathf.Abs(lossy.y) > 0.001f ? 1f / Mathf.Abs(lossy.y) : 1f;

        if (HasRealmModels())
        {
            if (trapColorBlock == null) trapColorBlock = new MaterialPropertyBlock();
            SetRealm(currentRealmIndex);
            SetSpikesExtended(false);
            ApplyPlateColor(idleColor, Color.black);
            return;
        }

        EnsurePlate();
        if (!continuousHazard)
        {
            EnsureSpikes(lossy);
            SetSpikesExtended(false);
        }

        ApplyPlateColor(idleColor, Color.black);
    }

    /// <summary>Diyara göre Mahzen diken (0) veya Çürük Orman spor (1) tuzağı modelini gösterir.</summary>
    public void SetRealm(int realmIndex)
    {
        currentRealmIndex = realmIndex;
        if (!HasRealmModels()) return;

        bool isOrman = realmIndex == 1 && ormanModel != null;
        if (mahzenModel != null) mahzenModel.SetActive(!isOrman);
        if (ormanModel != null) ormanModel.SetActive(isOrman);

        Animator activeAnim = isOrman ? ormanAnimator : mahzenAnimator;
        if (activeAnim != null && activeAnim.isActiveAndEnabled && activeAnim.runtimeAnimatorController != null)
        {
            activeAnim.SetBool(ParamAcik, spikesExtended);
        }
    }

    private bool HasRealmModels()
    {
        return !continuousHazard && (mahzenModel != null || ormanModel != null);
    }

    private void OnEnable()
    {
        if (trapActive && cycleRoutine == null)
        {
            cycleRoutine = StartCoroutine(continuousHazard ? ContinuousHazardRoutine() : TrapCycleRoutine());
        }
    }

    private void OnDisable()
    {
        StopCycle();
        if (!continuousHazard) SetSpikesExtended(false);
        ApplyPlateColor(idleColor, Color.black);
    }

    private void OnDestroy()
    {
        if (plateMaterial != null)
        {
            Destroy(plateMaterial);
            plateMaterial = null;
        }

        if (spikeMaterial != null)
        {
            Destroy(spikeMaterial);
            spikeMaterial = null;
        }
    }

    /// <summary>Tuzağı veya tehlike bölgesini açar/kapatır. Kapalıyken hasar verilmez.</summary>
    public void SetActive(bool on)
    {
        EnsureInitialized();
        trapActive = on;

        if (!on)
        {
            StopCycle();
            if (!continuousHazard) SetSpikesExtended(false);
            ApplyPlateColor(idleColor, Color.black);
            return;
        }

        if (cycleRoutine != null) return;
        if (isActiveAndEnabled)
        {
            cycleRoutine = StartCoroutine(continuousHazard ? ContinuousHazardRoutine() : TrapCycleRoutine());
        }
    }

    private void EnsurePlate()
    {
        // Giydirilmiş odalarda sürekli tehlike ('H') görseli (çukur / zehirli su) OdaGiydirici'den gelir.
        if (externalVisual) return;

        if (plateRenderer == null)
        {
            plateRenderer = GetComponent<Renderer>();
        }

        if (plateRenderer == null)
        {
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plaka";
            plate.transform.SetParent(transform, false);
            plate.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            plate.transform.localScale = new Vector3(0.96f, 0.08f, 0.96f);

            Collider col = plate.GetComponent<Collider>();
            if (col != null) Destroy(col);

            plateRenderer = plate.GetComponent<Renderer>();
        }

        if (plateRenderer != null)
        {
            plateMaterial = plateRenderer.material;
            plateMaterial.EnableKeyword("_EMISSION");
        }
    }

    private void EnsureSpikes(Vector3 lossyScale)
    {
        if (spikesRoot == null)
        {
            Transform model = transform.Find("Model");
            if (model != null) spikesRoot = model;
        }

        if (spikesRoot == null)
        {
            GameObject root = new GameObject("Dikenler");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = Vector3.zero;

            // Kök nesne ince bir plaka olarak ölçeklenmişse dikenlerin ezilmesini önle.
            float ix = Mathf.Abs(lossyScale.x) > 0.001f ? 1f / Mathf.Abs(lossyScale.x) : 1f;
            float iy = Mathf.Abs(lossyScale.y) > 0.001f ? 1f / Mathf.Abs(lossyScale.y) : 1f;
            float iz = Mathf.Abs(lossyScale.z) > 0.001f ? 1f / Mathf.Abs(lossyScale.z) : 1f;
            root.transform.localScale = new Vector3(ix, iy, iz);

            for (int i = 0; i < ProceduralSpikeOffsets.Length; i++)
            {
                GameObject spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
                spike.name = "Diken_" + (i + 1);
                spike.transform.SetParent(root.transform, false);
                spike.transform.localPosition = ProceduralSpikeOffsets[i];
                spike.transform.localScale = ProceduralSpikeScale;

                Collider col = spike.GetComponent<Collider>();
                if (col != null) Destroy(col);

                Renderer r = spike.GetComponent<Renderer>();
                if (r != null)
                {
                    if (spikeMaterial == null)
                    {
                        spikeMaterial = r.material;
                        if (spikeMaterial.HasProperty(BaseColorId)) spikeMaterial.SetColor(BaseColorId, spikeColor);
                        if (spikeMaterial.HasProperty(LegacyColorId)) spikeMaterial.SetColor(LegacyColorId, spikeColor);
                    }
                    else
                    {
                        r.sharedMaterial = spikeMaterial;
                    }
                }
            }

            spikesRoot = root.transform;
        }

        spikesBaseLocalPos = spikesRoot.localPosition;
    }

    private void StopCycle()
    {
        if (cycleRoutine == null) return;
        StopCoroutine(cycleRoutine);
        cycleRoutine = null;
    }

    private IEnumerator TrapCycleRoutine()
    {
        // Karoların aynı anda değil doğal bir faz kaymasıyla çalışması için başlangıç beklemesi.
        float initialOffset = Random.Range(0f, Mathf.Max(0.05f, idleDuration));
        yield return WaitGameSeconds(initialOffset);

        while (trapActive)
        {
            // 1) Bekleme fazı
            SetSpikesExtended(false);
            ApplyPlateColor(idleColor, Color.black);
            yield return WaitGameSeconds(Mathf.Max(0.05f, idleDuration));
            if (!trapActive) break;

            // 2) Uyarı fazı: plaka kırmızı yanıp söner
            float warn = Mathf.Max(0.05f, warnDuration);
            float elapsed = 0f;
            while (elapsed < warn && trapActive)
            {
                if (!GamePause.Paused)
                {
                    elapsed += Time.deltaTime;
                    float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * warnBlinkFrequency * Mathf.PI * 2f);
                    Color c = Color.Lerp(idleColor, warnColor, 0.35f + 0.65f * pulse);
                    Color e = warnEmission * (0.25f + 0.75f * pulse);
                    ApplyPlateColor(c, e);
                }
                yield return null;
            }
            if (!trapActive) break;

            // 3) Dikenler çıkar ve hasar verir
            SetSpikesExtended(true);
            ApplyPlateColor(activeColor, activeEmission);

            float activeTime = Mathf.Max(0.05f, activeDuration);
            float step = Mathf.Max(0.02f, damageCheckInterval);
            float activeElapsed = 0f;
            float checkTimer = 0f;

            CheckPlayerDamage();

            while (activeElapsed < activeTime && trapActive)
            {
                if (!GamePause.Paused)
                {
                    float dt = Time.deltaTime;
                    activeElapsed += dt;
                    checkTimer += dt;

                    if (checkTimer >= step)
                    {
                        checkTimer = 0f;
                        CheckPlayerDamage();
                    }
                }
                yield return null;
            }

            // 4) Geri çekilme
            SetSpikesExtended(false);
            ApplyPlateColor(idleColor, Color.black);
        }

        cycleRoutine = null;
    }

    private IEnumerator ContinuousHazardRoutine()
    {
        float aralik = Mathf.Max(0.05f, continuousTickInterval);
        float sayac = aralik;
        float nabizZaman = 0f;

        while (trapActive)
        {
            if (!GamePause.Paused)
            {
                float dt = Time.deltaTime;
                nabizZaman += dt;
                sayac += dt;

                // Hafif nefes alan tehlike yüzeyi parlaması
                float nabiz = 0.75f + 0.25f * Mathf.Sin(nabizZaman * 2.4f);
                ApplyPlateColor(activeColor, activeEmission * nabiz);

                if (sayac >= aralik)
                {
                    if (CheckPlayerDamage())
                    {
                        sayac = 0f;
                    }
                    else
                    {
                        // Oyuncu üstünde değilse bir sonraki karede hızlı yakala
                        sayac = aralik - Mathf.Min(aralik, Mathf.Max(0.05f, damageCheckInterval));
                    }
                }
            }
            yield return null;
        }

        ApplyPlateColor(idleColor, Color.black);
        cycleRoutine = null;
    }

    private IEnumerator WaitGameSeconds(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && trapActive)
        {
            if (!GamePause.Paused) elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private bool CheckPlayerDamage()
    {
        if (!trapActive || damage <= 0) return false;

        Vector3 center = transform.position + hitBoxCenter;
        int count = Physics.OverlapBoxNonAlloc(
            center,
            hitBoxHalfExtents,
            overlapBuffer,
            transform.rotation,
            ~0,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider col = overlapBuffer[i];
            if (col == null) continue;

            PlayerHealth playerHealth = col.GetComponentInParent<PlayerHealth>();
            if (playerHealth != null && playerHealth.IsAlive)
            {
                playerHealth.TakeDamage(damage);
                return true;
            }
        }

        return false;
    }

    private void SetSpikesExtended(bool extended)
    {
        spikesExtended = extended;

        if (HasRealmModels())
        {
            bool isOrman = currentRealmIndex == 1 && ormanModel != null;
            Animator activeAnim = isOrman ? ormanAnimator : mahzenAnimator;
            if (activeAnim != null && activeAnim.isActiveAndEnabled && activeAnim.runtimeAnimatorController != null)
            {
                activeAnim.SetBool(ParamAcik, extended);
            }
            return;
        }

        if (spikesRoot == null) return;

        float offsetY = (extended ? extendedOffsetY : retractedOffsetY) * invScaleY;
        spikesRoot.localPosition = spikesBaseLocalPos + new Vector3(0f, offsetY, 0f);
        spikesRoot.gameObject.SetActive(extended);
    }

    private void ApplyPlateColor(Color color, Color emission)
    {
        if (HasRealmModels())
        {
            Renderer[] hedef = (currentRealmIndex == 1 && ormanModel != null) ? ormanRenderers : mahzenRenderers;
            if (hedef == null || hedef.Length == 0) return;
            if (trapColorBlock == null) trapColorBlock = new MaterialPropertyBlock();

            // Uyarı/etkin fazda kenar ışığı ve hafif uyarı tonu ver; beklemede palet doğal hâline dönsün.
            bool uyariVar = emission.maxColorComponent > 0.02f;
            for (int i = 0; i < hedef.Length; i++)
            {
                Renderer r = hedef[i];
                if (r == null) continue;

                if (!uyariVar)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }

                r.GetPropertyBlock(trapColorBlock);
                trapColorBlock.SetColor(BaseColorId, Color.Lerp(Color.white, color * 1.4f, 0.35f));
                trapColorBlock.SetColor(RimColorId, color);
                trapColorBlock.SetFloat(RimStrengthId, Mathf.Clamp(emission.maxColorComponent * 1.1f, 0.4f, 1.8f));
                r.SetPropertyBlock(trapColorBlock);
            }
            return;
        }

        if (plateMaterial == null) return;

        if (plateMaterial.HasProperty(BaseColorId)) plateMaterial.SetColor(BaseColorId, color);
        if (plateMaterial.HasProperty(LegacyColorId)) plateMaterial.SetColor(LegacyColorId, color);
        if (plateMaterial.HasProperty(EmissionColorId)) plateMaterial.SetColor(EmissionColorId, emission);
    }
}
