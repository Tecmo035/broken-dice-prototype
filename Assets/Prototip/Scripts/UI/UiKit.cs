using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Koyu temalı UGUI ve TextMeshPro arayüzlerini çalışma zamanında kodla kurmak için
/// ortak renk sabitleri, tipografi ölçüleri, animasyonlu geçişler, girdi ipuçları ve
/// oyun kolu/klavye gezinme yardımcıları.
/// </summary>
public static class UiKit
{
    /// <summary>Tam ekran arka plan karartma rengi (#0E0F14, saydamlık 0.92).</summary>
    public static readonly Color Bg = Hex(0x0E, 0x0F, 0x14, 0.92f);

    /// <summary>Panel ve düğme arka plan rengi (#191B22, saydamlık 0.96).</summary>
    public static readonly Color PanelBg = Hex(0x19, 0x1B, 0x22, 0.96f);

    /// <summary>Üzerine gelinen düğme arka plan rengi (#232631, saydamlık 0.98).</summary>
    public static readonly Color PanelHoverBg = Hex(0x23, 0x26, 0x31, 0.98f);

    /// <summary>Odaklanılmış / seçili düğme arka plan rengi (sıcak koyu ton).</summary>
    public static readonly Color PanelSeciliBg = Hex(0x2A, 0x25, 0x1A, 0.98f);

    /// <summary>Panel kenarlık rengi (#2C2F3A).</summary>
    public static readonly Color PanelBorder = Hex(0x2C, 0x2F, 0x3A);

    /// <summary>Ana metin rengi (#D8D4CC).</summary>
    public static readonly Color Text = Hex(0xD8, 0xD4, 0xCC);

    /// <summary>İkincil ve soluk metin rengi (#8A877F).</summary>
    public static readonly Color TextDim = Hex(0x8A, 0x87, 0x7F);

    /// <summary>Yalnızca oyuncuya, seçime ve zarlara ait altın vurgu rengi (#F2B84B).</summary>
    public static readonly Color Gold = Hex(0xF2, 0xB8, 0x4B);

    /// <summary>Tehlike, hasar ve uyarı rengi (#B5413A).</summary>
    public static readonly Color Danger = Hex(0xB5, 0x41, 0x3A);

    /// <summary>Oyuncu hasarı ve zar çatlaması vurgusu için kırmızımsı renk (#C8484A).</summary>
    public static readonly Color HurtRed = Hex(0xC8, 0x48, 0x4A);

    /// <summary>Kilitli veya devre dışı öğe rengi (#55524C).</summary>
    public static readonly Color Locked = Hex(0x55, 0x52, 0x4C);

    /// <summary>1080p referansında en küçük standart başlık yazı boyutu (px).</summary>
    public const float BaslikYaziBoyutu = 44f;

    /// <summary>1080p referansında en küçük standart gövde yazı boyutu (px).</summary>
    public const float GovdeYaziBoyutu = 24f;

    /// <summary>Standart panel açılış/kapanış animasyon süresi (saniye, unscaled).</summary>
    public const float PanelGecisSuresi = 0.15f;

    /// <summary>Panel açılış/kapanışında kullanılan hafif başlangıç/bitiş ölçeği.</summary>
    public const float PanelBaslangicOlcek = 0.95f;

    private static readonly Color32 DefaultOutlineColor = new Color32(10, 10, 14, 255);
    private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
    private static readonly List<Selectable> SecilebilirTamponu = new List<Selectable>(32);

    private const float ScreenMatchWeight = 0.5f;
    private const float ButtonPressedDarken = 0.30f;
    private const float ButtonDisabledAlpha = 0.45f;
    private const float ButtonFadeDuration = 0.08f;

    /// <summary>
    /// Programatik ilk seçim sırasında hover sesini bastırmak için kullanılır.
    /// <see cref="UiDugmeSesi"/> tarafından okunur.
    /// </summary>
    public static bool SecimSesiBastirildi { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        SecimSesiBastirildi = false;
        SecilebilirTamponu.Clear();
    }

    // =====================================================================
    // Temel Oluşturucular (geriye uyumlu imzalar)
    // =====================================================================

