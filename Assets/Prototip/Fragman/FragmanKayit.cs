#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Fragman çekimleri için 4K ekran görüntüsü ve Unity Recorder MP4 klip kayıt API'si.
/// Unity Recorder'ın editör derlemesine (<c>Unity.Recorder.Editor</c>) erişim
/// <c>Assets/Prototip/Fragman/Editor/FragmanKayitEditor.cs</c> üzerinden kancalanır;
/// böylece proje için ek <c>.asmdef</c> gerekmez.
/// </summary>
public static class FragmanKayit
{
    /// <summary>Editör tarafındaki Unity Recorder başlatma kancası.</summary>
    public static Func<string, string, bool> KlipBaslatKancasi;

    /// <summary>Editör tarafındaki Unity Recorder durdurma kancası.</summary>
    public static Func<bool> KlipDurdurKancasi;

    /// <summary>Editör tarafındaki kayıt durum sorgulama kancası.</summary>
    public static Func<bool> KayitSuruyorKancasi;

    private static FragmanKayitZamanlayici zamanlayici;

    /// <summary>Şu anda aktif bir MP4 video kaydı sürüyor mu?</summary>
    public static bool KayitSuruyor => KayitSuruyorKancasi != null && KayitSuruyorKancasi();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void RuntimeDurumSifirla()
    {
        // Editör kancaları domain reload boyunca korunur; yalnızca sahne çalışma durumu sıfırlanır.
        zamanlayici = null;
    }

    /// <summary>
    /// <see cref="ScreenCapture.CaptureScreenshot(string, int)"/> (superSize = 2) ile 4K (3840x2160;
    /// Game View 1920x1080 iken) ekran görüntüsü alır.
    /// Zaman ölçeği 1 değilse, oyun duraklatılmışsa veya ölüm ekranı oynuyorsa çekim yapmaz ve <c>false</c> döner.
    /// </summary>
    public static bool Goruntu(string yol)
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[FragmanKayit] Ekran görüntüsü yalnızca Play modunda alınabilir.");
            return false;
        }

        if (GamePause.Paused || Mathf.Abs(Time.timeScale - 1f) > 0.01f)
        {
            Debug.LogWarning("[FragmanKayit] Zaman ölçeği 1 değil (mevcut: " + Time.timeScale.ToString("0.##") + "); ekran görüntüsü alınmadı.");
            return false;
        }

        if (DeathScreen.Instance != null && DeathScreen.Instance.IsPlaying)
        {
            Debug.LogWarning("[FragmanKayit] Ölüm ekranı oynarken ekran görüntüsü alınmaz.");
            return false;
        }

        string tamYol = GoruntuYolunuHazirla(yol);
        if (string.IsNullOrEmpty(tamYol))
        {
            Debug.LogWarning("[FragmanKayit] Geçersiz ekran görüntüsü yolu.");
            return false;
        }

        try
        {
            string klasor = Path.GetDirectoryName(tamYol);
            if (!string.IsNullOrEmpty(klasor)) Directory.CreateDirectory(klasor);

            ScreenCapture.CaptureScreenshot(tamYol, 2);
            Debug.Log("[FragmanKayit] 4K ekran görüntüsü istendi: " + tamYol);
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("[FragmanKayit] Ekran görüntüsü alınamadı: " + ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Belirtilen kare sayısı kadar bekledikten sonra <see cref="Goruntu"/> çağırır
    /// (ör. F1 menüsü kapatıldıktan sonra temiz kare yakalamak için).
    /// </summary>
    public static void GoruntuGecikmeli(string yol, int beklemeKaresi = 2)
    {
        if (!Application.isPlaying) return;
        FragmanKayitZamanlayici z = ZamanlayiciAl();
        if (z != null) z.GecikmeliGoruntuPlanla(yol, Mathf.Max(1, beklemeKaresi));
    }

    /// <summary>
    /// Unity Recorder üzerinden 1920x1080, 60 fps, H.264 MP4 Game View kaydı başlatır.
    /// <paramref name="klasor"/> boş bırakılırsa proje kökündeki <c>Kayitlar</c> klasörü kullanılır.
    /// </summary>
    public static bool KlipBaslat(string dosyaAdiUzantisiz, string klasor = null)
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[FragmanKayit] Klip kaydı yalnızca Play modunda başlatılabilir.");
            return false;
        }

        if (KlipBaslatKancasi == null)
        {
            Debug.LogError("[FragmanKayit] Unity Recorder editör köprüsü bağlı değil (com.unity.recorder yüklü mü?).");
            return false;
        }

        string ad = string.IsNullOrWhiteSpace(dosyaAdiUzantisiz)
            ? "fragman_" + DateTime.Now.ToString("yyyyMMdd_HHmmss")
            : dosyaAdiUzantisiz.Trim();

        if (ad.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
        {
            ad = ad.Substring(0, ad.Length - 4);
        }

        string hedefKlasor = string.IsNullOrWhiteSpace(klasor)
            ? Path.Combine(Directory.GetCurrentDirectory(), "Kayitlar")
            : klasor.Trim();

        if (!Path.IsPathRooted(hedefKlasor))
        {
            hedefKlasor = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), hedefKlasor));
        }

        if (zamanlayici != null) zamanlayici.KlipSayaciniIptalEt();
        return KlipBaslatKancasi(ad, hedefKlasor);
    }

    /// <summary>Aktif MP4 video kaydını durdurur ve dosyayı kapatır.</summary>
    public static bool KlipDurdur()
    {
        if (zamanlayici != null) zamanlayici.KlipSayaciniIptalEt();
        return KlipDurdurKancasi != null && KlipDurdurKancasi();
    }

    /// <summary>
    /// Aktif klibi verilen <paramref name="saniye"/> sonunda (ölçeklenmemiş zamanla,
    /// <see cref="Time.unscaledDeltaTime"/>) otomatik olarak durdurur.
    /// </summary>
    public static void KlipSure(float saniye)
    {
        if (!Application.isPlaying) return;

        if (saniye <= 0f)
        {
            KlipDurdur();
            return;
        }

        FragmanKayitZamanlayici z = ZamanlayiciAl();
        if (z != null) z.OtomatikDurdurmaPlanla(saniye);
    }

    private static string GoruntuYolunuHazirla(string yol)
    {
        string hedef = string.IsNullOrWhiteSpace(yol)
            ? Path.Combine(Directory.GetCurrentDirectory(), "Kayitlar", "ekran_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png")
            : yol.Trim();

        if (!Path.IsPathRooted(hedef))
        {
            hedef = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), hedef));
        }

        if (!Path.HasExtension(hedef))
        {
            hedef += ".png";
        }

        return hedef;
    }

    private static FragmanKayitZamanlayici ZamanlayiciAl()
    {
        if (zamanlayici != null) return zamanlayici;

        GameObject host = FragmanKontrol.HostAl();
        if (host == null) return null;

        zamanlayici = host.GetComponent<FragmanKayitZamanlayici>();
        if (zamanlayici == null) zamanlayici = host.AddComponent<FragmanKayitZamanlayici>();
        return zamanlayici;
    }
}

