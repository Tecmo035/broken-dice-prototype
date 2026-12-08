using System;
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>Kader Sandığının türü.</summary>
public enum ChestKind
{
    Lutuf,
    Kirinti,
    Zar
}

/// <summary>
/// Odanın sandığı. Oda BAŞLARKEN yoktur; tüm düşmanlar ölünce sandık noktasında
/// küçük bir belirme efektiyle ortaya çıkar. Oyuncu almadan kapıdan geçebilir;
/// odadan çıkınca alınmamış sandık silinir.
/// </summary>
public class TreasureChest : Interactable
{
    [Header("Tür")]
    [SerializeField, Tooltip("Sandığın vereceği ödül türü (Lütuf, Kırıntı veya Zar).")]
    private ChestKind kind = ChestKind.Lutuf;

    [Header("Görsel")]
    [SerializeField, Tooltip("Hafifçe süzülen gövde.")]
    private Transform body;
    [SerializeField, Tooltip("Süzülme yüksekliği (birim).")]
    private float bobHeight = 0.08f;
    [SerializeField, Tooltip("Süzülme hızı.")]
    private float bobSpeed = 1.6f;
    [SerializeField, Tooltip("Dönme hızı (derece/saniye).")]
    private float spinSpeed = 18f;
    [SerializeField, Tooltip("Kırıntı yazısının çıkacağı dikey kayma (birim).")]
    private float shardTextHeight = 0.8f;

    [Header("Tür Renkleri")]
    [SerializeField, Tooltip("Lütuf sandığı gövde rengi (mor).")]
    private Color lutufBodyColor = new Color(0.46f, 0.22f, 0.68f, 1f);
    [SerializeField, Tooltip("Lütuf sandığı kapak/vurgu rengi (altın).")]
    private Color lutufAccentColor = new Color(0.91f, 0.72f, 0.29f, 1f);
    [SerializeField, Tooltip("Lütuf sandığı parlama/ışık rengi.")]
    private Color lutufGlowColor = new Color(0.70f, 0.45f, 0.88f, 1f);

    [SerializeField, Tooltip("Kırıntı sandığı gövde rengi (koyu altın).")]
    private Color kirintiBodyColor = new Color(0.76f, 0.56f, 0.16f, 1f);
    [SerializeField, Tooltip("Kırıntı sandığı kapak/vurgu rengi (parlak altın).")]
    private Color kirintiAccentColor = new Color(0.96f, 0.79f, 0.34f, 1f);
    [SerializeField, Tooltip("Kırıntı sandığı parlama/ışık rengi.")]
    private Color kirintiGlowColor = new Color(0.96f, 0.76f, 0.30f, 1f);

    [SerializeField, Tooltip("Zar sandığı gövde rengi (fildişi beyaz).")]
    private Color zarBodyColor = new Color(0.90f, 0.89f, 0.85f, 1f);
    [SerializeField, Tooltip("Zar sandığı kapak/vurgu rengi (altın).")]
    private Color zarAccentColor = new Color(0.91f, 0.72f, 0.29f, 1f);
    [SerializeField, Tooltip("Zar sandığı parlama/ışık rengi.")]
    private Color zarGlowColor = new Color(0.95f, 0.90f, 0.75f, 1f);

    [SerializeField, Range(0f, 1f), Tooltip("Taban parçasının gövde rengine göre koyulaşma oranı.")]
    private float baseDarkenFactor = 0.45f;
    [SerializeField, Tooltip("Kapak dışındaki parçalara uygulanan parlama şiddeti.")]
    private float bodyEmissionScale = 0.25f;
    [SerializeField, Tooltip("Kapak parçasına uygulanan parlama şiddeti.")]
    private float accentEmissionScale = 0.75f;

    [Header("Belirme")]
    [SerializeField, Tooltip("Yerden yükselip büyüme süresi (saniye).")]
    private float appearDuration = 0.35f;
    [SerializeField, Tooltip("Belirirken yükselinecek mesafe (birim).")]
    private float appearRise = 0.7f;

    [Header("Tür Modelleri (Lütuf, Kırıntı, Zar)")]
    [SerializeField, Tooltip("Sandık türüne göre FBX modelleri (0=Lütuf, 1=Kırıntı, 2=Zar).")]
    private GameObject[] kindModels;
    [SerializeField, Tooltip("Sandık türüne göre kapak açılış animatörleri (0=Lütuf, 1=Kırıntı, 2=Zar).")]
    private Animator[] kindAnimators;
    [SerializeField, Tooltip("Anında ödül veren sandıklarda açılış klibinin oynama süresi (saniye).")]
    private float openConsumeDelay = 0.72f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int ParamAc = Animator.StringToHash("Ac");

    private Transform cachedBodyTransform;
    private Vector3 bodyBasePosition;
    private Vector3 spawnPosition;
    private float bobTimer;
    private float appearTimer;
    private bool consumed;
    private bool opening;
    private bool visualsCached;

