using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Son Sığınak'ın ortasındaki 7 yuvalı Tanrısal Zar sunağı.
/// Toplanan parçalara karşılık gelen yuvalar altın parıltıyla yanar, boş yuvalar
/// koyu taş görünümünde kalır; ortadaki çekirdek yavaşça döner.
/// </summary>
public class FragmentAltar : Interactable
{
    [Header("Yuva Görselleri (7 Parça — Eski İlkel Yedek)")]
    [SerializeField, Tooltip("7 Tanrısal Zar parça yuvasının eski ilkel renderer bileşenleri (boşsa yeni model alanları kullanılır).")]
    private Renderer[] slotRenderers = new Renderer[7];

    [SerializeField, Tooltip("7 parça yuvasının isteğe bağlı ışıkları (doluysa yanar).")]
    private Light[] slotLights = new Light[7];

    [SerializeField, Tooltip("Sunağın toplam parça yuvası sayısı.")]
    private int totalSlots = 7;

    [Header("Tanrısal Zar Modeli (Yeni 3B Bağlantı)")]
    [SerializeField, Tooltip("Havadaki Tanrısal Zar'ın dönüp süzülen pivot düğümü (ZarPivot).")]
    private Transform zarPivot;

    [SerializeField, Tooltip("7 kırık parça nesnesi (Parca_1..Parca_7); kazanılınca görünür ve altın parlar.")]
    private GameObject[] parcaNesneleri = new GameObject[7];

    [SerializeField, Tooltip("7 kırık yuva renderer'ı (Yuva_1..Yuva_7); boşken karanlık + zayıf kor sızıntısı, doluyken altın parlar.")]
    private Renderer[] yuvaRendererlari = new Renderer[7];

    [SerializeField, Tooltip("Tanrısal Zar'ın Y ekseni etrafında yavaş dönme hızı (derece/sn).")]
    private float zarDonmeHizi = 6f;

    [SerializeField, Tooltip("Tanrısal Zar'ın dikey süzülme genliği (±birim).")]
    private float zarSuzulmeGenligi = 0.08f;

    [SerializeField, Tooltip("Tanrısal Zar'ın dikey süzülme frekansı (Hz).")]
    private float zarSuzulmeFrekansi = 0.35f;

    [SerializeField, Tooltip("Kazanılan parçanın altın emisyon şiddeti (MaterialPropertyBlock).")]
    private float parcaAltinEmisyonSiddeti = 1.25f;

    [SerializeField, Tooltip("Boş yuvadaki zayıf kor ışık sızıntısı şiddeti.")]
    private float bosYuvaSizintiSiddeti = 0.38f;

    [SerializeField, Tooltip("Dolu yuvadaki iç altın ışık şiddeti.")]
    private float doluYuvaEmisyonSiddeti = 2.8f;

    [Header("Görünüm ve Hareket")]
    [SerializeField, Tooltip("Toplanan parçanın yuva temel rengi (altın).")]
    private Color filledColor = new Color(0.91f, 0.72f, 0.29f, 1f);

    [SerializeField, Tooltip("Toplanan parçanın emisyon şiddeti çarpanı.")]
    private float filledEmissionMultiplier = 2f;

    [SerializeField, Tooltip("Boş yuvanın koyu taş rengi (#1A1A1F).")]
    private Color emptyColor = new Color(0.102f, 0.102f, 0.122f, 1f);

    [SerializeField, Tooltip("Ortadaki çekirdeğin dönme hızı (derece/sn).")]
    private float coreSpinSpeed = 24f;

    [SerializeField, Tooltip("Etkileşim mesajının ekranda kalma süresi (saniye).")]
    private float messageDuration = 2.8f;

    [Header("Demo Sonu Sekansı")]
    [SerializeField, Tooltip("Demo sonunda oyuncunun sunağın güneyinde duracağı mesafe (birim).")]
    private float demoPlayerSouthDistance = 3.5f;

