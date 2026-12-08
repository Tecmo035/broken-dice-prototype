using System;
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Oyuncu canı: artık ayrı bir can sayısı tutmaz, can doğrudan sağlam zar sayısıdır.
/// Hasar alınca miktar ne olursa olsun tek bir zar çatlar, kısa dokunulmazlık ve
/// görsel yanıp sönme verilir. Son sağlam zar da çatladığında ölüm tetiklenir.
/// Kaçınma hamlesi sırasında hasar alınmaz.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("Dokunulmazlık")]
    [SerializeField, Tooltip("Hasar sonrası dokunulmazlık süresi (saniye).")]
    private float invulnerableAfterHit = 0.6f;
    [SerializeField, Tooltip("Yanıp sönme aralığı (saniye).")]
    private float blinkInterval = 0.06f;

    [Header("Referanslar")]
    [SerializeField, Tooltip("Can kaynağı olan zar havuzu.")]
    private DiceManager diceManager;
    [SerializeField, Tooltip("Yanıp sönerken kapatılıp açılacak görseller.")]
    private Renderer[] bodyRenderers;
    [SerializeField, Tooltip("Kaçınma durumunu okumak için oyuncu kontrolü.")]
    private PlayerController playerController;

    private DiceManager subscribedDiceManager;
    private VurulmaParlamasi vurulmaParlamasi;
    private Renderer[] activeRenderers;
    private bool renderersVisible = true;
    private bool isDead;
    private float invulnerabilityLeft;
    private Coroutine blinkRoutine;

    /// <summary>Mevcut can: sağlam zar sayısı.</summary>
    public int Current => diceManager != null ? diceManager.IntactCount : 0;

    /// <summary>Azami can: kalıcı zar tavanı.</summary>
    public int Max => diceManager != null ? diceManager.MaxDice : 0;

    /// <summary>Oyuncu hayatta mı?</summary>
    public bool IsAlive => !isDead;

    /// <summary>Hata ayıklama: açıkken oyuncu hiçbir kaynaktan hasar almaz.</summary>
    public static bool DebugInvulnerable { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDebugStatic()
    {
        DebugInvulnerable = false;
    }

    /// <summary>Şu anda hasar alınamaz mı? (hata ayıklama ölümsüzlüğü, dokunulmazlık ya da kaçınma)</summary>
    public bool IsInvulnerable => DebugInvulnerable || invulnerabilityLeft > 0f || (playerController != null && playerController.IsDashing);

    /// <summary>Hasar alındığında tetiklenir.</summary>
    public event Action OnDamaged;

    /// <summary>Son sağlam zar da çatladığında tetiklenir.</summary>
    public event Action OnDeath;

    /// <summary>Can sıfırlandığında (ör. Sığınak'a dönüşte) tetiklenir.</summary>
    public event Action OnReset;

    private void Awake()
    {
        if (playerController == null) playerController = GetComponent<PlayerController>();
        vurulmaParlamasi = GetComponent<VurulmaParlamasi>();
        ResolveModelRenderers(true);
        ResolveDiceManager();
    }

    /// <summary>
    /// Model görsellerini yeniden tarar (çalışma zamanında model veya kostüm değiştiğinde çağrılabilir)
    /// ve mevcut görünürlük durumunu yalnızca etkin parçalara uygular.
    /// </summary>
    public void RefreshModelRenderers()
    {
        ResolveModelRenderers(false, true);
        SetVisible(renderersVisible);
        if (vurulmaParlamasi != null) vurulmaParlamasi.RendererlariYenile();
    }

    private void OnEnable()
    {
        SubscribeDiceManager();
    }

    private void OnDisable()
    {
        UnsubscribeDiceManager();
        StopBlink();
    }

    private void Start()
    {
        // DiceManager bizden sonra hazırlanmış olabilir; referansı ve aboneliği tekrar dene.
        ResolveDiceManager();
        if (isActiveAndEnabled) SubscribeDiceManager();
    }

    private void Update()
    {
        if (invulnerabilityLeft > 0f) invulnerabilityLeft -= Time.deltaTime;
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0 || !IsAlive || IsInvulnerable) return;
        if (diceManager == null) return;

        // Miktar ne olursa olsun tek bir sağlam zar çatlar.
        if (!diceManager.CrackOne(transform.position)) return;

        // Kamera sarsıntısı, beyaz vurulma parlaması ve ekran kenarı kırmızı parlaması.
        if (vurulmaParlamasi != null) vurulmaParlamasi.Parlat();
        if (Fx.Instance != null) Fx.Instance.PlayerHurt();

        if (IsAlive)
        {
            RunState run = RunState.Instance;
            float invulnBonus = run != null ? run.Sum(BuffId.InvulnPlus) : 0f;
            float invulnDuration = Mathf.Max(0f, invulnerableAfterHit + invulnBonus);

            invulnerabilityLeft = invulnDuration;
            StopBlink();
            if (invulnDuration > 0f && isActiveAndEnabled)
            {
                blinkRoutine = StartCoroutine(BlinkRoutine(invulnDuration));
            }
        }

        OnDamaged?.Invoke();
    }

    /// <summary>Verilen miktar kadar zar eklemeyi dener; azami zar tavanını aşmaz. Eklenen zar sayısını döner.</summary>
    public int Heal(int amount)
    {
        if (amount <= 0 || !IsAlive || diceManager == null) return 0;

        int added = 0;
        for (int i = 0; i < amount; i++)
        {
            if (diceManager.AddDie()) added++;
            else break;
        }

        return added;
    }

    /// <summary>Ölü durumunu ve dokunulmazlığı sıfırlar, çatlak zarları temizleyip havuzu tam doldurur.</summary>
    public void ResetHealth()
    {
        isDead = false;
        invulnerabilityLeft = 0f;
        StopBlink();

        ResolveDiceManager();
        if (diceManager != null)
        {
            diceManager.ClearCracked();
            diceManager.RefillToMax();
        }

        OnReset?.Invoke();
    }

    private void HandleAllDiceBroken()
    {
        if (isDead) return;

        isDead = true;
        invulnerabilityLeft = 0f;
        StopBlink();

        // Son sağlam zar kırıldığında tüm zarlarda kırılma parçaları, ölüm sesi ve sarsıntı oynatılır.
        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatOyuncuOlum(transform.position, diceManager != null ? diceManager.ActiveDice : null);
        }

        AudioManager.Cal(SesId.OyuncuOlumu);

        OnDeath?.Invoke();
    }

    private void ResolveDiceManager()
    {
        if (diceManager != null) return;

        diceManager = DiceManager.Instance;
        if (diceManager == null) diceManager = FindFirstObjectByType<DiceManager>();
    }

    private void SubscribeDiceManager()
    {
        ResolveDiceManager();
        if (diceManager == null || subscribedDiceManager == diceManager) return;

        UnsubscribeDiceManager();
        diceManager.OnAllDiceBroken += HandleAllDiceBroken;
        subscribedDiceManager = diceManager;
    }

    private void UnsubscribeDiceManager()
    {
        if (subscribedDiceManager == null) return;

        subscribedDiceManager.OnAllDiceBroken -= HandleAllDiceBroken;
        subscribedDiceManager = null;
    }

    private void StopBlink()
    {
        if (blinkRoutine != null)
        {
            StopCoroutine(blinkRoutine);
            blinkRoutine = null;
        }
        SetVisible(true);
    }

    private IEnumerator BlinkRoutine(float duration)
    {
        float t = 0f;
        bool visible = false;
        float step = Mathf.Max(0.01f, blinkInterval);

        while (t < duration)
        {
            SetVisible(visible);
            visible = !visible;
            yield return new WaitForSeconds(step);
            t += step;
        }

        SetVisible(true);
        blinkRoutine = null;
    }

    private void ResolveModelRenderers(bool preferSerialized, bool onlyEnabled = false)
    {
        Transform model = transform.Find("Model");
        bool validSerialized = HasValidSerializedRenderers(bodyRenderers);

        if ((preferSerialized && validSerialized) || (!preferSerialized && model == null && validSerialized))
        {
            activeRenderers = FilterRenderers(bodyRenderers, onlyEnabled);
            return;
        }

        Renderer[] all = model != null
            ? model.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);
        activeRenderers = FilterRenderers(all, onlyEnabled);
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

    private static Renderer[] FilterRenderers(Renderer[] source, bool onlyEnabled)
    {
        if (source == null || source.Length == 0) return Array.Empty<Renderer>();

        int count = 0;
        for (int i = 0; i < source.Length; i++)
        {
            if (IsModelRenderer(source[i]) && (!onlyEnabled || source[i].enabled)) count++;
        }

        Renderer[] result = new Renderer[count];
        int index = 0;
        for (int i = 0; i < source.Length; i++)
        {
            if (IsModelRenderer(source[i]) && (!onlyEnabled || source[i].enabled)) result[index++] = source[i];
        }

        return result;
    }

    private static bool IsModelRenderer(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null
            || r.GetComponentInParent<EnemyHealthBar>() != null
            || r.GetComponentInParent<AyakAltiGostergesi>() != null) return false;
        return true;
    }

    private void SetVisible(bool visible)
    {
        renderersVisible = visible;
        if (activeRenderers == null || activeRenderers.Length == 0) return;

        for (int i = 0; i < activeRenderers.Length; i++)
        {
            if (activeRenderers[i] != null) activeRenderers[i].enabled = visible;
        }
    }
}
