#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fragman araçlarının merkezi editör-özel statik kontrol noktası.
/// Hem F1 menüsündeki "Fragman" sekmesinden hem de Unity MCP <c>execute_code</c>
/// üzerinden doğrudan çağrılabilir.
/// </summary>
public static class FragmanKontrol
{
    private const string HostAdi = "[FragmanAraclari]";

    private static GameObject hostNesne;
    private static FragmanBot bot;
    private static FragmanUiGizleyici uiGizleyici;

    /// <summary>Fragman botu şu anda açık mı?</summary>
    public static bool BotAktif => bot != null && bot.Aktif;

    /// <summary>Oyun içi HUD kanvasları gizli mi?</summary>
    public static bool HudGizli => uiGizleyici != null && uiGizleyici.HudGizli;

    /// <summary>Sinematik kartlar dâhil tüm oyun arayüzü gizli mi?</summary>
    public static bool TumUiGizli => uiGizleyici != null && uiGizleyici.TumUiGizli;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        hostNesne = null;
        bot = null;
        uiGizleyici = null;
    }

    /// <summary>Fragman botunu açar veya kapatır.</summary>
    public static void BotAc(bool acik)
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[FragmanKontrol] Fragman botu yalnızca Play modunda açılabilir.");
            return;
        }

        FragmanBot b = BotAl();
        if (b != null) b.Ayarla(acik);
    }

    /// <summary>
    /// Oyun içi HUD kanvaslarını (PrototipHud, ZarTepsisiCanvas vb.) gizler veya geri gösterir.
    /// F1 menüsü ve boss giriş kartı / Lütuf sandığı gibi sinematik paneller korunur.
    /// </summary>
    public static void HudGizle(bool gizli)
    {
        if (!Application.isPlaying) return;
        FragmanUiGizleyici g = UiGizleyiciAl();
        if (g != null) g.HudGizleAyarla(gizli);
    }

    /// <summary>
    /// Kayıt sırasında F1 menüsü hariç tüm UI kanvaslarını (sinematik kartlar ve paneller dâhil)
    /// gizler veya orijinal durumuna geri döndürür.
    /// </summary>
    public static void TumUiGizle(bool gizli)
    {
        if (!Application.isPlaying) return;
        FragmanUiGizleyici g = UiGizleyiciAl();
        if (g != null) g.TumUiGizleAyarla(gizli);
    }

    /// <summary>Zaman ölçeğini <see cref="GamePause.DebugSetTimeScale"/> üzerinden ayarlar (örn. 0.5f veya 1f).</summary>
    public static void ZamanHizi(float olcek)
    {
        GamePause.DebugSetTimeScale(olcek);
    }

    /// <summary>Önceden tanımlı sinematik kamera hareketini başlatır.</summary>
    public static bool KameraBaslat(string ad, float sure = -1f)
    {
        return FragmanKamera.Baslat(ad, sure);
    }

    /// <summary>Sinematik kamerayı bırakıp normal oyun kamerasına döner.</summary>
    public static void KameraDurdur()
    {
        FragmanKamera.Durdur();
    }

    /// <summary>Bot, gizli UI, sinematik kamera, aktif kayıt ve zaman hızını temiz biçimde sıfırlar.</summary>
    public static void HepsiniSifirla()
    {
        if (bot != null) bot.Ayarla(false);
        if (uiGizleyici != null) uiGizleyici.HepsiniGeriYukle();
        FragmanKamera.Durdur();
        FragmanKayit.KlipDurdur();
        FragmanModu.Sifirla();
        GamePause.DebugSetTimeScale(1f);
    }

    /// <summary>Fragman yardımcı bileşenlerini barındıran kalıcı gizli nesneyi döndürür.</summary>
    internal static GameObject HostAl()
    {
        if (!Application.isPlaying) return null;
        if (hostNesne != null) return hostNesne;

        hostNesne = new GameObject(HostAdi);
        UnityEngine.Object.DontDestroyOnLoad(hostNesne);
        return hostNesne;
    }

    private static FragmanBot BotAl()
    {
        if (bot != null) return bot;
        GameObject host = HostAl();
        if (host == null) return null;

        bot = host.GetComponent<FragmanBot>();
        if (bot == null) bot = host.AddComponent<FragmanBot>();
        return bot;
    }

    private static FragmanUiGizleyici UiGizleyiciAl()
    {
        if (uiGizleyici != null) return uiGizleyici;
        GameObject host = HostAl();
        if (host == null) return null;

        uiGizleyici = host.GetComponent<FragmanUiGizleyici>();
        if (uiGizleyici == null) uiGizleyici = host.AddComponent<FragmanUiGizleyici>();
        return uiGizleyici;
    }
}

/// <summary>
/// Oyun içi HUD ve tüm UI kanvaslarını güvenli biçimde gizleyip orijinal
/// <c>Canvas.enabled</c> durumlarına geri döndüren yardımcı bileşen.
/// </summary>
public class FragmanUiGizleyici : MonoBehaviour
{
    private const string HileCanvasAdi = "HileMenusuCanvas";
    private const float YenidenTaramaAraligi = 0.25f;

