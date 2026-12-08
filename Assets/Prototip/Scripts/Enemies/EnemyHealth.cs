using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Düşman canı ve görsel geri bildirimi. Hasar alınca beyaz yanıp söner,
/// saldırıya hazırlanırken uyarı rengine döner, ölünce parçacık efektiyle yok olur.
///
/// Boss için iki ek durum var: öfke (kalıcı renk değişimi) ve sersemleme
/// (duvara çarpınca, zar atma fırsatı).
/// </summary>
public class EnemyHealth : MonoBehaviour
{
    [Header("Can")]
    [SerializeField, Tooltip("Azami can.")]
    private int maxHealth = 80;

    [Header("Konum")]
    [SerializeField, Tooltip("Zarın oturacağı baş yüksekliği (yerel birim).")]
    private float headHeight = 2.3f;

    [Header("Görsel")]
    [SerializeField, Tooltip("Rengi değiştirilecek görseller.")]
    private Renderer[] bodyRenderers;
    [SerializeField, Tooltip("Normal gövde rengi.")]
    private Color baseColor = new Color(0.62f, 0.12f, 0.12f);
    [SerializeField, Tooltip("Saldırıya hazırlanırken alınan uyarı rengi.")]
    private Color telegraphColor = new Color(1f, 0.75f, 0.12f);
    [SerializeField, Tooltip("Hasar alınca kısa süre alınan renk.")]
    private Color blinkColor = Color.white;
    [SerializeField, Tooltip("Öfkeliyken (boss) gövde rengi.")]
    private Color enragedColor = new Color(1f, 0.18f, 0.1f);
    [SerializeField, Tooltip("Sersemlemişken (boss) gövde rengi.")]
    private Color stunnedColor = new Color(0.45f, 0.5f, 0.78f);
    [SerializeField, Tooltip("Hasar yanıp sönme süresi (saniye).")]
    private float blinkDuration = 0.12f;
    [SerializeField, Tooltip("Emisyon gücü; düşmanlar hafif parlasın diye.")]
    private float emissionStrength = 0.18f;

    [Header("Boss")]
    [SerializeField, Tooltip("Bu düşman boss mu? Ölümünde büyük patlama ve zaman yavaşlaması olur.")]
    private bool isBoss;
    [SerializeField, Tooltip("Boss ölürken zaman ölçeği.")]
    private float bossDeathTimeScale = 0.15f;
    [SerializeField, Tooltip("Boss ölürken zaman yavaşlaması süresi (gerçek saniye).")]
    private float bossDeathSlowTime = 0.7f;

    [Header("Yanma (Kor Taşı)")]
    [SerializeField, Tooltip("Alev efektinin gövde üzerindeki yüksekliği (birim).")]
    private float flameHeight = 1.1f;

    [Header("Kader Kırıntısı")]
    [SerializeField, Tooltip("Ölünce oyuncuya verilecek Kader Kırıntısı (-1 ise GameBalance varsayılanı kullanılır).")]
    private int shardReward = -1;

    [Header("Ölüm")]
    [SerializeField, Tooltip("Ölüm animasyonunun görünmesi için nesnenin yok edilmeden önce bekleyeceği süre (saniye; 0 = anında yok olur).")]
    private float deathDestroyDelay = 0f;

    [Header("Dokunulmazlık")]
    [SerializeField, Tooltip("Dokunulmazken çıkan geri bildirim yazısı rengi.")]
    private Color invulnerableTextColor = new Color(0.76f, 0.78f, 0.85f, 1f);
    [SerializeField, Tooltip("Dokunulmazken çıkan geri bildirim yazısı büyüklüğü.")]
    private float invulnerableTextSize = 0.85f;
    [SerializeField, Tooltip("Dokunulmazlık yazısının en sık gösterilme aralığı (saniye).")]
    private float invulnerableFeedbackCooldown = 0.35f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");

