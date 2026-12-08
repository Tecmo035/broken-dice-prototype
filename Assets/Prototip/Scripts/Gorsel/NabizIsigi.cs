using UnityEngine;

/// <summary>
/// Biyolüminesan mantarlar ve kristaller için MaterialPropertyBlock üzerinden
/// yumuşak HDR emisyon nabzı üretir (malzeme kopyalamaz, SRP/instancing dostu).
/// </summary>
public class NabizIsigi : MonoBehaviour
{
    private static readonly int EmisyonSiddetId = Shader.PropertyToID("_EmissionStrength");

    [SerializeField, Tooltip("Emisyon nabzı uygulanacak renderer'lar (boşsa Awake içinde alt nesnelerden toplanır).")]
    private Renderer[] hedefRendererlar;

    [SerializeField, Tooltip("En düşük emisyon şiddeti.")]
    private float minEmisyon = 1.45f;

    [SerializeField, Tooltip("En yüksek emisyon şiddeti.")]
    private float maxEmisyon = 3.10f;

    [SerializeField, Range(0.1f, 5f), Tooltip("Nabız hızı (rad/sn).")]
    private float nabizHizi = 1.35f;

    [SerializeField, Tooltip("Faz kayması (0 ise dünya konumundan kararlı üretilir).")]
    private float fazKaymasi = 0f;

    private MaterialPropertyBlock ozellikBlogu;
    private float etkinFaz;

    private void Awake()
    {
        if (hedefRendererlar == null || hedefRendererlar.Length == 0)
        {
            hedefRendererlar = GetComponentsInChildren<Renderer>(true);
        }

        ozellikBlogu = new MaterialPropertyBlock();

        if (Mathf.Approximately(fazKaymasi, 0f))
        {
            Vector3 p = transform.position;
            etkinFaz = Mathf.Abs(p.x * 9.1f + p.z * 4.7f) % 62.8318f;
        }
        else
        {
            etkinFaz = fazKaymasi;
        }
    }

    private void Update()
    {
        if (hedefRendererlar == null || hedefRendererlar.Length == 0 || ozellikBlogu == null) return;

        float dalga = 0.5f + 0.5f * Mathf.Sin(Time.time * nabizHizi + etkinFaz);
        float siddet = Mathf.Lerp(minEmisyon, maxEmisyon, dalga);

        for (int i = 0; i < hedefRendererlar.Length; i++)
        {
            Renderer r = hedefRendererlar[i];
            if (r == null) continue;
            r.GetPropertyBlock(ozellikBlogu);
            ozellikBlogu.SetFloat(EmisyonSiddetId, siddet);
            r.SetPropertyBlock(ozellikBlogu);
        }
    }
}