    /// <summary>
    /// 1920x1080 ölçeklemeli ScreenSpaceOverlay Canvas oluşturur; sahnede yoksa
    /// yeni Input System kullanan bir EventSystem ekler.
    /// </summary>
    public static Canvas CreateCanvas(string name, int sortOrder)
    {
        EnsureEventSystem();

        GameObject go = new GameObject(string.IsNullOrEmpty(name) ? "UiCanvas" : name);

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortOrder;

        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = ScreenMatchWeight;

        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    /// <summary>Ebeveynin tamamına esneyen boş bir RectTransform oluşturur.</summary>
    public static RectTransform Rect(Transform parent, string name)
    {
        GameObject go = new GameObject(string.IsNullOrEmpty(name) ? "Rect" : name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();

        if (parent != null) rt.SetParent(parent, false);

        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;

        return rt;
    }

    /// <summary>Belirtilen renkte, ebeveynine tam esneyen bir Image paneli oluşturur.</summary>
    public static Image Panel(Transform parent, string name, Color color)
    {
        RectTransform rt = Rect(parent, name);
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    /// <summary>
    /// Varsayılan TMP fontuyla, satır kaydırması açık ve tıklama geçiren bir metin oluşturur.
    /// </summary>
    public static TextMeshProUGUI Label(
        Transform parent,
        string name,
        string text,
        float size,
        Color color,
        TextAlignmentOptions align)
    {
        RectTransform rt = Rect(parent, name);
        TextMeshProUGUI label = rt.gameObject.AddComponent<TextMeshProUGUI>();

        if (TMP_Settings.defaultFontAsset != null)
        {
            label.font = TMP_Settings.defaultFontAsset;
        }

        label.text = text ?? string.Empty;
        label.fontSize = size;
        label.color = color;
        label.alignment = align;
        label.raycastTarget = false;
        label.textWrappingMode = TextWrappingModes.Normal;

        return label;
    }

    /// <summary>
    /// Koyu panel arka planlı, belirgin altın hover/seçim çerçeveli ve içinde metin
    /// barındıran düğme oluşturur.
    /// </summary>
    public static UnityEngine.UI.Button Button(Transform parent, string name, string text, float size, Action onClick)
    {
        // ColorBlock tonlamasının koyu panel rengini açabilmesi için temel grafik beyaz bırakılır.
        Image background = Panel(parent, name, Color.white);
        UnityEngine.UI.Button button = background.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.ColorTint;

        Color pressed = Color.Lerp(PanelBg, Color.black, ButtonPressedDarken);
        pressed.a = PanelBg.a;

        Color disabled = new Color(Locked.r, Locked.g, Locked.b, ButtonDisabledAlpha);

        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = PanelBg;
        colors.highlightedColor = PanelHoverBg;
        colors.selectedColor = PanelSeciliBg;
        colors.pressedColor = pressed;
        colors.disabledColor = disabled;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = ButtonFadeDuration;
        button.colors = colors;

        // Dört kenarlı keskin çerçeve (normalde PanelBorder, hover/seçili durumda parlak Gold).
        Image[] kenarlar = KenarCercevesiOlustur(background.transform, 2f, PanelBorder);

        TextMeshProUGUI etiket = Label(background.transform, "Label", text, size, Text, TextAlignmentOptions.Center);
        Anchor(etiket.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));

        UiDugmeVurgu vurgu = background.gameObject.AddComponent<UiDugmeVurgu>();
        vurgu.BaglaCoklu(button, kenarlar, etiket, PanelBorder, Gold, 2f, 3f);

        if (onClick != null)
        {
            button.onClick.AddListener(() => onClick());
        }

        BaglaDugmeSesleri(button);
        return button;
    }

    /// <summary>Verilen düğmeye standart hover, odaklanma ve tıklama seslerini bağlar.</summary>
    public static void BaglaDugmeSesleri(UnityEngine.UI.Button button)
    {
        if (button == null) return;

        UiDugmeSesi ses = button.GetComponent<UiDugmeSesi>();
        if (ses == null) ses = button.gameObject.AddComponent<UiDugmeSesi>();
        ses.Bagla();
    }

    /// <summary>Koyu panel stiline uygun, altın dolgulu ve odak çerçeveli yatay kaydırıcı oluşturur.</summary>
    public static UnityEngine.UI.Slider Slider(
        Transform parent,
        string name,
        float min,
        float max,
        float value,
        Action<float> onChanged)
    {
        Image cerceve = Panel(parent, string.IsNullOrEmpty(name) ? "Slider" : name, PanelBorder);
        cerceve.raycastTarget = false;

        Image arka = Panel(cerceve.transform, "Arka", PanelBg);
        Anchor(arka.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        Image yol = Panel(arka.transform, "Yol", Bg);
        yol.raycastTarget = false;
        Anchor(yol.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, -5f), new Vector2(-16f, 5f));

        RectTransform dolguAlani = Rect(arka.transform, "DolguAlani");
        Anchor(dolguAlani, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, -5f), new Vector2(-16f, 5f));

        Image dolgu = Panel(dolguAlani, "Dolgu", Gold);
        dolgu.raycastTarget = false;

        RectTransform tutamacAlani = Rect(arka.transform, "TutamacAlani");
        Anchor(tutamacAlani, Vector2.zero, Vector2.one, new Vector2(16f, 6f), new Vector2(-16f, -6f));

        Image tutamac = Panel(tutamacAlani, "Tutamac", Color.white);
        tutamac.rectTransform.sizeDelta = new Vector2(20f, 0f);

        UnityEngine.UI.Slider slider = arka.gameObject.AddComponent<UnityEngine.UI.Slider>();
        slider.fillRect = dolgu.rectTransform;
        slider.handleRect = tutamac.rectTransform;
        slider.targetGraphic = tutamac;
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = false;
        slider.SetValueWithoutNotify(Mathf.Clamp(value, min, max));

        ColorBlock renkler = ColorBlock.defaultColorBlock;
        renkler.normalColor = Text;
        renkler.highlightedColor = Gold;
        renkler.selectedColor = Gold;
        renkler.pressedColor = Gold;
        renkler.disabledColor = new Color(Locked.r, Locked.g, Locked.b, ButtonDisabledAlpha);
        renkler.fadeDuration = ButtonFadeDuration;
        slider.colors = renkler;

        UiDugmeVurgu vurgu = arka.gameObject.AddComponent<UiDugmeVurgu>();
        vurgu.BaglaTekli(slider, cerceve, null, PanelBorder, Gold);

        UiDugmeSesi ses = arka.gameObject.AddComponent<UiDugmeSesi>();
        ses.Bagla();

        if (onChanged != null)
        {
            slider.onValueChanged.AddListener(v => onChanged(v));
        }

        return slider;
    }

    /// <summary>Verilen RectTransform'un çapa ve kenar boşluk değerlerini tek adımda ayarlar.</summary>
    public static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        if (rt == null) return;

        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    /// <summary>Nesnedeki CanvasGroup bileşenini döndürür; yoksa ekleyip döndürür.</summary>
    public static CanvasGroup Fader(GameObject go)
    {
        if (go == null) return null;

        CanvasGroup group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();
        return group;
    }

    /// <summary>
    /// Çalışma zamanında TMP metnine okunabilir koyu dış hat uygular.
    /// Editör modunda malzeme sızıntısını önlemek için yalnızca oyun çalışırken işler.
    /// </summary>
    public static void ApplyOutline(TMP_Text label, float width = 0.22f)
    {
        ApplyOutline(label, width, DefaultOutlineColor);
    }

    /// <summary>
    /// Çalışma zamanında TMP metnine belirtilen renk ve kalınlıkta dış hat uygular.
    /// </summary>
    public static void ApplyOutline(TMP_Text label, float width, Color32 outlineColor)
    {
        if (label == null || !Application.isPlaying) return;

        label.outlineColor = outlineColor;
        label.outlineWidth = Mathf.Clamp01(width);
    }

    // =====================================================================
    // Ortak Panel Kabuğu, İpucu Çubuğu, Animasyon ve Fiyat Rozeti
    // =====================================================================

    /// <summary>
    /// Her ekranın üstüne standart başlık (&gt;=40px), tek cümlelik açıklama (&gt;=24px)
    /// ve ince alt ayırıcı çizgiden oluşan ortak kabuk ekler.
    /// </summary>
    public static RectTransform EkranBasligi(
        Transform parent,
        string baslik,
        string aciklamaTekCumle,
        TextAlignmentOptions hizalama = TextAlignmentOptions.Center,
        float baslikBoyut = BaslikYaziBoyutu,
        float aciklamaBoyut = GovdeYaziBoyutu)
    {
        float sonBaslikBoyut = Mathf.Max(40f, baslikBoyut);
        float sonAciklamaBoyut = Mathf.Max(GovdeYaziBoyutu, aciklamaBoyut);
        float baslikYukseklik = Mathf.Max(54f, sonBaslikBoyut * 1.25f);
        float aciklamaYukseklik = string.IsNullOrEmpty(aciklamaTekCumle) ? 0f : Mathf.Max(34f, sonAciklamaBoyut * 1.45f);
        float toplamYukseklik = baslikYukseklik + aciklamaYukseklik + 14f;

        RectTransform kabuk = Rect(parent, "EkranBasligi");
        Anchor(kabuk, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(28f, -16f - toplamYukseklik), new Vector2(-28f, -16f));

        TextMeshProUGUI baslikYazi = Label(kabuk, "Baslik", baslik, sonBaslikBoyut, Text, hizalama);
        baslikYazi.fontStyle = FontStyles.Bold;
        baslikYazi.characterSpacing = 6f;
        baslikYazi.textWrappingMode = TextWrappingModes.NoWrap;
        baslikYazi.overflowMode = TextOverflowModes.Ellipsis;
        Anchor(baslikYazi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -baslikYukseklik), Vector2.zero);

        if (!string.IsNullOrEmpty(aciklamaTekCumle))
        {
            TextMeshProUGUI aciklamaYazi = Label(kabuk, "Aciklama", aciklamaTekCumle, sonAciklamaBoyut, TextDim, hizalama);
            Anchor(aciklamaYazi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -baslikYukseklik - aciklamaYukseklik - 2f), new Vector2(0f, -baslikYukseklik - 2f));
        }

