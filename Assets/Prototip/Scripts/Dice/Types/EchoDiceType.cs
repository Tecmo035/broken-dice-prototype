using UnityEngine;

/// <summary>
/// Yankı Zarı — "Dönerken bir önceki düşüşünü fısıldar."
///
/// Bu zarın bir önceki HAM sonucunun belli bir oranı, bu atışın sonucuna
/// eklenir. Yankı zincirlenmez: sonraki atışa yine ham sonuç aktarılır,
/// yoksa sonuç kartopu gibi büyür. Kritik ham sonuçla kontrol edilir.
///
/// Her zar kendi geçmişini tutar (DiceTypeState); birden fazla Yankı Zarı
/// birbirinin sonucunu kullanmaz.
/// </summary>
[CreateAssetMenu(fileName = "EchoDice", menuName = "BrokenDice/Zar Türü/Yankı Zarı")]
public class EchoDiceType : DiceType
{
    [Header("Yankı")]
    [SerializeField, Range(0f, 1f), Tooltip("Önceki sonucun bu atışa eklenen oranı. 0.5 = yarısı (aşağı yuvarlanır).")]
    private float echoRatio = 0.5f;
    [SerializeField, Tooltip("Oda değişince yankı unutulsun mu?")]
    private bool forgetOnRoomChange = true;

    /// <summary>Bu atışa eklenecek yankı miktarı. Gösterge "4+2" yazmak için okuyabilir.</summary>
    public int GetEchoBonus(DiceTypeState state)
    {
        if (!state.HasPrevious) return 0;
        return Mathf.FloorToInt(state.PreviousResult * echoRatio);
    }

    public override int ModifyResult(int rawResult, int faces, DiceTypeState state)
    {
        return rawResult + GetEchoBonus(state);
    }

    public override void OnRoomReset(DiceTypeState state, int globalFaces)
    {
        // Yankı odalar arasında taşınacaksa önceki sonucu koru.
        int keptResult = state.PreviousResult;
        bool keptHas = state.HasPrevious;

        base.OnRoomReset(state, globalFaces);

        if (forgetOnRoomChange) return;

        state.PreviousResult = keptResult;
        state.HasPrevious = keptHas;
    }
}
