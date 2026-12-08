using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana menü ve duraklatma menüsünün paylaştığı ayarlar paneli. Kod ile kurulur;
/// Ana Ses, SFX, Müzik ve Ambiyans kaydırıcıları (yüzde + dB göstergeli) ile
/// tam ekran, dikey eşitleme ve hile menüsü anahtarlarını tek cümlelik açıklamalarıyla
/// birlikte <see cref="OyunAyarlari"/> üzerinden yönetir.
/// </summary>
public class AyarlarPaneli
{
    private readonly GameObject kok;
    private readonly RectTransform cerceveRect;
    private readonly CanvasGroup kokGrubu;

    private readonly Slider anaSesKaydirici;
    private readonly Slider sfxSesKaydirici;
    private readonly Slider muzikSesKaydirici;
    private readonly Slider ambiyansSesKaydirici;
    private readonly Slider kameraKaydirici;
    private readonly TextMeshProUGUI kameraYazisi;

    private readonly TextMeshProUGUI anaSesYazisi;
    private readonly TextMeshProUGUI sfxSesYazisi;
    private readonly TextMeshProUGUI muzikSesYazisi;
    private readonly TextMeshProUGUI ambiyansSesYazisi;

    private readonly Button tamEkranDugmesi;
    private readonly Button dikeyEsitlemeDugmesi;
    private readonly Button hileMenusuDugmesi;
    private readonly TextMeshProUGUI tamEkranYazisi;
    private readonly TextMeshProUGUI dikeyEsitlemeYazisi;
    private readonly TextMeshProUGUI hileMenusuYazisi;
    private readonly Button geriDugmesi;

    private readonly List<Selectable> secilebilirler = new List<Selectable>(8);
    private bool acik;
    private bool hazir;

    /// <summary>Panel mantıksal olarak açık mı?</summary>
    public bool Acik => acik;

    /// <summary>Panel açıldığında odaklanılacak ilk öğe (klavye / oyun kolu).</summary>
    public Selectable IlkSecilebilir => anaSesKaydirici;

    /// <summary>Paneli verilen ebeveynin ortasına kurar; "Geri" düğmesi <paramref name="geriDonus"/> çağırır.</summary>
    public AyarlarPaneli(Transform ebeveyn, Action geriDonus)
    {
        Image cerceve = UiKit.Panel(ebeveyn, "AyarlarPaneli", UiKit.PanelBorder);
        kok = cerceve.gameObject;
        cerceveRect = cerceve.rectTransform;
        kokGrubu = UiKit.Fader(kok);
        UiKit.Anchor(cerceveRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-540f, -460f), new Vector2(540f, 460f));

        Image arka = UiKit.Panel(cerceve.transform, "Icerik", UiKit.PanelBg);
        UiKit.Anchor(arka.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        // Ortak ekran başlığı + tek cümle açıklama
        UiKit.EkranBasligi(
            arka.transform,
            "AYARLAR",
            "Ses düzeylerini, görüntü seçeneklerini ve geliştirici araçlarını buradan düzenle.",
            TextAlignmentOptions.Center,
            44f,
            UiKit.GovdeYaziBoyutu);

        // Ses kaydırıcıları (yüzde + dB ve her biri için tek cümlelik açıklama)
        float y = -132f;
        const float satirAdimi = 76f;

        anaSesKaydirici = SesSatiriKur(
            arka.transform, "AnaSes", "Ana Ses",
            "Oyundaki tüm ses kanallarının genel yüksekliğini belirler.",
            y, OyunAyarlari.AnaSes, out anaSesYazisi, v =>
            {
                OyunAyarlari.AnaSes = v;
                SesDegeriYaz(anaSesYazisi, v);
                AudioManager.Cal(SesId.UiHover);
            });
        y -= satirAdimi;

        sfxSesKaydirici = SesSatiriKur(
            arka.transform, "SfxSes", "SFX",
            "Zar atışı, vuruş, arayüz ve çevresel efekt seslerini ayarlar.",
            y, OyunAyarlari.SfxSes, out sfxSesYazisi, v =>
            {
                OyunAyarlari.SfxSes = v;
                SesDegeriYaz(sfxSesYazisi, v);
                AudioManager.Cal(SesId.UiTiklama);
            });
        y -= satirAdimi;

        muzikSesKaydirici = SesSatiriKur(
            arka.transform, "MuzikSes", "Müzik",
            "Müzik parçalarının ses yüksekliğini ayarlar.",
            y, OyunAyarlari.MuzikSes, out muzikSesYazisi, v =>
            {
                OyunAyarlari.MuzikSes = v;
                SesDegeriYaz(muzikSesYazisi, v);
            });
        y -= satirAdimi;

        ambiyansSesKaydirici = SesSatiriKur(
            arka.transform, "AmbiyansSes", "Ambiyans",
            "Sığınak ve zindanlardaki arka plan ortam seslerini ayarlar.",
            y, OyunAyarlari.AmbiyansSes, out ambiyansSesYazisi, v =>
            {
                OyunAyarlari.AmbiyansSes = v;
                SesDegeriYaz(ambiyansSesYazisi, v);
            });
        y -= satirAdimi;

        // Kamera yakınlığı: sağa = daha yakın (yakınlık = 2 - oran), aralık varsayılanın ±%30'u
        kameraKaydirici = KameraSatiriKur(arka.transform, y, out kameraYazisi);
        y -= satirAdimi;

        // Ayırıcı çizgi
        Image ayirici = UiKit.Panel(arka.transform, "Ayirici", UiKit.PanelBorder);
        ayirici.raycastTarget = false;
        UiKit.Anchor(ayirici.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, y + 6f), new Vector2(-36f, y + 8f));
        y -= 10f;