        Image ayirici = Panel(kabuk, "Ayirici", PanelBorder);
        ayirici.raycastTarget = false;
        Anchor(ayirici.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
            Vector2.zero, new Vector2(0f, 2f));

        return kabuk;
    }

    /// <summary>
    /// Ekranın altına aktif girdi aygıtına (klavye / oyun kolu) göre otomatik güncellenen
    /// tuş ipucu çubuğu kurar.
    /// </summary>
    public static TextMeshProUGUI TusIpucuSatiri(
        Transform parent,
        string klavyeMetni = "Ok/WASD: Gez  ·  Enter: Seç  ·  Esc: Geri",
        string oyunKoluMetni = "D-Pad/Sol Çubuk: Gez  ·  A: Seç  ·  B: Geri",
        float yaziBoyutu = GovdeYaziBoyutu)
    {
        float yukseklik = Mathf.Max(36f, yaziBoyutu + 18f);

        RectTransform cubuk = Rect(parent, "TusIpucuCubugu");
        Anchor(cubuk, new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(24f, 10f), new Vector2(-24f, 10f + yukseklik));

        Image ayirici = Panel(cubuk, "Ayirici", PanelBorder);
        ayirici.raycastTarget = false;
        Anchor(ayirici.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -2f), Vector2.zero);

        TextMeshProUGUI yazi = Label(cubuk, "IpucuYazisi", string.Empty, yaziBoyutu, TextDim, TextAlignmentOptions.Center);
        yazi.textWrappingMode = TextWrappingModes.NoWrap;
        yazi.overflowMode = TextOverflowModes.Ellipsis;
        Anchor(yazi.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 2f), new Vector2(-8f, -4f));

        UiTusIpucu izleyici = cubuk.gameObject.AddComponent<UiTusIpucu>();
        izleyici.Bagla(yazi, klavyeMetni, oyunKoluMetni);

        return yazi;
    }

    /// <summary>
    /// Paneli 0.15 sn (unscaledDeltaTime) alfa + hafif ölçek animasyonuyla açar ve
    /// isteğe bağlı olarak <see cref="SesId.PanelAcilis"/> sesini çalar.
    /// </summary>
    public static void Ac(
        CanvasGroup grup,
        RectTransform olcekHedefi = null,
        float sure = PanelGecisSuresi,
        bool sesCal = true,
        Action tamamlaninca = null)
    {
        if (grup == null) return;

        GameObject go = grup.gameObject;
        if (!go.activeSelf) go.SetActive(true);

        RectTransform hedefRect = olcekHedefi != null ? olcekHedefi : go.transform as RectTransform;
        UiPanelGecis gecis = go.GetComponent<UiPanelGecis>();
        if (gecis == null) gecis = go.AddComponent<UiPanelGecis>();

        gecis.AcBaslat(grup, hedefRect, sure, tamamlaninca);

        if (sesCal)
        {
            AudioManager.Cal(SesId.PanelAcilis);
        }
    }

    /// <summary>
    /// RectTransform üzerindeki paneli (gerekirse CanvasGroup ekleyerek) açılış animasyonuyla gösterir.
    /// </summary>
    public static void Ac(
        RectTransform hedef,
        float sure = PanelGecisSuresi,
        bool sesCal = true,
        Action tamamlaninca = null)
    {
        if (hedef == null) return;
        Ac(Fader(hedef.gameObject), hedef, sure, sesCal, tamamlaninca);
    }

    /// <summary>
    /// Paneli 0.15 sn (unscaledDeltaTime) alfa + hafif ölçek animasyonuyla kapatıp gizler ve
    /// isteğe bağlı olarak <see cref="SesId.PanelKapanis"/> sesini çalar.
    /// </summary>
    public static void Kapat(
        CanvasGroup grup,
        RectTransform olcekHedefi = null,
        float sure = PanelGecisSuresi,
        bool sesCal = true,
        Action tamamlaninca = null)
    {
        if (grup == null) return;

        GameObject go = grup.gameObject;
        RectTransform hedefRect = olcekHedefi != null ? olcekHedefi : go.transform as RectTransform;

        if (!go.activeInHierarchy)
        {
            grup.alpha = 0f;
            grup.interactable = false;
            grup.blocksRaycasts = false;
            if (hedefRect != null) hedefRect.localScale = Vector3.one;
            if (go.activeSelf) go.SetActive(false);
            tamamlaninca?.Invoke();
            return;
        }

        UiPanelGecis gecis = go.GetComponent<UiPanelGecis>();
        if (gecis == null) gecis = go.AddComponent<UiPanelGecis>();

        gecis.KapatBaslat(grup, hedefRect, sure, tamamlaninca);

        if (sesCal)
        {
            AudioManager.Cal(SesId.PanelKapanis);
        }
    }

    /// <summary>
    /// RectTransform üzerindeki paneli (gerekirse CanvasGroup ekleyerek) kapanış animasyonuyla gizler.
    /// </summary>
    public static void Kapat(
        RectTransform hedef,
        float sure = PanelGecisSuresi,
        bool sesCal = true,
        Action tamamlaninca = null)
    {
        if (hedef == null) return;
        Kapat(Fader(hedef.gameObject), hedef, sure, sesCal, tamamlaninca);
    }

    /// <summary>
    /// Fiyat rozeti kurar: Kırıntı yeterliyse altın renkte "120 Kırıntı", yetmiyorsa soluk renkte
    /// "X Kırıntı eksik" yazar; bağlı düğme verilmişse yetmediğinde devre dışı görünümüne alır.
    /// </summary>
    public static TextMeshProUGUI FiyatRozeti(
        Transform parent,
        int fiyat,
        int mevcutKirinti,
        UnityEngine.UI.Button bagliDugme = null,
        float yaziBoyutu = GovdeYaziBoyutu)
    {
        Image cerceve = Panel(parent, "FiyatRozeti", PanelBorder);
        cerceve.raycastTarget = false;

        Image ic = Panel(cerceve.transform, "Dolgu", Bg);
        ic.raycastTarget = false;
        Anchor(ic.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        TextMeshProUGUI yazi = Label(ic.transform, "FiyatYazisi", string.Empty,
            Mathf.Max(GovdeYaziBoyutu, yaziBoyutu), Gold, TextAlignmentOptions.Center);
        yazi.fontStyle = FontStyles.Bold;
        yazi.textWrappingMode = TextWrappingModes.NoWrap;
        yazi.overflowMode = TextOverflowModes.Ellipsis;
        Anchor(yazi.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 4f), new Vector2(-10f, -4f));

        FiyatRozetiGuncelle(yazi, fiyat, mevcutKirinti, bagliDugme);
        return yazi;
    }

    /// <summary>
    /// Mevcut bir <see cref="FiyatRozeti"/> yazısını yeni nesne üretmeden günceller ve
    /// varsa bağlı düğmenin etkileşim durumunu ayarlar.
    /// <paramref name="fiyatiKoru"/> true ise Kırıntı yetmese bile rozette gerçek fiyat yazısı korunur
    /// (eksik bilgisi bağlı düğmede veya ayrı satırda gösterilir).
    /// </summary>
    public static void FiyatRozetiGuncelle(
        TextMeshProUGUI rozetYazisi,
        int fiyat,
        int mevcutKirinti,
        UnityEngine.UI.Button bagliDugme = null,
        bool fiyatiKoru = false)
    {
        int temizFiyat = Mathf.Max(0, fiyat);
        int temizMevcut = Mathf.Max(0, mevcutKirinti);
        bool yeterli = temizMevcut >= temizFiyat;

        if (rozetYazisi != null)
        {
            Image cerceve = null;
            Transform dolgu = rozetYazisi.transform.parent;
            if (dolgu != null && dolgu.parent != null)
            {
                cerceve = dolgu.parent.GetComponent<Image>();
            }

            if (temizFiyat == 0)
            {
                rozetYazisi.text = "Ücretsiz";
                rozetYazisi.color = Text;
                if (cerceve != null) cerceve.color = PanelBorder;
            }
            else if (yeterli)
            {
                rozetYazisi.text = temizFiyat + " Kırıntı";
                rozetYazisi.color = Gold;
                if (cerceve != null) cerceve.color = new Color(Gold.r, Gold.g, Gold.b, 0.72f);
            }
            else
            {
                int eksik = temizFiyat - temizMevcut;
                rozetYazisi.text = fiyatiKoru ? (temizFiyat + " Kırıntı") : (eksik + " Kırıntı eksik");
                rozetYazisi.color = fiyatiKoru ? new Color(Danger.r, Danger.g, Danger.b, 0.92f) : TextDim;
                if (cerceve != null) cerceve.color = new Color(Locked.r, Locked.g, Locked.b, 0.65f);
            }
        }

        if (bagliDugme != null)
        {
            DugmeEtkinAyarla(bagliDugme, yeterli);
        }
    }

    /// <summary>
    /// Verilen <see cref="FiyatRozeti"/> yazısına özel durum metni (ör. "Sahipsin", "Azami") uygular.
    /// </summary>
    public static void FiyatRozetiDurumYaz(TextMeshProUGUI rozetYazisi, string metin, Color yaziRengi, Color cerceveRengi)
    {
        if (rozetYazisi == null) return;

        rozetYazisi.text = metin ?? string.Empty;
        rozetYazisi.color = yaziRengi;

        Transform dolgu = rozetYazisi.transform.parent;
        if (dolgu != null && dolgu.parent != null)
        {
            Image cerceve = dolgu.parent.GetComponent<Image>();
            if (cerceve != null) cerceve.color = cerceveRengi;
        }
    }

    /// <summary>Düğmenin interactable durumunu ayarlar ve çerçeve/metin solukluğunu anında yeniler.</summary>
    public static void DugmeEtkinAyarla(UnityEngine.UI.Button dugme, bool etkin)
    {
        if (dugme == null) return;

        dugme.interactable = etkin;
        UiDugmeVurgu vurgu = dugme.GetComponent<UiDugmeVurgu>();
        if (vurgu != null) vurgu.DurumuYenile();
    }

    // =====================================================================
    // Oyun Kolu / Klavye Gezinme ve Girdi Yardımcıları
    // =====================================================================

    /// <summary>
    /// Verilen listedeki aktif ve etkileşimli Selectable öğeleri sırayla dikey veya yatay
    /// açık (Explicit) navigasyona bağlar; ilk geçerli öğeyi döndürür.
    /// </summary>
    public static Selectable GezinmeBagla(IList<Selectable> ogeler, bool dikey = true, bool dongusel = true)
    {
        if (ogeler == null || ogeler.Count == 0) return null;

        SecilebilirTamponu.Clear();
        for (int i = 0; i < ogeler.Count; i++)
        {
            Selectable s = ogeler[i];
            if (s == null || !s.gameObject.activeInHierarchy || !s.IsInteractable()) continue;
            SecilebilirTamponu.Add(s);
        }

        int adet = SecilebilirTamponu.Count;
        if (adet == 0) return null;

        for (int i = 0; i < adet; i++)
        {
            Selectable mevcut = SecilebilirTamponu[i];
            Navigation nav = mevcut.navigation;
            nav.mode = Navigation.Mode.Explicit;

            Selectable onceki = i > 0 ? SecilebilirTamponu[i - 1] : (dongusel ? SecilebilirTamponu[adet - 1] : null);
            Selectable sonraki = i < adet - 1 ? SecilebilirTamponu[i + 1] : (dongusel ? SecilebilirTamponu[0] : null);

            if (dikey)
            {
                nav.selectOnUp = onceki;
                nav.selectOnDown = sonraki;
                nav.selectOnLeft = null;
                nav.selectOnRight = null;
            }
            else
            {
                nav.selectOnLeft = onceki;
                nav.selectOnRight = sonraki;
                nav.selectOnUp = null;
                nav.selectOnDown = null;
            }

            mevcut.navigation = nav;
        }

        Selectable ilk = SecilebilirTamponu[0];
        SecilebilirTamponu.Clear();
        return ilk;
    }

    /// <summary>
    /// Satır/sütun düzenindeki Selectable öğeleri (devre dışı/gizli olanları atlayarak)
    /// dört yönlü açık (Explicit) navigasyona bağlar ve isteğe bağlı alt düğmeyi en alta ekler.
    /// İlk etkileşimli öğeyi (yoksa <paramref name="altDugme"/>) döndürür.
    /// </summary>
    public static Selectable GezinmeBaglaIzgara(
        IList<Selectable> izgaradakiOgeler,
        int sutunSayisi,
        Selectable altDugme = null)
    {
        int sutun = Mathf.Max(1, sutunSayisi);
        int toplam = izgaradakiOgeler != null ? izgaradakiOgeler.Count : 0;
        int satirSayisi = toplam > 0 ? Mathf.CeilToInt((float)toplam / sutun) : 0;
        bool altGecerli = altDugme != null && altDugme.gameObject.activeInHierarchy && altDugme.IsInteractable();

        Selectable ilkGecerli = null;
        Selectable sonGecerli = null;

        for (int i = 0; i < toplam; i++)
        {
            Selectable s = izgaradakiOgeler[i];
            if (!SecilebilirGecerliMi(s)) continue;

            if (ilkGecerli == null) ilkGecerli = s;
            sonGecerli = s;

            int r = i / sutun;
            int c = i % sutun;

            Navigation nav = s.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnLeft = IzgaraYatayBul(izgaradakiOgeler, toplam, sutun, r, c, -1);
            nav.selectOnRight = IzgaraYatayBul(izgaradakiOgeler, toplam, sutun, r, c, 1);
            nav.selectOnUp = IzgaraDikeyBul(izgaradakiOgeler, toplam, sutun, satirSayisi, r, c, -1) ?? (altGecerli ? altDugme : null);
            nav.selectOnDown = IzgaraDikeyBul(izgaradakiOgeler, toplam, sutun, satirSayisi, r, c, 1) ?? (altGecerli ? altDugme : null);
            s.navigation = nav;
        }

        if (altGecerli)
        {
            Navigation altNav = altDugme.navigation;
            altNav.mode = Navigation.Mode.Explicit;
            altNav.selectOnUp = sonGecerli;
            altNav.selectOnDown = ilkGecerli;
            altNav.selectOnLeft = null;
            altNav.selectOnRight = null;
            altDugme.navigation = altNav;
        }

        return ilkGecerli != null ? ilkGecerli : (altGecerli ? altDugme : null);
    }

    private static bool SecilebilirGecerliMi(Selectable s)
    {
        return s != null && s.gameObject.activeInHierarchy && s.IsInteractable();
    }

    private static Selectable IzgaraYatayBul(IList<Selectable> ogeler, int toplam, int sutun, int r, int c, int yon)
    {
        // Önce aynı satırda komşu ara, bulamazsan doğrusal sırada ara.
        for (int adim = 1; adim < sutun; adim++)
        {
            int nc = (c + yon * adim + sutun) % sutun;
            int idx = r * sutun + nc;
            if (idx >= 0 && idx < toplam && SecilebilirGecerliMi(ogeler[idx]))
            {
                return ogeler[idx];
            }
        }

        int bas = r * sutun + c;
        for (int adim = 1; adim < toplam; adim++)
        {
            int idx = (bas + yon * adim + toplam) % toplam;
            if (SecilebilirGecerliMi(ogeler[idx])) return ogeler[idx];
        }

        return null;
    }

    private static Selectable IzgaraDikeyBul(IList<Selectable> ogeler, int toplam, int sutun, int satirSayisi, int r, int c, int yon)
    {
        for (int nr = r + yon; nr >= 0 && nr < satirSayisi; nr += yon)
        {
            // Aynı sütun öncelikli; yoksa o satırdaki en yakın geçerli sütun.
            int ayni = nr * sutun + c;
            if (ayni >= 0 && ayni < toplam && SecilebilirGecerliMi(ogeler[ayni]))
            {
                return ogeler[ayni];
            }

            Selectable enYakin = null;
            int enAzFark = int.MaxValue;
            for (int nc = 0; nc < sutun; nc++)
            {
                int idx = nr * sutun + nc;
                if (idx >= toplam || !SecilebilirGecerliMi(ogeler[idx])) continue;
                int fark = Mathf.Abs(nc - c);
                if (fark < enAzFark)
                {
                    enAzFark = fark;
                    enYakin = ogeler[idx];
                }
            }

            if (enYakin != null) return enYakin;
        }

        return null;
    }

    /// <summary>
    /// Verilen kök altındaki ilk aktif ve etkileşimli Selectable öğesini bulup EventSystem'de seçer.
    /// Yalnızca panel açılışında çağrılmalıdır (Update içinde kullanılmaz).
    /// </summary>
    public static Selectable IlkSecilebilirSec(Transform kok)
    {
        if (kok == null) return null;

        SecilebilirTamponu.Clear();
        kok.GetComponentsInChildren(false, SecilebilirTamponu);

        Selectable ilk = null;
        for (int i = 0; i < SecilebilirTamponu.Count; i++)
        {
            Selectable s = SecilebilirTamponu[i];
            if (s == null || !s.gameObject.activeInHierarchy || !s.IsInteractable()) continue;
            ilk = s;
            break;
        }

        SecilebilirTamponu.Clear();
        if (ilk != null) Sec(ilk);
        return ilk;
    }

    /// <summary>Verilen Selectable öğesini ilk açılış hover sesi çıkarmadan odaklanır.</summary>
    public static void Sec(Selectable oge)
    {
        if (oge == null || !oge.gameObject.activeInHierarchy || EventSystem.current == null) return;

        SecimSesiBastirildi = true;
        try
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(oge.gameObject);
        }
        finally
        {
            SecimSesiBastirildi = false;
        }
    }

    /// <summary>
    /// EventSystem seçimi boşta kaldıysa (ör. boşluğa tıklandıysa) yön tuşu veya D-Pad/çubuk
    /// hareketinde varsayılan öğeyi yeniden seçer. Update içinde sıfır GC ile çalışır.
    /// </summary>
    public static void SecimiCanliTut(Selectable varsayilan)
    {
        if (varsayilan == null || !varsayilan.gameObject.activeInHierarchy) return;

        EventSystem es = EventSystem.current;
        if (es == null) return;

        GameObject secili = es.currentSelectedGameObject;
        if (secili != null && secili.activeInHierarchy) return;

        bool yonGirdisi = false;
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            yonGirdisi = kb.upArrowKey.wasPressedThisFrame
                         || kb.downArrowKey.wasPressedThisFrame
                         || kb.leftArrowKey.wasPressedThisFrame
                         || kb.rightArrowKey.wasPressedThisFrame
                         || kb.wKey.wasPressedThisFrame
                         || kb.sKey.wasPressedThisFrame
                         || kb.aKey.wasPressedThisFrame
                         || kb.dKey.wasPressedThisFrame;
        }

        if (!yonGirdisi)
        {
            Gamepad gp = Gamepad.current;
            if (gp != null)
            {
                yonGirdisi = gp.dpad.up.wasPressedThisFrame
                             || gp.dpad.down.wasPressedThisFrame
                             || gp.dpad.left.wasPressedThisFrame
                             || gp.dpad.right.wasPressedThisFrame
                             || gp.leftStick.ReadValue().sqrMagnitude > 0.25f;
            }
        }

        if (yonGirdisi)
        {
            Sec(varsayilan);
        }
    }

    /// <summary>Son kullanılan girdi aygıtı oyun koluysa true, klavye/fareyse false döner.</summary>
    public static bool OyunKoluAktifMi()
    {
        Gamepad gp = Gamepad.current;
        if (gp == null) return false;

        double kolZamani = gp.lastUpdateTime;
        if (kolZamani <= 0.0) return false;

        Keyboard kb = Keyboard.current;
        Mouse fare = Mouse.current;
        double klavyeZamani = kb != null ? kb.lastUpdateTime : -1.0;
        double fareZamani = fare != null ? fare.lastUpdateTime : -1.0;

        return kolZamani >= klavyeZamani && kolZamani >= fareZamani;
    }

    /// <summary>Geri tuşuna (Klavye Esc veya Oyun Kolu B/Circle) bu karede basıldı mı?</summary>
    public static bool GeriTusuBasildiMi()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;

        Gamepad gp = Gamepad.current;
        if (gp != null && gp.buttonEast.wasPressedThisFrame) return true;

        return false;
    }

    /// <summary>Duraklatma tuşuna (Klavye Esc veya Oyun Kolu Start) bu karede basıldı mı?</summary>
    public static bool DuraklatmaTusuBasildiMi()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;

        Gamepad gp = Gamepad.current;
        if (gp != null && gp.startButton.wasPressedThisFrame) return true;

        return false;
    }

    /// <summary>Klavye, fare veya oyun kolunda devam ettirme tuşuna bu karede basıldı mı?</summary>
    public static bool HerhangiBirTusBasildiMi()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.anyKey.wasPressedThisFrame) return true;

        Mouse fare = Mouse.current;
        if (fare != null
            && (fare.leftButton.wasPressedThisFrame
                || fare.rightButton.wasPressedThisFrame
                || fare.middleButton.wasPressedThisFrame))
        {
            return true;
        }

        Gamepad gp = Gamepad.current;
        if (gp != null
            && (gp.buttonSouth.wasPressedThisFrame
                || gp.buttonEast.wasPressedThisFrame
                || gp.buttonWest.wasPressedThisFrame
                || gp.buttonNorth.wasPressedThisFrame
                || gp.startButton.wasPressedThisFrame
                || gp.selectButton.wasPressedThisFrame))
        {
            return true;
        }

        return false;
    }

    // =====================================================================
    // İç Yardımcılar
    // =====================================================================

    private static Image[] KenarCercevesiOlustur(Transform parent, float kalinlik, Color renk)
    {
        RectTransform kok = Rect(parent, "SecimCercevesi");

        Image ust = Panel(kok, "Ust", renk);
        ust.raycastTarget = false;
        Anchor(ust.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -kalinlik), Vector2.zero);

        Image alt = Panel(kok, "Alt", renk);
        alt.raycastTarget = false;
        Anchor(alt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, kalinlik));

        Image sol = Panel(kok, "Sol", renk);
        sol.raycastTarget = false;
        Anchor(sol.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(kalinlik, 0f));

        Image sag = Panel(kok, "Sag", renk);
        sag.raycastTarget = false;
        Anchor(sag.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-kalinlik, 0f), Vector2.zero);

        return new[] { ust, alt, sol, sag };
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;

        GameObject go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
    }

    private static Color Hex(byte r, byte g, byte b, float a = 1f)
    {
        return new Color(r / 255f, g / 255f, b / 255f, a);
    }
}