    // HUD gizlemede görünür bırakılacak sinematik kart ve etkileşim paneli kanvasları.
    private static readonly HashSet<string> SinematikVePanelKanvaslari = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "BossIntroCardCanvas",
        "ChestPanelCanvas",
        "DemoEndScreenCanvas",
        "DeathScreenCanvas",
        "DungeonSelectCanvas",
        "DuraklatmaCanvas",
        "KostumPaneliCanvas",
        "NpcPanelCanvas",
        "AnaMenuCanvas"
    };

    private readonly Dictionary<Canvas, bool> gizlenenKanvaslar = new Dictionary<Canvas, bool>(16);
    private GameObject gizlenenFpsPaneli;
    private bool eskiFpsPaneliAktif;

    private bool hudGizli;
    private bool tumUiGizli;
    private float taramaSayac;

    public bool HudGizli => hudGizli;
    public bool TumUiGizli => tumUiGizli;

    public void HudGizleAyarla(bool gizli)
    {
        if (hudGizli == gizli) return;
        hudGizli = gizli;
        Uygula();
    }

    public void TumUiGizleAyarla(bool gizli)
    {
        if (tumUiGizli == gizli) return;
        tumUiGizli = gizli;
        Uygula();
    }

    public void HepsiniGeriYukle()
    {
        hudGizli = false;
        tumUiGizli = false;
        Uygula();
    }

    private void Update()
    {
        if (!hudGizli && !tumUiGizli) return;

        // Sonradan (tembel) oluşturulan kanvaslar da etkin gizleme moduna uysun.
        taramaSayac -= Time.unscaledDeltaTime;
        if (taramaSayac <= 0f)
        {
            taramaSayac = YenidenTaramaAraligi;
            Uygula();
        }
    }

    private void OnDestroy()
    {
        HepsiniGeriYukle();
    }

    private void Uygula()
    {
        // 1) Artık gizlenmemesi gereken kanvasları orijinal durumuna döndür.
        List<Canvas> geriYuklenecekler = null;
        foreach (KeyValuePair<Canvas, bool> kayit in gizlenenKanvaslar)
        {
            Canvas c = kayit.Key;
            if (c == null)
            {
                if (geriYuklenecekler == null) geriYuklenecekler = new List<Canvas>(4);
                geriYuklenecekler.Add(c);
                continue;
            }

            if (!GizlenmeliMi(c))
            {
                c.enabled = kayit.Value;
                if (geriYuklenecekler == null) geriYuklenecekler = new List<Canvas>(4);
                geriYuklenecekler.Add(c);
            }
        }

        if (geriYuklenecekler != null)
        {
            for (int i = 0; i < geriYuklenecekler.Count; i++)
            {
                gizlenenKanvaslar.Remove(geriYuklenecekler[i]);
            }
        }

        // 2) Etkin gizleme varsa sahnedeki kanvasları tara ve hedef olanları kapat.
        if (hudGizli || tumUiGizli)
        {
            Canvas[] kanvaslar = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < kanvaslar.Length; i++)
            {
                Canvas c = kanvaslar[i];
                if (c == null || !GizlenmeliMi(c)) continue;

                if (!gizlenenKanvaslar.ContainsKey(c))
                {
                    gizlenenKanvaslar[c] = c.enabled;
                }

                if (c.enabled) c.enabled = false;
            }
        }

        FpsPaneliniSenkronla();
    }

    private bool GizlenmeliMi(Canvas c)
    {
        if (c == null) return false;
        if (!hudGizli && !tumUiGizli) return false;

        // Alt kanvas yerine yalnızca kök kanvaslar yönetilir.
        if (!c.isRootCanvas) return false;

        string ad = c.gameObject.name;

        // F1 menü kanvası her zaman erişilebilir kalır (kapanınca zaten kendisi görünmezdir).
        if (string.Equals(ad, HileCanvasAdi, StringComparison.OrdinalIgnoreCase)) return false;

        if (tumUiGizli) return true;

        // Yalnızca HUD gizlemede sinematik kartlar ve paneller görünür kalır.
        if (SinematikVePanelKanvaslari.Contains(ad)) return false;

        return true;
    }

    private void FpsPaneliniSenkronla()
    {
        bool gizle = hudGizli || tumUiGizli;
        if (gizle)
        {
            if (gizlenenFpsPaneli == null)
            {
                GameObject hileCanvas = GameObject.Find(HileCanvasAdi);
                if (hileCanvas != null)
                {
                    Transform fps = hileCanvas.transform.Find("FpsPanel");
                    if (fps != null && fps.gameObject.activeSelf)
                    {
                        gizlenenFpsPaneli = fps.gameObject;
                        eskiFpsPaneliAktif = true;
                        gizlenenFpsPaneli.SetActive(false);
                    }
                }
            }
            else if (gizlenenFpsPaneli.activeSelf)
            {
                gizlenenFpsPaneli.SetActive(false);
            }
        }
        else if (gizlenenFpsPaneli != null)
        {
            gizlenenFpsPaneli.SetActive(eskiFpsPaneliAktif);
            gizlenenFpsPaneli = null;
        }
    }
}
#endif