    [SerializeField, Tooltip("Tüm yuvalar karardıktan sonra ilk yuvanın yanmasına kadar bekleme (sn).")]
    private float demoInitialDarkDelay = 0.4f;

    [SerializeField, Tooltip("Dolu yuvaların tek tek altın yanma aralığı (saniye).")]
    private float demoSlotLightInterval = 0.5f;

    [SerializeField, Tooltip("En son kazanılan parçanın daha uzun parlama süresi (saniye).")]
    private float demoNewestSlotDuration = 1.15f;

    [SerializeField, Tooltip("En son kazanılan parçanın ek emisyon parlama çarpanı.")]
    private float demoNewestEmissionBoost = 2.2f;

    [SerializeField, Tooltip("En son kazanılan parçanın ek ışık şiddeti çarpanı.")]
    private float demoNewestLightBoost = 1.8f;

    [SerializeField, Tooltip("Boş yuvaların soluk kırmızımsı nabız rengi.")]
    private Color emptyPulseColor = new Color(0.68f, 0.19f, 0.19f, 1f);

    [SerializeField, Tooltip("Boş yuva nabzının tepe emisyon şiddeti.")]
    private float emptyPulseEmission = 1.25f;

    [SerializeField, Min(1), Tooltip("Boş yuvaların nabız atma sayısı.")]
    private int emptyPulseCount = 2;

    [SerializeField, Tooltip("Tek bir boş yuva nabzının süresi (saniye).")]
    private float emptyPulseDuration = 0.65f;

    [SerializeField, Tooltip("Boş yuva nabızları arasındaki kısa duraklama (saniye).")]
    private float emptyPulseGap = 0.2f;

    [SerializeField, Tooltip("Yuva sekansı bitince DemoEndScreen açılmadan önce bekleme (sn).")]
    private float demoPreScreenDelay = 0.35f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
    private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");

    private static readonly Color BosYuvaKoyuTaban = new Color(0.55f, 0.52f, 0.50f, 1f);
    private static readonly Color BosYuvaKorSizinti = new Color(0.95f, 0.52f, 0.22f, 1f);

    private MaterialPropertyBlock propertyBlock;
    private Transform coreTransform;
    private Renderer[] parcaRendererlari;
    private bool zarDinlenmeKaydedildi;
    private Vector3 zarDinlenmeYerelKonum;
    private Quaternion zarDinlenmeDunyaDonusu;
    private Vector3 zarYukariYerel = Vector3.up;
    private float zarZaman;
    private float zarDonmeAcisi;

    private PlayerProgress subscribedProgress;
    private PlayerController cachedPlayer;
    private DiceManager cachedDiceManager;
    private IsometricCamera cachedCamera;
    private DungeonManager cachedDungeon;

    private float[] defaultLightIntensities;
    private bool[] knownFragments;
    private int lastGrantedFragmentIndex = -1;

    private Coroutine demoEndingRoutine;
    private bool demoEndingActive;
    private bool controlsLockedByDemo;
    private bool cameraOverriddenByDemo;
    private Transform previousCameraTarget;

    public override string Prompt => "Tanrısal Zar";

    /// <summary>Demo sonu sekansı şu anda sürüyorsa true döner.</summary>
    public bool IsPlayingDemoEnding => demoEndingActive;

