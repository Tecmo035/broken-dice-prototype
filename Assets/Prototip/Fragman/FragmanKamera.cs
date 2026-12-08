#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fragman çekimleri için sinematik ortografik kamera yöneticisi.
/// Başlatıldığında <see cref="IsometricCamera"/> bileşenini devre dışı bırakıp ana kamerayı
/// yumuşak önceden tanımlı hareketlerle sürer; <see cref="Durdur"/> çağrıldığında eski
/// kamera durumunu ve <see cref="IsometricCamera.SnapToTarget"/> odağını geri yükler.
/// </summary>
public static class FragmanKamera
{
    /// <summary>Önceden tanımlı hareketlerin kolaylık (ease) eğrisi türü.</summary>
    public enum EaseTuru
    {
        YumusakGirisCikis,
        YumusakCikis,
        Dogrusal
    }

    public const string AdSiginakZar = "Sığınak: Tanrısal Zar'a yaklaş";
    public const string AdOdaGenisPlan = "Oda üstünden kayan geniş plan";
    public const string AdBossaYaklas = "Boss'a yaklaş";
    public const string AdOyuncuTakipYakin = "Oyuncuyu takip (yakın)";
    public const string AdKostumYakinPlan = "Kostüm yakın plan";

    private static readonly string[] TumAdlar =
    {
        AdSiginakZar,
        AdOdaGenisPlan,
        AdBossaYaklas,
        AdOyuncuTakipYakin,
        AdKostumYakinPlan
    };

    private static FragmanKameraYurutucu yurutucu;

    /// <summary>F1 menüsünde ve dış API'de kullanılabilen önceden tanımlı hareket adları.</summary>
    public static IReadOnlyList<string> HareketAdlari => TumAdlar;

    /// <summary>Sinematik kamera şu anda etkin mi?</summary>
    public static bool Aktif => yurutucu != null && yurutucu.Aktif;

    /// <summary>Etkin sinematik hareketin görünen adı (kapalıysa boş).</summary>
    public static string AktifHareketAdi => yurutucu != null && yurutucu.Aktif ? yurutucu.AktifAd : string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        yurutucu = null;
    }

    /// <summary>
    /// Verilen ada karşılık gelen sinematik kamera hareketini başlatır.
    /// Hem tam Türkçe adları (örn. "Boss'a yaklaş") hem de kısa takma adları
    /// ("tanrisal_zar", "oda_genis", "boss", "oyuncu_yakin", "kostum") kabul eder.
    /// </summary>
    public static bool Baslat(string ad, float sure = -1f, EaseTuru ease = EaseTuru.YumusakGirisCikis)
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[FragmanKamera] Sinematik kamera yalnızca Play modunda başlatılabilir.");
            return false;
        }

        if (!HareketCoz(ad, out FragmanKameraYurutucu.Mod mod, out string kanonikAd))
        {
            Debug.LogWarning("[FragmanKamera] Bilinmeyen kamera hareketi: '" + ad + "'.");
            return false;
        }

        FragmanKameraYurutucu r = YurutucuAl();
        if (r == null) return false;

        return r.Baslat(mod, kanonikAd, sure, ease);
    }

    /// <summary>Sinematik kamerayı bırakır ve normal <see cref="IsometricCamera"/> takibini geri yükler.</summary>
    public static void Durdur()
    {
        if (yurutucu != null) yurutucu.Durdur();
    }

    private static FragmanKameraYurutucu YurutucuAl()
    {
        if (yurutucu != null) return yurutucu;

        GameObject host = FragmanKontrol.HostAl();
        if (host == null) return null;

        yurutucu = host.GetComponent<FragmanKameraYurutucu>();
        if (yurutucu == null) yurutucu = host.AddComponent<FragmanKameraYurutucu>();
        return yurutucu;
    }

    private static bool HareketCoz(string ad, out FragmanKameraYurutucu.Mod mod, out string kanonikAd)
    {
        mod = FragmanKameraYurutucu.Mod.Yok;
        kanonikAd = string.Empty;
        if (string.IsNullOrWhiteSpace(ad)) return false;

        string temiz = Normalizasyon(ad);

        if (temiz.Contains("tanrisal") || temiz.Contains("siginak") || temiz.Contains("sunak") || temiz.Contains("altar"))
        {
            mod = FragmanKameraYurutucu.Mod.SiginakTanrisalZar;
            kanonikAd = AdSiginakZar;
            return true;
        }

        if (temiz.Contains("genis") || temiz.Contains("oda") || temiz.Contains("kay"))
        {
            mod = FragmanKameraYurutucu.Mod.OdaGenisPlan;
            kanonikAd = AdOdaGenisPlan;
            return true;
        }

        if (temiz.Contains("boss"))
        {
            mod = FragmanKameraYurutucu.Mod.BossaYaklas;
            kanonikAd = AdBossaYaklas;
            return true;
        }

        if (temiz.Contains("kostum") || temiz.Contains("costume"))
        {
            mod = FragmanKameraYurutucu.Mod.KostumYakinPlan;
            kanonikAd = AdKostumYakinPlan;
            return true;
        }

        if (temiz.Contains("oyuncu") || temiz.Contains("takip") || temiz.Contains("yakin") || temiz.Contains("follow"))
        {
            mod = FragmanKameraYurutucu.Mod.OyuncuTakipYakin;
            kanonikAd = AdOyuncuTakipYakin;
            return true;
        }

        return false;
    }

    private static string Normalizasyon(string metin)
    {
        return metin.Trim()
            .ToLowerInvariant()
            .Replace('ı', 'i')
            .Replace('ğ', 'g')
            .Replace('ü', 'u')
            .Replace('ş', 's')
            .Replace('ö', 'o')
            .Replace('ç', 'c');
    }
}