    private Renderer[] cachedRenderers;
    private Light cachedLight;
    private MaterialPropertyBlock propertyBlock;

    /// <summary>Sandığın ödül türü. Atandığında görsel rengi anında güncellenir.</summary>
    public ChestKind Kind
    {
        get => kind;
        set
        {
            kind = value;
            ApplyKindVisual();
        }
    }

    public override string Prompt
    {
        get
        {
            switch (kind)
            {
                case ChestKind.Kirinti: return "Kırıntı Sandığını aç";
                case ChestKind.Zar: return "Zar Sandığını aç";
                default: return "Lütuf Sandığını aç";
            }
        }
    }

    public override bool CanInteract => !consumed && !opening && appearTimer >= appearDuration;

    private void Awake()
    {
        if (body != null)
        {
            cachedBodyTransform = body;
            bodyBasePosition = body.localPosition;
        }

        spawnPosition = transform.position;
        transform.position = spawnPosition - Vector3.up * appearRise;
        transform.localScale = Vector3.one * 0.2f;

        RefreshModelRenderers();
    }

    private void Update()
    {
        if (GamePause.Paused) return;

        float dt = Time.deltaTime;

        // Belirme: yerden yükselerek büyür.
        if (appearTimer < appearDuration)
        {
            appearTimer += dt;

            float t = Mathf.Clamp01(appearTimer / Mathf.Max(0.01f, appearDuration));
            transform.position = Vector3.Lerp(spawnPosition - Vector3.up * appearRise, spawnPosition, t);
            transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1f, t);
            return;
        }

        transform.position = spawnPosition;
        transform.localScale = Vector3.one;

        if (body == null) return;

        body.Rotate(Vector3.up, spinSpeed * dt, Space.Self);