    /// <summary>Sahnedeki yaşayan tüm düşmanlar. Patlama, Zincir, Güdüm ve HUD bunu kullanır.</summary>
    public static readonly List<EnemyHealth> All = new List<EnemyHealth>();

    /// <summary>Hata ayıklama: açıkken herhangi bir vuruş düşmanı tek seferde öldürür.</summary>
    public static bool DebugOneHitKill { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDebugStatic()
    {
        DebugOneHitKill = false;
    }

    private Renderer[] activeRenderers;
    private bool[] toonPaletteFlags;
    private Color[] baseRimColors;
    private float[] baseRimStrengths;
    private MaterialPropertyBlock colorBlock;
    private VurulmaParlamasi vurulmaParlamasi;
    private Coroutine blinkRoutine;
    private Coroutine burnRoutine;
    private GameObject flame;
    private int current;
    private bool dead;
    private bool shardsGranted;
    private bool blinking;
    private bool telegraphing;
    private bool enraged;
    private bool stunned;
    private bool invulnerable;
    private float lastInvulnerableFeedbackTime = -10f;

    public int Current => current;
    public int Max => maxHealth;
    public bool IsAlive => !dead;
    public Color BaseColor => baseColor;
    public bool IsBoss => isBoss;
    /// <summary>Bu düşman elit mi? Ölümde varsayılan olarak shardsPerElite verir.</summary>
    public bool IsElite { get; set; }
    public bool IsStunned => stunned;
    /// <summary>Düşman şu anda saldırı hazırlığında mı?</summary>
    public bool IsTelegraphing => telegraphing;
    /// <summary>Açıkken hasar uygulanmaz; vuruşlarda küçük geri bildirim gösterilir.</summary>
    public bool IsInvulnerable => invulnerable;

    /// <summary>Dokunulmazlık durumunu açar veya kapatır.</summary>
    public void SetInvulnerable(bool on)
    {
        invulnerable = on;
    }

    /// <summary>Ölümde verilecek Kader Kırıntısı miktarını özel olarak ayarlar (-1 = GameBalance varsayılanı).</summary>
    public void SetShardReward(int v)
    {
        shardReward = v;
    }

    /// <summary>Azami ve mevcut canı ayarlar (en az 1). ScaleHealth bundan sonra çarpar.</summary>
    public void SetMaxHealth(int max)
    {
        if (dead) return;
        maxHealth = Mathf.Max(1, max);
        current = maxHealth;
    }

    /// <summary>Normal gövde rengini günceller ve yanıp sönme/uyarı sistemiyle uyumlu uygular.</summary>
    public void SetBaseColor(Color color)
    {
        baseColor = color;
        if (activeRenderers != null) ApplyColor();
    }

    /// <summary>Azami ve mevcut canı verilen çarpanla ölçekler (0 veya altı yok sayılır).</summary>
    public void ScaleHealth(float m)
    {
        if (m <= 0f || dead) return;

        // Awake henüz çalışmadıysa mevcut canı azami candan başlat.
        if (current <= 0) current = maxHealth;

        maxHealth = Mathf.Max(1, Mathf.RoundToInt(maxHealth * m));
        current = Mathf.Clamp(Mathf.RoundToInt(current * m), 1, maxHealth);
    }

    /// <summary>Şu anda yanıyor mu?</summary>
    public bool IsBurning => burnRoutine != null;

    /// <summary>Zarın üzerinde döneceği nokta.</summary>
    public Vector3 HeadPoint => transform.position + Vector3.up * headHeight;

    /// <summary>Düşman öldüğünde tetiklenir. Oda yöneticisi bunu dinler.</summary>
    public event Action<EnemyHealth> OnDeath;
    /// <summary>Düşman öldürmeyen bir darbe aldığında tetiklenir (hasar animasyonu için).</summary>
    public event Action<int> OnDamaged;

    private void Awake()
    {
        current = maxHealth;
        vurulmaParlamasi = GetComponent<VurulmaParlamasi>();
        ResolveModelRenderers(true);
        ApplyColor();
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
        if (vurulmaParlamasi != null) vurulmaParlamasi.OnParlamaBitti += HandleFlashEnded;
    }

    private void OnDisable()
    {
        All.Remove(this);
        if (vurulmaParlamasi != null) vurulmaParlamasi.OnParlamaBitti -= HandleFlashEnded;
    }

    /// <summary>
    /// Model görsellerini yeniden tarar (çalışma zamanında model değiştiğinde çağrılabilir)
    /// ve mevcut durum rengini uygular.
    /// </summary>
    public void RefreshModelRenderers()
    {
        ResolveModelRenderers(false);
        if (vurulmaParlamasi != null) vurulmaParlamasi.RendererlariYenile();
        ApplyColor();
    }

    private void ResolveModelRenderers(bool preferSerialized)
    {
        Transform model = transform.Find("Model");
        bool validSerialized = HasValidSerializedRenderers(bodyRenderers);

        Renderer[] source;
        if ((preferSerialized && validSerialized) || (!preferSerialized && model == null && validSerialized))
        {
            source = bodyRenderers;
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
            if (IsModelRenderer(source[i])) count++;
        }

        activeRenderers = new Renderer[count];
        toonPaletteFlags = new bool[count];
        baseRimColors = new Color[count];
        baseRimStrengths = new float[count];
        int index = 0;
        for (int i = 0; i < source.Length; i++)
        {
            if (IsModelRenderer(source[i]))
            {
                Renderer r = source[i];
                activeRenderers[index] = r;
                Material mat = r.sharedMaterial;
                bool toonPalet = mat != null && mat.shader != null &&
                                 mat.shader.name.StartsWith("BrokenDice/", StringComparison.Ordinal);
                toonPaletteFlags[index] = toonPalet;
                if (toonPalet)
                {
                    baseRimColors[index] = mat.HasProperty(RimColorId) ? mat.GetColor(RimColorId) : Color.white;
                    baseRimStrengths[index] = mat.HasProperty(RimStrengthId) ? mat.GetFloat(RimStrengthId) : 0.68f;
                }
                index++;
            }
        }

        if (colorBlock == null) colorBlock = new MaterialPropertyBlock();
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

    private bool IsModelRenderer(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null
            || r.GetComponentInParent<EnemyHealthBar>() != null
            || r.GetComponentInParent<AyakAltiGostergesi>() != null) return false;
        if (flame != null && r.transform.IsChildOf(flame.transform)) return false;
        return true;
    }

    private int damageFloor;

    /// <summary>Can bu değerin altına hasarla inemez (0 = kapalı). Boss faz eşiği için.</summary>
    public void SetDamageFloor(int minHealth) { damageFloor = Mathf.Max(0, minHealth); }

    public void TakeDamage(int amount)
    {
        if (dead || amount <= 0) return;

        if (invulnerable)
        {
            if (Fx.Instance != null && Time.time - lastInvulnerableFeedbackTime >= invulnerableFeedbackCooldown)
            {
                lastInvulnerableFeedbackTime = Time.time;
                Fx.Instance.ShowText(HeadPoint, "ETKİSİZ", invulnerableTextColor, invulnerableTextSize);
            }
            return;
        }

        if (DebugOneHitKill)
        {
            amount = Mathf.Max(amount, current);
        }

        // Faz tabanı: kaçan/sahneli bosslar tek büyük vuruşla eşiği atlayıp ölmesin.
        if (damageFloor > 0) amount = Mathf.Min(amount, Mathf.Max(0, current - damageFloor));
        if (amount <= 0) return;

        current -= amount;

        // Vurulma anında 0.08 sn gerçek zamanlı beyaz parlama (hitstop sırasında da çalışır).
        if (vurulmaParlamasi != null && (current > 0 || deathDestroyDelay > 0.001f))
        {
            vurulmaParlamasi.Parlat();
        }

        if (current <= 0)
        {
            Die();
            return;
        }

        AudioManager.Cal(SesId.DusmanVurusu, transform.position);

        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatDusmanVurulma(transform.position + Vector3.up * (headHeight * 0.5f));
        }

        OnDamaged?.Invoke(amount);

        if (vurulmaParlamasi == null)
        {
            if (blinkRoutine != null) StopCoroutine(blinkRoutine);
            blinkRoutine = StartCoroutine(BlinkRoutine());
        }
    }

