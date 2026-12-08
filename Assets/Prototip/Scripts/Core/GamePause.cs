using System;
using UnityEngine;

/// <summary>
/// Oyunun duraklatılmasının tek sahibi. Sandık paneli gibi ekranlar burayı
/// kullanır; Time.timeScale'e başka hiçbir yer doğrudan 0 yazmaz.
///
/// Hit-stop (kritikteki kısa zaman yavaşlaması) bu bayrağı okur: duraklatma
/// sırasında hiç başlamaz, başlamışsa bitişinde timeScale'i geri yazmaz.
/// Bu olmadan panel açıkken oyun kendiliğinden devam ederdi.
/// </summary>
public static class GamePause
{
    private static float unpausedTimeScale = 1f;

    /// <summary>Oyun şu anda duraklatılmış mı?</summary>
    public static bool Paused { get; private set; }

    /// <summary>Duraklatma dışındaki etkin zaman hızı (varsayılan 1).</summary>
    public static float UnpausedTimeScale => unpausedTimeScale;

    /// <summary>Duraklatma durumunun son değiştiği kare (Time.frameCount).</summary>
    public static int LastChangeFrame { get; private set; } = -1;

    /// <summary>
    /// Duraklatma durumu bu karede mi değişti?
    ///
    /// Aynı E tuşunu iki ayrı bileşen okuyor: PlayerInteractor paneli açar,
    /// ArmoryPanel paneli kapatır. MonoBehaviour Update sırası garanti
    /// olmadığından, sonra çalışan taraf aynı basımı ikinci kez görür ve
    /// paneli açıldığı karede kapatır (ya da kapandığı karede yeniden açar).
    /// Tuşu okuyan her iki taraf da bu bayrak açıkken o kareyi atlar.
    /// </summary>
    public static bool ChangedThisFrame => LastChangeFrame == Time.frameCount;

    /// <summary>Duraklatma durumunu değiştirdiğinde tetiklenir.</summary>
    public static event Action<bool> OnChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic()
    {
        Paused = false;
        LastChangeFrame = -1;
        unpausedTimeScale = 1f;
        OnChanged = null;
    }

    /// <summary>Hata ayıklama: duraklatma kapalıyken uygulanacak zaman ölçeğini ayarlar.</summary>
    public static void DebugSetTimeScale(float scale)
    {
        unpausedTimeScale = Mathf.Clamp(scale, 0.1f, 4f);
        if (!Paused) Time.timeScale = unpausedTimeScale;
    }

    public static void Set(bool paused)
    {
        if (Paused == paused) return;

        Paused = paused;
        LastChangeFrame = Time.frameCount;
        Time.timeScale = paused ? 0f : unpausedTimeScale;
        OnChanged?.Invoke(paused);
    }

    /// <summary>
    /// Koşu geçişlerinde çağrılır: duraklatma ve hit-stop ne durumda olursa olsun
    /// oyunu etkin zaman hızına döndürür.
    /// </summary>
    public static void ForceResume()
    {
        bool wasPaused = Paused;
        Paused = false;
        Time.timeScale = unpausedTimeScale;

        if (!wasPaused) return;

        LastChangeFrame = Time.frameCount;
        OnChanged?.Invoke(false);
    }
}
