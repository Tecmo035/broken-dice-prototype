using System;
using UnityEngine;

/// <summary>
/// Çalışma zamanında koddan 16-bit PCM hassasiyetinde <see cref="AudioClip"/> üreten statik ses sentezleyici.
/// Sinüs, üçgen, testere ve gürültü osilatörleri; zarf (ADSR/üstel), alçak/yüksek/bant geçiren ve
/// formant benzeri filtreler ile kısa yankı (reverb-benzeri) gecikme hattı içerir.
/// Üretilen tüm klipler bellekte önbelleğe alınır; aynı ses için yeniden üretim yapılmaz.
/// </summary>
public static class SesSentezleyici
{
    private const int SfxOrnekHizi = 44100;
    private const int AmbiyansOrnekHizi = 22050;
    private const float IkiPi = Mathf.PI * 2f;

    private static AudioClip[] sfxOnbellek;
    private static AudioClip[] ambiyansOnbellek;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        sfxOnbellek = null;
        ambiyansOnbellek = null;
    }

    /// <summary>
    /// Verilen <see cref="SesId"/> için sentezlenmiş ses klibini döner (ilk çağrıda üretir, sonra önbellekten verir).
    /// İmza klipleri sahnede atanmamışsa yedek olarak da kullanılır.
    /// </summary>
    public static AudioClip SfxAl(SesId id)
    {
        int adet = AudioManager.SesIdSayisi;
        if (sfxOnbellek == null || sfxOnbellek.Length != adet)
        {
            sfxOnbellek = new AudioClip[adet];
        }

        int indeks = (int)id;
        if (indeks < 0 || indeks >= adet) return null;

        AudioClip mevcut = sfxOnbellek[indeks];
        if (mevcut != null) return mevcut;

        AudioClip uretilen = SfxUret(id);
        sfxOnbellek[indeks] = uretilen;
        return uretilen;
    }

    /// <summary>
    /// Verilen <see cref="AmbiyansTuru"/> için dikişsiz döngülü ambiyans klibini döner (önbellekli).
    /// </summary>
    public static AudioClip AmbiyansAl(AmbiyansTuru tur)
    {
        if (tur == AmbiyansTuru.Yok) return null;

        int adet = 4;
        if (ambiyansOnbellek == null || ambiyansOnbellek.Length != adet)
        {
            ambiyansOnbellek = new AudioClip[adet];
        }

        int indeks = (int)tur;
        if (indeks < 0 || indeks >= adet) return null;

        AudioClip mevcut = ambiyansOnbellek[indeks];
        if (mevcut != null) return mevcut;

        AudioClip uretilen = AmbiyansUret(tur);
        ambiyansOnbellek[indeks] = uretilen;
        return uretilen;
    }

    /// <summary>Önbellekteki çalışma zamanı üretilmiş tüm klipleri temizler.</summary>
    public static void OnbellegiTemizle()
    {
        if (sfxOnbellek != null)
        {
            for (int i = 0; i < sfxOnbellek.Length; i++)
            {
                if (sfxOnbellek[i] != null) UnityEngine.Object.Destroy(sfxOnbellek[i]);
                sfxOnbellek[i] = null;
            }
        }

        if (ambiyansOnbellek != null)
        {
            for (int i = 0; i < ambiyansOnbellek.Length; i++)
            {
                if (ambiyansOnbellek[i] != null) UnityEngine.Object.Destroy(ambiyansOnbellek[i]);
                ambiyansOnbellek[i] = null;
            }
        }
    }

    // =====================================================================
    // SFX Dağıtıcı
    // =====================================================================

    private static AudioClip SfxUret(SesId id)
    {
        switch (id)
        {
            case SesId.UiTiklama: return UretUiTiklama();
            case SesId.UiHover: return UretUiHover();
            case SesId.PanelAcilis: return UretPanelWhoosh(true);
            case SesId.PanelKapanis: return UretPanelWhoosh(false);
            case SesId.DashWhoosh: return UretDashWhoosh();
            case SesId.DusmanVurusu: return UretDusmanVurusu();
            case SesId.DusmanOlumu: return UretDusmanOlumu();
            case SesId.DusmanSaldiriUyari: return UretSaldiriUyari();
            case SesId.ZarDonus: return UretZarDonus();
            case SesId.ZarSonucTik: return UretZarSonucTik();
            case SesId.ZarCatlakToplama: return UretZarCatlakToplama();
            case SesId.OyuncuOlumu: return UretOyuncuOlumu();
            case SesId.SandikAcilis: return UretSandikAcilis();
            case SesId.KapiAcilis: return UretKapiAcilis();
            case SesId.LutufSecimi: return UretLutufSecimi();
            case SesId.SatinAlma: return UretSatinAlma();
            case SesId.BossSaldiri: return UretBossSaldiri();
            case SesId.KaderIsaretiParilti: return UretKaderIsaretiParilti();
            case SesId.NpcMirilti1: return UretNpcMirilti(0);
            case SesId.NpcMirilti2: return UretNpcMirilti(1);
            case SesId.NpcMirilti3: return UretNpcMirilti(2);
            case SesId.SunakParcaYerlesim: return UretSunakParcaYerlesim();

            // İmza klipleri atanmamışsa yedek sentezler devreye girer
            case SesId.ZarTikirti: return UretYedekZarTikirti();
            case SesId.ZarCatlama: return UretYedekZarCatlama();
            case SesId.Kritik: return UretYedekKritik();
            case SesId.Kombo: return UretYedekKombo();
            case SesId.KirintiToplama: return UretYedekKirintiToplama();
            case SesId.SiginagaDonus: return UretYedekSiginagaDonus();
            case SesId.BossGiris: return UretYedekBossGiris();

            default: return UretUiTiklama();
        }
    }

    private static AudioClip AmbiyansUret(AmbiyansTuru tur)
    {
        switch (tur)
        {
            case AmbiyansTuru.Siginak: return UretSiginakAmbiyansi();
            case AmbiyansTuru.Mahzen: return UretMahzenAmbiyansi();
            case AmbiyansTuru.CurukOrman: return UretYedekOrmanAmbiyansi();
            default: return null;
        }
    }

    // =====================================================================
    // UI ve Panel Sesleri
    // =====================================================================

    private static AudioClip UretUiTiklama()
    {
        const float sure = 0.055f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 101u;
        float faz = 0f;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float frekans = Mathf.Lerp(960f, 380f, Mathf.Clamp01(t / 0.032f));
            faz += IkiPi * frekans / SfxOrnekHizi;

            float env = Mathf.Exp(-t * 88f) * YumusakGiris(t, 0.0015f);
            float ton = Ucgen(faz) * 0.55f + Mathf.Sin(faz * 2.1f) * 0.22f;
            float gurultu = AlcapGecir(ref lp, Rastgele(ref tohum), 2600f, SfxOrnekHizi) * Mathf.Exp(-t * 170f) * 0.45f;
            veri[i] = (ton + gurultu) * env * 0.72f;
        }

        return KlipOlustur("Sentez_UiTiklama", veri, SfxOrnekHizi);
    }

    private static AudioClip UretUiHover()
    {
        const float sure = 0.035f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float frekans = Mathf.Lerp(1080f, 1340f, t / sure);
            faz += IkiPi * frekans / SfxOrnekHizi;
            float env = YumusakGiris(t, 0.003f) * Mathf.Exp(-t * 120f);
            veri[i] = Mathf.Sin(faz) * env * 0.38f;
        }

        return KlipOlustur("Sentez_UiHover", veri, SfxOrnekHizi);
    }

    private static AudioClip UretPanelWhoosh(bool acilis)
    {
        float sure = acilis ? 0.20f : 0.17f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = acilis ? 202u : 203u;
        float lp = 0f;
        float hp = 0f;
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;
            float kesim = acilis
                ? Mathf.Lerp(320f, 1650f, norm)
                : Mathf.Lerp(1550f, 260f, norm);

            float ham = Rastgele(ref tohum);
            float suzulmus = AlcapGecir(ref lp, ham, kesim, SfxOrnekHizi);
            float bant = suzulmus - AlcapGecir(ref hp, suzulmus, 140f, SfxOrnekHizi);

            float tonFrekans = acilis ? Mathf.Lerp(190f, 360f, norm) : Mathf.Lerp(320f, 160f, norm);
            faz += IkiPi * tonFrekans / SfxOrnekHizi;
            float env = Mathf.Sin(norm * Mathf.PI) * YumusakGiris(t, 0.015f);

            veri[i] = (bant * 0.55f + Mathf.Sin(faz) * 0.18f) * env * 0.65f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.028f, 0.20f);
        return KlipOlustur(acilis ? "Sentez_PanelAcilis" : "Sentez_PanelKapanis", veri, SfxOrnekHizi);
    }

    // =====================================================================
    // Hareket ve Savaş Sesleri
    // =====================================================================

    private static AudioClip UretDashWhoosh()
    {
        const float sure = 0.21f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 303u;
        float lp = 0f;
        float hp = 0f;
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;
            float kesim = Mathf.Lerp(2200f, 340f, norm * norm);
            float ham = Rastgele(ref tohum);
            float bant = AlcapGecir(ref lp, ham, kesim, SfxOrnekHizi);
            bant -= AlcapGecir(ref hp, bant, 180f, SfxOrnekHizi);

            float subFrek = Mathf.Lerp(170f, 62f, norm);
            faz += IkiPi * subFrek / SfxOrnekHizi;
            float env = YumusakGiris(t, 0.012f) * Mathf.Pow(1f - norm, 1.35f);

            veri[i] = (bant * 0.85f + Mathf.Sin(faz) * 0.30f) * env * 0.80f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.022f, 0.16f);
        return KlipOlustur("Sentez_DashWhoosh", veri, SfxOrnekHizi);
    }

    private static AudioClip UretDusmanVurusu()
    {
        const float sure = 0.17f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 404u;
        float lp = 0f;
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float frek = Mathf.Lerp(185f, 50f, Mathf.Clamp01(t / 0.09f));
            faz += IkiPi * frek / SfxOrnekHizi;

            float darbeEnv = YumusakGiris(t, 0.002f) * Mathf.Exp(-t * 28f);
            float vucut = Mathf.Sin(faz) * 0.72f + Ucgen(faz * 1.5f) * 0.28f;
            float citirti = AlcapGecir(ref lp, Rastgele(ref tohum), 1400f, SfxOrnekHizi) * Mathf.Exp(-t * 68f) * 0.55f;

            veri[i] = (float)Math.Tanh((vucut * darbeEnv + citirti) * 1.45f) * 0.78f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.031f, 0.18f);
        return KlipOlustur("Sentez_DusmanVurusu", veri, SfxOrnekHizi);
    }

    private static AudioClip UretDusmanOlumu()
    {
        const float sure = 0.36f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 505u;
        float lp = 0f;
        float faz1 = 0f;
        float faz2 = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;
            float frek = Mathf.Lerp(240f, 48f, norm);
            faz1 += IkiPi * frek / SfxOrnekHizi;
            faz2 += IkiPi * (frek * 1.49f) / SfxOrnekHizi;

            float tonEnv = YumusakGiris(t, 0.004f) * Mathf.Exp(-t * 10.5f);
            float ton = (Ucgen(faz1) * 0.60f + Mathf.Sin(faz2) * 0.30f) * tonEnv;

            float kesim = Mathf.Lerp(2100f, 420f, norm);
            float dagilma = AlcapGecir(ref lp, Rastgele(ref tohum), kesim, SfxOrnekHizi) * Mathf.Exp(-t * 14f) * 0.52f;

            veri[i] = (ton + dagilma) * 0.80f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.042f, 0.26f);
        return KlipOlustur("Sentez_DusmanOlumu", veri, SfxOrnekHizi);
    }

    private static AudioClip UretSaldiriUyari()
    {
        const float sure = 0.19f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;
            float frek = Mathf.Lerp(430f, 920f, norm * norm);
            faz += IkiPi * frek / SfxOrnekHizi;

            float env = YumusakGiris(t, 0.008f) * YumusakCikis(t, sure, 0.045f);
            float dalga = Mathf.Sin(faz) * 0.68f + Ucgen(faz * 2f) * 0.22f;
            veri[i] = dalga * env * 0.56f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.025f, 0.15f);
        return KlipOlustur("Sentez_DusmanSaldiriUyari", veri, SfxOrnekHizi);
    }

    // =====================================================================
    // Zar Sesleri
    // =====================================================================

    private static AudioClip UretZarDonus()
    {
        const float sure = 0.15f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 606u;
        float lp = 0f;
        float hp = 0f;
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;

            // Hafif hava whoosh'u + iki küçük kemik tıkırtısı
            float gurultu = AlcapGecir(ref lp, Rastgele(ref tohum), 1900f, SfxOrnekHizi);
            gurultu -= AlcapGecir(ref hp, gurultu, 360f, SfxOrnekHizi);
            float whoosh = gurultu * Mathf.Sin(norm * Mathf.PI) * 0.32f;

            float tik1 = t >= 0.015f ? Mathf.Exp(-(t - 0.015f) * 145f) : 0f;
            float tik2 = t >= 0.075f ? Mathf.Exp(-(t - 0.075f) * 155f) : 0f;
            faz += IkiPi * 1120f / SfxOrnekHizi;
            float tikSesi = (Mathf.Sin(faz) * 0.65f + Ucgen(faz * 1.62f) * 0.35f) * (tik1 + tik2 * 0.85f) * 0.48f;

            veri[i] = (whoosh + tikSesi) * 0.72f;
        }

        return KlipOlustur("Sentez_ZarDonus", veri, SfxOrnekHizi);
    }

    private static AudioClip UretZarSonucTik()
    {
        const float sure = 0.10f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 707u;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float env = YumusakGiris(t, 0.0012f) * Mathf.Exp(-t * 58f);
            float kemik = Mathf.Sin(IkiPi * 1380f * t) * 0.55f
                        + Mathf.Sin(IkiPi * 640f * t) * 0.45f
                        + Ucgen(IkiPi * 2120f * t) * 0.20f;
            float darbe = AlcapGecir(ref lp, Rastgele(ref tohum), 3400f, SfxOrnekHizi) * Mathf.Exp(-t * 190f) * 0.45f;

            veri[i] = (kemik * env + darbe) * 0.72f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.019f, 0.18f);
        return KlipOlustur("Sentez_ZarSonucTik", veri, SfxOrnekHizi);
    }

    private static AudioClip UretZarCatlakToplama()
    {
        const float sure = 0.28f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        float[] notalar = { 587.33f, 880f, 1174.66f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float toplam = 0f;
            for (int k = 0; k < notalar.Length; k++)
            {
                float bas = k * 0.045f;
                if (t < bas) continue;
                float lt = t - bas;
                float env = YumusakGiris(lt, 0.004f) * Mathf.Exp(-lt * 14f);
                toplam += (Mathf.Sin(IkiPi * notalar[k] * lt) * 0.7f + Ucgen(IkiPi * notalar[k] * 2f * lt) * 0.2f) * env;
            }
            veri[i] = toplam * 0.38f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.036f, 0.28f);
        return KlipOlustur("Sentez_ZarCatlakToplama", veri, SfxOrnekHizi);
    }

    // =====================================================================
    // Oyun Akışı, Ödül, Çevre ve Boss Sesleri
    // =====================================================================

    private static AudioClip UretOyuncuOlumu()
    {
        const float sure = 1.05f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 808u;
        float lp = 0f;
        float faz = 0f;

        // Kırılma parçacık anları (saniye)
        float[] kirilmaAnlari = { 0.02f, 0.07f, 0.14f, 0.22f, 0.31f, 0.42f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;

            // Alçalan derin boom
            float boomFrek = Mathf.Lerp(135f, 30f, Mathf.Pow(norm, 0.65f));
            faz += IkiPi * boomFrek / SfxOrnekHizi;
            float boomEnv = YumusakGiris(t, 0.006f) * Mathf.Exp(-t * 3.1f);
            float boom = (Mathf.Sin(faz) * 0.78f + Ucgen(faz * 0.5f) * 0.28f) * boomEnv;

            // Çoklu zar kırılma çatırtıları
            float kirilma = 0f;
            float gurultu = AlcapGecir(ref lp, Rastgele(ref tohum), 3800f, SfxOrnekHizi);
            for (int k = 0; k < kirilmaAnlari.Length; k++)
            {
                float lt = t - kirilmaAnlari[k];
                if (lt < 0f || lt > 0.18f) continue;
                float kEnv = Mathf.Exp(-lt * 46f);
                float cinlama = Mathf.Sin(IkiPi * (1450f + k * 270f) * lt) * 0.35f;
                kirilma += (gurultu * 0.65f + cinlama) * kEnv * 0.38f;
            }

            veri[i] = (float)Math.Tanh((boom + kirilma) * 1.25f) * 0.85f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.068f, 0.38f);
        return KlipOlustur("Sentez_OyuncuOlumu", veri, SfxOrnekHizi);
    }

    private static AudioClip UretSandikAcilis()
    {
        const float sure = 0.72f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        // Parıltılı yükselen D majör arpej (D5, F#5, A5, D6, F#6)
        float[] notalar = { 587.33f, 739.99f, 880f, 1174.66f, 1479.98f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float toplam = 0f;

            for (int k = 0; k < notalar.Length; k++)
            {
                float bas = k * 0.072f;
                if (t < bas) continue;
                float lt = t - bas;
                float env = YumusakGiris(lt, 0.006f) * Mathf.Exp(-lt * 6.5f);
                float f = notalar[k];
                float ton = Mathf.Sin(IkiPi * f * lt) * 0.68f
                          + Ucgen(IkiPi * f * 2f * lt) * 0.22f
                          + Mathf.Sin(IkiPi * f * 3f * lt) * 0.10f;
                toplam += ton * env;
            }

            veri[i] = toplam * 0.30f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.055f, 0.36f);
        return KlipOlustur("Sentez_SandikAcilis", veri, SfxOrnekHizi);
    }

    private static AudioClip UretKapiAcilis()
    {
        const float sure = 0.78f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 909u;
        float lp1 = 0f;
        float lp2 = 0f;
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;
            float env = YumusakGiris(t, 0.045f) * YumusakCikis(t, sure, 0.16f);

            // Taş sürtünmesi: yavaş modüle edilen koyu gürültü + derin kaya uğultusu
            float lfo = 0.72f + 0.28f * Mathf.Sin(IkiPi * 7.5f * t);
            float ham = Rastgele(ref tohum);
            float tas = AlcapGecir(ref lp1, ham, Mathf.Lerp(420f, 760f, Mathf.Sin(norm * Mathf.PI)), SfxOrnekHizi);
            float kum = AlcapGecir(ref lp2, ham, 1500f, SfxOrnekHizi) * 0.22f;

            faz += IkiPi * Mathf.Lerp(64f, 88f, norm) / SfxOrnekHizi;
            float ugultu = (Mathf.Sin(faz) * 0.6f + Ucgen(faz * 0.75f) * 0.4f) * 0.42f;

            // Sonda yerine oturma tok sesi
            float oturma = t > 0.58f
                ? Mathf.Sin(IkiPi * 74f * (t - 0.58f)) * Mathf.Exp(-(t - 0.58f) * 26f) * 0.55f
                : 0f;

            veri[i] = (float)Math.Tanh(((tas * 0.85f + kum) * lfo + ugultu) * env + oturma) * 0.82f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.052f, 0.30f);
        return KlipOlustur("Sentez_KapiAcilis", veri, SfxOrnekHizi);
    }

    private static AudioClip UretLutufSecimi()
    {
        const float sure = 0.65f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        // Sıcak altın akor (C4, E4, G4, B4, D5)
        float[] notalar = { 261.63f, 329.63f, 392.00f, 493.88f, 587.33f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float toplam = 0f;

            for (int k = 0; k < notalar.Length; k++)
            {
                float bas = k * 0.022f;
                if (t < bas) continue;
                float lt = t - bas;
                float env = YumusakGiris(lt, 0.025f) * Mathf.Exp(-lt * 4.8f);
                float f = notalar[k];
                toplam += (Mathf.Sin(IkiPi * f * lt) * 0.72f + Ucgen(IkiPi * f * lt) * 0.28f) * env;
            }

            veri[i] = toplam * 0.25f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.062f, 0.38f);
        return KlipOlustur("Sentez_LutufSecimi", veri, SfxOrnekHizi);
    }

    private static AudioClip UretSatinAlma()
    {
        const float sure = 0.38f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        // İki ardışık madeni para tıngırtısı
        float[] anlar = { 0.0f, 0.085f };
        float[] tabanlar = { 2380f, 2980f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float toplam = 0f;

            for (int k = 0; k < anlar.Length; k++)
            {
                float lt = t - anlar[k];
                if (lt < 0f) continue;
                float f = tabanlar[k];
                float env = YumusakGiris(lt, 0.0015f) * Mathf.Exp(-lt * 16f);
                float metal = Mathf.Sin(IkiPi * f * lt) * 0.55f
                            + Mathf.Sin(IkiPi * f * 1.37f * lt) * 0.28f
                            + Mathf.Sin(IkiPi * f * 2.19f * lt) * 0.17f;
                toplam += metal * env;
            }

            veri[i] = toplam * 0.55f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.032f, 0.24f);
        return KlipOlustur("Sentez_SatinAlma", veri, SfxOrnekHizi);
    }

    private static AudioClip UretBossSaldiri()
    {
        const float sure = 0.46f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 1010u;
        float lp = 0f;
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;
            float frek = Mathf.Lerp(105f, 32f, Mathf.Pow(norm, 0.6f));
            faz += IkiPi * frek / SfxOrnekHizi;

            float env = YumusakGiris(t, 0.004f) * Mathf.Exp(-t * 6.8f);
            float bas = (Mathf.Sin(faz) * 0.75f + Ucgen(faz * 1.5f) * 0.25f) * env;
            float gurultu = AlcapGecir(ref lp, Rastgele(ref tohum), Mathf.Lerp(950f, 220f, norm), SfxOrnekHizi)
                          * Mathf.Exp(-t * 9.5f) * 0.55f;

            veri[i] = (float)Math.Tanh((bas + gurultu) * 1.55f) * 0.88f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.058f, 0.34f);
        return KlipOlustur("Sentez_BossSaldiri", veri, SfxOrnekHizi);
    }

    private static AudioClip UretKaderIsaretiParilti()
    {
        const float sure = 0.48f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        float[] harmonikler = { 880f, 1318.51f, 1760f, 2637.02f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float toplam = 0f;
            for (int k = 0; k < harmonikler.Length; k++)
            {
                float lt = t - k * 0.025f;
                if (lt < 0f) continue;
                float env = YumusakGiris(lt, 0.008f) * Mathf.Exp(-lt * (7.5f + k * 1.8f));
                toplam += Mathf.Sin(IkiPi * harmonikler[k] * lt) * env * (0.42f / (1f + k * 0.45f));
            }
            veri[i] = toplam * 0.70f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.048f, 0.35f);
        return KlipOlustur("Sentez_KaderIsaretiParilti", veri, SfxOrnekHizi);
    }

    private static AudioClip UretSunakParcaYerlesim()
    {
        const float sure = 0.95f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        float fazBas = 0f;
        float[] akor = { 293.66f, 440f, 587.33f, 880f, 1174.66f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float basFrek = Mathf.Lerp(118f, 58.7f, Mathf.Clamp01(t / 0.35f));
            fazBas += IkiPi * basFrek / SfxOrnekHizi;
            float bas = Mathf.Sin(fazBas) * YumusakGiris(t, 0.005f) * Mathf.Exp(-t * 4.2f) * 0.55f;

            float parilti = 0f;
            for (int k = 0; k < akor.Length; k++)
            {
                float lt = t - k * 0.035f;
                if (lt < 0f) continue;
                float env = YumusakGiris(lt, 0.012f) * Mathf.Exp(-lt * 3.8f);
                parilti += (Mathf.Sin(IkiPi * akor[k] * lt) * 0.7f + Ucgen(IkiPi * akor[k] * 2f * lt) * 0.2f) * env;
            }

            veri[i] = (float)Math.Tanh((bas + parilti * 0.26f) * 1.15f) * 0.84f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.075f, 0.42f);
        return KlipOlustur("Sentez_SunakParcaYerlesim", veri, SfxOrnekHizi);
    }

    // =====================================================================
    // NPC Mırıltı (3 Formant-Benzeri Varyasyon)
    // =====================================================================

    private static AudioClip UretNpcMirilti(int varyasyon)
    {
        float sure = varyasyon == 2 ? 0.24f : 0.18f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = (uint)(1200 + varyasyon * 37);

        // İki rezonanslı formant süzgeci (sesli harf rengi için F1 ve F2)
        float f1 = varyasyon == 0 ? 480f : (varyasyon == 1 ? 610f : 520f);
        float f2 = varyasyon == 0 ? 1150f : (varyasyon == 1 ? 1480f : 1280f);
        BiquadDurum bq1 = BiquadBantGeciren(f1, 4.5f, SfxOrnekHizi);
        BiquadDurum bq2 = BiquadBantGeciren(f2, 5.5f, SfxOrnekHizi);

        float faz = 0f;
        float nefesLp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;

            // Varyasyona göre hece tonlaması: 0 = yükselen, 1 = alçalan, 2 = çift heceli mırıltı
            float temelFrek;
            float heceZarf;
            if (varyasyon == 0)
            {
                temelFrek = Mathf.Lerp(155f, 198f, norm);
                heceZarf = Mathf.Sin(norm * Mathf.PI);
            }
            else if (varyasyon == 1)
            {
                temelFrek = Mathf.Lerp(192f, 142f, norm);
                heceZarf = Mathf.Sin(norm * Mathf.PI);
            }
            else
            {
                temelFrek = norm < 0.45f
                    ? Mathf.Lerp(162f, 186f, norm / 0.45f)
                    : Mathf.Lerp(178f, 148f, (norm - 0.45f) / 0.55f);
                float h1 = norm < 0.44f ? Mathf.Sin((norm / 0.44f) * Mathf.PI) : 0f;
                float h2 = norm > 0.48f ? Mathf.Sin(((norm - 0.48f) / 0.52f) * Mathf.PI) : 0f;
                heceZarf = Mathf.Max(h1, h2 * 0.92f);
            }

            // Hafif vibrato + gırtlak harmonikleri (zengin testere/üçgen karışımı)
            temelFrek += Mathf.Sin(IkiPi * 6.5f * t) * 3.5f;
            faz += IkiPi * temelFrek / SfxOrnekHizi;
            float kaynak = Testere(faz) * 0.55f + Ucgen(faz) * 0.35f + Mathf.Sin(faz) * 0.15f;
            float nefes = AlcapGecir(ref nefesLp, Rastgele(ref tohum), 1600f, SfxOrnekHizi) * 0.10f;

            float giris = kaynak + nefes;
            float formant = BiquadIsle(ref bq1, giris) * 1.65f + BiquadIsle(ref bq2, giris) * 0.95f;
            float env = YumusakGiris(t, 0.014f) * YumusakCikis(t, sure, 0.032f) * heceZarf;

            veri[i] = (float)Math.Tanh(formant * env * 1.35f) * 0.72f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.024f, 0.14f);
        return KlipOlustur("Sentez_NpcMirilti_" + (varyasyon + 1), veri, SfxOrnekHizi);
    }

    // =====================================================================
    // Dikişsiz Döngülü Ambiyanslar (~8 sn, sonu başa crossfade)
    // =====================================================================

    private static AudioClip UretMahzenAmbiyansi()
    {
        const float donguSure = 8f;
        const float gecisSure = 0.8f;
        int donguOrnek = OrnekSayisi(donguSure, AmbiyansOrnekHizi);
        int gecisOrnek = OrnekSayisi(gecisSure, AmbiyansOrnekHizi);
        int toplamOrnek = donguOrnek + gecisOrnek;
        float[] ham = new float[toplamOrnek];

        uint tohum = 2026u;
        float lpHava = 0f;
        float lpDerin = 0f;

        // Seyrek su damlalarının zamanları ve perdeleri (geçiş bölgesinden uzak seçilir)
        float[] damlaAnlari = { 1.15f, 2.85f, 4.70f, 6.25f };
        float[] damlaFrek = { 980f, 1240f, 860f, 1120f };

        for (int i = 0; i < toplamOrnek; i++)
        {
            float t = (float)i / AmbiyansOrnekHizi;

            // Tam döngü katı frekanslar (8 sn'de tam sayı periyot -> sıfır faz atlaması)
            float lfo = 0.82f + 0.18f * Mathf.Sin(IkiPi * 0.25f * t);
            float ugultu = (Mathf.Sin(IkiPi * 52f * t) * 0.45f
                          + Mathf.Sin(IkiPi * 78f * t) * 0.26f
                          + Ucgen(IkiPi * 39f * t) * 0.22f) * 0.17f * lfo;

            float g = Rastgele(ref tohum);
            float derinHava = AlcapGecir(ref lpDerin, g, 160f, AmbiyansOrnekHizi) * 0.36f;
            float serinRuzgar = AlcapGecir(ref lpHava, g, 420f, AmbiyansOrnekHizi) * 0.08f
                              * (0.6f + 0.4f * Mathf.Sin(IkiPi * 0.125f * t));

            // Seyrek yankılı su damlaları (hızlı yükselen sinüs damla sesi)
            float damlalar = 0f;
            for (int d = 0; d < damlaAnlari.Length; d++)
            {
                float lt = t - damlaAnlari[d];
                if (lt < 0f || lt > 0.14f) continue;
                float dEnv = YumusakGiris(lt, 0.003f) * Mathf.Exp(-lt * 34f);
                float dFrek = damlaFrek[d] * (1f + lt * 5.2f);
                damlalar += Mathf.Sin(IkiPi * dFrek * lt) * dEnv * 0.24f;
            }

            ham[i] = ugultu + derinHava + serinRuzgar + damlalar;
        }

        KisaYankiUygula(ham, AmbiyansOrnekHizi, 0.14f, 0.34f);
        float[] dongu = DikissizDonguyeCevir(ham, donguOrnek, gecisOrnek);
        return KlipOlustur("Sentez_AmbiyansMahzen", dongu, AmbiyansOrnekHizi);
    }

    private static AudioClip UretSiginakAmbiyansi()
    {
        const float donguSure = 8f;
        const float gecisSure = 0.8f;
        int donguOrnek = OrnekSayisi(donguSure, AmbiyansOrnekHizi);
        int gecisOrnek = OrnekSayisi(gecisSure, AmbiyansOrnekHizi);
        int toplamOrnek = donguOrnek + gecisOrnek;
        float[] ham = new float[toplamOrnek];

        uint tohum = 3037u;
        float lpAtes = 0f;
        float lpCitirti = 0f;
        float hpCitirti = 0f;
        float citirtiZarf = 0f;

        for (int i = 0; i < toplamOrnek; i++)
        {
            float t = (float)i / AmbiyansOrnekHizi;

            // Sıcak Sığınak uğultusu (tam 8 sn periyotlu sıcak beşli harmonikler)
            float nefes = 0.85f + 0.15f * Mathf.Sin(IkiPi * 0.25f * t);
            float sicakPed = (Mathf.Sin(IkiPi * 82f * t) * 0.44f
                            + Mathf.Sin(IkiPi * 123f * t) * 0.30f
                            + Mathf.Sin(IkiPi * 164f * t) * 0.14f) * 0.16f * nefes;

            float g = Rastgele(ref tohum);
            float ocakUgultu = AlcapGecir(ref lpAtes, g, 240f, AmbiyansOrnekHizi) * 0.30f;

            // Rastgele kıvılcım/ateş çıtırtısı
            float zar = (Rastgele(ref tohum) + 1f) * 0.5f;
            if (zar > 0.99925f)
            {
                citirtiZarf = 0.55f + (zar - 0.99925f) * 600f;
                if (citirtiZarf > 1f) citirtiZarf = 1f;
            }
            citirtiZarf *= 0.986f;

            float hamCit = AlcapGecir(ref lpCitirti, Rastgele(ref tohum), 4800f, AmbiyansOrnekHizi);
            float bantCit = hamCit - AlcapGecir(ref hpCitirti, hamCit, 950f, AmbiyansOrnekHizi);
            float citirti = bantCit * citirtiZarf * 0.42f;

            ham[i] = sicakPed + ocakUgultu + citirti;
        }

        KisaYankiUygula(ham, AmbiyansOrnekHizi, 0.085f, 0.22f);
        float[] dongu = DikissizDonguyeCevir(ham, donguOrnek, gecisOrnek);
        return KlipOlustur("Sentez_AmbiyansSiginak", dongu, AmbiyansOrnekHizi);
    }

    // =====================================================================
    // İmza Klipleri İçin Yedek Sentezler (Inspector Ataması Boşsa)
    // =====================================================================

    private static AudioClip UretYedekZarTikirti()
    {
        const float sure = 0.22f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 4101u;
        float lp = 0f;
        float[] anlar = { 0f, 0.048f, 0.105f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float toplam = 0f;
            float g = AlcapGecir(ref lp, Rastgele(ref tohum), 2800f, SfxOrnekHizi);
            for (int k = 0; k < anlar.Length; k++)
            {
                float lt = t - anlar[k];
                if (lt < 0f) continue;
                float f = 1050f + k * 210f;
                float env = YumusakGiris(lt, 0.001f) * Mathf.Exp(-lt * 110f);
                toplam += (Mathf.Sin(IkiPi * f * lt) * 0.55f + g * 0.45f) * env;
            }
            veri[i] = toplam * 0.72f;
        }

        return KlipOlustur("Sentez_YedekZarTikirti", veri, SfxOrnekHizi);
    }

    private static AudioClip UretYedekZarCatlama()
    {
        const float sure = 0.34f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 4102u;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float g = AlcapGecir(ref lp, Rastgele(ref tohum), 4200f, SfxOrnekHizi);
            float cat1 = Mathf.Exp(-t * 48f);
            float cat2 = t > 0.045f ? Mathf.Exp(-(t - 0.045f) * 32f) : 0f;
            float cam = Mathf.Sin(IkiPi * 1950f * t) * 0.30f + Mathf.Sin(IkiPi * 2840f * t) * 0.22f;
            veri[i] = (float)Math.Tanh((g * 0.85f + cam) * (cat1 + cat2 * 0.7f) * 1.4f) * 0.82f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.036f, 0.25f);
        return KlipOlustur("Sentez_YedekZarCatlama", veri, SfxOrnekHizi);
    }

    private static AudioClip UretYedekKritik()
    {
        const float sure = 0.44f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            faz += IkiPi * Mathf.Lerp(260f, 65f, Mathf.Clamp01(t / 0.18f)) / SfxOrnekHizi;
            float darbe = Mathf.Sin(faz) * Mathf.Exp(-t * 14f) * 0.65f;
            float altin = (Mathf.Sin(IkiPi * 880f * t) + Mathf.Sin(IkiPi * 1320f * t) * 0.6f)
                        * YumusakGiris(t, 0.004f) * Mathf.Exp(-t * 8f) * 0.35f;
            veri[i] = (float)Math.Tanh((darbe + altin) * 1.35f) * 0.84f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.048f, 0.32f);
        return KlipOlustur("Sentez_YedekKritik", veri, SfxOrnekHizi);
    }

    private static AudioClip UretYedekKombo()
    {
        const float sure = 0.42f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        float[] notalar = { 523.25f, 659.25f, 783.99f, 1046.5f };

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float toplam = 0f;
            for (int k = 0; k < notalar.Length; k++)
            {
                float lt = t - k * 0.045f;
                if (lt < 0f) continue;
                toplam += Mathf.Sin(IkiPi * notalar[k] * lt) * YumusakGiris(lt, 0.004f) * Mathf.Exp(-lt * 10f);
            }
            veri[i] = toplam * 0.35f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.040f, 0.28f);
        return KlipOlustur("Sentez_YedekKombo", veri, SfxOrnekHizi);
    }

    private static AudioClip UretYedekKirintiToplama()
    {
        const float sure = 0.22f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float env = YumusakGiris(t, 0.002f) * Mathf.Exp(-t * 18f);
            veri[i] = (Mathf.Sin(IkiPi * 1567.98f * t) * 0.6f + Mathf.Sin(IkiPi * 2349.32f * t) * 0.35f) * env * 0.60f;
        }

        return KlipOlustur("Sentez_YedekKirintiToplama", veri, SfxOrnekHizi);
    }

    private static AudioClip UretYedekSiginagaDonus()
    {
        const float sure = 0.90f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        uint tohum = 4106u;
        float lp = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;
            float env = Mathf.Sin(norm * Mathf.PI);
            float ruzgar = AlcapGecir(ref lp, Rastgele(ref tohum), Mathf.Lerp(280f, 1200f, env), SfxOrnekHizi) * 0.40f;
            float koro = (Mathf.Sin(IkiPi * 220f * t) * 0.4f + Mathf.Sin(IkiPi * 330f * t) * 0.3f) * 0.35f;
            veri[i] = (ruzgar + koro) * env * 0.75f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.070f, 0.36f);
        return KlipOlustur("Sentez_YedekSiginagaDonus", veri, SfxOrnekHizi);
    }

    private static AudioClip UretYedekBossGiris()
    {
        const float sure = 1.10f;
        int n = OrnekSayisi(sure, SfxOrnekHizi);
        float[] veri = new float[n];
        float faz = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SfxOrnekHizi;
            float norm = t / sure;
            faz += IkiPi * Mathf.Lerp(82f, 44f, norm) / SfxOrnekHizi;
            float env = YumusakGiris(t, 0.03f) * Mathf.Exp(-t * 2.2f);
            float boru = (Testere(faz) * 0.45f + Mathf.Sin(faz) * 0.55f + Mathf.Sin(faz * 1.5f) * 0.25f) * env;
            veri[i] = (float)Math.Tanh(boru * 1.3f) * 0.84f;
        }

        KisaYankiUygula(veri, SfxOrnekHizi, 0.085f, 0.40f);
        return KlipOlustur("Sentez_YedekBossGiris", veri, SfxOrnekHizi);
    }

    private static AudioClip UretYedekOrmanAmbiyansi()
    {
        const float donguSure = 6f;
        const float gecisSure = 0.6f;
        int donguOrnek = OrnekSayisi(donguSure, AmbiyansOrnekHizi);
        int gecisOrnek = OrnekSayisi(gecisSure, AmbiyansOrnekHizi);
        int toplamOrnek = donguOrnek + gecisOrnek;
        float[] ham = new float[toplamOrnek];
        uint tohum = 4108u;
        float lp = 0f;

        for (int i = 0; i < toplamOrnek; i++)
        {
            float t = (float)i / AmbiyansOrnekHizi;
            float lfo = 0.65f + 0.35f * Mathf.Sin(IkiPi * (1f / 3f) * t);
            float yaprak = AlcapGecir(ref lp, Rastgele(ref tohum), 650f * lfo + 250f, AmbiyansOrnekHizi) * 0.25f;
            float ugultu = Mathf.Sin(IkiPi * 64f * t) * 0.08f;
            ham[i] = yaprak + ugultu;
        }

        float[] dongu = DikissizDonguyeCevir(ham, donguOrnek, gecisOrnek);
        return KlipOlustur("Sentez_YedekAmbiyansOrman", dongu, AmbiyansOrnekHizi);
    }

    // =====================================================================
    // DSP Yardımcıları (Osilatör, Filtre, Yankı, 16-bit PCM Kuantalama)
    // =====================================================================

    private struct BiquadDurum
    {
        public float B0, B1, B2, A1, A2;
        public float X1, X2, Y1, Y2;
    }

    private static BiquadDurum BiquadBantGeciren(float merkezFrekans, float q, int ornekHizi)
    {
        float w0 = IkiPi * Mathf.Clamp(merkezFrekans, 40f, ornekHizi * 0.45f) / ornekHizi;
        float alpha = Mathf.Sin(w0) / (2f * Mathf.Max(0.2f, q));
        float a0 = 1f + alpha;

        return new BiquadDurum
        {
            B0 = alpha / a0,
            B1 = 0f,
            B2 = -alpha / a0,
            A1 = (-2f * Mathf.Cos(w0)) / a0,
            A2 = (1f - alpha) / a0
        };
    }

    private static float BiquadIsle(ref BiquadDurum d, float x)
    {
        float y = d.B0 * x + d.B1 * d.X1 + d.B2 * d.X2 - d.A1 * d.Y1 - d.A2 * d.Y2;
        d.X2 = d.X1;
        d.X1 = x;
        d.Y2 = d.Y1;
        d.Y1 = y;
        return y;
    }

    private static float Ucgen(float radyan)
    {
        float p = (radyan / IkiPi) % 1f;
        if (p < 0f) p += 1f;
        return 4f * Mathf.Abs(p - 0.5f) - 1f;
    }

    private static float Testere(float radyan)
    {
        float p = (radyan / IkiPi) % 1f;
        if (p < 0f) p += 1f;
        return 2f * p - 1f;
    }

    /// <summary>Deterministik Xorshift32 gürültü üretici (-1..1).</summary>
    private static float Rastgele(ref uint durum)
    {
        durum ^= durum << 13;
        durum ^= durum >> 17;
        durum ^= durum << 5;
        return ((durum & 0xFFFFu) / 32767.5f) - 1f;
    }

    private static float AlcapGecir(ref float durum, float giris, float kesimHz, int ornekHizi)
    {
        float dt = 1f / ornekHizi;
        float rc = 1f / (IkiPi * Mathf.Max(20f, kesimHz));
        float alfa = dt / (rc + dt);
        durum += alfa * (giris - durum);
        return durum;
    }

    private static float YumusakGiris(float t, float sure)
    {
        if (sure <= 0f || t >= sure) return 1f;
        return Mathf.Clamp01(t / sure);
    }

    private static float YumusakCikis(float t, float toplamSure, float cikisSuresi)
    {
        float kalan = toplamSure - t;
        if (cikisSuresi <= 0f || kalan >= cikisSuresi) return 1f;
        return Mathf.Clamp01(kalan / cikisSuresi);
    }

    /// <summary>İki kademeli basit gecikme hattıyla kısa oda yankısı (reverb-benzeri) ekler.</summary>
    private static void KisaYankiUygula(float[] veri, int ornekHizi, float gecikmeSaniye, float geriBesleme)
    {
        int d1 = Mathf.Clamp(Mathf.RoundToInt(gecikmeSaniye * ornekHizi), 16, veri.Length - 1);
        int d2 = Mathf.Clamp(Mathf.RoundToInt(gecikmeSaniye * 1.47f * ornekHizi), 24, veri.Length - 1);
        float fb = Mathf.Clamp(geriBesleme, 0f, 0.65f);

        for (int i = d1; i < veri.Length; i++)
        {
            float y = veri[i - d1] * fb;
            if (i >= d2) y += veri[i - d2] * (fb * 0.6f);
            veri[i] += y;
        }
    }

    /// <summary>
    /// Fazladan üretilen kuyruğu eşit-güçlü çapraz geçişle (crossfade) başlangıca bindirerek
    /// tıkırtısız ve dikişsiz döngü üretir.
    /// </summary>
    private static float[] DikissizDonguyeCevir(float[] genisVeri, int donguOrnek, int gecisOrnek)
    {
        float[] sonuc = new float[donguOrnek];
        Array.Copy(genisVeri, 0, sonuc, 0, donguOrnek);

        int guvenliGecis = Mathf.Min(gecisOrnek, donguOrnek / 2);
        for (int i = 0; i < guvenliGecis; i++)
        {
            float oran = (float)i / guvenliGecis;
            float basAgirlik = Mathf.Sin(oran * Mathf.PI * 0.5f);
            float sonAgirlik = Mathf.Cos(oran * Mathf.PI * 0.5f);
            sonuc[i] = sonuc[i] * basAgirlik + genisVeri[donguOrnek + i] * sonAgirlik;
        }

        return sonuc;
    }

    /// <summary>
    /// Sentez seslere ortak son işlem: DC/çok düşük frekans temizliği (yüksek geçiren), kısa oda yankısı
    /// (iki katmanlı erken yansıma; arayüz sesleri hariç), attack/decay zarfı ile tıkırtısız uç ve yumuşak
    /// doyurma (tanh) ile daha dolgun, kırpılmayan ses.
    /// </summary>
    private static void SfxBitir(string ad, float[] veri, int ornekHizi)
    {
        if (veri == null || veri.Length < 64) return;

        bool arayuz = ad.Contains("Ui") || ad.Contains("ZarSonucTik");

        // 1) Yüksek geçiren (~35 Hz): DC kayması ve uğultu giderilir
        float rc = 1f / (2f * Mathf.PI * 35f);
        float dt = 1f / ornekHizi;
        float a = rc / (rc + dt);
        float oncekiGiris = 0f;
        float oncekiCikis = 0f;
        for (int i = 0; i < veri.Length; i++)
        {
            float x = veri[i];
            float y = a * (oncekiCikis + x - oncekiGiris);
            oncekiGiris = x;
            oncekiCikis = y;
            veri[i] = y;
        }

        // 2) Kısa yankı: yakın yansıma + biraz daha uzak ikinci katman (katmanlama hissi)
        if (!arayuz && veri.Length > ornekHizi / 8)
        {
            KisaYankiUygula(veri, ornekHizi, 0.019f, 0.20f);
            KisaYankiUygula(veri, ornekHizi, 0.043f, 0.12f);
        }

        // 3) Yumuşak doyurma: tepeleri sıkıştırır, gövdeyi doldurur
        for (int i = 0; i < veri.Length; i++)
        {
            veri[i] = (float)Math.Tanh(veri[i] * 1.25f) * 0.9f;
        }

        // 4) Zarf: 1,5 ms attack (tık önleme) ve sonda en çok 18 ms decay
        int attack = Mathf.Min(veri.Length / 4, Mathf.Max(8, Mathf.RoundToInt(0.0015f * ornekHizi)));
        for (int i = 0; i < attack; i++) veri[i] *= (float)i / attack;

        int decay = Mathf.Min(veri.Length / 3, Mathf.Max(16, Mathf.RoundToInt(0.018f * ornekHizi)));
        for (int i = 0; i < decay; i++)
        {
            int k = veri.Length - 1 - i;
            veri[k] *= (float)i / decay;
        }
    }

    private static int OrnekSayisi(float sure, int ornekHizi)
    {
        return Mathf.Max(64, Mathf.RoundToInt(sure * ornekHizi));
    }

    /// <summary>Örnekleri 16-bit PCM aralığına (-32767..32767) kuantalayıp <see cref="AudioClip"/> oluşturur.</summary>
    private static AudioClip KlipOlustur(string ad, float[] ornekler, int ornekHizi)
    {
        // Döngülü ambiyanslar dikişsizdir; zarf/yankı uygulanmaz. Diğer bütün sentezler bitiriş aşamasından geçer.
        if (!ad.Contains("Ambiyans")) SfxBitir(ad, ornekler, ornekHizi);

        // Tepe kırpmayı önle ve 16-bit PCM adımına kuanta et
        float tepe = 0f;
        for (int i = 0; i < ornekler.Length; i++)
        {
            float a = Mathf.Abs(ornekler[i]);
            if (a > tepe) tepe = a;
        }

        float olcek = tepe > 0.96f ? (0.96f / tepe) : 1f;
        for (int i = 0; i < ornekler.Length; i++)
        {
            float v = Mathf.Clamp(ornekler[i] * olcek, -1f, 1f);
            ornekler[i] = Mathf.Round(v * 32767f) / 32767f;
        }

        AudioClip klip = AudioClip.Create(ad, ornekler.Length, 1, ornekHizi, false);
        klip.SetData(ornekler, 0);
        return klip;
    }
}