    /// <summary>Hata ayıklama: dokunulmazlık ve faz tabanını yok sayarak düşmanı anında öldürür.</summary>
    public void DebugKill()
    {
        if (dead) return;
        invulnerable = false;
        damageFloor = 0;
        Die();
    }

    /// <summary>
    /// Kor Taşı etkisi: düşmanı belirli süre boyunca düzenli aralıklarla yakar
    /// ve üzerine alev efekti bırakır. Tekrar uygulanırsa süre baştan başlar.
    /// </summary>
    public void ApplyBurn(int damagePerTick, float interval, float duration)
    {
        if (dead || damagePerTick <= 0 || duration <= 0f) return;

        if (burnRoutine != null) StopCoroutine(burnRoutine);
        burnRoutine = StartCoroutine(BurnRoutine(damagePerTick, Mathf.Max(0.1f, interval), duration));
    }

    private IEnumerator BurnRoutine(int damagePerTick, float interval, float duration)
    {
        if (flame == null && Fx.Instance != null)
        {
            flame = Fx.Instance.SpawnFlame(transform, Vector3.up * flameHeight);
        }

        float elapsed = 0f;
        while (elapsed < duration && !dead)
        {
            yield return new WaitForSeconds(interval);
            elapsed += interval;

            if (dead) break;
            if (invulnerable) continue;

            // Yanma hasarı ayrı renkte, küçük sayılarla gösterilir.
            if (Fx.Instance != null) Fx.Instance.ShowSideDamage(HeadPoint, damagePerTick, SideDamageKind.Burn);
            TakeDamage(damagePerTick);
        }

        StopFlame();
        burnRoutine = null;
    }

