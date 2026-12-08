using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Fısıltı Ruhu ("kostüm odası") etkileşimiyle açılan kostüm seçme ve satın alma paneli.
/// - Tamamı <see cref="UiKit"/> stiliyle kurulur (başlık + tek cümle açıklama, fiyat rozeti,
///   tuş ipuçları, açılış/kapanış animasyonu ve ses, tam oyun kolu/klavye gezinmesi).
/// - Solda kostüm listesi (açık olanlar renkli, kilitliler siluet rozeti + açılma koşulu).
/// - Ortada uzak bir sahne noktasında, ayrı katman/kamera/ışıkla dönen 3B Elçi önizlemesi
///   (RenderTexture, UnscaledTime Idle animasyonu; kilitli kostümler koyu Unlit siluet).
/// - Altta seçili kostümün açıklaması, fiyat/koşul rozeti ve Giy / Giyildi / Satın Al düğmesi.
/// - Panel açıkken <see cref="GamePause"/> oyunu duraklatır; kapalıyken önizleme kamerası ve
///   ışıkları tamamen devre dışı kalır.
/// </summary>
public class KostumPaneli : MonoBehaviour
{
    /// <summary>Sahnedeki tek kostüm paneli örneği.</summary>
    public static KostumPaneli Instance { get; private set; }

    /// <summary>Önizleme katmanı için varsayılan ad (TagManager'da yoksa 31 kullanılır).</summary>
    public const string OnizlemeKatmanAdi = "KostumOnizleme";

    private sealed class SatirOdakDinleyici : MonoBehaviour, ISelectHandler
    {
        private int indeks;
        private Action<int> secilince;

        public void Bagla(int satirIndeksi, Action<int> callback)
        {
            indeks = satirIndeksi;
            secilince = callback;
        }

        public void OnSelect(BaseEventData eventData)
        {
            secilince?.Invoke(indeks);
        }
    }

    private sealed class KostumSatirGorunumu
    {
        public string Id;
        public Button Dugme;
        public Image RozetKutu;
        public Image AktifSerit;
        public TextMeshProUGUI AdYazisi;
        public TextMeshProUGUI DurumYazisi;
    }

    private static readonly Color[] KostumVurguRenkleri =
    {
        new Color(0.82f, 0.65f, 0.36f, 1f), // Gezgin
        new Color(0.84f, 0.78f, 0.64f, 1f), // Kemik Oymacı
        new Color(0.76f, 0.54f, 0.90f, 1f), // Kader Rahibesi
        new Color(0.42f, 0.78f, 0.56f, 1f), // Mahzen Kaçağı
        new Color(0.56f, 0.72f, 0.36f, 1f)  // Çürük Orman Peleriği
    };

    private static readonly Color SiluetKutuRengi = new Color(0.05f, 0.05f, 0.07f, 1f);
    private static readonly Color OnizlemeArkaPlan = new Color(0.065f, 0.070f, 0.095f, 1f);
    private static readonly Color OnizlemeSiluetRenk = new Color(0.025f, 0.028f, 0.038f, 1f);
    private static readonly Color SatirSeciliDolgu = new Color(0.18f, 0.16f, 0.12f, 0.98f);
    private static readonly Color SatirNormalDolgu = new Color(0.10f, 0.11f, 0.14f, 0.94f);
    private static readonly Color OnayDolgu = new Color(0.22f, 0.18f, 0.09f, 0.96f);

    [Header("Referanslar (KostumKurucu Bağlar)")]
    [SerializeField, Tooltip("Oyuncudaki KostumUygulayici bileşeni (boşsa KostumUygulayici.Instance kullanılır).")]
    private KostumUygulayici kostumUygulayici;
    [SerializeField, Tooltip("3B önizleme için örneklenen Elci.fbx varlığı.")]
    private GameObject elciFbxPrefab;
    [SerializeField, Tooltip("Önizleme Elçi'sinin Idle oynatması için AnimatorController (Elci.controller).")]
    private RuntimeAnimatorController elciController;

    [Header("Canvas ve Pencere (1920x1080)")]
    [SerializeField, Tooltip("Panel Canvas sıralama önceliği (HUD üstünde, duraklatma altında).")]
    private int canvasSortOrder = 106;
    [SerializeField, Tooltip("Ana pencere genişliği (piksel).")]
    private float pencereGenislik = 1480f;
    [SerializeField, Tooltip("Ana pencere yüksekliği (piksel).")]
    private float pencereYukseklik = 920f;

    [Header("3B Önizleme Sahnesi")]
    [SerializeField, Tooltip("Önizleme sahnesinin dünya konumu (Y=0 olmalı ki yeraltı solması etkilemesin).")]
    private Vector3 onizlemeSahneKonumu = new Vector3(0f, 0f, -600f);
    [SerializeField, Range(8, 31), Tooltip("Önizleme kamerası ve modelinin kullanacağı katman indeksi.")]
    private int onizlemeKatmani = 31;
    [SerializeField, Tooltip("Önizleme Elçi'sinin saniyedeki yavaş dönüş hızı (derece/sn).")]
    private float onizlemeDonusHizi = 24f;
    [SerializeField, Tooltip("RenderTexture genişliği (piksel).")]
    private int onizlemeGenislik = 768;
    [SerializeField, Tooltip("RenderTexture yüksekliği (piksel).")]
    private int onizlemeYukseklik = 1024;

    private Canvas canvas;
    private GameObject perdeKok;
    private CanvasGroup perdeGrubu;
    private RectTransform pencereRect;
    private TextMeshProUGUI kirintiSayacYazisi;

    private KostumSatirGorunumu[] satirlar;
    private RawImage onizlemeGorsel;
    private TextMeshProUGUI onizlemeDurumEtiketi;
    private TextMeshProUGUI detayAdYazisi;
    private TextMeshProUGUI detayAciklamaYazisi;
    private TextMeshProUGUI fiyatRozetiYazisi;
    private Button aksiyonDugmesi;
    private GameObject rozetNesnesi;
    private TextMeshProUGUI aksiyonDugmeYazisi;
    private Button kapatDugmesi;
    private CanvasGroup onayGrubu;
    private TextMeshProUGUI onayYazisi;