/// <summary>
/// <see cref="FragmanKamera"/> hareketlerini <c>LateUpdate</c> içinde yürüten yardımcı bileşen.
/// </summary>
public class FragmanKameraYurutucu : MonoBehaviour
{
    public enum Mod
    {
        Yok,
        SiginakTanrisalZar,
        OdaGenisPlan,
        BossaYaklas,
        OyuncuTakipYakin,
        KostumYakinPlan
    }

    private const float VarsayilanMesafe = 30f;

    private IsometricCamera isoKamera;
    private Camera anaKamera;
    private OnuKapatanSaydamlastirma onuKapatan;

    private bool aktif;
    private Mod aktifMod = Mod.Yok;
    private string aktifAd = string.Empty;

    private bool eskiDurumKaydedildi;
    private bool eskiIsoEtkin = true;
    private bool eskiOrtho = true;
    private float eskiOrthoBoyut = IsometricCamera.VarsayilanZoom;

    private Quaternion bakisDonusu = Quaternion.Euler(50f, 45f, 0f);
    private float kameraMesafesi = VarsayilanMesafe;

    private Vector3 baslangicOdak;
    private Vector3 hedefOdak;
    private Vector3 mevcutOdak;
    private Vector3 takipHizi;
    private float baslangicBoyut;
    private float hedefBoyut;
    private float toplamSure;
    private float gecenSure;
    private FragmanKamera.EaseTuru easeTuru;
    private Transform dinamikHedef;
    private Vector3 hedefOfset;

    public bool Aktif => aktif;
    public string AktifAd => aktifAd;