    private void StopFlame()
    {
        if (flame == null) return;
        Destroy(flame);
        flame = null;
    }

    /// <summary>Saldırı hazırlığı uyarısını açar/kapatır.</summary>
    public void SetTelegraph(bool on)
    {
        if (dead) return;
        telegraphing = on;
        ApplyColor();
    }

    /// <summary>Boss öfkelendi: kalıcı renk değişimi.</summary>
    public void SetEnraged(bool on)
    {
        if (dead) return;
        enraged = on;
        ApplyColor();
    }

    /// <summary>Boss duvara çarpıp sersemledi.</summary>
    public void SetStunned(bool on)
    {
        if (dead) return;
        stunned = on;
        ApplyColor();
    }

    private IEnumerator BlinkRoutine()
    {
        blinking = true;
        ApplyColor();
        yield return new WaitForSeconds(Mathf.Max(0.01f, blinkDuration));
        blinking = false;
        ApplyColor();
        blinkRoutine = null;
    }

    private void Die()
    {
        if (dead) return;
        dead = true;
        current = 0;

        StopFlame();

        Vector3 burstAt = transform.position + Vector3.up * (headHeight * 0.5f);

        AudioManager.Cal(SesId.DusmanOlumu, burstAt, isBoss ? 1.15f : 0.95f);

        if (VfxHavuzu.Instance != null)
        {
            VfxHavuzu.Instance.OynatDusmanOlum(burstAt, isBoss);
            if (isBoss && Fx.Instance != null)
            {
                Fx.Instance.HitStop(bossDeathTimeScale, bossDeathSlowTime);
            }
        }
        else if (Fx.Instance != null)
        {
            if (isBoss)
            {
                Fx.Instance.BossDeath(burstAt, baseColor);
                Fx.Instance.HitStop(bossDeathTimeScale, bossDeathSlowTime);
            }
            else
            {
                Fx.Instance.DeathBurst(burstAt, baseColor);
            }
        }

        GrantShards(burstAt);

        // Ölüm animasyonu sürerken düşman hemen listeden düşsün (HUD ve güdüm/zincir hedeflemesin).
        All.Remove(this);
        OnDeath?.Invoke(this);

        if (deathDestroyDelay > 0.001f)
        {
            // Dağılan kemikler zar veya oyuncuyu engellemesin diye çarpıştırıcı ve ajan kapatılır.
            Collider[] colliderlar = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliderlar.Length; i++)
            {
                if (colliderlar[i] != null) colliderlar[i].enabled = false;
            }

            if (TryGetComponent(out NavMeshAgent ajan))
            {
                if (ajan.enabled && ajan.isOnNavMesh) ajan.ResetPath();
                ajan.enabled = false;
            }

            Destroy(gameObject, deathDestroyDelay);
            return;
        }

