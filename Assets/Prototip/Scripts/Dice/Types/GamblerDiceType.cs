using UnityEngine;

/// <summary>
/// Kumarbaz Zarı — "Sahibi hepsini masaya sürdü. Zar kaldı, sahibi kalmadı."
///
/// En düşük yüz gelirse oyuncu küçük hasar alır; GERÇEK en yüksek yüz gelirse
/// kritik çarpanı ×3 olur. Şans Tılsımı'yla düşen eşikteki kritikler normal
/// çarpanda kalır, böylece ×3 sadece tam isabette gelir.
///
/// Etkileşim: İkinci Şans en düşük yüzü çözülmeden yeniden attığı için bu
/// zarın "sigortası" olur. Bu bilinçli bir sinerji.
/// </summary>
[CreateAssetMenu(fileName = "GamblerDice", menuName = "BrokenDice/Zar Türü/Kumarbaz Zarı")]
public class GamblerDiceType : DiceType
{
    [Header("Kumar")]
    [SerializeField, Min(1), Tooltip("En yüksek yüzde kullanılan kritik çarpanı.")]
    private int jackpotCritMultiplier = 3;
    [SerializeField, Min(0), Tooltip("En düşük yüzde oyuncunun aldığı hasar.")]
    private int bustSelfDamage = 1;
    [SerializeField, Tooltip("Kayıp anında oyuncunun üstünde çıkan yazının rengi.")]
    private Color bustTextColor = new Color(1f, 0.35f, 0.3f);

    public override int GetCritMultiplier(int baseCritMultiplier, int rawResult, int faces, DiceTypeState state)
    {
        return rawResult >= faces ? Mathf.Max(baseCritMultiplier, jackpotCritMultiplier) : baseCritMultiplier;
    }

    public override void OnResolved(int rawResult, int faces, DiceTypeState state, DiceResolveContext context)
    {
        base.OnResolved(rawResult, faces, state, context);

        if (rawResult != 1 || bustSelfDamage <= 0) return;

        PlayerHealth player = context.Player;
        if (player == null || !player.IsAlive || player.IsInvulnerable) return;

        player.TakeDamage(bustSelfDamage);

        if (Fx.Instance != null)
        {
            Fx.Instance.ShowText(player.transform.position + Vector3.up * 2f, "kaybettin",
                bustTextColor, 1f);
        }
    }
}