/// <summary>
/// <see cref="UiKit.TusIpucuSatiri"/> tarafından eklenen hafif bileşen;
/// son kullanılan girdi aygıtı değiştikçe (klavye / oyun kolu) metni sıfır GC ile günceller.
/// </summary>
public sealed class UiTusIpucu : MonoBehaviour
{
    private TextMeshProUGUI yazi;
    private string klavyeMetni;
    private string oyunKoluMetni;
    private int sonAygitDurumu = -1;

    /// <summary>Hedef metin ve aygıt bazlı ipucu dizgilerini bağlar.</summary>
    public void Bagla(TextMeshProUGUI hedefYazi, string klavye, string oyunKolu)
    {
        yazi = hedefYazi;
        klavyeMetni = klavye ?? string.Empty;
        oyunKoluMetni = oyunKolu ?? string.Empty;
        sonAygitDurumu = -1;
        Yenile(true);
    }

    /// <summary>İpucu metinlerini çalışma zamanında günceller.</summary>
    public void MetinleriGuncelle(string klavye, string oyunKolu)
    {
        klavyeMetni = klavye ?? string.Empty;
        oyunKoluMetni = oyunKolu ?? string.Empty;
        Yenile(true);
    }

    private void OnEnable()
    {
        Yenile(true);
    }

