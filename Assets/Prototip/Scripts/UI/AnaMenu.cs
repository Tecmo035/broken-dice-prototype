using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Oyunun açılış ekranı. Devam Et / Yeni Oyun / Ayarlar / Çıkış seçeneklerini kod ile kurar.
/// Hangi seçenek seçilirse seçilsin oyun HER ZAMAN Son Sığınak'ta (lobi) başlar: oyun sahnesi
/// yüklenince DungeonManager koşu başlatmadan doğrudan lobiye ışınlar; zindan koşusu asla kaydedilmez.
/// </summary>
public class AnaMenu : MonoBehaviour
{
    [Header("Sahne")]
    [SerializeField, Tooltip("Yeni Oyun ve Devam Et ile yüklenecek oyun sahnesinin adı (Build Settings'te olmalı).")]
    private string oyunSahnesi = "Prototip";

    [Header("Arka Plan")]
    [SerializeField, Tooltip("Menü arkasında yavaşça dönen nesne (Tanrısal Zar).")]
    private Transform donenNesne;
    [SerializeField, Tooltip("Dönen nesnenin derece/saniye dönüş hızı.")]
    private float donusHizi = 6f;
    [SerializeField, Tooltip("Dönen nesnenin yukarı-aşağı süzülme genliği.")]
    private float suzulmeGenligi = 0.08f;

    [Header("Görünüm")]
    [SerializeField, Tooltip("Oyun başlığı.")]
    private string baslik = "BROKEN DICE";
    [SerializeField, Tooltip("Başlık altındaki tek cümlelik açıklama.")]
    private string altBaslik = "Kırık zarın son sığınağı — zarlarını at, Kırıntı topla, parçaları sunağa döndür.";
    [SerializeField, Tooltip("Açılış ve sahne geçişi kararma süresi (saniye).")]
    private float kararmaSuresi = 0.6f;

    private Canvas canvas;
    private GameObject anaGrup;
    private RectTransform anaGrupRect;
    private CanvasGroup anaGrupFader;

    private GameObject onayGrubu;
    private RectTransform onayPanelRect;
    private CanvasGroup onayGrubuFader;

    private CanvasGroup karartma;
    private AyarlarPaneli ayarlar;
    private Button ilkDugme;
    private Button ayarlarDugmesi;
    private Button yeniOyunDugmesi;
    private Button onayEvet;
    private Button onayHayir;

    private readonly List<Selectable> anaDugmeler = new List<Selectable>(4);
    private readonly List<Selectable> onayDugmeleri = new List<Selectable>(2);

    private Vector3 donenBaslangic;
    private bool geciste;
    private bool onayAcik;

    private void Awake()
    {
        // Menüye her dönüşte zaman ölçeği ve duraklatma sıfırlanır
        GamePause.ForceResume();
        if (donenNesne != null) donenBaslangic = donenNesne.localPosition;
        ArayuzuKur();
    }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void Start()
    {
        AudioManager.AmbiyansDegistir(AmbiyansTuru.Siginak);
        StartCoroutine(Solma(1f, 0f));
        UiKit.GezinmeBagla(anaDugmeler, true, true);
        UiKit.Sec(ilkDugme);
    }

    private void Update()
    {
        if (donenNesne != null)
        {
            donenNesne.Rotate(Vector3.up, donusHizi * Time.unscaledDeltaTime, Space.World);
            donenNesne.localPosition = donenBaslangic + Vector3.up * (Mathf.Sin(Time.unscaledTime * 0.8f) * suzulmeGenligi);
        }

        if (geciste) return;

        if (UiKit.GeriTusuBasildiMi())
        {
            GeriDon();
            return;
        }

        // Klavye / oyun kolu odağı boşluğa düştüyse aktif ekranda ilk öğeye geri döndür
        if (ayarlar != null && ayarlar.Acik)
        {
            UiKit.SecimiCanliTut(ayarlar.IlkSecilebilir);
        }
        else if (onayAcik)
        {
            UiKit.SecimiCanliTut(onayHayir);
        }
        else
        {
            UiKit.SecimiCanliTut(ilkDugme);
        }
    }

    // =====================================================================
    // Arayüz kurulumu
    // =====================================================================

