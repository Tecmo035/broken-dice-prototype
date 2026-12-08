using UnityEngine;

/// <summary>
/// Ölüm animasyonu sırasında model parçalarının zeminin altına inmesini engeller.
/// Animasyon uygulandıktan sonra (LateUpdate) görsel sınırların en alçak noktasına bakar ve
/// zemin seviyesinin altındaysa modeli yalnızca yukarı iter (asla aşağı çekmez).
/// Ölüm anında köprü bileşenleri tarafından bir kez eklenir.
/// </summary>
public class OlumZeminKorumasi : MonoBehaviour
{
    [SerializeField, Tooltip("Zemin seviyesinin altına inmeye izin verilen pay (metre).")]
    private float tolerans = 0.01f;

    private Renderer[] rendererlar;
    private Transform model;
    private float zeminY;

    /// <summary>Köprü tarafından ölüm anında çağrılır; zemin, kök nesnenin yüksekliğidir.</summary>
    public void Kur(Transform modelKok, Renderer[] modelRendererlari)
    {
        model = modelKok;
        rendererlar = modelRendererlari;
        zeminY = transform.position.y;
    }

    private void LateUpdate()
    {
        if (model == null || rendererlar == null) return;

        float enAlcak = float.MaxValue;
        for (int i = 0; i < rendererlar.Length; i++)
        {
            Renderer r = rendererlar[i];
            if (r == null || !r.enabled) continue;
            float alt = r.bounds.min.y;
            if (alt < enAlcak) enAlcak = alt;
        }

        if (enAlcak == float.MaxValue) return;

        float fark = (zeminY - tolerans) - enAlcak;
        if (fark > 0f) model.position += Vector3.up * fark;
    }
}
