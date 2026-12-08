using UnityEngine;

/// <summary>
/// BrokenDice/ToonSu shader'ının dalga fazını ve genlik nefesini
/// MaterialPropertyBlock üzerinden güncelleyen bileşen.
/// </summary>
public class SuYuzeyi : MonoBehaviour
{
    private static readonly int SuFazId = Shader.PropertyToID("_SuFaz");
    private static readonly int DalgaGenlikId = Shader.PropertyToID("_DalgaGenlikCarpani");

    [SerializeField, Tooltip("Su yüzeyinin MeshRenderer bileşeni (boşsa Awake içinde bu nesneden alınır).")]
    private Renderer hedefRenderer;

    [SerializeField, Range(0.05f, 4f), Tooltip("Dalga ilerleme hızı.")]
    private float akisHizi = 0.85f;

    [SerializeField, Range(0f, 0.5f), Tooltip("Dalga genliğindeki yavaş solunum değişimi.")]
    private float genlikSalinimi = 0.14f;

    [SerializeField, Range(0.1f, 3f), Tooltip("Genlik salınım hızı.")]
    private float salinimHizi = 0.55f;

    private MaterialPropertyBlock ozellikBlogu;
    private float birikenFaz;

    private void Awake()
    {
        if (hedefRenderer == null)
        {
            hedefRenderer = GetComponent<Renderer>();
        }

        ozellikBlogu = new MaterialPropertyBlock();
        Vector3 p = transform.position;
        birikenFaz = Mathf.Abs(p.x * 1.7f + p.z * 2.3f) % 50f;
    }

    private void Update()
    {
        if (hedefRenderer == null || ozellikBlogu == null) return;

        birikenFaz += Time.deltaTime * akisHizi;
        float genlik = 1f + Mathf.Sin(Time.time * salinimHizi) * genlikSalinimi;

        hedefRenderer.GetPropertyBlock(ozellikBlogu);
        ozellikBlogu.SetFloat(SuFazId, birikenFaz);
        ozellikBlogu.SetFloat(DalgaGenlikId, genlik);
        hedefRenderer.SetPropertyBlock(ozellikBlogu);
    }
}