    private void Update()
    {
        Yenile(false);
    }

    private void Yenile(bool zorla)
    {
        if (yazi == null) return;

        int durum = UiKit.OyunKoluAktifMi() ? 1 : 0;
        if (!zorla && durum == sonAygitDurumu) return;

        sonAygitDurumu = durum;
        yazi.text = durum == 1 ? oyunKoluMetni : klavyeMetni;
    }
}

/// <summary>
/// <see cref="UiKit.Ac"/> ve <see cref="UiKit.Kapat"/> çağrılarını unscaledDeltaTime ile
/// 0.15 sn alfa + hafif ölçek geçişiyle çalıştıran hafif bileşen (sıfır GC).
/// </summary>
public sealed class UiPanelGecis : MonoBehaviour
{
    private CanvasGroup grup;
    private RectTransform olcekHedefi;
    private Action tamamlaninca;

    private bool animasyonAktif;
    private bool aciliyor;
    private float basAlfa;
    private float hedefAlfa;
    private float basOlcek;
    private float hedefOlcek;
    private float gecenSure;
    private float toplamSure;

    /// <summary>Panel şu anda açılma/kapanma geçişinde mi?</summary>
    public bool Geciste => animasyonAktif;

    /// <summary>Açılış animasyonunu başlatır.</summary>
    public void AcBaslat(CanvasGroup hedefGrup, RectTransform hedefRect, float sure, Action bitince)
    {
        grup = hedefGrup;
        olcekHedefi = hedefRect;
        tamamlaninca = bitince;
        aciliyor = true;

        float temizSure = Mathf.Max(0.01f, sure);
        grup.interactable = true;
        grup.blocksRaycasts = true;

        basAlfa = animasyonAktif ? grup.alpha : 0f;
        hedefAlfa = 1f;
        basOlcek = (animasyonAktif && olcekHedefi != null) ? olcekHedefi.localScale.x : UiKit.PanelBaslangicOlcek;
        hedefOlcek = 1f;
        gecenSure = 0f;
        toplamSure = temizSure;
        animasyonAktif = true;

        grup.alpha = basAlfa;
        if (olcekHedefi != null) olcekHedefi.localScale = new Vector3(basOlcek, basOlcek, 1f);
    }