    public bool Baslat(Mod mod, string ad, float ozelSure, FragmanKamera.EaseTuru ease)
    {
        KameraReferanslariniCoz();
        if (anaKamera == null)
        {
            Debug.LogWarning("[FragmanKamera] Sahne kamerası bulunamadı.");
            return false;
        }

        bakisDonusu = isoKamera != null ? isoKamera.ViewRotation : anaKamera.transform.rotation;
        kameraMesafesi = VarsayilanMesafe;

        // Kamera ekran eksenleri (yatay kaydırma ve dolly yönleri için).
        Vector3 camSag = bakisDonusu * Vector3.right;
        camSag.y = 0f;
        camSag = camSag.sqrMagnitude > 0.001f ? camSag.normalized : Vector3.right;

        Vector3 camIleri = bakisDonusu * Vector3.forward;
        camIleri.y = 0f;
        camIleri = camIleri.sqrMagnitude > 0.001f ? camIleri.normalized : Vector3.forward;

        dinamikHedef = null;
        hedefOfset = Vector3.zero;
        takipHizi = Vector3.zero;
        easeTuru = ease;
        gecenSure = 0f;

        switch (mod)
        {
            case Mod.SiginakTanrisalZar:
            {
                Transform zar = TanrisalZarBul();
                if (zar == null)
                {
                    Debug.LogWarning("[FragmanKamera] Sığınak'ta Tanrısal Zar sunağı bulunamadı.");
                    return false;
                }

                hedefOdak = zar.position + Vector3.up * 1.0f;
                baslangicOdak = hedefOdak - camSag * 2.2f - camIleri * 2.6f;
                baslangicBoyut = 9.0f;
                hedefBoyut = 4.5f;
                toplamSure = ozelSure > 0.05f ? ozelSure : 6.0f;
                break;
            }

            case Mod.OdaGenisPlan:
            {
                Bounds sinir = AktifOdaSiniriBul();
                Vector3 merkez = new Vector3(sinir.center.x, 0.4f, sinir.center.z);
                float kayma = Mathf.Clamp(Mathf.Max(sinir.extents.x, sinir.extents.z) * 0.48f, 3.5f, 8.0f);

                baslangicOdak = merkez - camSag * kayma;
                hedefOdak = merkez + camSag * kayma;
                baslangicBoyut = 9.6f;
                hedefBoyut = 9.2f;
                toplamSure = ozelSure > 0.05f ? ozelSure : 7.0f;
                break;
            }

            case Mod.BossaYaklas:
            {
                Transform boss = BossBul();
                if (boss == null)
                {
                    Debug.LogWarning("[FragmanKamera] Aktif odada BossEnemy bulunamadı.");
                    return false;
                }

                dinamikHedef = boss;
                hedefOfset = Vector3.up * 1.1f;
                hedefOdak = boss.position + hedefOfset;
                baslangicOdak = hedefOdak - camIleri * 2.8f + camSag * 1.2f;
                baslangicBoyut = 8.0f;
                hedefBoyut = 4.5f;
                toplamSure = ozelSure > 0.05f ? ozelSure : 4.5f;
                break;
            }

            case Mod.OyuncuTakipYakin:
            {
                PlayerController oyuncu = FindFirstObjectByType<PlayerController>();
                if (oyuncu == null)
                {
                    Debug.LogWarning("[FragmanKamera] Sahnedeki oyuncu (PlayerController) bulunamadı.");
                    return false;
                }

                dinamikHedef = oyuncu.transform;
                hedefOfset = Vector3.up * 0.4f;
                baslangicOdak = MevcutKameraOdagiTahminEt(oyuncu.transform.position.y);
                hedefOdak = oyuncu.transform.position + hedefOfset;
                baslangicBoyut = anaKamera.orthographicSize;
                hedefBoyut = 4.2f;
                toplamSure = ozelSure > 0.05f ? ozelSure : 1.4f;
                break;
            }

            case Mod.KostumYakinPlan:
            {
                PlayerController oyuncu = FindFirstObjectByType<PlayerController>();
                if (oyuncu == null)
                {
                    Debug.LogWarning("[FragmanKamera] Sahnedeki oyuncu (PlayerController) bulunamadı.");
                    return false;
                }

                dinamikHedef = oyuncu.transform;
                hedefOfset = Vector3.up * 0.95f;
                baslangicOdak = MevcutKameraOdagiTahminEt(oyuncu.transform.position.y + 0.95f);
                hedefOdak = oyuncu.transform.position + hedefOfset;
                baslangicBoyut = Mathf.Min(anaKamera.orthographicSize, 5.6f);
                hedefBoyut = 2.4f;
                toplamSure = ozelSure > 0.05f ? ozelSure : 2.5f;
                break;
            }

            default:
                return false;
        }

        // Hedef başarıyla çözüldükten sonra eski kamera durumunu bir kez kaydet.
        if (!eskiDurumKaydedildi)
        {
            eskiIsoEtkin = isoKamera != null && isoKamera.enabled;
            eskiOrtho = anaKamera.orthographic;
            eskiOrthoBoyut = anaKamera.orthographicSize;
            eskiDurumKaydedildi = true;
        }

        if (isoKamera != null) isoKamera.enabled = false;

        aktif = true;
        aktifMod = mod;
        aktifAd = ad;
        mevcutOdak = baslangicOdak;

        KamerayaUygula(mevcutOdak, baslangicBoyut);
        return true;
    }

