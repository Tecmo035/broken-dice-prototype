#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Fragman klipleri için Elçi'yi verilen dünya noktaları boyunca yumuşak biçimde yürütür.
/// Girdi <see cref="FragmanModu.HareketGirdisi"/> üzerinden enjekte edilir; yön ani değişmez.
/// </summary>
public static class FragmanYuru
{
    private static FragmanYuruBilesen bilesen;

    /// <summary>Elçi'yi sırayla noktalara yürütür. Bitince girdi serbest bırakılır.</summary>
    public static void Baslat(params Vector3[] noktalar)
    {
        if (!Application.isPlaying || noktalar == null || noktalar.Length == 0) return;

        if (bilesen == null)
        {
            GameObject go = new GameObject("FragmanYuru");
            go.hideFlags = HideFlags.HideAndDontSave;
            bilesen = go.AddComponent<FragmanYuruBilesen>();
        }

        bilesen.Ayarla(noktalar);
    }

    /// <summary>Yürüyüşü durdurur ve girdiyi serbest bırakır.</summary>
    public static void Durdur()
    {
        if (bilesen != null) bilesen.Bitir();
    }
}

/// <summary>Noktalar arasında dönüşü yumuşatarak ilerleyen yürüyüş bileşeni.</summary>
public class FragmanYuruBilesen : MonoBehaviour
{
    private Vector3[] noktalar;
    private int indeks;
    private Vector2 mevcutGirdi;
    private PlayerController oyuncu;

    public void Ayarla(Vector3[] yeniNoktalar)
    {
        noktalar = yeniNoktalar;
        indeks = 0;
        mevcutGirdi = Vector2.zero;
        oyuncu = FindFirstObjectByType<PlayerController>();
        enabled = true;
    }

    public void Bitir()
    {
        noktalar = null;
        FragmanModu.HareketGirdisi = null;
        enabled = false;
    }

    private void Update()
    {
        if (noktalar == null || oyuncu == null) return;

        if (indeks >= noktalar.Length)
        {
            Bitir();
            return;
        }

        Vector3 hedef = noktalar[indeks];
        Vector3 fark = hedef - oyuncu.transform.position;
        fark.y = 0f;
        if (fark.magnitude < 0.6f)
        {
            indeks++;
            return;
        }

        Camera kam = Camera.main;
        Vector3 ileri = Vector3.forward;
        Vector3 sag = Vector3.right;
        if (kam != null)
        {
            ileri = kam.transform.forward; ileri.y = 0f; ileri.Normalize();
            sag = kam.transform.right; sag.y = 0f; sag.Normalize();
        }

        Vector3 yon = fark.normalized;
        Vector2 istenen = new Vector2(Vector3.Dot(yon, sag), Vector3.Dot(yon, ileri));
        // Ani dönüşü önlemek için girdi yönü yumuşakça hedefe yaklaştırılır.
        mevcutGirdi = Vector2.MoveTowards(mevcutGirdi, istenen, 3.5f * Time.unscaledDeltaTime);
        FragmanModu.HareketGirdisi = mevcutGirdi;
    }
}
#endif
