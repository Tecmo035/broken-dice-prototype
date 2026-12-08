using UnityEngine;

/// <summary>
/// Zincir, kafes, kök perdesi gibi "Sallanan" alt nesnelerine yavaş sarkaç
/// sallanması uygular. Blender FBX düğümlerindeki -90° X yerel dönüşünü bozmamak
/// için dinlenme dönüşünü saklar ve dünya uzayında fark döndürmesi uygular.
/// </summary>
public class SallanmaAnimasyonu : MonoBehaviour
{
    [SerializeField, Range(0f, 25f), Tooltip("Ana sarkaç açısı (derece).")]
    private float anaAci = 4.5f;

    [SerializeField, Range(0f, 15f), Tooltip("İkincil dikey eksen sallanma açısı (derece).")]
    private float ikincilAci = 2.2f;

    [SerializeField, Range(0.1f, 4f), Tooltip("Ana salınım frekansı (rad/sn).")]
    private float frekans = 0.85f;

    [SerializeField, Tooltip("Konuma bağlı faz kayması (0 ise otomatik hesaplanır).")]
    private float fazKaymasi = 0f;

    private Quaternion dinlenmeYerelDonusu;
    private float etkinFaz;
    private bool hazir;

    private void Awake()
    {
        dinlenmeYerelDonusu = transform.localRotation;

        if (Mathf.Approximately(fazKaymasi, 0f))
        {
            Vector3 p = transform.position;
            etkinFaz = Mathf.Abs(p.x * 5.3f + p.z * 11.1f + p.y * 2.7f) % 62.8318f;
        }
        else
        {
            etkinFaz = fazKaymasi;
        }

        hazir = true;
    }

    private void Update()
    {
        if (!hazir) return;

        float t = Time.time * frekans + etkinFaz;
        float aciX = Mathf.Sin(t) * anaAci;
        float aciZ = Mathf.Cos(t * 0.73f + 1.1f) * ikincilAci;

        // Dünya uzayında fark dönüşü hesapla ve ebeveyn dönüşünü gözeterek yerel dönüşe uygula
        Quaternion dunyaFark = Quaternion.AngleAxis(aciX, Vector3.right) * Quaternion.AngleAxis(aciZ, Vector3.forward);
        Transform ebeveyn = transform.parent;
        if (ebeveyn != null)
        {
            Quaternion ebeveynRot = ebeveyn.rotation;
            transform.localRotation = Quaternion.Inverse(ebeveynRot) * dunyaFark * ebeveynRot * dinlenmeYerelDonusu;
        }
        else
        {
            transform.localRotation = dunyaFark * dinlenmeYerelDonusu;
        }
    }
}