    private void ArayuzuKur()
    {
        canvas = UiKit.CreateCanvas("AnaMenuCanvas", 100);

        // Sol taraftan sağa açılan koyu panel: metin okunur, sağdaki Tanrısal Zar görünür kalır
        Image solGolge = UiKit.Panel(canvas.transform, "SolGolge", new Color(0.03f, 0.03f, 0.04f, 0.80f));
        UiKit.Anchor(solGolge.rectTransform, Vector2.zero, new Vector2(0.48f, 1f), Vector2.zero, Vector2.zero);

        anaGrupRect = UiKit.Rect(canvas.transform, "AnaGrup");
        anaGrup = anaGrupRect.gameObject;
        anaGrupFader = UiKit.Fader(anaGrup);

        // Ortak başlık + tek cümle açıklama (sol hizalı, sağdaki zarı örtmeden)
        RectTransform baslikKabugu = UiKit.EkranBasligi(
            anaGrup.transform,
            baslik,
            altBaslik,
            TextAlignmentOptions.Left,
            72f,
            UiKit.GovdeYaziBoyutu);
        UiKit.Anchor(baslikKabugu, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(110f, -340f), new Vector2(840f, -150f));

        float y = -410f;
        Button devam = null;
        if (SaveSystem.Exists)
        {
            devam = MenuDugmesi("DevamEt", "DEVAM ET", ref y, DevamEt);
        }

        yeniOyunDugmesi = MenuDugmesi("YeniOyun", "YENİ OYUN", ref y, YeniOyunIstegi);
        ayarlarDugmesi = MenuDugmesi("Ayarlar", "AYARLAR", ref y, AyarlariAc);
        MenuDugmesi("Cikis", "ÇIKIŞ", ref y, Cik);
        ilkDugme = devam != null ? devam : yeniOyunDugmesi;

        // Alt tuş ipucu çubuğu (aktif cihaza göre değişir)
        UiKit.TusIpucuSatiri(
            anaGrup.transform,
            "Ok/WASD: Gez  ·  Enter: Seç",
            "D-Pad/Sol Çubuk: Gez  ·  A: Seç",
            UiKit.GovdeYaziBoyutu);

        OnayPaneliniKur();
        ayarlar = new AyarlarPaneli(canvas.transform, AyarlariKapat);

        Image kararmaPaneli = UiKit.Panel(canvas.transform, "Karartma", Color.black);
        karartma = UiKit.Fader(kararmaPaneli.gameObject);
        karartma.alpha = 1f;
        karartma.blocksRaycasts = false;
        kararmaPaneli.raycastTarget = false;
    }

    private Button MenuDugmesi(string ad, string yazi, ref float y, System.Action tiklama)
    {
        Button dugme = UiKit.Button(anaGrup.transform, ad, yazi, 30f, () => tiklama());
        UiKit.Anchor((RectTransform)dugme.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(110f, y - 68f), new Vector2(530f, y));
        TextMeshProUGUI etiket = dugme.GetComponentInChildren<TextMeshProUGUI>();
        if (etiket != null) etiket.fontStyle = FontStyles.Bold;

        anaDugmeler.Add(dugme);
        y -= 86f;
        return dugme;
    }

    private void OnayPaneliniKur()
    {
        Image perde = UiKit.Panel(canvas.transform, "OnayPerde", new Color(0.02f, 0.02f, 0.03f, 0.72f));
        onayGrubu = perde.gameObject;
        onayGrubuFader = UiKit.Fader(onayGrubu);

        Image cerceve = UiKit.Panel(perde.transform, "OnayPaneli", UiKit.PanelBorder);
        onayPanelRect = cerceve.rectTransform;
        UiKit.Anchor(onayPanelRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-430f, -210f), new Vector2(430f, 210f));