    private void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();
        coreTransform = (transform.Find("Model/Core") ?? transform.Find("Core"));
        ParcaRendererlariniOnbellekle();
        ZarPivotDinlenmeKaydet();
        CacheLightIntensities();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        SubscribeProgress();
    }

    private void Start()
    {
        ResolveSceneReferences();
        SubscribeProgress();
        SnapshotKnownFragments();
        Refresh();
    }

    protected override void OnDisable()
    {
        CleanupDemoEndingIfActive();
        UnsubscribeProgress();
        base.OnDisable();
    }

    private void OnDestroy()
    {
        CleanupDemoEndingIfActive();
        UnsubscribeProgress();
    }

    private void Update()
    {
        if (GamePause.Paused) return;

        // Yeni Tanrısal Zar modeli bağlıysa dünya-Y ekseninde yavaş dönme + sinüs süzülmesi uygula.
        // FBX yerel -90° X yan etkisini korumak için dinlenme dönüşüne dünya ekseninde fark eklenir.
        if (zarPivot != null)
        {
            if (!zarDinlenmeKaydedildi) ZarPivotDinlenmeKaydet();

            zarZaman += Time.deltaTime;
            zarDonmeAcisi = (zarDonmeAcisi + zarDonmeHizi * Time.deltaTime) % 360f;
            zarPivot.rotation = Quaternion.AngleAxis(zarDonmeAcisi, Vector3.up) * zarDinlenmeDunyaDonusu;

            float suzulme = Mathf.Sin(zarZaman * zarSuzulmeFrekansi * Mathf.PI * 2f) * zarSuzulmeGenligi;
            zarPivot.localPosition = zarDinlenmeYerelKonum + zarYukariYerel * suzulme;
            return;
        }

        if (coreTransform == null) return;

        coreTransform.Rotate(Vector3.up, coreSpinSpeed * Time.deltaTime, Space.Self);
    }

    public override void Interact(PlayerController player)
    {
        if (demoEndingActive) return;

        PlayerProgress progress = PlayerProgress.Instance;
        int collected = progress != null ? progress.FragmentCount : 0;
        int total = Mathf.Max(1, totalSlots);
        int missing = Mathf.Max(0, total - collected);

        string message = "Toplanan parçalar: " + collected + "/" + total
            + " — Sunakta hâlâ " + missing + " boşluk var.";

        Say(message, messageDuration);
    }

    /// <summary>Tüm parça yuvalarının görselini ve ışıklarını mevcut ilerlemeye göre günceller.</summary>
    public void Refresh()
    {
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
        if (parcaRendererlari == null) ParcaRendererlariniOnbellekle();

        PlayerProgress progress = PlayerProgress.Instance;
        Color filledEmission = filledColor * filledEmissionMultiplier;
        int count = GetSlotCount();
        bool yeniModel = YeniModelKullaniliyorMu();

        for (int i = 0; i < count; i++)
        {
            bool filled = progress != null && progress.HasFragment(i);
            if (yeniModel)
            {
                if (filled) YeniYuvaDoluAyarla(i, 1f);
                else YeniYuvaBosAyarla(i, 1f);
            }
            else
            {
                SetSlotVisual(i, filled ? filledColor : emptyColor, filled ? filledEmission : Color.black);
            }
            SetSlotLight(i, filled, 1f);
        }
    }

    /// <summary>
    /// Demo bitiş sahnesini başlatır: oyuncu kontrolünü kesip sunağın önüne konumlandırır,
    /// dolu yuvaları sırayla yakıp boş yuvaları nabızlatır ve <see cref="DemoEndScreen"/> açar.
    /// </summary>
    public void PlayDemoEnding()
    {
        if (demoEndingActive) return;

        ResolveSceneReferences();
        demoEndingActive = true;
        demoEndingRoutine = StartCoroutine(DemoEndingRoutine());
    }

    private IEnumerator DemoEndingRoutine()
    {
        // 1) Oyuncuyu sunağın 3.5 birim güneyine ışınla, sunağa baktır ve girdiyi kapat.
        if (cachedPlayer != null)
        {
            Vector3 altarPos = transform.position;
            Vector3 southPos = new Vector3(
                altarPos.x,
                cachedPlayer.transform.position.y,
                altarPos.z - demoPlayerSouthDistance);

            cachedPlayer.Teleport(southPos);

            Vector3 lookDir = altarPos - southPos;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                cachedPlayer.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            }
        }

        if (cachedDiceManager != null)
        {
            cachedDiceManager.ResetAll();
        }

        LockPlayerControls();

        // Kamerayı yumuşakça sunağa odakla; kapanınca eski hedefe döner.
        if (cachedCamera != null)
        {
            previousCameraTarget = cachedCamera.Target;
            cachedCamera.SetTarget(transform, false);
            cameraOverriddenByDemo = true;
        }

        // 2) Başta tüm yuvaları karart.
        bool yeniModel = YeniModelKullaniliyorMu();
        int slotCount = GetSlotCount();
        for (int i = 0; i < slotCount; i++)
        {
            if (yeniModel) YeniYuvaBosAyarla(i, 0.25f);
            else SetSlotVisual(i, emptyColor, Color.black);
            SetSlotLight(i, false, 1f);
        }

        yield return WaitUnscaled(demoInitialDarkDelay);

        // 3) Dolu ve boş yuvaları ayır; en son kazanılan parçayı sıranın sonuna al.
        PlayerProgress progress = PlayerProgress.Instance;
        List<int> filledSlots = new List<int>(slotCount);
        List<int> emptySlots = new List<int>(slotCount);

        for (int i = 0; i < slotCount; i++)
        {
            if (progress != null && progress.HasFragment(i)) filledSlots.Add(i);
            else emptySlots.Add(i);
        }

        int newestSlot = ResolveNewestSlotIndex(filledSlots);
        if (newestSlot >= 0 && filledSlots.Count > 1 && filledSlots[filledSlots.Count - 1] != newestSlot)
        {
            filledSlots.Remove(newestSlot);
            filledSlots.Add(newestSlot);
        }

        // 4) Dolu yuvalar 0.5 sn arayla TEK TEK altın yanar; en son parça daha uzun parlar ve efekt verir.
        Color normalEmission = filledColor * filledEmissionMultiplier;
        for (int i = 0; i < filledSlots.Count; i++)
        {
            int slotIndex = filledSlots[i];
            bool isNewest = slotIndex == newestSlot;

            if (isNewest)
            {
                SpawnGoldSlotBurst(slotIndex);
                yield return AnimateNewestSlotGlow(slotIndex);
            }
            else
            {
                if (yeniModel) YeniYuvaDoluAyarla(slotIndex, 1f);
                else SetSlotVisual(slotIndex, filledColor, normalEmission);
                SetSlotLight(slotIndex, true, 1f);
                yield return WaitUnscaled(demoSlotLightInterval);
            }
        }

        // 5) Boş yuvalar boş olduklarını göstermek için 2 kez soluk kırmızımsı nabız atar.
        if (emptySlots.Count > 0)
        {
            int pulses = Mathf.Max(1, emptyPulseCount);
            float pulseDuration = Mathf.Max(0.05f, emptyPulseDuration);

            for (int p = 0; p < pulses; p++)
            {
                float elapsed = 0f;
                while (elapsed < pulseDuration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / pulseDuration);
                    float pulse = Mathf.Sin(t * Mathf.PI);

                    Color albedo = Color.Lerp(emptyColor, emptyPulseColor, pulse * 0.55f);
                    Color emission = emptyPulseColor * (emptyPulseEmission * pulse);

                    for (int k = 0; k < emptySlots.Count; k++)
                    {
                        if (yeniModel) YeniYuvaNabizAyarla(emptySlots[k], pulse);
                        else SetSlotVisual(emptySlots[k], albedo, emission);
                    }

                    yield return null;
                }

                for (int k = 0; k < emptySlots.Count; k++)
                {
                    if (yeniModel) YeniYuvaBosAyarla(emptySlots[k], 1f);
                    else SetSlotVisual(emptySlots[k], emptyColor, Color.black);
                }

                if (p < pulses - 1)
                {
                    yield return WaitUnscaled(emptyPulseGap);
                }
            }
        }

        yield return WaitUnscaled(demoPreScreenDelay);

        // 6) DemoEndScreen ekranını oynat; kapandığında kontrolü geri ver ve sunağı yenile.
        demoEndingRoutine = null;
        DemoEndScreen screen = ResolveDemoEndScreen();
        if (screen != null && !screen.IsPlaying)
        {
            screen.Play(HandleDemoEndClosed);
        }
        else
        {
            HandleDemoEndClosed();
        }
    }

    private IEnumerator AnimateNewestSlotGlow(int slotIndex)
    {
        float duration = Mathf.Max(0.1f, demoNewestSlotDuration);
        float boostEmission = Mathf.Max(1f, demoNewestEmissionBoost);
        float boostLight = Mathf.Max(1f, demoNewestLightBoost);
        bool yeniModel = YeniModelKullaniliyorMu();

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            // Başta güçlü altın parıltı, sonra yumuşakça normal altın seviyeye iner.
            float peak = Mathf.Sin(t * Mathf.PI);
            float boostCarpani = Mathf.Lerp(1f, boostEmission, peak);
            float emissionMult = filledEmissionMultiplier * boostCarpani;
            float lightMult = Mathf.Lerp(1f, boostLight, peak);

            if (yeniModel) YeniYuvaDoluAyarla(slotIndex, boostCarpani);
            else SetSlotVisual(slotIndex, filledColor, filledColor * emissionMult);

            SetSlotLight(slotIndex, true, lightMult);
            yield return null;
        }

        if (yeniModel) YeniYuvaDoluAyarla(slotIndex, 1f);
        else SetSlotVisual(slotIndex, filledColor, filledColor * filledEmissionMultiplier);
        SetSlotLight(slotIndex, true, 1f);
    }

    /// <summary>En son kazanılan parçanın yuvasında altın ışık patlaması oynatır.</summary>
    public void OynatSonParcaPatlamasi()
    {
        SpawnGoldSlotBurst(lastGrantedFragmentIndex);
    }

    private void SpawnGoldSlotBurst(int slotIndex)
    {
        Vector3 burstPosition = ResolveSlotBurstPosition(slotIndex);

        AudioManager.Cal(SesId.SunakParcaYerlesim, burstPosition);

        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatSunakParcaPatlama(burstPosition);
            return;
        }

        if (Fx.Instance != null)
        {
            Fx.Instance.ChestAppear(burstPosition);
        }
    }

    private Vector3 ResolveSlotBurstPosition(int slotIndex)
    {
        Vector3 burstPosition = transform.position + Vector3.up * 0.8f;
        if (YeniModelKullaniliyorMu())
        {
            if (parcaNesneleri != null && slotIndex >= 0 && slotIndex < parcaNesneleri.Length && parcaNesneleri[slotIndex] != null)
            {
                burstPosition = parcaNesneleri[slotIndex].transform.position;
            }
            else if (yuvaRendererlari != null && slotIndex >= 0 && slotIndex < yuvaRendererlari.Length && yuvaRendererlari[slotIndex] != null)
            {
                burstPosition = yuvaRendererlari[slotIndex].transform.position;
            }
            else if (zarPivot != null)
            {
                burstPosition = zarPivot.position;
            }
        }
        else if (slotRenderers != null && slotIndex >= 0 && slotIndex < slotRenderers.Length && slotRenderers[slotIndex] != null)
        {
            burstPosition = slotRenderers[slotIndex].transform.position;
        }

        return burstPosition;
    }

    private void HandleDemoEndClosed()
    {
        RestoreCameraTarget();
        UnlockPlayerControls();
        demoEndingActive = false;
        demoEndingRoutine = null;
        Refresh();
    }

    private void CleanupDemoEndingIfActive()
    {
        if (demoEndingRoutine != null)
        {
            StopCoroutine(demoEndingRoutine);
            demoEndingRoutine = null;
        }

        if (!demoEndingActive && !controlsLockedByDemo && !cameraOverriddenByDemo) return;

        RestoreCameraTarget();
        UnlockPlayerControls();
        demoEndingActive = false;
    }

    private void LockPlayerControls()
    {
        if (cachedPlayer != null) cachedPlayer.enabled = false;
        if (cachedDiceManager != null) cachedDiceManager.enabled = false;
        controlsLockedByDemo = true;
    }

    private void UnlockPlayerControls()
    {
        if (!controlsLockedByDemo) return;

        if (cachedPlayer != null) cachedPlayer.enabled = true;
        if (cachedDiceManager != null) cachedDiceManager.enabled = true;
        controlsLockedByDemo = false;
    }

    private void RestoreCameraTarget()
    {
        if (!cameraOverriddenByDemo) return;

        if (cachedCamera != null)
        {
            Transform restoreTarget = previousCameraTarget != null
                ? previousCameraTarget
                : (cachedPlayer != null ? cachedPlayer.transform : null);
            if (restoreTarget != null)
            {
                cachedCamera.SetTarget(restoreTarget, false);
            }
        }

        previousCameraTarget = null;
        cameraOverriddenByDemo = false;
    }

    private int ResolveNewestSlotIndex(List<int> filledSlots)
    {
        if (filledSlots == null || filledSlots.Count == 0) return -1;

        if (lastGrantedFragmentIndex >= 0 && filledSlots.Contains(lastGrantedFragmentIndex))
        {
            return lastGrantedFragmentIndex;
        }

        return filledSlots[filledSlots.Count - 1];
    }

    private int GetSlotCount()
    {
        if (YeniModelKullaniliyorMu())
        {
            int parcaSayisi = parcaNesneleri != null ? parcaNesneleri.Length : 0;
            int yuvaSayisi = yuvaRendererlari != null ? yuvaRendererlari.Length : 0;
            int isikSayisi = slotLights != null ? slotLights.Length : 0;
            return Mathf.Max(Mathf.Max(parcaSayisi, yuvaSayisi), Mathf.Max(isikSayisi, Mathf.Max(0, totalSlots)));
        }

        int rendererCount = slotRenderers != null ? slotRenderers.Length : 0;
        int lightCount = slotLights != null ? slotLights.Length : 0;
        return Mathf.Max(Mathf.Max(rendererCount, lightCount), Mathf.Max(0, totalSlots));
    }

    /// <summary>Eski ilkel slotRenderers boşsa yeni Tanrısal Zar alanlarının kullanılacağını bildirir.</summary>
    private bool YeniModelKullaniliyorMu()
    {
        if (slotRenderers != null)
        {
            for (int i = 0; i < slotRenderers.Length; i++)
            {
                if (slotRenderers[i] != null) return false;
            }
        }

        if (yuvaRendererlari != null)
        {
            for (int i = 0; i < yuvaRendererlari.Length; i++)
            {
                if (yuvaRendererlari[i] != null) return true;
            }
        }

        if (parcaNesneleri != null)
        {
            for (int i = 0; i < parcaNesneleri.Length; i++)
            {
                if (parcaNesneleri[i] != null) return true;
            }
        }

        return false;
    }

    private void ParcaRendererlariniOnbellekle()
    {
        if (parcaNesneleri == null || parcaNesneleri.Length == 0)
        {
            parcaRendererlari = null;
            return;
        }

        parcaRendererlari = new Renderer[parcaNesneleri.Length];
        for (int i = 0; i < parcaNesneleri.Length; i++)
        {
            if (parcaNesneleri[i] != null)
            {
                parcaRendererlari[i] = parcaNesneleri[i].GetComponent<Renderer>()
                    ?? parcaNesneleri[i].GetComponentInChildren<Renderer>(true);
            }
        }
    }

    private void ZarPivotDinlenmeKaydet()
    {
        if (zarPivot == null || zarDinlenmeKaydedildi) return;

        zarDinlenmeYerelKonum = zarPivot.localPosition;
        zarDinlenmeDunyaDonusu = zarPivot.rotation;
        zarYukariYerel = zarPivot.parent != null
            ? zarPivot.parent.InverseTransformDirection(Vector3.up).normalized
            : Vector3.up;
        zarDinlenmeKaydedildi = true;
    }

    /// <summary>Dolu yuva: parçayı açar ve malzeme kopyası üretmeden altın emisyonla parlatır; yuva içini altın yakar.</summary>
    private void YeniYuvaDoluAyarla(int index, float emisyonCarpani)
    {
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

        if (parcaNesneleri != null && index >= 0 && index < parcaNesneleri.Length && parcaNesneleri[index] != null)
        {
            if (!parcaNesneleri[index].activeSelf) parcaNesneleri[index].SetActive(true);
        }

        if (parcaRendererlari != null && index >= 0 && index < parcaRendererlari.Length && parcaRendererlari[index] != null)
        {
            Renderer pr = parcaRendererlari[index];
            pr.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, Color.Lerp(Color.white, filledColor, 0.35f));
            propertyBlock.SetTexture(EmissionMapId, Texture2D.whiteTexture);
            propertyBlock.SetColor(EmissionColorId, filledColor);
            propertyBlock.SetFloat(EmissionStrengthId, parcaAltinEmisyonSiddeti * emisyonCarpani);
            propertyBlock.SetColor(RimColorId, filledColor);
            propertyBlock.SetFloat(RimStrengthId, 0.85f);
            pr.SetPropertyBlock(propertyBlock);
        }

        if (yuvaRendererlari != null && index >= 0 && index < yuvaRendererlari.Length && yuvaRendererlari[index] != null)
        {
            Renderer yr = yuvaRendererlari[index];
            yr.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, Color.white);
            propertyBlock.SetColor(EmissionColorId, filledColor);
            propertyBlock.SetFloat(EmissionStrengthId, doluYuvaEmisyonSiddeti * emisyonCarpani);
            yr.SetPropertyBlock(propertyBlock);
        }
    }

    /// <summary>Boş yuva: parçayı gizler, yuva içini karanlık + çok zayıf kor ışık sızıntısı hâline getirir.</summary>
    private void YeniYuvaBosAyarla(int index, float sizintiCarpani)
    {
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

        if (parcaNesneleri != null && index >= 0 && index < parcaNesneleri.Length && parcaNesneleri[index] != null)
        {
            if (parcaNesneleri[index].activeSelf) parcaNesneleri[index].SetActive(false);
        }

        if (yuvaRendererlari != null && index >= 0 && index < yuvaRendererlari.Length && yuvaRendererlari[index] != null)
        {
            Renderer yr = yuvaRendererlari[index];
            yr.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, BosYuvaKoyuTaban);
            propertyBlock.SetColor(EmissionColorId, BosYuvaKorSizinti);
            propertyBlock.SetFloat(EmissionStrengthId, bosYuvaSizintiSiddeti * sizintiCarpani);
            yr.SetPropertyBlock(propertyBlock);
        }
    }

    /// <summary>Demo sonu boş yuva nabzı: parça gizli kalır, yuva içi soluk kırmızımsı parlar.</summary>
    private void YeniYuvaNabizAyarla(int index, float nabiz)
    {
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

        if (parcaNesneleri != null && index >= 0 && index < parcaNesneleri.Length && parcaNesneleri[index] != null)
        {
            if (parcaNesneleri[index].activeSelf) parcaNesneleri[index].SetActive(false);
        }

        if (yuvaRendererlari != null && index >= 0 && index < yuvaRendererlari.Length && yuvaRendererlari[index] != null)
        {
            Renderer yr = yuvaRendererlari[index];
            yr.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, Color.Lerp(BosYuvaKoyuTaban, emptyPulseColor, nabiz * 0.65f));
            propertyBlock.SetColor(EmissionColorId, emptyPulseColor);
            propertyBlock.SetFloat(EmissionStrengthId, Mathf.Lerp(bosYuvaSizintiSiddeti, emptyPulseEmission * 2.4f, nabiz));
            yr.SetPropertyBlock(propertyBlock);
        }
    }

    private void SetSlotVisual(int index, Color albedo, Color emission)
    {
        if (slotRenderers == null || index < 0 || index >= slotRenderers.Length) return;

        Renderer r = slotRenderers[index];
        if (r == null) return;

        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

        r.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, albedo);
        propertyBlock.SetColor(LegacyColorId, albedo);
        propertyBlock.SetColor(EmissionColorId, emission);
        r.SetPropertyBlock(propertyBlock);
    }

    private void SetSlotLight(int index, bool enabledState, float intensityMultiplier)
    {
        if (slotLights == null || index < 0 || index >= slotLights.Length) return;

        Light l = slotLights[index];
        if (l == null) return;

        if (defaultLightIntensities != null && index < defaultLightIntensities.Length)
        {
            l.intensity = defaultLightIntensities[index] * intensityMultiplier;
        }

        l.enabled = enabledState;
    }

    private void CacheLightIntensities()
    {
        if (slotLights == null || slotLights.Length == 0) return;

        defaultLightIntensities = new float[slotLights.Length];
        for (int i = 0; i < slotLights.Length; i++)
        {
            defaultLightIntensities[i] = slotLights[i] != null ? slotLights[i].intensity : 1f;
        }
    }

    private void ResolveSceneReferences()
    {
        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerController>();

        if (cachedDiceManager == null)
        {
            cachedDiceManager = DiceManager.Instance != null
                ? DiceManager.Instance
                : FindFirstObjectByType<DiceManager>();
        }

        if (cachedCamera == null) cachedCamera = FindFirstObjectByType<IsometricCamera>();
        if (cachedDungeon == null) cachedDungeon = FindFirstObjectByType<DungeonManager>();
    }

    private static DemoEndScreen ResolveDemoEndScreen()
    {
        if (DemoEndScreen.Instance != null) return DemoEndScreen.Instance;

        DemoEndScreen existing = FindFirstObjectByType<DemoEndScreen>();
        if (existing != null) return existing;

        // Sahne kurucusu bileşeni henüz eklemediyse çalışma zamanında oluştur.
        GameObject go = new GameObject("DemoEndScreen");
        return go.AddComponent<DemoEndScreen>();
    }

    private void SnapshotKnownFragments()
    {
        int count = GetSlotCount();
        if (knownFragments == null || knownFragments.Length != count)
        {
            knownFragments = new bool[count];
        }

        PlayerProgress progress = PlayerProgress.Instance;
        for (int i = 0; i < count; i++)
        {
            knownFragments[i] = progress != null && progress.HasFragment(i);
        }
    }

    private void HandleProgressChanged()
    {
        PlayerProgress progress = PlayerProgress.Instance;
        int count = GetSlotCount();

        int yeniParcaIndeks = -1;
        if (knownFragments == null || knownFragments.Length != count)
        {
            SnapshotKnownFragments();
        }
        else if (progress != null)
        {
            for (int i = 0; i < count; i++)
            {
                bool hasNow = progress.HasFragment(i);
                if (hasNow && !knownFragments[i])
                {
                    lastGrantedFragmentIndex = i;
                    yeniParcaIndeks = i;
                }
                knownFragments[i] = hasNow;
            }
        }

        // Demo sonu sekansı oynarken yuva animasyonunu bozma.
        if (!demoEndingActive)
        {
            Refresh();
            // Oyuncu Sığınak'tayken doğrudan parça yerleştiyse ışık patlaması oynat.
            bool zindanda = cachedDungeon != null && cachedDungeon.InDungeon;
            if (yeniParcaIndeks >= 0 && !zindanda)
            {
                SpawnGoldSlotBurst(yeniParcaIndeks);
            }
        }
    }

    private void SubscribeProgress()
    {
        PlayerProgress current = PlayerProgress.Instance;
        if (current == null || subscribedProgress == current) return;

        UnsubscribeProgress();
        current.OnProgressChanged += HandleProgressChanged;
        subscribedProgress = current;
    }

    private void UnsubscribeProgress()
    {
        if (subscribedProgress == null) return;

        subscribedProgress.OnProgressChanged -= HandleProgressChanged;
        subscribedProgress = null;
    }

    private static IEnumerator WaitUnscaled(float duration)
    {
        if (duration <= 0f) yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }
}
