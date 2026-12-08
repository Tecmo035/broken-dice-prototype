using UnityEngine;

/// <summary>
/// Çatlak Zar — "Her düşüşte biraz daha kırılır. Her kırıkta biraz daha acıtır."
///
/// Her çözülen atıştan sonra bir yüz kaybeder (taban: minFaces). Kaybedilen
/// her yüz hasar çarpanını artırır. Oda değişince onarılır.
///
/// Denge notu: yüz azaldıkça kritik eşiği de düşer (d4'te %25 kritik).
/// Oda başında zayıf, oda sonunda güçlü bir eğri hedeflenir.
/// </summary>
[CreateAssetMenu(fileName = "CrackedDice", menuName = "BrokenDice/Zar Türü/Çatlak Zar")]
public class CrackedDiceType : DiceType
{
    [Header("Çatlak")]
    [SerializeField, Range(4, 20), Tooltip("Zar bu yüz sayısının altına inmez.")]
    private int minFaces = 4;
    [SerializeField, Range(0f, 1f), Tooltip("Her çatlağın eklediği hasar oranı. 0.15 = çatlak başına +%15.")]
    private float damagePerCrack = 0.15f;
    [SerializeField, Tooltip("Çatlama anında gösterilen yazının rengi.")]
    private Color crackTextColor = new Color(0.9f, 0.75f, 0.5f);

    public override float GetDamageMultiplier(int rawResult, int faces, DiceTypeState state, out string label)
    {
        if (state.Cracks <= 0)
        {
            label = null;
            return 1f;
        }

        label = "Çatlak";
        return 1f + state.Cracks * damagePerCrack;
    }

    public override void OnResolved(int rawResult, int faces, DiceTypeState state, DiceResolveContext context)
    {
        base.OnResolved(rawResult, faces, state, context);

        // Bu atış hasarını verdikten sonra çatlar; yeni çarpan bir sonraki atışta geçerli.
        if (state.CurrentFaces <= minFaces) return;

        state.CurrentFaces--;
        state.Cracks++;

        if (Fx.Instance != null)
        {
            Fx.Instance.ShowText(context.Anchor + Vector3.up * 1.1f, "çatırt! d" + state.CurrentFaces,
                crackTextColor, 0.9f);
        }
    }
}
