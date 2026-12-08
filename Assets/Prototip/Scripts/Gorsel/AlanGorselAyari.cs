using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Bir yeralti alaninin (Mahzen, Curuk Orman, Siginak) toon malzemesini,
/// post-process Volume profilini, ortam isigini, sisini, ust/alt yukseklik
/// solmasini ve yonlu isik ayarlarini tutan veri varligi.
/// </summary>
[CreateAssetMenu(fileName = "YeniAlanGorselAyari", menuName = "Broken Dice/Alan Görsel Ayarı")]
public class AlanGorselAyari : ScriptableObject
{
    [Header("Kimlik ve Varliklar")]
    [SerializeField, Tooltip("Alanin adi (Mahzen, Orman veya Siginak).")]
    private string alanAdi = "Mahzen";

    [SerializeField, Tooltip("Alana ait ana toon malzemesi.")]
    private Material malzeme;

    [SerializeField, Tooltip("Alana ait dusman toon malzemesi (guclu rim ve kalin dis hat).")]
    private Material dusmanMalzemesi;

    [SerializeField, Tooltip("Alana ozel post-process Volume profili.")]
    private VolumeProfile volumeProfili;

    [Header("Ortam ve Sis")]
    [SerializeField, Tooltip("Yeralti duz ortam isigi rengi.")]
    private Color ortamIsigiRengi = new Color(0.149f, 0.173f, 0.200f, 1f);

    [SerializeField, Tooltip("Hafif yeralti mesafe sisi acik mi?")]
    private bool sisAcik = true;

    [SerializeField, Tooltip("Siyaha yakin mesafe sisi rengi.")]
    private Color sisRengi = new Color(0.025f, 0.032f, 0.042f, 1f);

    [SerializeField, Range(0f, 0.05f), Tooltip("ExponentialSquared sis yogunlugu.")]
    private float sisYogunlugu = 0.008f;

    [Header("Kuresel Yeralti Yukseklik Solmasi")]
    [SerializeField, Tooltip("Yukari dogru karanliga erimenin basladigi Y yuksekligi.")]
    private float ustSolmaBaslangic = 4.5f;

    [SerializeField, Tooltip("Yukari dogru tamamen karanliga erinilen Y yuksekligi.")]
    private float ustSolmaBitis = 10.5f;

    [SerializeField, Tooltip("Yukarida erinilen karanlik veya sis rengi.")]
    private Color ustSolmaRengi = new Color(0.015f, 0.020f, 0.026f, 1f);

    [SerializeField, Tooltip("Zemin altinda ucuruma erimenin basladigi Y yuksekligi.")]
    private float altSolmaBaslangic = -0.3f;

    [SerializeField, Tooltip("Zemin altinda tamamen kaybolunan Y yuksekligi.")]
    private float altSolmaBitis = -5.5f;

    [SerializeField, Tooltip("Dipsiz ucurum alt solma rengi.")]
    private Color altSolmaRengi = new Color(0.012f, 0.016f, 0.022f, 1f);

    [Header("Yonlu Isik (Soguk, Dusuk ve Form Okutan)")]
    [SerializeField, Tooltip("Yonlu isik bu alanda acik kalsin mi?")]
    private bool yonluIsikAcik = true;

    [SerializeField, Range(0f, 1.5f), Tooltip("Yonlu isik siddeti (formlari okutacak duzeyde dusuk).")]
    private float yonluIsikSiddeti = 0.42f;

    [SerializeField, Tooltip("Yonlu isik rengi.")]
    private Color yonluIsikRengi = new Color(0.706f, 0.812f, 0.878f, 1f);

    public string AlanAdi => alanAdi;
    public Material Malzeme => malzeme;
    public Material DusmanMalzemesi => dusmanMalzemesi;
    public VolumeProfile VolumeProfili => volumeProfili;
    public Color OrtamIsigiRengi => ortamIsigiRengi;
    public bool SisAcik => sisAcik;
    public Color SisRengi => sisRengi;
    public float SisYogunlugu => sisYogunlugu;
    public float UstSolmaBaslangic => ustSolmaBaslangic;
    public float UstSolmaBitis => ustSolmaBitis;
    public Color UstSolmaRengi => ustSolmaRengi;
    public float AltSolmaBaslangic => altSolmaBaslangic;
    public float AltSolmaBitis => altSolmaBitis;
    public Color AltSolmaRengi => altSolmaRengi;
    public bool YonluIsikAcik => yonluIsikAcik;
    public float YonluIsikSiddeti => yonluIsikSiddeti;
    public Color YonluIsikRengi => yonluIsikRengi;
}
