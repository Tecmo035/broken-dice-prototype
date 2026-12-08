using TMPro;
using UnityEngine;

/// <summary>
/// Düşman mermisi. Düz çizgide gider, oyuncuya değerse hasar verir,
/// duvara çarpınca ya da süresi dolunca yok olur. Diğer düşmanlardan geçer.
/// </summary>
public class EnemyProjectile : MonoBehaviour
{
    [Header("Uçuş")]
    [SerializeField, Tooltip("Hız (birim/saniye).")]
    private float speed = 9f;
    [SerializeField, Tooltip("Çarpışma yarıçapı (birim).")]
    private float hitRadius = 0.25f;
    [SerializeField, Tooltip("Hiçbir şeye çarpmazsa yok olma süresi (saniye).")]
    private float lifetime = 5f;

    [Header("Hasar")]
    [SerializeField, Tooltip("Oyuncuya verilen hasar.")]
    private int damage = 1;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");

    private readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    private Renderer[] modelRenderers;
    private MaterialPropertyBlock colorBlock;
    private Color tintColor = Color.white;
    private bool hasTintColor;

    private Vector3 direction = Vector3.forward;
    private float age;
    private bool spent;

    private void Awake()
    {
        RefreshModelRenderers();
    }

    /// <summary>
    /// Model görsellerini yeniden tarar (çalışma zamanında model değiştiğinde çağrılabilir)
    /// ve tanımlıysa renk tonunu uygular.
    /// </summary>
    public void RefreshModelRenderers()
    {
        Transform model = transform.Find("Model");
        Renderer[] all = model != null
            ? model.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);

        int count = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (IsModelRenderer(all[i])) count++;
        }

        modelRenderers = new Renderer[count];
        int index = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (IsModelRenderer(all[i]))
            {
                modelRenderers[index++] = all[i];
            }
        }

        if (colorBlock == null) colorBlock = new MaterialPropertyBlock();
        if (hasTintColor) ApplyColor();
    }

    /// <summary>Merminin tüm model görsellerine MaterialPropertyBlock ile renk uygular.</summary>
    public void SetColor(Color color)
    {
        tintColor = color;
        hasTintColor = true;
        ApplyColor();
    }

    /// <summary>Doğduktan hemen sonra yön, hız ve hasar buradan verilir.</summary>
    public void Setup(Vector3 newDirection, float newSpeed, int newDamage)
    {
        newDirection.y = 0f;
        if (newDirection.sqrMagnitude > 0.0001f) direction = newDirection.normalized;

        speed = newSpeed;
        damage = newDamage;

        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
    }

    private void Update()
    {
        if (spent) return;

        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Despawn();
            return;
        }

        float step = speed * Time.deltaTime;
        if (step <= 0f) return;

        if (TryCast(step, out PlayerHealth player, out bool blocked, out Vector3 point))
        {
            if (player != null)
            {
                transform.position = point;
                player.TakeDamage(damage);
                if (Fx.Instance != null) Fx.Instance.HitBurst(point, false);
                Despawn();
                return;
            }

            if (blocked)
            {
                transform.position = point;
                Despawn();
                return;
            }
        }

        transform.position += direction * step;
    }

    /// <summary>
    /// Yoldaki en yakın engeli bulur. Düşmanlar atlanır (mermi onlardan geçer),
    /// oyuncu bulunursa player dolu döner, başka bir şeyse blocked true olur.
    /// </summary>
    private bool TryCast(float distance, out PlayerHealth player, out bool blocked, out Vector3 point)
    {
        player = null;
        blocked = false;
        point = transform.position;

        int count = Physics.SphereCastNonAlloc(
            transform.position, hitRadius, direction, hitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        bool found = false;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hitBuffer[i];
            if (hit.collider == null) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.distance > nearest) continue;

            // Düşmanlar mermiyi engellemez.
            if (hit.collider.GetComponentInParent<EnemyHealth>() != null) continue;

            nearest = hit.distance;
            point = transform.position + direction * hit.distance;
            player = hit.collider.GetComponentInParent<PlayerHealth>();
            blocked = player == null;
            found = true;
        }

        return found;
    }

    private static bool IsModelRenderer(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null || r.GetComponentInParent<EnemyHealthBar>() != null) return false;
        return true;
    }

    private void ApplyColor()
    {
        if (modelRenderers == null || modelRenderers.Length == 0) return;
        if (colorBlock == null) colorBlock = new MaterialPropertyBlock();

        for (int i = 0; i < modelRenderers.Length; i++)
        {
            Renderer r = modelRenderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(colorBlock);
            colorBlock.SetColor(BaseColorId, tintColor);
            colorBlock.SetColor(LegacyColorId, tintColor);
            r.SetPropertyBlock(colorBlock);
        }
    }

    private void Despawn()
    {
        spent = true;
        Destroy(gameObject);
    }
}
