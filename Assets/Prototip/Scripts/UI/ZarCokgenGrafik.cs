using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Zar tepsisi ikonlarının çokgen biçimlerini sprite dosyası kullanmadan
/// doğrudan <see cref="VertexHelper"/> ile çizen uGUI grafik bileşeni.
/// Dolu çokgen, ince kenarlık ve çatlak durumunda kırık çizgisi üretir.
/// </summary>
public class ZarCokgenGrafik : MaskableGraphic
{
    /// <summary>Çizilebilen zar çokgenleri ve yön oku biçimi.</summary>
    public enum ZarSekil
    {
        D4Ucgen,
        D6Kare,
        D8Elmas,
        D10Ucurtma,
        D12Besgen,
        D20Altigen,
        OkYukari
    }

    [Header("Şekil")]
    [SerializeField, Tooltip("Çizilecek çokgen biçimi.")]
    private ZarSekil sekil = ZarSekil.D6Kare;
    [SerializeField, Tooltip("İnce dış kenarlığın kalınlığı (piksel). 0 ise kenarlık çizilmez.")]
    private float kenarKalinligi = 3f;

    [Header("Renkler")]
    [SerializeField, Tooltip("Çokgenin iç dolgu rengi.")]
    private Color dolguRengi = new Color(0.24f, 0.20f, 0.13f, 0.96f);
    [SerializeField, Tooltip("Çokgenin kenarlık rengi.")]
    private Color kenarRengi = new Color(0.91f, 0.72f, 0.29f, 1f);
    [SerializeField, Tooltip("Çatlak çizgisinin rengi.")]
    private Color catlakRengi = new Color(0.95f, 0.35f, 0.32f, 1f);

    [Header("Çatlak")]
    [SerializeField, Tooltip("Etkinse çokgenin ortasından kırık çatlak çizgisi geçer.")]
    private bool catlak;
    [SerializeField, Tooltip("Çatlak çizgisinin kalınlığı (piksel).")]
    private float catlakKalinligi = 2.4f;

    // OnPopulateMesh içinde tahsis (GC) önlemek için sabit köşe tamponları.
    private readonly Vector2[] disKoseler = new Vector2[6];
    private readonly Vector2[] icKoseler = new Vector2[6];

    private static readonly Color CatlakGolgeRengi = new Color(0.06f, 0.02f, 0.03f, 0.92f);

    /// <summary>Yüz sayısına karşılık gelen zar çokgenini döner.</summary>
    public static ZarSekil YuzSayisindanSekil(int yuzSayisi)
    {
        if (yuzSayisi <= 4) return ZarSekil.D4Ucgen;
        if (yuzSayisi <= 6) return ZarSekil.D6Kare;
        if (yuzSayisi <= 8) return ZarSekil.D8Elmas;
        if (yuzSayisi <= 10) return ZarSekil.D10Ucurtma;
        if (yuzSayisi <= 12) return ZarSekil.D12Besgen;
        return ZarSekil.D20Altigen;
    }

    /// <summary>Şekil ve kenarlık kalınlığını ayarlar; yalnızca değişim varsa ağı yeniler.</summary>
    public void SekliAyarla(ZarSekil yeniSekil, float yeniKenarKalinligi)
    {
        float clampedBorder = Mathf.Max(0f, yeniKenarKalinligi);
        if (sekil == yeniSekil && Mathf.Approximately(kenarKalinligi, clampedBorder)) return;

        sekil = yeniSekil;
        kenarKalinligi = clampedBorder;
        SetVerticesDirty();
    }

    /// <summary>Dolgu, kenarlık ve çatlak görsel durumunu tek adımda günceller.</summary>
    public void GorunumuAyarla(Color yeniDolgu, Color yeniKenar, bool yeniCatlak, Color yeniCatlakRengi)
    {
        if (dolguRengi == yeniDolgu &&
            kenarRengi == yeniKenar &&
            catlak == yeniCatlak &&
            catlakRengi == yeniCatlakRengi)
        {
            return;
        }

        dolguRengi = yeniDolgu;
        kenarRengi = yeniKenar;
        catlak = yeniCatlak;
        catlakRengi = yeniCatlakRengi;
        SetVerticesDirty();
    }