    public void Durdur()
    {
        if (!aktif && !eskiDurumKaydedildi) return;

        aktif = false;
        aktifMod = Mod.Yok;
        aktifAd = string.Empty;
        dinamikHedef = null;

        if (eskiDurumKaydedildi)
        {
            if (anaKamera != null)
            {
                anaKamera.orthographic = eskiOrtho;
                anaKamera.orthographicSize = eskiOrthoBoyut;
            }

            if (isoKamera != null)
            {
                isoKamera.enabled = eskiIsoEtkin;
                isoKamera.ApplySettings();
                isoKamera.SnapToTarget();
            }

            eskiDurumKaydedildi = false;
        }
    }

    private void OnDestroy()
    {
        Durdur();
    }

    private void LateUpdate()
    {
        if (!aktif) return;
        if (anaKamera == null)
        {
            Durdur();
            return;
        }

        // F1 menüsü gibi tam duraklatmalarda hareket donuk kalır; 0,5x ağır çekimde akıcı ilerler.
        float dt = GamePause.Paused ? 0f : Time.unscaledDeltaTime;
        gecenSure += dt;

        float t = toplamSure > 0.001f ? Mathf.Clamp01(gecenSure / toplamSure) : 1f;
        float e = EaseHesapla(t, easeTuru);

        if (aktifMod == Mod.OyuncuTakipYakin)
        {
            Vector3 istenen = dinamikHedef != null ? dinamikHedef.position + hedefOfset : hedefOdak;
            mevcutOdak = dt > 0.00001f
                ? Vector3.SmoothDamp(mevcutOdak, istenen, ref takipHizi, 0.20f, Mathf.Infinity, dt)
                : mevcutOdak;
            float boyut = Mathf.Lerp(baslangicBoyut, hedefBoyut, e);
            KamerayaUygula(mevcutOdak, boyut);
            return;
        }

        if (aktifMod == Mod.KostumYakinPlan)
        {
            Vector3 guncelHedef = dinamikHedef != null ? dinamikHedef.position + hedefOfset : hedefOdak;
            if (t < 1f)
            {
                mevcutOdak = Vector3.Lerp(baslangicOdak, guncelHedef, e);
            }
            else if (dt > 0.00001f)
            {
                mevcutOdak = Vector3.SmoothDamp(mevcutOdak, guncelHedef, ref takipHizi, 0.16f, Mathf.Infinity, dt);
            }
            float boyut = Mathf.Lerp(baslangicBoyut, hedefBoyut, e);
            KamerayaUygula(mevcutOdak, boyut);
            return;
        }

        if (aktifMod == Mod.BossaYaklas && dinamikHedef != null)
        {
            hedefOdak = dinamikHedef.position + hedefOfset;
        }

        mevcutOdak = Vector3.Lerp(baslangicOdak, hedefOdak, e);
        float mevcutBoyut = Mathf.Lerp(baslangicBoyut, hedefBoyut, e);
        KamerayaUygula(mevcutOdak, mevcutBoyut);
    }