    /// <summary>Kapanış animasyonunu başlatır; bitince GameObject devre dışı bırakılır.</summary>
    public void KapatBaslat(CanvasGroup hedefGrup, RectTransform hedefRect, float sure, Action bitince)
    {
        grup = hedefGrup;
        olcekHedefi = hedefRect;
        tamamlaninca = bitince;
        aciliyor = false;

        float temizSure = Mathf.Max(0.01f, sure);
        grup.interactable = false;
        grup.blocksRaycasts = false;

        basAlfa = grup.alpha;
        hedefAlfa = 0f;
        basOlcek = olcekHedefi != null ? olcekHedefi.localScale.x : 1f;
        hedefOlcek = UiKit.PanelBaslangicOlcek;
        gecenSure = 0f;
        toplamSure = temizSure;
        animasyonAktif = true;
    }

    private void OnDisable()
    {
        animasyonAktif = false;
        tamamlaninca = null;
        if (olcekHedefi != null) olcekHedefi.localScale = Vector3.one;
    }

    private void Update()
    {
        if (!animasyonAktif || grup == null) return;

        gecenSure += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(gecenSure / toplamSure);
        float inv = 1f - t;
        float ease = 1f - inv * inv * inv;

        grup.alpha = Mathf.Lerp(basAlfa, hedefAlfa, ease);
        if (olcekHedefi != null)
        {
            float s = Mathf.Lerp(basOlcek, hedefOlcek, ease);
            olcekHedefi.localScale = new Vector3(s, s, 1f);
        }

        if (t < 1f) return;

        animasyonAktif = false;
        grup.alpha = hedefAlfa;
        if (olcekHedefi != null) olcekHedefi.localScale = Vector3.one;

        Action cb = tamamlaninca;
        tamamlaninca = null;

        if (!aciliyor)
        {
            gameObject.SetActive(false);
        }

        cb?.Invoke();
    }
}