    /// <summary>Sadece dolgu rengini (ör. yön oku için) ayarlar.</summary>
    public void DolguRenginiAyarla(Color yeniDolgu)
    {
        if (dolguRengi == yeniDolgu) return;

        dolguRengi = yeniDolgu;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = GetPixelAdjustedRect();
        if (rect.width <= 0.5f || rect.height <= 0.5f) return;

        Vector2 merkez = rect.center;
        float yariCap = Mathf.Min(rect.width, rect.height) * 0.5f;

        int koseSayisi = NormalKoseDoldur(sekil, disKoseler);
        if (koseSayisi < 3) return;

        for (int i = 0; i < koseSayisi; i++)
        {
            disKoseler[i] = merkez + disKoseler[i] * yariCap;
        }

        Color temelCarpan = color;
        Color32 dolgu = dolguRengi * temelCarpan;
        Color32 kenar = kenarRengi * temelCarpan;

        float kalinlik = Mathf.Min(Mathf.Max(0f, kenarKalinligi), yariCap * 0.42f);

        if (kalinlik > 0.05f && kenar.a > 0)
        {
            IcKoseleriHesapla(koseSayisi, kalinlik, yariCap);

            if (dolgu.a > 0)
            {
                DoluCokgenEkle(vh, icKoseler, koseSayisi, dolgu);
            }

            KenarSeridiEkle(vh, koseSayisi, kenar);
        }
        else if (dolgu.a > 0)
        {
            DoluCokgenEkle(vh, disKoseler, koseSayisi, dolgu);
        }

        if (catlak && sekil != ZarSekil.OkYukari)
        {
            CatlakCizgisiEkle(vh, merkez, yariCap, temelCarpan);
        }
    }

    /// <summary>
    /// Saat yönünde sıralı, dışbükey birim köşeleri [-1, 1] aralığında doldurur.
    /// </summary>
    private static int NormalKoseDoldur(ZarSekil hedefSekil, Vector2[] hedef)
    {
        switch (hedefSekil)
        {
            case ZarSekil.D4Ucgen:
                hedef[0] = new Vector2(0f, 0.94f);
                hedef[1] = new Vector2(0.88f, -0.72f);
                hedef[2] = new Vector2(-0.88f, -0.72f);
                return 3;

            case ZarSekil.D6Kare:
                hedef[0] = new Vector2(-0.78f, 0.78f);
                hedef[1] = new Vector2(0.78f, 0.78f);
                hedef[2] = new Vector2(0.78f, -0.78f);
                hedef[3] = new Vector2(-0.78f, -0.78f);
                return 4;

            case ZarSekil.D8Elmas:
                hedef[0] = new Vector2(0f, 0.96f);
                hedef[1] = new Vector2(0.76f, 0f);
                hedef[2] = new Vector2(0f, -0.96f);
                hedef[3] = new Vector2(-0.76f, 0f);
                return 4;

            case ZarSekil.D10Ucurtma:
                hedef[0] = new Vector2(0f, 0.96f);
                hedef[1] = new Vector2(0.84f, 0.24f);
                hedef[2] = new Vector2(0f, -0.96f);
                hedef[3] = new Vector2(-0.84f, 0.24f);
                return 4;

            case ZarSekil.D12Besgen:
                DuzgunCokgenDoldur(hedef, 5, 0.94f, -0.04f);
                return 5;

            case ZarSekil.D20Altigen:
                DuzgunCokgenDoldur(hedef, 6, 0.95f, 0f);
                return 6;

            case ZarSekil.OkYukari:
                hedef[0] = new Vector2(0f, 0.85f);
                hedef[1] = new Vector2(0.85f, -0.70f);
                hedef[2] = new Vector2(-0.85f, -0.70f);
                return 3;

            default:
                return 0;
        }
    }

    private static void DuzgunCokgenDoldur(Vector2[] hedef, int kenarSayisi, float yaricap, float yKayma)
    {
        float adim = 360f / kenarSayisi;
        for (int i = 0; i < kenarSayisi; i++)
        {
            float rad = (90f - i * adim) * Mathf.Deg2Rad;
            hedef[i] = new Vector2(Mathf.Cos(rad) * yaricap, Mathf.Sin(rad) * yaricap + yKayma);
        }
    }

    /// <summary>Saat yönündeki dış köşelerden içe doğru eşit kenar kalınlığıyla iç köşeleri bulur.</summary>
    private void IcKoseleriHesapla(int koseSayisi, float kalinlik, float yariCap)
    {
        float azamiKayma = yariCap * 0.65f;

        for (int i = 0; i < koseSayisi; i++)
        {
            int onceki = (i + koseSayisi - 1) % koseSayisi;
            int sonraki = (i + 1) % koseSayisi;

            Vector2 e1 = (disKoseler[i] - disKoseler[onceki]).normalized;
            Vector2 e2 = (disKoseler[sonraki] - disKoseler[i]).normalized;

            // Saat yönü kenar (dx, dy) için içe bakan normal: (dy, -dx).
            Vector2 n1 = new Vector2(e1.y, -e1.x);
            Vector2 n2 = new Vector2(e2.y, -e2.x);

            Vector2 birlesim = n1 + n2;
            float uzunluk = birlesim.magnitude;
            birlesim = uzunluk > 0.0001f ? birlesim / uzunluk : n1;

            float payda = Mathf.Max(0.4f, Vector2.Dot(birlesim, n1));
            float mesafe = Mathf.Min(kalinlik / payda, azamiKayma);
            icKoseler[i] = disKoseler[i] + birlesim * mesafe;
        }
    }