        // Görüntü ve geliştirici anahtarları (her biri tek cümlelik açıklamalı)
        tamEkranDugmesi = AnahtarSatiriKur(
            arka.transform, "TamEkran", "Tam Ekran",
            "Oyunu çerçevesiz tam ekran veya pencere modunda çalıştırır.",
            y, out tamEkranYazisi, () =>
            {
                OyunAyarlari.TamEkran = !OyunAyarlari.TamEkran;
                Yenile();
            });
        y -= satirAdimi;

        dikeyEsitlemeDugmesi = AnahtarSatiriKur(
            arka.transform, "DikeyEsitleme", "Dikey Eşitleme",
            "Kare hızını ekran yenileme hızıyla eşitleyip yırtılmayı önler.",
            y, out dikeyEsitlemeYazisi, () =>
            {
                OyunAyarlari.DikeyEsitleme = !OyunAyarlari.DikeyEsitleme;
                Yenile();
            });
        y -= satirAdimi;

        hileMenusuDugmesi = AnahtarSatiriKur(
            arka.transform, "HileMenusu", "Hile Menüsü",
            "Oyun içinde F1 test menüsünü ve F5-F9 kısayollarını etkinleştirir.",
            y, out hileMenusuYazisi, () =>
            {
                OyunAyarlari.HileMenusuAcik = !OyunAyarlari.HileMenusuAcik;
                Yenile();
            });