/// <summary>
/// <see cref="UiKit.Button"/> ve <see cref="UiKit.Slider"/> öğelerinde hover, odaklanma ve
/// devre dışı (interactable=false) durumlarını belirgin altın çerçeveyle gösterir.
/// </summary>
public sealed class UiDugmeVurgu : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
{
    private Selectable secilebilir;
    private Image[] cerceveKenarlari;
    private Image tekCerceve;
    private TMP_Text etiket;
    private Color normalRenk;
    private Color odakRenk;
    private float normalKalinlik = 2f;
    private float odakKalinlik = 3f;
    private bool secili;
    private bool uzerinde;

    /// <summary>Dört kenarlı çerçeve şeritlerini bağlar.</summary>
    public void BaglaCoklu(
        Selectable hedef,
        Image[] kenarlar,
        TMP_Text hedefEtiket,
        Color normal,
        Color odak,
        float kalinlikNormal,
        float kalinlikOdak)
    {
        secilebilir = hedef;
        cerceveKenarlari = kenarlar;
        tekCerceve = null;
        etiket = hedefEtiket;
        normalRenk = normal;
        odakRenk = odak;
        normalKalinlik = kalinlikNormal;
        odakKalinlik = kalinlikOdak;
        DurumuYenile();
    }

    /// <summary>Tekil çerçeve grafiğini (ör. Slider dış çerçevesi) bağlar.</summary>
    public void BaglaTekli(Selectable hedef, Image cerceve, TMP_Text hedefEtiket, Color normal, Color odak)
    {
        secilebilir = hedef;
        cerceveKenarlari = null;
        tekCerceve = cerceve;
        etiket = hedefEtiket;
        normalRenk = normal;
        odakRenk = odak;
        DurumuYenile();
    }