    private static void DoluCokgenEkle(VertexHelper vh, Vector2[] koseler, int koseSayisi, Color32 renk)
    {
        Vector2 agirlikMerkezi = Vector2.zero;
        for (int i = 0; i < koseSayisi; i++)
        {
            agirlikMerkezi += koseler[i];
        }
        agirlikMerkezi /= koseSayisi;

        int merkezIndeks = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = renk;
        v.position = agirlikMerkezi;
        vh.AddVert(v);

        for (int i = 0; i < koseSayisi; i++)
        {
            v.position = koseler[i];
            vh.AddVert(v);
        }

        for (int i = 0; i < koseSayisi; i++)
        {
            int mevcut = merkezIndeks + 1 + i;
            int sonraki = merkezIndeks + 1 + ((i + 1) % koseSayisi);
            vh.AddTriangle(merkezIndeks, mevcut, sonraki);
        }
    }

    private void KenarSeridiEkle(VertexHelper vh, int koseSayisi, Color32 renk)
    {
        int baslangic = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = renk;

        for (int i = 0; i < koseSayisi; i++)
        {
            v.position = disKoseler[i];
            vh.AddVert(v);

            v.position = icKoseler[i];
            vh.AddVert(v);
        }

        for (int i = 0; i < koseSayisi; i++)
        {
            int next = (i + 1) % koseSayisi;
            int o0 = baslangic + i * 2;
            int i0 = o0 + 1;
            int o1 = baslangic + next * 2;
            int i1 = o1 + 1;

            vh.AddTriangle(o0, o1, i1);
            vh.AddTriangle(o0, i1, i0);
        }
    }

    private void CatlakCizgisiEkle(VertexHelper vh, Vector2 merkez, float yariCap, Color temelCarpan)
    {
        // Çatlak ana kırığı ve kısa yan dalı (çokgenin iç sınırlarında kalacak şekilde ölçekli).
        Vector2 p0 = merkez + new Vector2(0.30f, 0.56f) * yariCap;
        Vector2 p1 = merkez + new Vector2(0.03f, 0.12f) * yariCap;
        Vector2 p2 = merkez + new Vector2(0.18f, -0.09f) * yariCap;
        Vector2 p3 = merkez + new Vector2(-0.26f, -0.56f) * yariCap;
        Vector2 p4 = merkez + new Vector2(-0.30f, 0.24f) * yariCap;

        float yariKalinlik = Mathf.Max(0.6f, catlakKalinligi * 0.5f);
        float golgeYariKalinlik = yariKalinlik + 0.9f;

        Color32 golge = CatlakGolgeRengi * temelCarpan;
        Color32 ana = catlakRengi * temelCarpan;

        CizgiParcasiEkle(vh, p0, p1, golgeYariKalinlik, golge);
        CizgiParcasiEkle(vh, p1, p2, golgeYariKalinlik, golge);
        CizgiParcasiEkle(vh, p2, p3, golgeYariKalinlik, golge);
        CizgiParcasiEkle(vh, p1, p4, golgeYariKalinlik * 0.85f, golge);

        CizgiParcasiEkle(vh, p0, p1, yariKalinlik, ana);
        CizgiParcasiEkle(vh, p1, p2, yariKalinlik, ana);
        CizgiParcasiEkle(vh, p2, p3, yariKalinlik, ana);
        CizgiParcasiEkle(vh, p1, p4, yariKalinlik * 0.82f, ana);
    }

    private static void CizgiParcasiEkle(VertexHelper vh, Vector2 a, Vector2 b, float yariKalinlik, Color32 renk)
    {
        Vector2 yon = b - a;
        float uzunluk = yon.magnitude;
        if (uzunluk < 0.001f) return;

        Vector2 dik = new Vector2(-yon.y, yon.x) * (yariKalinlik / uzunluk);

        int baslangic = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;
        v.color = renk;

        v.position = a - dik;
        vh.AddVert(v);

        v.position = a + dik;
        vh.AddVert(v);

        v.position = b + dik;
        vh.AddVert(v);

        v.position = b - dik;
        vh.AddVert(v);

        vh.AddTriangle(baslangic, baslangic + 1, baslangic + 2);
        vh.AddTriangle(baslangic, baslangic + 2, baslangic + 3);
    }
}