        Destroy(gameObject);
    }

    private void GrantShards(Vector3 at)
    {
        if (shardsGranted) return;
        shardsGranted = true;

        int amount = ResolveShardReward();
        if (amount <= 0) return;

        if (PlayerProgress.Instance != null) PlayerProgress.Instance.AddShards(amount);
        Fx.ShardText(at, amount);
    }

    private int ResolveShardReward()
    {
        if (shardReward >= 0) return shardReward;

        GameBalance balance = GameBalance.Get();
        if (isBoss) return balance.ShardsBoss;
        if (IsElite) return balance.ShardsPerElite;
        return balance.ShardsPerEnemy;
    }

    private void HandleFlashEnded()
    {
        if (!dead) ApplyColor();
    }

    private void ApplyColor()
    {
        if (vurulmaParlamasi != null && vurulmaParlamasi.Parliyor) return;
        if (activeRenderers == null || activeRenderers.Length == 0) return;
        if (colorBlock == null) colorBlock = new MaterialPropertyBlock();

        // Öncelik sırası: yanıp sönme > uyarı > sersemleme > öfke > normal.
        Color c = baseColor;
        if (enraged) c = enragedColor;
        if (stunned) c = stunnedColor;
        if (telegraphing) c = telegraphColor;
        if (blinking) c = blinkColor;
        Color emission = c * emissionStrength;

        for (int i = 0; i < activeRenderers.Length; i++)
        {
            Renderer r = activeRenderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(colorBlock);
            if (toonPaletteFlags != null && i < toonPaletteFlags.Length && toonPaletteFlags[i])
            {
                // Palet dokulu Toon malzemelerde normal renklendirme dokudan gelir;
                // _EmissionStrength alanına dokunulmaz (hazırlık göz parlamasını animasyon köprüsü yönetir).
                Color toonRenk = Color.white;
                if (enraged) toonRenk = new Color(1.15f, 0.85f, 0.85f, 1f);
                if (stunned) toonRenk = new Color(0.75f, 0.84f, 1.0f, 1f);
                if (blinking) toonRenk = new Color(2.2f, 2.2f, 2.2f, 1f);

                colorBlock.SetColor(BaseColorId, toonRenk);
                colorBlock.SetColor(EmissionColorId, Color.white);
                colorBlock.SetColor(RimColorId, blinking ? Color.white : baseRimColors[i]);
                colorBlock.SetFloat(RimStrengthId, blinking ? 1.65f : baseRimStrengths[i]);
            }
            else
            {
                colorBlock.SetColor(BaseColorId, c);
                colorBlock.SetColor(LegacyColorId, c);
                colorBlock.SetColor(EmissionColorId, emission);
            }
            r.SetPropertyBlock(colorBlock);
        }
    }
}