    private void KamerayaUygula(Vector3 odak, float orthoBoyut)
    {
        if (anaKamera == null) return;

        Vector3 konum = odak - bakisDonusu * Vector3.forward * kameraMesafesi;
        anaKamera.transform.SetPositionAndRotation(konum, bakisDonusu);
        anaKamera.orthographic = true;
        anaKamera.orthographicSize = Mathf.Clamp(orthoBoyut, 1.2f, 22f);

        if (onuKapatan != null)
        {
            onuKapatan.HemenTara();
        }
    }

    private Vector3 MevcutKameraOdagiTahminEt(float zeminY)
    {
        Plane duzlem = new Plane(Vector3.up, new Vector3(0f, zeminY, 0f));
        Ray isin = new Ray(anaKamera.transform.position, anaKamera.transform.forward);
        if (duzlem.Raycast(isin, out float t) && t > 0f)
        {
            return isin.GetPoint(t);
        }

        return anaKamera.transform.position + anaKamera.transform.forward * kameraMesafesi;
    }

    private void KameraReferanslariniCoz()
    {
        if (isoKamera == null) isoKamera = FindFirstObjectByType<IsometricCamera>();
        if (anaKamera == null) anaKamera = isoKamera != null && isoKamera.Cam != null ? isoKamera.Cam : Camera.main;
        if (onuKapatan == null && anaKamera != null) onuKapatan = anaKamera.GetComponent<OnuKapatanSaydamlastirma>();
    }

    private static Transform TanrisalZarBul()
    {
        FragmentAltar sunak = FindFirstObjectByType<FragmentAltar>();
        if (sunak != null) return sunak.transform;

        string[] adayAdlar = { "TanrisalZarSunagi", "TanrisalZar", "TanrisalZar_Menu", "FragmentAltar" };
        for (int i = 0; i < adayAdlar.Length; i++)
        {
            GameObject go = GameObject.Find(adayAdlar[i]);
            if (go != null) return go.transform;
        }

        return null;
    }

    private Bounds AktifOdaSiniriBul()
    {
        DungeonManager zindan = FindFirstObjectByType<DungeonManager>();
        if (zindan != null && zindan.TryGetActiveBounds(out Bounds aktifSinir))
        {
            return aktifSinir;
        }

        if (isoKamera != null && isoKamera.RoomBounds.size.x > 0.1f && isoKamera.RoomBounds.size.z > 0.1f)
        {
            return isoKamera.RoomBounds;
        }

        PlayerController oyuncu = FindFirstObjectByType<PlayerController>();
        Vector3 merkez = oyuncu != null ? oyuncu.transform.position : Vector3.zero;
        return new Bounds(merkez, new Vector3(24f, 4f, 20f));
    }

    private static Transform BossBul()
    {
        if (BossEnemy.Active != null) return BossEnemy.Active.transform;

        BossEnemy sahneBoss = FindFirstObjectByType<BossEnemy>();
        if (sahneBoss != null) return sahneBoss.transform;

        for (int i = 0; i < EnemyHealth.All.Count; i++)
        {
            EnemyHealth e = EnemyHealth.All[i];
            if (e != null && e.IsAlive && e.IsBoss) return e.transform;
        }

        return null;
    }

    private static float EaseHesapla(float t, FragmanKamera.EaseTuru tur)
    {
        t = Mathf.Clamp01(t);
        switch (tur)
        {
            case FragmanKamera.EaseTuru.Dogrusal:
                return t;
            case FragmanKamera.EaseTuru.YumusakCikis:
                float inv = 1f - t;
                return 1f - inv * inv * inv;
            default:
                // Yumuşak kübik giriş-çıkış (sinematik dolly hissi).
                return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
        }
    }
}
#endif