/// <summary>
/// Ölçeklenmemiş zamanla (<see cref="Time.unscaledDeltaTime"/>) klip otomatik durdurma ve
/// gecikmeli ekran görüntüsü zamanlayıcısı.
/// </summary>
public class FragmanKayitZamanlayici : MonoBehaviour
{
    private bool klipSayaciAktif;
    private float klipKalanSure;

    private bool gecikmeliGoruntuAktif;
    private int gecikmeliGoruntuKare;
    private string gecikmeliGoruntuYol;

    public void OtomatikDurdurmaPlanla(float saniye)
    {
        klipKalanSure = Mathf.Max(0.01f, saniye);
        klipSayaciAktif = true;
    }

    public void KlipSayaciniIptalEt()
    {
        klipSayaciAktif = false;
        klipKalanSure = 0f;
    }

    public void GecikmeliGoruntuPlanla(string yol, int kare)
    {
        gecikmeliGoruntuYol = yol;
        gecikmeliGoruntuKare = Mathf.Max(1, kare);
        gecikmeliGoruntuAktif = true;
    }

    private void Update()
    {
        if (klipSayaciAktif)
        {
            if (!FragmanKayit.KayitSuruyor)
            {
                klipSayaciAktif = false;
            }
            else
            {
                // Her kayıt karesi videoda 1/60 sn sürer; süre kare sayısıyla ölçülür (editör yavaş çalışsa da klip tam uzunlukta çıkar).
                klipKalanSure -= 1f / 60f;
                if (klipKalanSure <= 0f)
                {
                    klipSayaciAktif = false;
                    FragmanKayit.KlipDurdur();
                }
            }
        }

        if (gecikmeliGoruntuAktif)
        {
            gecikmeliGoruntuKare--;
            if (gecikmeliGoruntuKare <= 0)
            {
                gecikmeliGoruntuAktif = false;
                string yol = gecikmeliGoruntuYol;
                gecikmeliGoruntuYol = null;
                FragmanKayit.Goruntu(yol);
            }
        }
    }

    private void OnDestroy()
    {
        klipSayaciAktif = false;
        gecikmeliGoruntuAktif = false;
    }
}
#endif
