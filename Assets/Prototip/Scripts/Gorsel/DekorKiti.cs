using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Prop kiti sözleşmesindeki dekor kategorileri.
/// Dosya adlandırması: Assets/Prototip/Models/&lt;Alan&gt;/&lt;Alan&gt;_&lt;Kategori&gt;_&lt;Ad&gt;[_vN].fbx
/// </summary>
public enum DekorKategorisi
{
    KenarYuksek = 0,
    KenarAlcak = 1,
    Kose = 2,
    Ucurum = 3,
    Tehlike = 4,
    TehlikeKenar = 5,
    Sarkan = 6,
    OyunAlani = 7,
    DisHalka = 8,
    Isik = 9,
    Zemin = 10,
    Derinlik = 11,
    Kopru = 12
}

/// <summary>
/// Bir dekor prop modelinin tarama sırasında toplanan meta ve ağırlık bilgileri.
/// </summary>
[Serializable]
public class DekorGirdisi
{
    [SerializeField, Tooltip("Modelin tanımlayıcı adı.")]
    private string ad;

    [SerializeField, Tooltip("Kaynak FBX modeli.")]
    private GameObject model;

    [SerializeField, Tooltip("Işık kategorisi için üretilen hazır prefab (varsa model yerine kullanılır).")]
    private GameObject prefab;

    [SerializeField, Tooltip("Prop sözleşmesindeki kategori.")]
    private DekorKategorisi kategori;

    [SerializeField, Tooltip("Modelin XZ ayak izi genişliği ve derinliği (Unity birimi).")]
    private Vector2 ayakIzi = Vector2.one;

    [SerializeField, Tooltip("Modelin Y yüksekliği (Unity birimi).")]
    private float yukseklik = 1f;

    [SerializeField, Tooltip("Rastgele seçimdeki göreceli ağırlık.")]
    private float agirlik = 1f;

    [SerializeField, Tooltip("Işık kategorisindeki modeller için nokta ışık rengi.")]
    private Color isikRengi = Color.white;

    [SerializeField, Tooltip("Alt tür etiketi (örn. Ucurum için Duz, IcKose, DisKose).")]
    private string altTur;

    public string Ad => ad;
    public GameObject Model => model;
    public GameObject Prefab => prefab;
    public GameObject AktifModel => prefab != null ? prefab : model;
    public DekorKategorisi Kategori => kategori;
    public Vector2 AyakIzi => ayakIzi;
    public float Yukseklik => yukseklik;
    public float Agirlik => agirlik > 0f ? agirlik : 1f;
    public Color IsikRengi => isikRengi;
    public string AltTur => altTur;

    public DekorGirdisi()
    {
    }

    public DekorGirdisi(
        string ad,
        GameObject model,
        GameObject prefab,
        DekorKategorisi kategori,
        Vector2 ayakIzi,
        float yukseklik,
        float agirlik,
        Color isikRengi,
        string altTur = "")
    {
        this.ad = ad;
        this.model = model;
        this.prefab = prefab;
        this.kategori = kategori;
        this.ayakIzi = ayakIzi;
        this.yukseklik = yukseklik;
        this.agirlik = agirlik > 0f ? agirlik : 1f;
        this.isikRengi = isikRengi;
        this.altTur = altTur ?? string.Empty;
    }
}

/// <summary>
/// Bir yeraltı alanı (Mahzen, Orman, Siginak) için taranmış dekor modellerini tutan ScriptableObject.
/// </summary>
[CreateAssetMenu(fileName = "DekorKiti", menuName = "Broken Dice/Dekor Kiti")]
public class DekorKiti : ScriptableObject
{
    [SerializeField, Tooltip("Bu kitin ait olduğu alan adı (Mahzen, Orman, Siginak).")]
    private string alanAdi = "Mahzen";

    [SerializeField, Tooltip("Taranan dekor girdileri listesi.")]
    private List<DekorGirdisi> girdiler = new List<DekorGirdisi>();

    public string AlanAdi => alanAdi;
    public IReadOnlyList<DekorGirdisi> Girdiler => girdiler;

    /// <summary>Verilen kategorideki geçerli (modeli atanmış) tüm girdileri hedef listeye doldurur.</summary>
    public void KategoriyeGoreTopla(DekorKategorisi kategori, List<DekorGirdisi> hedef, string altTurFiltresi = null)
    {
        if (hedef == null) return;
        hedef.Clear();
        if (girdiler == null) return;

        bool filtreVar = !string.IsNullOrEmpty(altTurFiltresi);
        for (int i = 0; i < girdiler.Count; i++)
        {
            DekorGirdisi g = girdiler[i];
            if (g == null || g.Kategori != kategori || g.AktifModel == null) continue;
            if (filtreVar && !string.Equals(g.AltTur, altTurFiltresi, StringComparison.OrdinalIgnoreCase)) continue;
            hedef.Add(g);
        }
    }

    /// <summary>Verilen kategoride en az bir geçerli model olup olmadığını döner.</summary>
    public bool KategoriVarMi(DekorKategorisi kategori)
    {
        if (girdiler == null) return false;
        for (int i = 0; i < girdiler.Count; i++)
        {
            DekorGirdisi g = girdiler[i];
            if (g != null && g.Kategori == kategori && g.AktifModel != null) return true;
        }
        return false;
    }

#if UNITY_EDITOR
    /// <summary>Editör tarayıcısı tarafından kit içeriğini yenilemek için kullanılır.</summary>
    public void EditorGirdileriAyarla(string yeniAlanAdi, List<DekorGirdisi> yeniGirdiler)
    {
        alanAdi = yeniAlanAdi;
        girdiler = yeniGirdiler ?? new List<DekorGirdisi>();
    }
#endif
}