    public void OnSelect(BaseEventData eventData)
    {
        secili = true;
        DurumuYenile();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        secili = false;
        DurumuYenile();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        uzerinde = true;
        DurumuYenile();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        uzerinde = false;
        DurumuYenile();
    }

    private void OnEnable()
    {
        DurumuYenile();
    }

    private void OnDisable()
    {
        secili = false;
        uzerinde = false;
        DurumuYenile();
    }

    private void OnCanvasGroupChanged()
    {
        DurumuYenile();
    }

    /// <summary>Seçim, hover ve interactable durumuna göre çerçeve rengini ve kalınlığını günceller.</summary>
    public void DurumuYenile()
    {
        bool etkin = secilebilir == null || secilebilir.IsInteractable();
        bool vurgulu = etkin && (secili || uzerinde);

        Color hedefRenk;
        if (!etkin)
        {
            hedefRenk = new Color(UiKit.Locked.r, UiKit.Locked.g, UiKit.Locked.b, 0.50f);
        }
        else
        {
            hedefRenk = vurgulu ? odakRenk : normalRenk;
        }

        if (tekCerceve != null)
        {
            tekCerceve.color = hedefRenk;
        }

        if (cerceveKenarlari != null && cerceveKenarlari.Length == 4)
        {
            float kalinlik = vurgulu ? odakKalinlik : normalKalinlik;

            // 0: Ust, 1: Alt, 2: Sol, 3: Sag
            if (cerceveKenarlari[0] != null)
            {
                cerceveKenarlari[0].color = hedefRenk;
                cerceveKenarlari[0].rectTransform.offsetMin = new Vector2(0f, -kalinlik);
            }
            if (cerceveKenarlari[1] != null)
            {
                cerceveKenarlari[1].color = hedefRenk;
                cerceveKenarlari[1].rectTransform.offsetMax = new Vector2(0f, kalinlik);
            }
            if (cerceveKenarlari[2] != null)
            {
                cerceveKenarlari[2].color = hedefRenk;
                cerceveKenarlari[2].rectTransform.offsetMax = new Vector2(kalinlik, 0f);
            }
            if (cerceveKenarlari[3] != null)
            {
                cerceveKenarlari[3].color = hedefRenk;
                cerceveKenarlari[3].rectTransform.offsetMin = new Vector2(-kalinlik, 0f);
            }
        }

        if (etiket != null)
        {
            etiket.alpha = etkin ? 1f : 0.45f;
        }
    }
}