        Image arka = UiKit.Panel(cerceve.transform, "Icerik", UiKit.PanelBg);
        UiKit.Anchor(arka.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        UiKit.EkranBasligi(
            arka.transform,
            "YENİ OYUN",
            "Mevcut kayıt silinir ve Sığınak'ta sıfırdan başlanır.",
            TextAlignmentOptions.Center,
            42f,
            UiKit.GovdeYaziBoyutu);

        TextMeshProUGUI soru = UiKit.Label(
            arka.transform,
            "Soru",
            "Kayıtlı bütün ilerleme (Kırıntı, statlar, zar yüzü ve parçalar) kalıcı olarak silinecek.\nEmin misin?",
            UiKit.GovdeYaziBoyutu,
            UiKit.Text,
            TextAlignmentOptions.Center);
        UiKit.Anchor(soru.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(36f, -242f), new Vector2(-36f, -134f));

        onayEvet = UiKit.Button(arka.transform, "Evet", "SİL VE BAŞLA", 26f, YeniOyunBaslat);
        UiKit.Anchor((RectTransform)onayEvet.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-340f, 68f), new Vector2(-20f, 130f));

        onayHayir = UiKit.Button(arka.transform, "Hayir", "VAZGEÇ", 26f, OnayiKapat);
        UiKit.Anchor((RectTransform)onayHayir.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(20f, 68f), new Vector2(340f, 130f));

        onayDugmeleri.Add(onayEvet);
        onayDugmeleri.Add(onayHayir);

        UiKit.TusIpucuSatiri(
            arka.transform,
            "Sol/Sağ: Gez  ·  Enter: Seç  ·  Esc: Vazgeç",
            "D-Pad/Sol Çubuk: Gez  ·  A: Seç  ·  B: Vazgeç",
            UiKit.GovdeYaziBoyutu);

        onayGrubuFader.alpha = 0f;
        onayGrubu.SetActive(false);
    }

    // =====================================================================
    // Seçenekler
    // =====================================================================

    private void DevamEt()
    {
        OyunuYukle();
    }

    private void YeniOyunIstegi()
    {
        if (!SaveSystem.Exists)
        {
            YeniOyunBaslat();
            return;
        }

        onayAcik = true;
        UiKit.Kapat(anaGrupFader, anaGrupRect, UiKit.PanelGecisSuresi, false);
        UiKit.Ac(onayGrubuFader, onayPanelRect, UiKit.PanelGecisSuresi, true);
        UiKit.GezinmeBagla(onayDugmeleri, false, true);
        UiKit.Sec(onayHayir);
    }

    private void YeniOyunBaslat()
    {
        // Kayıt silinir; PlayerProgress oyun sahnesinde Awake'te temiz başlangıç verisi kurar
        SaveSystem.Delete();
        OyunuYukle();
    }

    private void OnayiKapat()
    {
        if (!onayAcik) return;
        onayAcik = false;

        UiKit.Kapat(onayGrubuFader, onayPanelRect, UiKit.PanelGecisSuresi, true);
        UiKit.Ac(anaGrupFader, anaGrupRect, UiKit.PanelGecisSuresi, false);
        UiKit.GezinmeBagla(anaDugmeler, true, true);
        UiKit.Sec(yeniOyunDugmesi != null ? yeniOyunDugmesi : ilkDugme);
    }

    private void AyarlariAc()
    {
        UiKit.Kapat(anaGrupFader, anaGrupRect, UiKit.PanelGecisSuresi, false);
        ayarlar.Goster(true);
    }

    private void AyarlariKapat()
    {
        ayarlar.Goster(false);
        UiKit.Ac(anaGrupFader, anaGrupRect, UiKit.PanelGecisSuresi, false);
        UiKit.GezinmeBagla(anaDugmeler, true, true);
        UiKit.Sec(ayarlarDugmesi != null ? ayarlarDugmesi : ilkDugme);
    }

    private void GeriDon()
    {
        if (geciste) return;
        if (ayarlar != null && ayarlar.Acik) AyarlariKapat();
        else if (onayAcik) OnayiKapat();
    }

    private void Cik()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OyunuYukle()
    {
        if (geciste) return;
        geciste = true;
        StartCoroutine(YuklemeAkisi());
    }

    private IEnumerator YuklemeAkisi()
    {
        karartma.blocksRaycasts = true;
        yield return Solma(0f, 1f);
        SceneManager.LoadScene(oyunSahnesi, LoadSceneMode.Single);
    }

    private IEnumerator Solma(float bas, float bit)
    {
        float t = 0f;
        while (t < kararmaSuresi)
        {
            t += Time.unscaledDeltaTime;
            karartma.alpha = Mathf.Lerp(bas, bit, Mathf.Clamp01(t / kararmaSuresi));
            yield return null;
        }
        karartma.alpha = bit;
    }
}