        // Geri düğmesi
        geriDugmesi = UiKit.Button(arka.transform, "Geri", "GERİ", 26f, () => geriDonus?.Invoke());
        UiKit.Anchor((RectTransform)geriDugmesi.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-170f, 64f), new Vector2(170f, 120f));

        // Alt tuş ipucu çubuğu (aktif cihaza göre değişir)
        UiKit.TusIpucuSatiri(
            arka.transform,
            "Yukarı/Aşağı: Gez  ·  Sol/Sağ: Ayarla  ·  Enter: Değiştir  ·  Esc: Geri",
            "D-Pad/Sol Çubuk: Gez & Ayarla  ·  A: Değiştir  ·  B: Geri",
            UiKit.GovdeYaziBoyutu);

        // Dikey gezinme sırası
        secilebilirler.Add(anaSesKaydirici);
        secilebilirler.Add(sfxSesKaydirici);
        secilebilirler.Add(muzikSesKaydirici);
        secilebilirler.Add(ambiyansSesKaydirici);
        secilebilirler.Add(kameraKaydirici);
        secilebilirler.Add(tamEkranDugmesi);
        secilebilirler.Add(dikeyEsitlemeDugmesi);
        secilebilirler.Add(hileMenusuDugmesi);
        secilebilirler.Add(geriDugmesi);

        Yenile();
        GizleAninda();
        hazir = true;
    }

    /// <summary>Paneli 0.15 sn animasyon ve sesle gösterir ya da gizler.</summary>
    public void Goster(bool goster)
    {
        if (kok == null) return;

        bool degisti = acik != goster;
        acik = goster;

        if (goster)
        {
            Yenile();
            UiKit.Ac(kokGrubu, cerceveRect, UiKit.PanelGecisSuresi, hazir && degisti);
            Selectable ilk = UiKit.GezinmeBagla(secilebilirler, true, true);
            UiKit.Sec(ilk);
        }
        else
        {
            UiKit.Kapat(kokGrubu, cerceveRect, UiKit.PanelGecisSuresi, hazir && degisti);
        }
    }

    /// <summary>Paneli animasyon ve ses olmadan anında gizler (ilk kurulum ve temizleme için).</summary>
    public void GizleAninda()
    {
        acik = false;
        if (kokGrubu != null)
        {
            kokGrubu.alpha = 0f;
            kokGrubu.interactable = false;
            kokGrubu.blocksRaycasts = false;
        }
        if (cerceveRect != null) cerceveRect.localScale = Vector3.one;
        if (kok != null) kok.SetActive(false);
    }

    private static Slider SesSatiriKur(
        Transform ebeveyn,
        string ad,
        string etiketMetni,
        string aciklamaMetni,
        float ustY,
        float baslangicDegeri,
        out TextMeshProUGUI degerYazisi,
        Action<float> degisince)
    {
        const float kontrolYuksekligi = 42f;
        const float aciklamaYuksekligi = 30f;

        TextMeshProUGUI etiket = UiKit.Label(ebeveyn, ad + "Etiket", etiketMetni,
            UiKit.GovdeYaziBoyutu, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        etiket.fontStyle = FontStyles.Bold;
        etiket.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(etiket.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(36f, ustY - kontrolYuksekligi), new Vector2(250f, ustY));

        Slider kaydirici = UiKit.Slider(ebeveyn, ad + "Kaydirici", 0f, 1f, baslangicDegeri, degisince);
        RectTransform cerceveRect = (RectTransform)kaydirici.transform.parent;
        UiKit.Anchor(cerceveRect, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(260f, ustY - kontrolYuksekligi + 3f), new Vector2(-276f, ustY - 3f));

        degerYazisi = UiKit.Label(ebeveyn, ad + "Deger", string.Empty,
            UiKit.GovdeYaziBoyutu, UiKit.Text, TextAlignmentOptions.MidlineRight);
        degerYazisi.fontStyle = FontStyles.Bold;
        degerYazisi.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(degerYazisi.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-268f, ustY - kontrolYuksekligi), new Vector2(-36f, ustY));

        TextMeshProUGUI aciklama = UiKit.Label(ebeveyn, ad + "Aciklama", aciklamaMetni,
            UiKit.GovdeYaziBoyutu, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        aciklama.textWrappingMode = TextWrappingModes.NoWrap;
        aciklama.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(aciklama.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, ustY - kontrolYuksekligi - aciklamaYuksekligi - 2f),
            new Vector2(-36f, ustY - kontrolYuksekligi - 2f));

        SesDegeriYaz(degerYazisi, baslangicDegeri);
        return kaydirici;
    }

    private static Slider KameraSatiriKur(Transform ebeveyn, float ustY, out TextMeshProUGUI degerYazisi)
    {
        TextMeshProUGUI yazi = null;
        Slider kaydirici = SesSatiriKur(
            ebeveyn, "KameraYakinligi", "Kamera yakınlığı",
            "Kameranın oyuna ne kadar yakın duracağını belirler (varsayılan %100).",
            ustY, 1f, out yazi, v =>
            {
                OyunAyarlari.KameraOrani = 2f - v;
                KameraDegeriYaz(yazi, v);
            });
        kaydirici.minValue = OyunAyarlari.KameraOraniMin;
        kaydirici.maxValue = OyunAyarlari.KameraOraniMax;
        kaydirici.SetValueWithoutNotify(2f - OyunAyarlari.KameraOrani);
        KameraDegeriYaz(yazi, 2f - OyunAyarlari.KameraOrani);
        degerYazisi = yazi;
        return kaydirici;
    }

    private static void KameraDegeriYaz(TextMeshProUGUI yazi, float yakinlik)
    {
        if (yazi == null) return;
        yazi.text = "%" + Mathf.RoundToInt(yakinlik * 100f);
        yazi.color = UiKit.Text;
    }

    private static Button AnahtarSatiriKur(
        Transform ebeveyn,
        string ad,
        string etiketMetni,
        string aciklamaMetni,
        float ustY,
        out TextMeshProUGUI durumYazisi,
        Action tiklama)
    {
        const float kontrolYuksekligi = 44f;
        const float aciklamaYuksekligi = 30f;

        TextMeshProUGUI etiket = UiKit.Label(ebeveyn, ad + "Etiket", etiketMetni,
            UiKit.GovdeYaziBoyutu, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        etiket.fontStyle = FontStyles.Bold;
        etiket.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(etiket.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, ustY - kontrolYuksekligi), new Vector2(-280f, ustY));

        Button dugme = UiKit.Button(ebeveyn, ad, string.Empty, UiKit.GovdeYaziBoyutu, tiklama);
        UiKit.Anchor((RectTransform)dugme.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-264f, ustY - kontrolYuksekligi), new Vector2(-36f, ustY));
        durumYazisi = dugme.GetComponentInChildren<TextMeshProUGUI>();
        if (durumYazisi != null) durumYazisi.fontStyle = FontStyles.Bold;

        TextMeshProUGUI aciklama = UiKit.Label(ebeveyn, ad + "Aciklama", aciklamaMetni,
            UiKit.GovdeYaziBoyutu, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        aciklama.textWrappingMode = TextWrappingModes.NoWrap;
        aciklama.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(aciklama.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, ustY - kontrolYuksekligi - aciklamaYuksekligi - 2f),
            new Vector2(-36f, ustY - kontrolYuksekligi - 2f));

        return dugme;
    }

    private static void SesDegeriYaz(TextMeshProUGUI yazi, float deger)
    {
        if (yazi == null) return;

        float temiz = Mathf.Clamp01(deger);
        int yuzde = Mathf.RoundToInt(temiz * 100f);

        if (yuzde <= 0 || temiz <= 0.0001f)
        {
            yazi.text = "%0 (-80 dB)";
            yazi.color = UiKit.TextDim;
            return;
        }

        float db = Mathf.Clamp(Mathf.Log10(temiz) * 20f, -80f, 0f);
        string dbMetin = Mathf.Abs(db) < 0.05f
            ? "0 dB"
            : db.ToString("0.0", CultureInfo.InvariantCulture) + " dB";

        yazi.text = "%" + yuzde + " (" + dbMetin + ")";
        yazi.color = UiKit.Text;
    }

    private void Yenile()
    {
        float ana = OyunAyarlari.AnaSes;
        float sfx = OyunAyarlari.SfxSes;
        float muzik = OyunAyarlari.MuzikSes;
        float amb = OyunAyarlari.AmbiyansSes;

        if (anaSesKaydirici != null) anaSesKaydirici.SetValueWithoutNotify(ana);
        if (sfxSesKaydirici != null) sfxSesKaydirici.SetValueWithoutNotify(sfx);
        if (muzikSesKaydirici != null) muzikSesKaydirici.SetValueWithoutNotify(muzik);
        if (ambiyansSesKaydirici != null) ambiyansSesKaydirici.SetValueWithoutNotify(amb);

        SesDegeriYaz(anaSesYazisi, ana);
        SesDegeriYaz(sfxSesYazisi, sfx);
        SesDegeriYaz(muzikSesYazisi, muzik);
        SesDegeriYaz(ambiyansSesYazisi, amb);

        if (kameraKaydirici != null) kameraKaydirici.SetValueWithoutNotify(2f - OyunAyarlari.KameraOrani);
        KameraDegeriYaz(kameraYazisi, 2f - OyunAyarlari.KameraOrani);

        AnahtarYaz(tamEkranYazisi, OyunAyarlari.TamEkran);
        AnahtarYaz(dikeyEsitlemeYazisi, OyunAyarlari.DikeyEsitleme);
        AnahtarYaz(hileMenusuYazisi, OyunAyarlari.HileMenusuAcik);
    }

    private static void AnahtarYaz(TextMeshProUGUI yazi, bool acikMi)
    {
        if (yazi == null) return;
        yazi.text = acikMi ? "AÇIK" : "KAPALI";
        yazi.color = acikMi ? UiKit.Gold : UiKit.TextDim;
    }
}
