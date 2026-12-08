using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Oyun içi duraklatma menüsü (Esc / Start). Başka bir panel (NPC, sandık, zindan seçimi)
/// açıkken devreye girmez. Devam / Ayarlar / Sığınak'a Dön (yalnızca zindanda) / Ana Menü / Çıkış
/// seçenekleri sunar. Kalıcı ilerleme PlayerProgress tarafından anında kaydedildiği için ana menüye
/// dönüşte kayıp olmaz; süren zindan koşusu ise bırakılır (oyun her zaman Sığınak'tan devam eder).
/// </summary>
public class DuraklatmaMenusu : MonoBehaviour
{
    [SerializeField, Tooltip("Ana menü sahnesinin adı (Build Settings'te olmalı).")]
    private string anaMenuSahnesi = "AnaMenu";
    [SerializeField, Tooltip("Zindan durumunu soran yönetici (boşsa sahnede bulunur).")]
    private DungeonManager zindan;
    [SerializeField, Tooltip("Canvas sıralama önceliği (diğer panellerin üstünde).")]
    private int canvasSirasi = 550;

    private Canvas canvas;
    private GameObject kok;
    private CanvasGroup kokGrubu;
    private GameObject pencereNesnesi;
    private RectTransform pencereRect;
    private CanvasGroup pencereGrubu;

    private Button devamDugmesi;
    private Button ayarlarDugmesi;
    private Button siginakDugmesi;
    private Button anaMenuDugmesi;
    private Button cikisDugmesi;
    private AyarlarPaneli ayarlar;

    private readonly List<Selectable> aktifDugmeler = new List<Selectable>(5);
    private bool acik;

    /// <summary>Duraklatma menüsü açık mı?</summary>
    public bool Acik => acik;

    private void Awake()
    {
        if (zindan == null) zindan = FindFirstObjectByType<DungeonManager>();
        ArayuzuKur();
    }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void Update()
    {
        if (acik)
        {
            // Açılma karesinde aynı tuşun hemen kapatmasını önle
            if (GamePause.ChangedThisFrame) return;

            bool geri = UiKit.GeriTusuBasildiMi();
            Gamepad gp = Gamepad.current;
            bool startBasildi = gp != null && gp.startButton.wasPressedThisFrame;

            if (ayarlar != null && ayarlar.Acik)
            {
                if (geri) AyarlariKapat();
                else UiKit.SecimiCanliTut(ayarlar.IlkSecilebilir);
                return;
            }

            if (geri || startBasildi)
            {
                Kapat();
                return;
            }

            UiKit.SecimiCanliTut(devamDugmesi);
            return;
        }

        if (!UiKit.DuraklatmaTusuBasildiMi()) return;

        // Başka panel oyunu duraklattıysa ya da bu karede kapattıysa menü açılmaz
        if (GamePause.Paused || GamePause.ChangedThisFrame) return;
        if (DeathScreen.Instance != null && DeathScreen.Instance.IsPlaying) return;
        if (DemoEndScreen.Instance != null && DemoEndScreen.Instance.IsPlaying) return;

        Ac();
    }

    private void ArayuzuKur()
    {
        canvas = UiKit.CreateCanvas("DuraklatmaCanvas", canvasSirasi);

        Image perde = UiKit.Panel(canvas.transform, "Perde", new Color(0.02f, 0.02f, 0.03f, 0.74f));
        kok = perde.gameObject;
        kokGrubu = UiKit.Fader(kok);

        Image cerceve = UiKit.Panel(perde.transform, "PencereCerceve", UiKit.PanelBorder);
        pencereNesnesi = cerceve.gameObject;
        pencereRect = cerceve.rectTransform;
        pencereGrubu = UiKit.Fader(pencereNesnesi);
        UiKit.Anchor(pencereRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-350f, -350f), new Vector2(350f, 350f));

        Image ic = UiKit.Panel(cerceve.transform, "Icerik", UiKit.PanelBg);
        UiKit.Anchor(ic.rectTransform, Vector2.zero, Vector2.one,
            new Vector2(2.5f, 2.5f), new Vector2(-2.5f, -2.5f));

        // Ortak başlık + tek cümle açıklama
        UiKit.EkranBasligi(
            ic.transform,
            "DURAKLATILDI",
            "Oyun durduruldu; devam edebilir, ayarları düzenleyebilir veya çıkabilirsin.",
            TextAlignmentOptions.Center,
            44f,
            UiKit.GovdeYaziBoyutu);