    // 3B önizleme nesneleri (panel kapalıyken devre dışı)
    private GameObject onizlemeKok;
    private Transform onizlemePivot;
    private GameObject onizlemeElci;
    private Animator onizlemeAnimator;
    private Camera onizlemeKamerasi;
    private RenderTexture onizlemeHedefDoku;
    private Material siluetMateryali;

    private bool acik;
    private int seciliIndeks;
    private Selectable varsayilanSecim;
    private float onayKalanSure;
    private float onizlemeVurguSuresi;
    private int etkinOnizlemeKatmani = 31;

    private static readonly int IdleDurumHash = Animator.StringToHash("Idle");
    private static readonly int SpeedParamHash = Animator.StringToHash("Speed");

    /// <summary>Kostüm paneli şu anda açık mı?</summary>
    public bool Acik => acik;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void StatikleriSifirla()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        etkinOnizlemeKatmani = KatmaniCoz();
        ArayuzuKur();
        GizleAninda();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;

        if (acik)
        {
            acik = false;
            GamePause.ForceResume();
        }

        OnizlemeyiTemizle();

        if (siluetMateryali != null)
        {
            Destroy(siluetMateryali);
            siluetMateryali = null;
        }

        if (canvas != null)
        {
            Destroy(canvas.gameObject);
            canvas = null;
        }
    }

    /// <summary>Kostüm panelini animasyon ve sesle açar, oyunu duraklatır ve 3B önizlemeyi etkinleştirir.</summary>
    public void Ac(NpcData npc = null)
    {
        if (acik) return;
        if (canvas == null) ArayuzuKur();
        if (kostumUygulayici == null) kostumUygulayici = KostumUygulayici.Instance;

        acik = true;
        onayKalanSure = 0f;
        onizlemeVurguSuresi = 0f;
        if (onayGrubu != null) onayGrubu.alpha = 0f;

        // Açılışta oyuncunun şu an giyili kostümü seçili başlasın.
        PlayerProgress progress = PlayerProgress.Instance;
        string giyiliId = progress != null ? progress.SelectedCostume : KostumKatalogu.VarsayilanKostumId;
        int baslangicIndeks = KostumKatalogu.IndeksBul(giyiliId);
        seciliIndeks = baslangicIndeks >= 0 ? baslangicIndeks : 0;

        OnizlemeyiHazirlaVeAc();
        if (onizlemePivot != null) onizlemePivot.localRotation = Quaternion.Euler(0f, 18f, 0f);

        GamePause.Set(true);
        UiKit.Ac(perdeGrubu, pencereRect, UiKit.PanelGecisSuresi, true);

        TumunuYenile();
        GezinmeyiBagla();

        if (satirlar != null && seciliIndeks >= 0 && seciliIndeks < satirlar.Length && satirlar[seciliIndeks] != null)
        {
            varsayilanSecim = satirlar[seciliIndeks].Dugme;
            UiKit.Sec(varsayilanSecim);
        }
    }

    /// <summary>Kostüm panelini animasyon ve sesle kapatır, 3B önizlemeyi devre dışı bırakır ve oyunu devam ettirir.</summary>
    public void Kapat()
    {
        if (!acik) return;

        acik = false;
        varsayilanSecim = null;
        onayKalanSure = 0f;
        onizlemeVurguSuresi = 0f;
        if (onayGrubu != null) onayGrubu.alpha = 0f;

        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        if (onizlemeKok != null && onizlemeKok.activeSelf)
        {
            onizlemeKok.SetActive(false);
        }

        GamePause.Set(false);
        UiKit.Kapat(perdeGrubu, pencereRect, UiKit.PanelGecisSuresi, true);
    }

    private void Update()
    {
        if (!acik) return;

        float udt = Time.unscaledDeltaTime;

        // 3B Elçi önizlemesini oyun duraklatılmışken bile yavaşça döndür.
        if (onizlemePivot != null)
        {
            onizlemePivot.Rotate(Vector3.up, onizlemeDonusHizi * udt, Space.Self);

            if (onizlemeVurguSuresi > 0f)
            {
                onizlemeVurguSuresi = Mathf.Max(0f, onizlemeVurguSuresi - udt);
                float t = onizlemeVurguSuresi / 0.18f;
                float olcek = 1f + 0.055f * Mathf.Sin(t * Mathf.PI);
                onizlemePivot.localScale = new Vector3(olcek, olcek, olcek);
            }
            else if (onizlemePivot.localScale != Vector3.one)
            {
                onizlemePivot.localScale = Vector3.one;
            }
        }

        // Kısa satın alma/giyme onay şeridi solması.
        if (onayKalanSure > 0f && onayGrubu != null)
        {
            onayKalanSure -= udt;
            if (onayKalanSure <= 0f)
            {
                onayKalanSure = 0f;
                onayGrubu.alpha = 0f;
            }
            else if (onayKalanSure < 0.45f)
            {
                onayGrubu.alpha = Mathf.Clamp01(onayKalanSure / 0.45f);
            }
            else
            {
                onayGrubu.alpha = 1f;
            }
        }

        if (GamePause.ChangedThisFrame) return;

        if (UiKit.GeriTusuBasildiMi())
        {
            Kapat();
            return;
        }

        UiKit.SecimiCanliTut(varsayilanSecim);
    }

    // =====================================================================
    // Arayüz Kurulumu (UiKit, 1920x1080)
    // =====================================================================

    private void ArayuzuKur()
    {
        if (canvas != null) return;

        canvas = UiKit.CreateCanvas("KostumPaneliCanvas", canvasSortOrder);
        Transform root = canvas.transform;

        Image perde = UiKit.Panel(root, "Perde", UiKit.Bg);
        perde.raycastTarget = true;
        perdeKok = perde.gameObject;
        perdeGrubu = UiKit.Fader(perdeKok);

        float w = Mathf.Max(1420f, pencereGenislik);
        float h = Mathf.Max(880f, pencereYukseklik);

        Image pencereCerceve = UiKit.Panel(perde.transform, "PencereCerceve", UiKit.PanelBorder);
        pencereCerceve.raycastTarget = false;
        pencereRect = pencereCerceve.rectTransform;
        pencereRect.anchorMin = new Vector2(0.5f, 0.5f);
        pencereRect.anchorMax = new Vector2(0.5f, 0.5f);
        pencereRect.pivot = new Vector2(0.5f, 0.5f);
        pencereRect.sizeDelta = new Vector2(w, h);

        Image pencereIc = UiKit.Panel(pencereRect, "PencereIc", UiKit.PanelBg);
        UiKit.Anchor(pencereIc.rectTransform, Vector2.zero, Vector2.one, new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        // 1) Üst başlık + tek cümle açıklama + sağ üst Kırıntı kutusu
        BasligiKur(pencereIc.transform);

        // 2) Gövde: sol liste + orta 3B önizleme + alt detay/aksiyon alanı
        RectTransform govde = UiKit.Rect(pencereIc.transform, "Govde");
        UiKit.Anchor(govde, Vector2.zero, Vector2.one, new Vector2(28f, 62f), new Vector2(-28f, -138f));

        SolListeyiKur(govde);
        OrtaOnizlemeyiKur(govde);
        AltDetayAlaniKur(govde);

        // 3) En altta girdi aygıtına duyarlı tuş ipuçları
        UiKit.TusIpucuSatiri(
            pencereIc.transform,
            "Ok/WASD: Kostüm Seç  ·  Sağ Ok / Tık: Eylem  ·  Enter: Onayla  ·  Esc: Kapat",
            "D-Pad/Sol Çubuk: Gez  ·  A: Onayla  ·  B: Kapat",
            UiKit.GovdeYaziBoyutu);
    }

    private void BasligiKur(Transform parent)
    {
        RectTransform kabuk = UiKit.EkranBasligi(
            parent,
            "KOSTÜMLER",
            "Fısıltı Ruhu'nun sakladığı kıyafetleri incele, aç ve Elçi'ye giydir.",
            TextAlignmentOptions.Left,
            44f,
            UiKit.GovdeYaziBoyutu);

        // Fısıltı Ruhu vurgu şeridi (nötr-mor ton; altın yalnızca oyuncuya/Kırıntı'ya ayrılır)
        Image serit = UiKit.Panel(kabuk, "NpcSerit", new Color(0.72f, 0.58f, 0.88f, 1f));
        serit.raycastTarget = false;
        UiKit.Anchor(serit.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 12f), new Vector2(6f, -6f));

        Transform baslikT = kabuk.Find("Baslik");
        if (baslikT != null && baslikT.TryGetComponent(out TextMeshProUGUI baslikYazi))
        {
            baslikYazi.characterSpacing = 4f;
            UiKit.Anchor(baslikYazi.rectTransform, new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(20f, -56f), new Vector2(-12f, 0f));
        }

        Transform aciklamaT = kabuk.Find("Aciklama");
        if (aciklamaT != null && aciklamaT.TryGetComponent(out TextMeshProUGUI aciklamaYazi))
        {
            aciklamaYazi.textWrappingMode = TextWrappingModes.NoWrap;
            aciklamaYazi.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Anchor(aciklamaYazi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -96f), new Vector2(0f, -58f));
        }

        // Sağ üstte oyuncunun Kader Kırıntısı kutusu
        Image kirintiKutu = UiKit.Panel(kabuk, "KirintiKutu", new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.55f));
        kirintiKutu.raycastTarget = false;
        UiKit.Anchor(kirintiKutu.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-360f, -54f), new Vector2(0f, -2f));

        Image kirintiIc = UiKit.Panel(kirintiKutu.transform, "Dolgu", UiKit.Bg);
        kirintiIc.raycastTarget = false;
        UiKit.Anchor(kirintiIc.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        kirintiSayacYazisi = UiKit.Label(kirintiIc.transform, "KirintiYazi", "Kader Kırıntısı: 0", 24f, UiKit.Gold, TextAlignmentOptions.Center);
        kirintiSayacYazisi.fontStyle = FontStyles.Bold;
        kirintiSayacYazisi.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(kirintiSayacYazisi.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 2f), new Vector2(-12f, -2f));
    }

    private void SolListeyiKur(Transform parent)
    {
        // Sol sütun: 480 px genişlik, üstten alttaki detay kutusuna kadar (alt boşluk 204 px).
        Image cerceve = UiKit.Panel(parent, "SolListeCerceve", UiKit.PanelBorder);
        cerceve.raycastTarget = false;
        UiKit.Anchor(cerceve.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 206f), new Vector2(490f, 0f));

        Image dolgu = UiKit.Panel(cerceve.transform, "SolListeDolgu", UiKit.Bg);
        dolgu.raycastTarget = false;
        UiKit.Anchor(dolgu.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        TextMeshProUGUI baslik = UiKit.Label(dolgu.transform, "ListeBaslik", "KOSTÜM LİSTESİ", 18f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
        baslik.fontStyle = FontStyles.Bold;
        baslik.characterSpacing = 3f;
        baslik.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(baslik.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -38f), new Vector2(-18f, -10f));

        int adet = KostumKatalogu.Sayi;
        satirlar = new KostumSatirGorunumu[adet];

        const float satirYukseklik = 84f;
        const float satirAralik = 10f;
        float baslangicY = -48f;

        for (int i = 0; i < adet; i++)
        {
            KostumTanimi tanim = KostumKatalogu.Hepsi[i];
            int yakalananIndeks = i;

            Button dugme = UiKit.Button(dolgu.transform, "KostumSatir_" + tanim.Id, string.Empty, 24f, () => SatiraTiklandi(yakalananIndeks));
            RectTransform rt = (RectTransform)dugme.transform;
            float ust = baslangicY - i * (satirYukseklik + satirAralik);
            UiKit.Anchor(rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, ust - satirYukseklik), new Vector2(-14f, ust));

            // Varsayılan ortalı etiketi gizle; yerine sol ikon + ad + durum satırı yerleşir.
            TextMeshProUGUI eskiEtiket = dugme.GetComponentInChildren<TextMeshProUGUI>();
            if (eskiEtiket != null) eskiEtiket.gameObject.SetActive(false);

            SatirOdakDinleyici odak = dugme.gameObject.AddComponent<SatirOdakDinleyici>();
            odak.Bagla(yakalananIndeks, SatirOdaklandi);

            // Sol kenarda seçili kostüm şeridi
            Image aktifSerit = UiKit.Panel(dugme.transform, "AktifSerit", UiKit.Gold);
            aktifSerit.raycastTarget = false;
            UiKit.Anchor(aktifSerit.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(4f, 10f), new Vector2(9f, -10f));

            // Sol renk/siluet rozeti
            Image rozetCerceve = UiKit.Panel(dugme.transform, "RozetCerceve", UiKit.PanelBorder);
            rozetCerceve.raycastTarget = false;
            UiKit.Anchor(rozetCerceve.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, -24f), new Vector2(68f, 24f));

            Image rozetIc = UiKit.Panel(rozetCerceve.transform, "RozetIc", SiluetKutuRengi);
            rozetIc.raycastTarget = false;
            UiKit.Anchor(rozetIc.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

            // Kostüm adı
            TextMeshProUGUI adYazisi = UiKit.Label(dugme.transform, "Ad", tanim.Ad, 24f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
            adYazisi.fontStyle = FontStyles.Bold;
            adYazisi.textWrappingMode = TextWrappingModes.NoWrap;
            adYazisi.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Anchor(adYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(82f, -44f), new Vector2(-14f, -10f));

            // Durum / koşul alt satırı
            TextMeshProUGUI durumYazisi = UiKit.Label(dugme.transform, "Durum", tanim.KisaKosulMetni, 18f, UiKit.TextDim, TextAlignmentOptions.MidlineLeft);
            durumYazisi.textWrappingMode = TextWrappingModes.NoWrap;
            durumYazisi.overflowMode = TextOverflowModes.Ellipsis;
            UiKit.Anchor(durumYazisi.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(82f, 10f), new Vector2(-14f, 40f));

            satirlar[i] = new KostumSatirGorunumu
            {
                Id = tanim.Id,
                Dugme = dugme,
                RozetKutu = rozetIc,
                AktifSerit = aktifSerit,
                AdYazisi = adYazisi,
                DurumYazisi = durumYazisi
            };
        }
    }

    private void OrtaOnizlemeyiKur(Transform parent)
    {
        // Sağ/orta 3B önizleme alanı (510 px'ten sağ kenara, alttaki detay kutusunun üstünde).
        Image cerceve = UiKit.Panel(parent, "OnizlemeCerceve", UiKit.PanelBorder);
        cerceve.raycastTarget = false;
        UiKit.Anchor(cerceve.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(510f, 206f), Vector2.zero);

        Image arkaPlan = UiKit.Panel(cerceve.transform, "OnizlemeArka", OnizlemeArkaPlan);
        arkaPlan.raycastTarget = false;
        UiKit.Anchor(arkaPlan.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        // 3:4 oranlı ortalanmış RenderTexture görünümü
        RectTransform gorselRt = UiKit.Rect(arkaPlan.transform, "ElciOnizlemeRawImage");
        gorselRt.anchorMin = new Vector2(0.5f, 0.5f);
        gorselRt.anchorMax = new Vector2(0.5f, 0.5f);
        gorselRt.pivot = new Vector2(0.5f, 0.5f);
        gorselRt.sizeDelta = new Vector2(390f, 512f);
        gorselRt.anchoredPosition = new Vector2(0f, 6f);

        onizlemeGorsel = gorselRt.gameObject.AddComponent<RawImage>();
        onizlemeGorsel.color = Color.white;
        onizlemeGorsel.raycastTarget = false;

        // Kilitli kostüm silueti için alt köşe etiket satırı
        onizlemeDurumEtiketi = UiKit.Label(arkaPlan.transform, "OnizlemeDurum", string.Empty, 20f, UiKit.TextDim, TextAlignmentOptions.Center);
        onizlemeDurumEtiketi.fontStyle = FontStyles.Italic;
        onizlemeDurumEtiketi.textWrappingMode = TextWrappingModes.NoWrap;
        UiKit.Anchor(onizlemeDurumEtiketi.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 12f), new Vector2(-16f, 44f));

        // Sağ üstte kısa onay şeridi (satın alındı / giyildi)
        Image onayCerceve = UiKit.Panel(arkaPlan.transform, "OnaySeridi", UiKit.Gold);
        onayCerceve.raycastTarget = false;
        onayGrubu = UiKit.Fader(onayCerceve.gameObject);
        onayGrubu.alpha = 0f;
        onayGrubu.interactable = false;
        onayGrubu.blocksRaycasts = false;
        UiKit.Anchor(onayCerceve.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-340f, -64f), new Vector2(-16f, -16f));

        Image onayIc = UiKit.Panel(onayCerceve.transform, "Dolgu", OnayDolgu);
        onayIc.raycastTarget = false;
        UiKit.Anchor(onayIc.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        onayYazisi = UiKit.Label(onayIc.transform, "OnayYazi", string.Empty, 20f, UiKit.Gold, TextAlignmentOptions.Center);
        onayYazisi.fontStyle = FontStyles.Bold;
        onayYazisi.textWrappingMode = TextWrappingModes.NoWrap;
        onayYazisi.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(onayYazisi.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f));
    }

    private void AltDetayAlaniKur(Transform parent)
    {
        // Alt bant: 188 px yükseklik, solda kostüm adı + açıklaması, sağda fiyat/koşul rozeti + aksiyon + kapat düğmesi.
        Image cerceve = UiKit.Panel(parent, "AltDetayCerceve", UiKit.PanelBorder);
        cerceve.raycastTarget = false;
        UiKit.Anchor(cerceve.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 188f));

        Image dolgu = UiKit.Panel(cerceve.transform, "AltDetayDolgu", UiKit.Bg);
        dolgu.raycastTarget = false;
        UiKit.Anchor(dolgu.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f));

        detayAdYazisi = UiKit.Label(dolgu.transform, "DetayAd", string.Empty, 30f, UiKit.Text, TextAlignmentOptions.MidlineLeft);
        detayAdYazisi.fontStyle = FontStyles.Bold;
        detayAdYazisi.textWrappingMode = TextWrappingModes.NoWrap;
        detayAdYazisi.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(detayAdYazisi.rectTransform, new Vector2(0f, 1f), new Vector2(0.56f, 1f), new Vector2(24f, -54f), new Vector2(-16f, -14f));

        detayAciklamaYazisi = UiKit.Label(dolgu.transform, "DetayAciklama", string.Empty, 22f, UiKit.TextDim, TextAlignmentOptions.TopLeft);
        detayAciklamaYazisi.lineSpacing = 4f;
        detayAciklamaYazisi.overflowMode = TextOverflowModes.Ellipsis;
        UiKit.Anchor(detayAciklamaYazisi.rectTransform, new Vector2(0f, 0f), new Vector2(0.56f, 1f), new Vector2(24f, 16f), new Vector2(-16f, -60f));

        // Sağ tarafta fiyat / koşul rozeti (UiKit.FiyatRozeti)
        fiyatRozetiYazisi = UiKit.FiyatRozeti(dolgu.transform, 0, 0, null, UiKit.GovdeYaziBoyutu);
        RectTransform rozetKok = (RectTransform)fiyatRozetiYazisi.transform.parent.parent;
        rozetNesnesi = rozetKok.gameObject;
        UiKit.Anchor(rozetKok, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-556f, -68f), new Vector2(-24f, -16f));

        // Alt sağda ana aksiyon düğmesi ("Giy" / "Giyildi" / "Satın Al")
        aksiyonDugmesi = UiKit.Button(dolgu.transform, "AksiyonDugme", "Giy", 24f, AksiyonTiklandi);
        UiKit.Anchor((RectTransform)aksiyonDugmesi.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-556f, 20f), new Vector2(-244f, 88f));
        aksiyonDugmeYazisi = aksiyonDugmesi.GetComponentInChildren<TextMeshProUGUI>();
        if (aksiyonDugmeYazisi != null)
        {
            aksiyonDugmeYazisi.fontStyle = FontStyles.Bold;
            aksiyonDugmeYazisi.textWrappingMode = TextWrappingModes.NoWrap;
            aksiyonDugmeYazisi.overflowMode = TextOverflowModes.Ellipsis;
        }

        // En sağda Kapat düğmesi
        kapatDugmesi = UiKit.Button(dolgu.transform, "KapatDugme", "Kapat", 24f, Kapat);
        UiKit.Anchor((RectTransform)kapatDugmesi.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-224f, 20f), new Vector2(-24f, 88f));
        TextMeshProUGUI kapatYazi = kapatDugmesi.GetComponentInChildren<TextMeshProUGUI>();
        if (kapatYazi != null) kapatYazi.fontStyle = FontStyles.Bold;
    }

    // =====================================================================
    // 3B Önizleme Kurulumu (RenderTexture + Ayrı Kamera, Işık ve Katman)
    // =====================================================================

    private void OnizlemeyiHazirlaVeAc()
    {
        if (onizlemeKok == null)
        {
            OnizlemeSahnesiniKur();
        }

        if (onizlemeKok != null && !onizlemeKok.activeSelf)
        {
            onizlemeKok.SetActive(true);
        }

        if (onizlemeAnimator != null && onizlemeAnimator.runtimeAnimatorController != null)
        {
            onizlemeAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
            onizlemeAnimator.speed = 1f;
            onizlemeAnimator.SetFloat(SpeedParamHash, 0f);
            onizlemeAnimator.Play(IdleDurumHash, 0, 0f);
        }
    }

    private void OnizlemeSahnesiniKur()
    {
        if (onizlemeHedefDoku == null)
        {
            int w = Mathf.Clamp(onizlemeGenislik, 256, 1536);
            int h = Mathf.Clamp(onizlemeYukseklik, 256, 2048);
            onizlemeHedefDoku = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
            {
                name = "RT_KostumOnizleme",
                useMipMap = false,
                antiAliasing = 2
            };
            onizlemeHedefDoku.Create();
        }

        if (onizlemeGorsel != null)
        {
            onizlemeGorsel.texture = onizlemeHedefDoku;
        }

        if (siluetMateryali == null)
        {
            siluetMateryali = SiluetMateryaliUret();
        }

        // Ana kameradan bu katmanı gizle ki önizleme sahnesi asla oyun kamerasına girmesin.
        Camera anaKamera = Camera.main;
        if (anaKamera != null)
        {
            anaKamera.cullingMask &= ~(1 << etkinOnizlemeKatmani);
        }

        onizlemeKok = new GameObject("KostumOnizlemeSahnesi");
        // Y = 0 korunur ki BrokenDice/Toon'un yeraltı yükseklik solması modeli karartmasın.
        onizlemeKok.transform.position = new Vector3(onizlemeSahneKonumu.x, 0f, onizlemeSahneKonumu.z);
        onizlemeKok.layer = etkinOnizlemeKatmani;

        // Dönen model pivotu
        GameObject pivotGo = new GameObject("ModelPivot");
        pivotGo.layer = etkinOnizlemeKatmani;
        pivotGo.transform.SetParent(onizlemeKok.transform, false);
        pivotGo.transform.localPosition = Vector3.zero;
        pivotGo.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
        onizlemePivot = pivotGo.transform;

        // Ayrı Elçi örneği
        if (elciFbxPrefab != null)
        {
            onizlemeElci = Instantiate(elciFbxPrefab, onizlemePivot);
            onizlemeElci.name = "Elci_Onizleme";
            onizlemeElci.transform.localPosition = Vector3.zero;
            onizlemeElci.transform.localRotation = elciFbxPrefab.transform.localRotation;
            onizlemeElci.transform.localScale = Vector3.one;

            // Önizlemede çarpıştırıcı bulunmasın.
            Collider[] coller = onizlemeElci.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < coller.Length; i++)
            {
                if (coller[i] != null) Destroy(coller[i]);
            }

            KatmaniAltAgacaUygula(onizlemeElci, etkinOnizlemeKatmani);

            onizlemeAnimator = onizlemeElci.GetComponent<Animator>();
            if (onizlemeAnimator == null) onizlemeAnimator = onizlemeElci.AddComponent<Animator>();
            if (elciController != null) onizlemeAnimator.runtimeAnimatorController = elciController;
            onizlemeAnimator.applyRootMotion = false;
            onizlemeAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            onizlemeAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }

        // Önizleme kamerası (yalnızca önizleme katmanını görür)
        GameObject camGo = new GameObject("OnizlemeKamera");
        camGo.layer = etkinOnizlemeKatmani;
        camGo.transform.SetParent(onizlemeKok.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.12f, 3.85f);
        camGo.transform.LookAt(onizlemeKok.transform.position + new Vector3(0f, 0.94f, 0f), Vector3.up);

        onizlemeKamerasi = camGo.AddComponent<Camera>();
        onizlemeKamerasi.clearFlags = CameraClearFlags.SolidColor;
        onizlemeKamerasi.backgroundColor = OnizlemeArkaPlan;
        onizlemeKamerasi.cullingMask = 1 << etkinOnizlemeKatmani;
        onizlemeKamerasi.orthographic = false;
        onizlemeKamerasi.fieldOfView = 30f;
        onizlemeKamerasi.nearClipPlane = 0.1f;
        onizlemeKamerasi.farClipPlane = 20f;
        onizlemeKamerasi.allowHDR = false;
        onizlemeKamerasi.targetTexture = onizlemeHedefDoku;

        UniversalAdditionalCameraData urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
        urpCam.renderPostProcessing = false;
        urpCam.renderShadows = false;
        urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

        // Önizleme ışıkları (sıcak anahtar ışık + soğuk dolgu ışığı, yalnızca önizleme katmanı)
        OnizlemeIsigiEkle(onizlemeKok.transform, "OnizlemeIsik_Anahtar",
            new Vector3(1.85f, 2.25f, 2.35f), new Color(1f, 0.94f, 0.86f), 8.0f, 10f);
        OnizlemeIsigiEkle(onizlemeKok.transform, "OnizlemeIsik_Dolgu",
            new Vector3(-2.10f, 1.85f, -1.65f), new Color(0.68f, 0.78f, 0.96f), 4.0f, 10f);
    }

    private void OnizlemeIsigiEkle(Transform ebeveyn, string ad, Vector3 yerelKonum, Color renk, float siddet, float menzil)
    {
        GameObject go = new GameObject(ad);
        go.layer = etkinOnizlemeKatmani;
        go.transform.SetParent(ebeveyn, false);
        go.transform.localPosition = yerelKonum;

        Light isik = go.AddComponent<Light>();
        isik.type = LightType.Point;
        isik.color = renk;
        isik.intensity = siddet;
        isik.range = menzil;
        isik.shadows = LightShadows.None;
        isik.cullingMask = 1 << etkinOnizlemeKatmani;
    }

    private void OnizlemeyiTemizle()
    {
        if (onizlemeKamerasi != null) onizlemeKamerasi.targetTexture = null;
        if (onizlemeGorsel != null) onizlemeGorsel.texture = null;

        if (onizlemeKok != null)
        {
            Destroy(onizlemeKok);
            onizlemeKok = null;
            onizlemePivot = null;
            onizlemeElci = null;
            onizlemeAnimator = null;
            onizlemeKamerasi = null;
        }

        if (onizlemeHedefDoku != null)
        {
            onizlemeHedefDoku.Release();
            Destroy(onizlemeHedefDoku);
            onizlemeHedefDoku = null;
        }
    }

    private static Material SiluetMateryaliUret()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        Material mat = new Material(shader) { name = "M_Kostum_KilitliSiluet" };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", OnizlemeSiluetRenk);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", OnizlemeSiluetRenk);
        return mat;
    }

    private int KatmaniCoz()
    {
        int bulunan = LayerMask.NameToLayer(OnizlemeKatmanAdi);
        if (bulunan >= 0 && bulunan <= 31) return bulunan;
        return Mathf.Clamp(onizlemeKatmani, 8, 31);
    }

    private static void KatmaniAltAgacaUygula(GameObject kok, int katman)
    {
        if (kok == null) return;
        Transform[] hepsi = kok.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < hepsi.Length; i++)
        {
            if (hepsi[i] != null) hepsi[i].gameObject.layer = katman;
        }
    }

    // =====================================================================
    // Seçim, Yenileme ve Eylemler
    // =====================================================================

    private void SatirOdaklandi(int indeks)
    {
        if (!acik || indeks < 0 || indeks >= KostumKatalogu.Sayi) return;
        if (seciliIndeks == indeks) return;

        seciliIndeks = indeks;
        TumunuYenile();
        GezinmeyiBagla();
    }

    private void SatiraTiklandi(int indeks)
    {
        if (!acik || indeks < 0 || indeks >= KostumKatalogu.Sayi) return;

        bool zatenSeciliydi = seciliIndeks == indeks;
        seciliIndeks = indeks;
        TumunuYenile();
        GezinmeyiBagla();

        // Oyun kolu veya klavye ile zaten seçili satırda Enter/A basılınca eylem düğmesine geç.
        if (zatenSeciliydi && aksiyonDugmesi != null && aksiyonDugmesi.interactable)
        {
            UiKit.Sec(aksiyonDugmesi);
        }
    }

    private void AksiyonTiklandi()
    {
        if (!acik || seciliIndeks < 0 || seciliIndeks >= KostumKatalogu.Sayi) return;

        PlayerProgress progress = PlayerProgress.Instance;
        if (progress == null) return;

        KostumTanimi tanim = KostumKatalogu.Hepsi[seciliIndeks];
        bool kostumAcik = KostumKatalogu.AcikMi(tanim.Id, progress);

        if (kostumAcik)
        {
            if (string.Equals(progress.SelectedCostume, tanim.Id, StringComparison.Ordinal)) return;

            if (progress.SelectCostume(tanim.Id))
            {
                AudioManager.Cal(SesId.LutufSecimi);
                KostumDegisimEfektiOynat();
                OnayGoster("Giyildi: " + tanim.Ad);
                TumunuYenile();
                GezinmeyiBagla();

                // Giy düğmesi pasifleştiğinden odağı seçili kostüm satırına geri al.
                if (satirlar != null && seciliIndeks < satirlar.Length)
                {
                    UiKit.Sec(satirlar[seciliIndeks].Dugme);
                }
            }
            return;
        }

        // Kilitli ve Kırıntı ile satın alınabilirse satın al.
        if (tanim.KosulTuru == KostumKosulTuru.Kirinti)
        {
            if (!progress.TryBuyCostume(tanim.Id))
            {
                AudioManager.Cal(SesId.UiTiklama);
                return;
            }

            AudioManager.Cal(SesId.SatinAlma);
            KostumDegisimEfektiOynat();
            OnayGoster("Açıldı: " + tanim.Ad);
            TumunuYenile();
            GezinmeyiBagla();

            // Açılan kostümü hemen giymek için odak "Giy" düğmesinde kalsın.
            if (aksiyonDugmesi != null && aksiyonDugmesi.interactable)
            {
                UiKit.Sec(aksiyonDugmesi);
            }
        }
    }

    private void KostumDegisimEfektiOynat()
    {
        onizlemeVurguSuresi = 0.18f;

        if (VfxHavuzu.Instance == null) return;

        KostumUygulayici aktifUygulayici = kostumUygulayici != null ? kostumUygulayici : KostumUygulayici.Instance;
        if (aktifUygulayici != null)
        {
            VfxHavuzu.Instance.OynatKostumDegisimi(aktifUygulayici.transform.position);
        }
    }

    private void OnayGoster(string metin)
    {
        if (onayYazisi == null || onayGrubu == null) return;
        onayYazisi.text = metin;
        onayKalanSure = 2.0f;
        onayGrubu.alpha = 1f;
    }

    private void TumunuYenile()
    {
        PlayerProgress progress = PlayerProgress.Instance;
        int kirinti = progress != null ? progress.Shards : 0;
        string giyiliId = progress != null ? progress.SelectedCostume : KostumKatalogu.VarsayilanKostumId;

        if (kirintiSayacYazisi != null)
        {
            kirintiSayacYazisi.text = "Kader Kırıntısı: " + kirinti;
        }

        // 1) Sol liste satırlarını güncelle.
        if (satirlar != null)
        {
            for (int i = 0; i < satirlar.Length; i++)
            {
                KostumSatirGorunumu satir = satirlar[i];
                if (satir == null) continue;

                KostumTanimi t = KostumKatalogu.Hepsi[i];
                bool acikMi = KostumKatalogu.AcikMi(t.Id, progress);
                bool giyiliMi = string.Equals(giyiliId, t.Id, StringComparison.Ordinal);
                bool seciliMi = i == seciliIndeks;

                if (satir.AktifSerit != null)
                {
                    satir.AktifSerit.gameObject.SetActive(seciliMi || giyiliMi);
                    satir.AktifSerit.color = giyiliMi ? UiKit.Gold : UiKit.Text;
                }

                if (satir.RozetKutu != null)
                {
                    satir.RozetKutu.color = acikMi
                        ? (i < KostumVurguRenkleri.Length ? KostumVurguRenkleri[i] : UiKit.Gold)
                        : SiluetKutuRengi;
                }

                if (satir.AdYazisi != null)
                {
                    satir.AdYazisi.text = t.Ad;
                    satir.AdYazisi.color = giyiliMi ? UiKit.Gold : (acikMi ? UiKit.Text : UiKit.TextDim);
                }

                if (satir.DurumYazisi != null)
                {
                    if (giyiliMi)
                    {
                        satir.DurumYazisi.text = "Giyildi";
                        satir.DurumYazisi.color = UiKit.Gold;
                    }
                    else if (acikMi)
                    {
                        satir.DurumYazisi.text = "Açık";
                        satir.DurumYazisi.color = UiKit.TextDim;
                    }
                    else
                    {
                        satir.DurumYazisi.text = t.KisaKosulMetni;
                        satir.DurumYazisi.color = (t.KosulTuru == KostumKosulTuru.Kirinti && kirinti >= t.Fiyat)
                            ? UiKit.Gold
                            : UiKit.TextDim;
                    }
                }

                if (satir.Dugme != null)
                {
                    ColorBlock renkler = satir.Dugme.colors;
                    renkler.normalColor = seciliMi ? SatirSeciliDolgu : SatirNormalDolgu;
                    satir.Dugme.colors = renkler;
                }
            }
        }

        // 2) Seçili kostümün 3B önizlemesini ve alt detay alanını güncelle.
        if (seciliIndeks < 0 || seciliIndeks >= KostumKatalogu.Sayi) seciliIndeks = 0;
        KostumTanimi secili = KostumKatalogu.Hepsi[seciliIndeks];
        bool seciliAcik = KostumKatalogu.AcikMi(secili.Id, progress);
        bool seciliGiyili = string.Equals(giyiliId, secili.Id, StringComparison.Ordinal);

        OnizlemeKostumuGuncelle(secili.Id, seciliAcik);

        if (onizlemeDurumEtiketi != null)
        {
            if (seciliAcik)
            {
                onizlemeDurumEtiketi.text = seciliGiyili ? "Şu an giyili" : string.Empty;
                onizlemeDurumEtiketi.color = UiKit.Gold;
            }
            else
            {
                onizlemeDurumEtiketi.text = "Kilitli — " + secili.KisaKosulMetni;
                onizlemeDurumEtiketi.color = UiKit.TextDim;
            }
        }

        if (detayAdYazisi != null)
        {
            detayAdYazisi.text = secili.Ad;
            detayAdYazisi.color = seciliGiyili ? UiKit.Gold : (seciliAcik ? UiKit.Text : UiKit.TextDim);
        }

        if (detayAciklamaYazisi != null)
        {
            detayAciklamaYazisi.text = secili.Aciklama;
        }

        // Tek eylem düğmesi: rozet yalnızca koşullu kilitli kostümde (düğmesiz) koşul metnini gösterir.
        bool kosulluKilitli = !seciliGiyili && !seciliAcik && secili.KosulTuru != KostumKosulTuru.Kirinti;
        if (rozetNesnesi != null) rozetNesnesi.SetActive(kosulluKilitli);
        if (aksiyonDugmesi != null) aksiyonDugmesi.gameObject.SetActive(!kosulluKilitli);

        if (seciliGiyili)
        {
            if (aksiyonDugmeYazisi != null) aksiyonDugmeYazisi.text = "Giyildi";
            UiKit.DugmeEtkinAyarla(aksiyonDugmesi, false);
        }
        else if (seciliAcik)
        {
            if (aksiyonDugmeYazisi != null) aksiyonDugmeYazisi.text = "Giy";
            UiKit.DugmeEtkinAyarla(aksiyonDugmesi, true);
        }
        else if (secili.KosulTuru == KostumKosulTuru.Kirinti)
        {
            // Yetmeyen Kırıntıda düğme soluk kalır ve "X Kırıntı eksik" yazar.
            bool yeterli = kirinti >= secili.Fiyat;
            if (aksiyonDugmeYazisi != null)
            {
                aksiyonDugmeYazisi.text = yeterli
                    ? "Satın al (" + secili.Fiyat + " Kırıntı)"
                    : (secili.Fiyat - kirinti) + " Kırıntı eksik";
            }
            UiKit.DugmeEtkinAyarla(aksiyonDugmesi, yeterli);
        }
        else
        {
            UiKit.FiyatRozetiDurumYaz(fiyatRozetiYazisi, secili.DetayKosulMetni, UiKit.TextDim, new Color(UiKit.Locked.r, UiKit.Locked.g, UiKit.Locked.b, 0.7f));
            UiKit.DugmeEtkinAyarla(aksiyonDugmesi, false);
        }
    }

    private void OnizlemeKostumuGuncelle(string kostumId, bool kostumAcik)
    {
        if (onizlemeElci == null) return;

        KostumUygulayici uygulayici = kostumUygulayici != null ? kostumUygulayici : KostumUygulayici.Instance;
        if (uygulayici == null) return;

        Material materyalOverride = kostumAcik ? null : siluetMateryali;
        uygulayici.HedefeUygula(onizlemeElci.transform, kostumId, materyalOverride);
        KatmaniAltAgacaUygula(onizlemeElci, etkinOnizlemeKatmani);
    }

    private void GezinmeyiBagla()
    {
        if (satirlar == null || satirlar.Length == 0) return;

        Selectable sagHedef = (aksiyonDugmesi != null && aksiyonDugmesi.interactable)
            ? (Selectable)aksiyonDugmesi
            : kapatDugmesi;

        int adet = satirlar.Length;
        for (int i = 0; i < adet; i++)
        {
            Button b = satirlar[i] != null ? satirlar[i].Dugme : null;
            if (b == null) continue;

            Navigation nav = b.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = satirlar[(i + adet - 1) % adet].Dugme;
            nav.selectOnDown = satirlar[(i + 1) % adet].Dugme;
            nav.selectOnRight = sagHedef;
            nav.selectOnLeft = null;
            b.navigation = nav;
        }

        Selectable seciliSatir = (seciliIndeks >= 0 && seciliIndeks < adet) ? satirlar[seciliIndeks].Dugme : satirlar[0].Dugme;
        varsayilanSecim = seciliSatir;

        if (aksiyonDugmesi != null)
        {
            Navigation nav = aksiyonDugmesi.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnLeft = seciliSatir;
            nav.selectOnRight = kapatDugmesi;
            nav.selectOnUp = seciliSatir;
            nav.selectOnDown = kapatDugmesi;
            aksiyonDugmesi.navigation = nav;
        }

        if (kapatDugmesi != null)
        {
            Navigation nav = kapatDugmesi.navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnLeft = (aksiyonDugmesi != null && aksiyonDugmesi.interactable) ? (Selectable)aksiyonDugmesi : seciliSatir;
            nav.selectOnRight = null;
            nav.selectOnUp = seciliSatir;
            nav.selectOnDown = null;
            kapatDugmesi.navigation = nav;
        }
    }

    private void GizleAninda()
    {
        acik = false;
        if (perdeGrubu != null)
        {
            perdeGrubu.alpha = 0f;
            perdeGrubu.interactable = false;
            perdeGrubu.blocksRaycasts = false;
        }
        if (perdeKok != null) perdeKok.SetActive(false);
        if (onizlemeKok != null) onizlemeKok.SetActive(false);
    }
}
