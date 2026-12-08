using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Düşman saldırısı öncesinde zeminde (y = 0.03) okunur bir uyarı şekli çizer.
/// Soluk dış katman tüm etki alanını gösterir; iç katman uyarı süresi boyunca
/// merkezden dışa (çizgide baştan uca) dolarak vuruş anını haber verir.
/// </summary>
public class TelegraphIndicator : MonoBehaviour
{
    private enum ShapeKind
    {
        None,
        Circle,
        Cone,
        Line
    }

    [Header("Malzeme")]
    [SerializeField, Tooltip("Şeffaf/unlit uyarı malzemesi; boş bırakılırsa URP Unlit ile kodla oluşturulur.")]
    private Material material;

    [Header("Yerleşim ve Görünüm")]
    [SerializeField, Tooltip("Uyarı şeklinin zeminden yüksekliği (birim).")]
    private float groundY = 0.03f;
    [SerializeField, Tooltip("İç dolgu katmanının dış katman üzerindeki dikey ofseti (z-fighting önler).")]
    private float fillHeightOffset = 0.005f;
    [SerializeField, Range(0.05f, 1f), Tooltip("Dış soluk katmanın alfa çarpanı.")]
    private float outerAlphaMultiplier = 0.35f;
    [SerializeField, Range(0.1f, 2f), Tooltip("İç dolan katmanın alfa çarpanı.")]
    private float fillAlphaMultiplier = 1.15f;
    [SerializeField, Tooltip("Daire şeklinin kenar sayısı.")]
    private int circleSegments = 32;
    [SerializeField, Tooltip("Koni şeklinin en az kenar sayısı.")]
    private int minConeSegments = 8;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int BlendId = Shader.PropertyToID("_Blend");
    private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
    private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
    private static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
    private static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");

    private Mesh outerMesh;
    private Mesh fillMesh;
    private Material runtimeMaterial;
    private MeshRenderer outerRenderer;
    private MeshRenderer fillRenderer;
    private Transform fillTransform;
    private MaterialPropertyBlock outerBlock;
    private MaterialPropertyBlock fillBlock;

    private ShapeKind currentShape = ShapeKind.None;
    private float duration;
    private float elapsed;
    private bool showing;
    private bool visualsReady;

    private void Awake()
    {
        EnsureVisuals();
        Hide();
    }

    private void Update()
    {
        if (!showing || GamePause.Paused) return;

        elapsed += Time.deltaTime;
        float progress = duration > 0.0001f ? Mathf.Clamp01(elapsed / duration) : 1f;
        ApplyFillScale(progress);

        if (elapsed >= duration)
        {
            Hide();
        }
    }

    private void OnDestroy()
    {
        if (outerMesh != null)
        {
            Destroy(outerMesh);
            outerMesh = null;
        }

        if (fillMesh != null)
        {
            Destroy(fillMesh);
            fillMesh = null;
        }

        if (runtimeMaterial != null)
        {
            Destroy(runtimeMaterial);
            runtimeMaterial = null;
        }
    }

    /// <summary>Verilen merkezde daire şeklinde uyarı gösterir; süre boyunca merkezden dışa dolar.</summary>
    public void ShowCircle(Vector3 center, float radius, float duration, Color color)
    {
        EnsureVisuals();

        float safeRadius = Mathf.Max(0.05f, radius);
        int segments = Mathf.Max(12, circleSegments);

        transform.SetPositionAndRotation(new Vector3(center.x, groundY, center.z), Quaternion.identity);
        BuildSectorMesh(outerMesh, safeRadius, 360f, segments);
        BuildSectorMesh(fillMesh, safeRadius, 360f, segments);

        BeginDisplay(ShapeKind.Circle, duration, color);
    }

    /// <summary>Verilen başlangıç ve yönde koni (dilim) uyarısı gösterir; süre boyunca uçtan dışa dolar.</summary>
    public void ShowCone(Vector3 origin, Vector3 forward, float radius, float angleDeg, float duration, Color color)
    {
        EnsureVisuals();

        float safeRadius = Mathf.Max(0.05f, radius);
        float safeAngle = Mathf.Clamp(angleDeg, 1f, 360f);
        Vector3 dir = FlattenDirection(forward);
        int segments = Mathf.Clamp(Mathf.CeilToInt(safeAngle / 8f), Mathf.Max(4, minConeSegments), Mathf.Max(12, circleSegments));

        transform.SetPositionAndRotation(
            new Vector3(origin.x, groundY, origin.z),
            Quaternion.LookRotation(dir, Vector3.up));

        BuildSectorMesh(outerMesh, safeRadius, safeAngle, segments);
        BuildSectorMesh(fillMesh, safeRadius, safeAngle, segments);

        BeginDisplay(ShapeKind.Cone, duration, color);
    }