        devamDugmesi = DugmeOlustur(ic.transform, "Devam", "DEVAM", Kapat);
        ayarlarDugmesi = DugmeOlustur(ic.transform, "Ayarlar", "AYARLAR", AyarlariAc);
        siginakDugmesi = DugmeOlustur(ic.transform, "SiginagaDon", "SIĞINAĞA DÖN", SiginagaDon);
        anaMenuDugmesi = DugmeOlustur(ic.transform, "AnaMenu", "ANA MENÜ", AnaMenuyeDon);
        cikisDugmesi = DugmeOlustur(ic.transform, "Cikis", "ÇIKIŞ", Cik);

        // Alt tuş ipucu çubuğu
        UiKit.TusIpucuSatiri(
            ic.transform,
            "Ok/WASD: Gez  ·  Enter: Seç  ·  Esc: Devam",
            "D-Pad/Sol Çubuk: Gez  ·  A: Seç  ·  B/Start: Devam",
            UiKit.GovdeYaziBoyutu);

        ayarlar = new AyarlarPaneli(perde.transform, AyarlariKapat);

        kokGrubu.alpha = 0f;
        kok.SetActive(false);
    }

    private static Button DugmeOlustur(Transform ebeveyn, string ad, string yazi, System.Action tiklama)
    {
        Button d = UiKit.Button(ebeveyn, ad, yazi, 28f, () => tiklama());
        TextMeshProUGUI etiket = d.GetComponentInChildren<TextMeshProUGUI>();
        if (etiket != null) etiket.fontStyle = FontStyles.Bold;
        return d;
    }

    private void DugmeleriYerlestirVeBagla(bool zindanda)
    {
        siginakDugmesi.gameObject.SetActive(zindanda);

        aktifDugmeler.Clear();
        aktifDugmeler.Add(devamDugmesi);
        aktifDugmeler.Add(ayarlarDugmesi);
        if (zindanda) aktifDugmeler.Add(siginakDugmesi);
        aktifDugmeler.Add(anaMenuDugmesi);
        aktifDugmeler.Add(cikisDugmesi);

        const float dugmeYukseklik = 64f;
        const float dugmeAdim = 78f;
        float icerikYukseklik = 136f + aktifDugmeler.Count * dugmeAdim + 68f;
        float yarimYukseklik = icerikYukseklik * 0.5f;

        UiKit.Anchor(pencereRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-350f, -yarimYukseklik), new Vector2(350f, yarimYukseklik));

        float y = -140f;
        for (int i = 0; i < aktifDugmeler.Count; i++)
        {
            RectTransform rt = (RectTransform)aktifDugmeler[i].transform;
            UiKit.Anchor(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-240f, y - dugmeYukseklik), new Vector2(240f, y));
            y -= dugmeAdim;
        }

        UiKit.GezinmeBagla(aktifDugmeler, true, true);
    }

    private void Ac()
    {
        acik = true;
        GamePause.Set(true);

        bool zindanda = zindan != null && zindan.InDungeon;
        ayarlar.GizleAninda();
        pencereNesnesi.SetActive(true);
        pencereGrubu.alpha = 1f;
        pencereGrubu.interactable = true;
        pencereGrubu.blocksRaycasts = true;

        UiKit.Ac(kokGrubu, pencereRect, UiKit.PanelGecisSuresi, true);
        DugmeleriYerlestirVeBagla(zindanda);
        UiKit.Sec(devamDugmesi);
    }

    private void Kapat()
    {
        if (!acik) return;
        acik = false;

        if (ayarlar != null) ayarlar.GizleAninda();
        GamePause.Set(false);
        UiKit.Kapat(kokGrubu, pencereRect, UiKit.PanelGecisSuresi, true);
    }

    private void AyarlariAc()
    {
        UiKit.Kapat(pencereGrubu, pencereRect, UiKit.PanelGecisSuresi, false);
        ayarlar.Goster(true);
    }

    private void AyarlariKapat()
    {
        ayarlar.Goster(false);
        UiKit.Ac(pencereGrubu, pencereRect, UiKit.PanelGecisSuresi, false);
        DugmeleriYerlestirVeBagla(zindan != null && zindan.InDungeon);
        UiKit.Sec(ayarlarDugmesi);
    }

    private void SiginagaDon()
    {
        Kapat();
        // Koşu bırakılır; kalıcı ilerleme korunur
        if (zindan != null && zindan.InDungeon) zindan.GoToLobby();
    }

    private void AnaMenuyeDon()
    {
        acik = false;
        GamePause.ForceResume();
        SceneManager.LoadScene(anaMenuSahnesi, LoadSceneMode.Single);
    }

    private void Cik()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
