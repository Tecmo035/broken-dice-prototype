#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Fragman araçlarının oyun koduyla haberleşmek için kullandığı en küçük editör-özel
/// statik köprü. Fragman modu kapalıyken tüm alanlar varsayılan (null/false) kalır ve
/// oyun davranışını hiçbir şekilde değiştirmez.
/// </summary>
public static class FragmanModu
{
    /// <summary>
    /// Doluysa <see cref="PlayerController"/> WASD yerine bu kamera-uzayı hareket girdisini kullanır.
    /// Null iken normal klavye girdisi geçerlidir.
    /// </summary>
    public static Vector2? HareketGirdisi;

    /// <summary>
    /// Doluysa <see cref="PlayerController"/> fare yerine bu dünya-uzayı nişan yönünü kullanır.
    /// Null iken normal fare nişanı geçerlidir.
    /// </summary>
    public static Vector3? NisanYonu;

    /// <summary>
    /// Açıkken <see cref="CombatModifiers"/> yüksek kritik (~%68) ve daha sık kombo üretir.
    /// </summary>
    public static bool KritikKomboArtisiAktif;

    /// <summary>
    /// Fragman botu açıkken zarın en yüksek yüzü (kritik) getirme olasılığı (0..1).
    /// </summary>
    public static float KritikOlasiligi = 0.68f;

    private static bool bekleyenDash;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        Sifirla();
    }

    /// <summary>Bir sonraki güncellemede oyuncuya tek seferlik kaçınma (dash) tetikler.</summary>
    public static void DashIste()
    {
        bekleyenDash = true;
    }

    /// <summary>Bekleyen kaçınma isteğini okur ve tüketir.</summary>
    public static bool DashTetikleTuket()
    {
        if (!bekleyenDash) return false;
        bekleyenDash = false;
        return true;
    }

    /// <summary>Tüm girdi enjeksiyonu ve kritik/kombo bayraklarını sıfırlar.</summary>
    public static void Sifirla()
    {
        HareketGirdisi = null;
        NisanYonu = null;
        KritikKomboArtisiAktif = false;
        KritikOlasiligi = 0.68f;
        bekleyenDash = false;
    }
}
#endif