    /// <summary>Verilen noktadan yöne doğru çizgi (dikdörtgen) uyarısı gösterir; baştan uca dolar.</summary>
    public void ShowLine(Vector3 from, Vector3 dir, float length, float width, float duration, Color color)
    {
        EnsureVisuals();

        float safeLength = Mathf.Max(0.05f, length);
        float safeWidth = Mathf.Max(0.05f, width);
        Vector3 flatDir = FlattenDirection(dir);

        transform.SetPositionAndRotation(
            new Vector3(from.x, groundY, from.z),
            Quaternion.LookRotation(flatDir, Vector3.up));

        BuildRectMesh(outerMesh, safeWidth, safeLength);
        BuildRectMesh(fillMesh, safeWidth, safeLength);

        BeginDisplay(ShapeKind.Line, duration, color);
    }

    /// <summary>Uyarı görselini gizler ve dolumu sıfırlar.</summary>
    public void Hide()
    {
        showing = false;
        currentShape = ShapeKind.None;
        elapsed = 0f;

        if (outerRenderer != null) outerRenderer.enabled = false;
        if (fillRenderer != null) fillRenderer.enabled = false;
    }

    private void BeginDisplay(ShapeKind shape, float displayDuration, Color color)
    {
        currentShape = shape;
        duration = Mathf.Max(0f, displayDuration);
        elapsed = 0f;
        showing = true;

        ApplyColors(color);
        ApplyFillScale(duration > 0.0001f ? 0f : 1f);

        if (outerRenderer != null) outerRenderer.enabled = true;
        if (fillRenderer != null) fillRenderer.enabled = true;

        AudioManager.Cal(SesId.DusmanSaldiriUyari, transform.position, 0.78f);
    }

    private void EnsureVisuals()
    {
        if (visualsReady) return;
        visualsReady = true;

        Material mat = ResolveMaterial();
        outerBlock = new MaterialPropertyBlock();
        fillBlock = new MaterialPropertyBlock();

        outerMesh = new Mesh { name = "TelegraphDisMesh" };
        fillMesh = new Mesh { name = "TelegraphDolguMesh" };
        outerMesh.MarkDynamic();
        fillMesh.MarkDynamic();

        outerRenderer = CreateLayer("DisHat", outerMesh, mat, 0f);
        fillRenderer = CreateLayer("Dolgu", fillMesh, mat, fillHeightOffset);
        fillTransform = fillRenderer.transform;
    }

    private MeshRenderer CreateLayer(string layerName, Mesh mesh, Material mat, float localY)
    {
        GameObject layer = new GameObject(layerName);
        layer.transform.SetParent(transform, false);
        layer.transform.localPosition = new Vector3(0f, localY, 0f);
        layer.transform.localRotation = Quaternion.identity;
        layer.transform.localScale = Vector3.one;

        MeshFilter filter = layer.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer renderer = layer.AddComponent<MeshRenderer>();
        if (mat != null) renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.enabled = false;

        return renderer;
    }

    private Material ResolveMaterial()
    {
        if (material != null) return material;
        if (runtimeMaterial != null) return runtimeMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) return null;

        runtimeMaterial = new Material(shader);
        runtimeMaterial.name = "TelegraphUnlitTransparent";

        // URP Unlit saydam yüzey ayarları.
        if (runtimeMaterial.HasProperty(SurfaceId)) runtimeMaterial.SetFloat(SurfaceId, 1f);
        if (runtimeMaterial.HasProperty(BlendId)) runtimeMaterial.SetFloat(BlendId, 0f);
        if (runtimeMaterial.HasProperty(SrcBlendId)) runtimeMaterial.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
        if (runtimeMaterial.HasProperty(DstBlendId)) runtimeMaterial.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
        if (runtimeMaterial.HasProperty(SrcBlendAlphaId)) runtimeMaterial.SetFloat(SrcBlendAlphaId, (float)BlendMode.One);
        if (runtimeMaterial.HasProperty(DstBlendAlphaId)) runtimeMaterial.SetFloat(DstBlendAlphaId, (float)BlendMode.OneMinusSrcAlpha);
        if (runtimeMaterial.HasProperty(ZWriteId)) runtimeMaterial.SetFloat(ZWriteId, 0f);
        if (runtimeMaterial.HasProperty(AlphaClipId)) runtimeMaterial.SetFloat(AlphaClipId, 0f);

        runtimeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        runtimeMaterial.SetOverrideTag("RenderType", "Transparent");
        runtimeMaterial.renderQueue = (int)RenderQueue.Transparent;

        return runtimeMaterial;
    }

    private void ApplyColors(Color color)
    {
        Color outerColor = new Color(color.r, color.g, color.b, Mathf.Clamp01(color.a * outerAlphaMultiplier));
        Color fillColor = new Color(color.r, color.g, color.b, Mathf.Clamp01(color.a * fillAlphaMultiplier));

        if (outerRenderer != null)
        {
            outerBlock.Clear();
            outerBlock.SetColor(BaseColorId, outerColor);
            outerBlock.SetColor(LegacyColorId, outerColor);
            outerRenderer.SetPropertyBlock(outerBlock);
        }

        if (fillRenderer != null)
        {
            fillBlock.Clear();
            fillBlock.SetColor(BaseColorId, fillColor);
            fillBlock.SetColor(LegacyColorId, fillColor);
            fillRenderer.SetPropertyBlock(fillBlock);
        }
    }

    private void ApplyFillScale(float progress)
    {
        if (fillTransform == null) return;

        float p = Mathf.Clamp01(progress);
        if (currentShape == ShapeKind.Line)
        {
            fillTransform.localScale = new Vector3(1f, 1f, p);
        }
        else
        {
            fillTransform.localScale = new Vector3(p, 1f, p);
        }
    }

    /// <summary>XZ düzleminde +Y yönüne bakan daire veya koni dilimi mesh'i üretir.</summary>
    private static void BuildSectorMesh(Mesh mesh, float radius, float angleDeg, int segments)
    {
        bool fullCircle = angleDeg >= 359.5f;
        int rimCount = fullCircle ? segments : segments + 1;
        Vector3[] vertices = new Vector3[rimCount + 1];
        Vector3[] normals = new Vector3[rimCount + 1];
        Vector2[] uvs = new Vector2[rimCount + 1];
        int[] triangles = new int[segments * 3];

        vertices[0] = Vector3.zero;
        normals[0] = Vector3.up;
        uvs[0] = new Vector2(0.5f, 0.5f);

        float startAngle = fullCircle ? 0f : -angleDeg * 0.5f;
        float step = angleDeg / segments;

        for (int i = 0; i < rimCount; i++)
        {
            float rad = (startAngle + step * i) * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);

            vertices[i + 1] = new Vector3(sin * radius, 0f, cos * radius);
            normals[i + 1] = Vector3.up;
            uvs[i + 1] = new Vector2(0.5f + sin * 0.5f, 0.5f + cos * 0.5f);
        }

        for (int i = 0; i < segments; i++)
        {
            int next = fullCircle && i == segments - 1 ? 1 : i + 2;
            int tri = i * 3;
            triangles[tri] = 0;
            triangles[tri + 1] = i + 1;
            triangles[tri + 2] = next;
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    /// <summary>XZ düzleminde +Z boyunca uzanan dikdörtgen (çizgi) mesh'i üretir.</summary>
    private static void BuildRectMesh(Mesh mesh, float width, float length)
    {
        float halfW = width * 0.5f;

        Vector3[] vertices =
        {
            new Vector3(-halfW, 0f, 0f),
            new Vector3(-halfW, 0f, length),
            new Vector3(halfW, 0f, length),
            new Vector3(halfW, 0f, 0f)
        };

        Vector3[] normals =
        {
            Vector3.up,
            Vector3.up,
            Vector3.up,
            Vector3.up
        };

        Vector2[] uvs =
        {
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 0f)
        };

        int[] triangles = { 0, 1, 2, 0, 2, 3 };

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    private static Vector3 FlattenDirection(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return Vector3.forward;
        return dir.normalized;
    }
}