        bobTimer += dt * bobSpeed;
        body.localPosition = bodyBasePosition + Vector3.up * (Mathf.Sin(bobTimer) * bobHeight);
    }

    public override void Interact(PlayerController player)
    {
        if (consumed || !CanInteract) return;

        switch (kind)
        {
            case ChestKind.Kirinti:
                OpenShardsChest();
                break;

            case ChestKind.Zar:
                OpenDiceChest();
                break;

            default:
                OpenLutufChest();
                break;
        }
    }

    /// <summary>Panelde seçim yapıldı veya ödül verildi: sandık tükenir ve kaybolur.</summary>
    public void Consume()
    {
        if (consumed) return;

        consumed = true;
        Destroy(gameObject);
    }

    private void OpenLutufChest()
    {
        ChestPanel panel = ChestPanel.Instance;
        if (panel == null)
        {
            Say("Sandık paneli bulunamadı.", 2f);
            return;
        }

        PlayOpenAnimation();
        PlayOpenVfx();
        panel.Open(this);
    }

    private void OpenShardsChest()
    {
        PlayOpenVfx();
        GameBalance balance = GameBalance.Get();
        int min = Mathf.Max(1, balance.ShardsChestMin);
        int max = Mathf.Max(min, balance.ShardsChestMax);
        int amount = UnityEngine.Random.Range(min, max + 1);

        if (PlayerProgress.Instance != null)
        {
            PlayerProgress.Instance.AddShards(amount);
        }

        Fx.ShardText(transform.position + Vector3.up * shardTextHeight, amount);
        Say("Kader Kırıntıları saçıldı: +" + amount, 2.4f);
        StartDelayedConsume();
    }

    private void OpenDiceChest()
    {
        PlayOpenVfx();
        DiceManager manager = DiceManager.Instance;
        if (manager != null && manager.AddDie())
        {
            Say("Kader bir zar bağışladı! Artık " + manager.TotalDice + " zarın var.", 2.4f);
            StartDelayedConsume();
            return;
        }

        GameBalance balance = GameBalance.Get();
        int fallback = Mathf.Max(1, balance.ShardsChestMin);

        if (PlayerProgress.Instance != null)
        {
            PlayerProgress.Instance.AddShards(fallback);
        }

        Fx.ShardText(transform.position + Vector3.up * shardTextHeight, fallback);
        Say("Zar tavanın dolu — yerine +" + fallback + " Kader Kırıntısı verildi.", 2.4f);
        StartDelayedConsume();
    }

    private void StartDelayedConsume()
    {
        if (opening || consumed) return;
        opening = true;

        bool played = PlayOpenAnimation();
        if (played && openConsumeDelay > 0.01f && isActiveAndEnabled)
        {
            StartCoroutine(DelayedConsumeRoutine());
            return;
        }

        Consume();
    }

    private IEnumerator DelayedConsumeRoutine()
    {
        yield return new WaitForSeconds(openConsumeDelay);
        Consume();
    }

    private bool PlayOpenAnimation()
    {
        int idx = KindToIndex(kind);
        if (kindAnimators == null || idx < 0 || idx >= kindAnimators.Length) return false;

        Animator anim = kindAnimators[idx];
        if (anim == null || anim.runtimeAnimatorController == null) return false;

        // Lütuf paneli oyunu duraklattığında bile kapak açılışı akıcı oynasın.
        anim.updateMode = AnimatorUpdateMode.UnscaledTime;
        anim.SetTrigger(ParamAc);
        return true;
    }

    /// <summary>Sandık açıldığında havuzdan dikey ışık sütunu, parıltı, nokta ışık ve açılış sesi oynatır.</summary>
    private void PlayOpenVfx()
    {
        AudioManager.Cal(SesId.SandikAcilis, transform.position);
        if (VfxHavuzu.Instance == null) return;
        GetKindPalette(out _, out _, out Color glowColor);
        VfxHavuzu.Instance.OynatSandikAcilis(transform.position, glowColor);
    }

    private bool HasKindModels()
    {
        if (kindModels == null || kindModels.Length == 0) return false;
        for (int i = 0; i < kindModels.Length; i++)
        {
            if (kindModels[i] != null) return true;
        }
        return false;
    }

    private static int KindToIndex(ChestKind k)
    {
        switch (k)
        {
            case ChestKind.Kirinti: return 1;
            case ChestKind.Zar: return 2;
            default: return 0;
        }
    }

    /// <summary>
    /// Model görsellerini yeniden tarar (çalışma zamanında model değiştiğinde çağrılabilir)
    /// ve sandık türünün renklerini uygular.
    /// </summary>
    public void RefreshModelRenderers()
    {
        Transform model = transform.Find("Model");

        // Eski gövde referansı silindiyse Model çocuğunu süzülme/dönme gövdesi olarak kullan.
        if (body == null && model != null) body = model;
        if (body != null && body != cachedBodyTransform)
        {
            cachedBodyTransform = body;
            bodyBasePosition = body.localPosition;
        }

        Renderer[] all = model != null
            ? model.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);

        int validCount = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (IsChestRenderer(all[i])) validCount++;
        }

        cachedRenderers = new Renderer[validCount];
        int index = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (IsChestRenderer(all[i]))
            {
                cachedRenderers[index++] = all[i];
            }
        }

        cachedLight = GetComponentInChildren<Light>(true);
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
        visualsCached = true;

        ApplyKindVisual();
    }

    private static bool IsChestRenderer(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null || r.GetComponentInParent<EnemyHealthBar>() != null) return false;
        return true;
    }

    private void ApplyKindVisual()
    {
        if (!visualsCached)
        {
            RefreshModelRenderers();
            return;
        }

        GetKindPalette(out Color bodyColor, out Color accentColor, out Color glowColor);

        if (cachedLight != null)
        {
            cachedLight.color = glowColor;
        }

        // Türe özel FBX modelleri bağlıysa yalnızca ilgili sandığı göster; palet dokusu renklerini ezme.
        if (HasKindModels())
        {
            int idx = KindToIndex(kind);
            for (int i = 0; i < kindModels.Length; i++)
            {
                if (kindModels[i] != null) kindModels[i].SetActive(i == idx);
            }
            return;
        }

        if (cachedRenderers == null || cachedRenderers.Length == 0) return;
        if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer r = cachedRenderers[i];
            if (r == null) continue;

            string partName = r.gameObject.name;
            bool isLid = string.Equals(partName, "Kapak", StringComparison.OrdinalIgnoreCase);
            bool isBase = string.Equals(partName, "Taban", StringComparison.OrdinalIgnoreCase);

            Color albedo;
            Color emission;

            if (isLid)
            {
                albedo = accentColor;
                emission = accentColor * accentEmissionScale;
            }
            else if (isBase)
            {
                albedo = Color.Lerp(bodyColor, Color.black, Mathf.Clamp01(baseDarkenFactor));
                emission = Color.black;
            }
            else
            {
                albedo = bodyColor;
                emission = glowColor * bodyEmissionScale;
            }

            r.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, albedo);
            propertyBlock.SetColor(LegacyColorId, albedo);
            propertyBlock.SetColor(EmissionColorId, emission);
            r.SetPropertyBlock(propertyBlock);
        }
    }

    private void GetKindPalette(out Color bodyColor, out Color accentColor, out Color glowColor)
    {
        switch (kind)
        {
            case ChestKind.Kirinti:
                bodyColor = kirintiBodyColor;
                accentColor = kirintiAccentColor;
                glowColor = kirintiGlowColor;
                break;

            case ChestKind.Zar:
                bodyColor = zarBodyColor;
                accentColor = zarAccentColor;
                glowColor = zarGlowColor;
                break;

            default:
                bodyColor = lutufBodyColor;
                accentColor = lutufAccentColor;
                glowColor = lutufGlowColor;
                break;
        }
    }
}
