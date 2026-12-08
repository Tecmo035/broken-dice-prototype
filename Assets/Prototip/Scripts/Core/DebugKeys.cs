using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Sunum ve test için F5-F9 kısayol tuşları. Derlemede de çalışır; yalnızca
/// ayarlardan "Hile Menüsü" açıkken etkindir. Bütün işlevler <see cref="HileMenusu"/>
/// içindeki statik metotlara yönlendirilir.
///
///   F5 = doğrudan boss odasına ışınlan
///   F6 = +100 Kırıntı ver
///   F7 = Ek Zar ver
///   F8 = şartı yok sayarak sıradaki Lütfu ver
///   F9 = kaydı sıfırla (statlar ve eşyalar dahil)
/// </summary>
public class DebugKeys : MonoBehaviour
{
    [SerializeField, Tooltip("Hata ayıklama kısayol tuşlarını aç/kapat.")]
    private bool enableKeys = true;

    [SerializeField, Tooltip("F6 tuşuna basıldığında eklenecek Kader Kırıntısı miktarı.")]
    private int debugShardAmount = 100;

    private void Update()
    {
        if (!enableKeys || !OyunAyarlari.HileMenusuAcik) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.f5Key.wasPressedThisFrame) HileMenusu.JumpToBoss();
        if (kb.f6Key.wasPressedThisFrame) HileMenusu.AddShards(debugShardAmount);
        if (kb.f7Key.wasPressedThisFrame) HileMenusu.GiveExtraDie();
        if (kb.f8Key.wasPressedThisFrame) HileMenusu.GiveNextBuff();
        if (kb.f9Key.wasPressedThisFrame) HileMenusu.ResetSave();
    }
}
