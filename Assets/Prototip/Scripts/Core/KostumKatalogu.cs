using System;

/// <summary>Bir kostümün açılma koşulu türü.</summary>
public enum KostumKosulTuru
{
    Baslangic = 0,
    Kirinti = 1,
    Mahzen19Bitir = 2,
    CurukCadiYen = 3
}

/// <summary>Tek bir oyuncu kostümünün kimlik, metin, koşul ve varlık adları.</summary>
public readonly struct KostumTanimi
{
    public readonly string Id;
    public readonly string Ad;
    public readonly string Aciklama;
    public readonly KostumKosulTuru KosulTuru;
    public readonly int Fiyat;
    public readonly string KisaKosulMetni;
    public readonly string DetayKosulMetni;
    public readonly string FbxAdi;
    public readonly string PaletDosyaAdi;
    public readonly string MateryalAdi;

    public KostumTanimi(
        string id,
        string ad,
        string aciklama,
        KostumKosulTuru kosulTuru,
        int fiyat,
        string kisaKosulMetni,
        string detayKosulMetni,
        string fbxAdi,
        string paletDosyaAdi,
        string materyalAdi)
    {
        Id = id;
        Ad = ad;
        Aciklama = aciklama;
        KosulTuru = kosulTuru;
        Fiyat = fiyat;
        KisaKosulMetni = kisaKosulMetni;
        DetayKosulMetni = detayKosulMetni;
        FbxAdi = fbxAdi;
        PaletDosyaAdi = paletDosyaAdi;
        MateryalAdi = materyalAdi;
    }
}

/// <summary>
/// Oyundaki tüm Elçi kostümlerinin statik kataloğu ve durum sorgu yardımcıları.
/// ScriptableObject gerektirmez; yeni kostüm eklendiğinde tek kayıt noktası burasıdır.
/// </summary>
public static class KostumKatalogu
{
    /// <summary>Baştan açık ve varsayılan seçili kostüm kimliği.</summary>
    public const string VarsayilanKostumId = "Gezgin";

    /// <summary>Çürük Cadı'nın yenildiğini kalıcı kayıtta işaretleyen bayrak.</summary>
    public const string CurukCadiYenildiBayragi = "boss_curuk_cadi_yenildi";

    /// <summary>Sıralı tüm kostüm tanımları.</summary>
    public static readonly KostumTanimi[] Hepsi =
    {
        new KostumTanimi(
            id: "Gezgin",
            ad: "Gezgin",
            aciklama: "Sığınak'a ilk ayak bastığın eski yolcu kıyafeti. Yıpranmış kumaşı yedi diyarın rüzgârına hâlâ dayanır.",
            kosulTuru: KostumKosulTuru.Baslangic,
            fiyat: 0,
            kisaKosulMetni: "Başlangıç",
            detayKosulMetni: "Baştan açık",
            fbxAdi: "Kostum_Gezgin",
            paletDosyaAdi: "Palet_Oyuncu.png",
            materyalAdi: "M_Toon_Oyuncu"),

        new KostumTanimi(
            id: "KemikOymaci",
            ad: "Kemik Oymacı",
            aciklama: "Zar Ustası'nın atölyesinden kalma deri önlük ve kemik tozuna bulanmış iş elbisesi. Keskin kenarlı zarlar kadar soğukkanlı görünür.",
            kosulTuru: KostumKosulTuru.Kirinti,
            fiyat: 300,
            kisaKosulMetni: "300 Kırıntı",
            detayKosulMetni: "300 Kırıntı ile satın alınır",
            fbxAdi: "Kostum_KemikOymaci",
            paletDosyaAdi: "Palet_Oyuncu_KemikOymaci.png",
            materyalAdi: "M_Toon_Kostum_KemikOymaci"),

        new KostumTanimi(
            id: "KaderRahibesi",
            ad: "Kader Rahibesi",
            aciklama: "Tanrısal Zar henüz kırılmadan önce tapınakta giyilen kapüşonlu ayin cübbesi. Altın nakışları loş koridorlarda bile seçilir.",
            kosulTuru: KostumKosulTuru.Kirinti,
            fiyat: 500,
            kisaKosulMetni: "500 Kırıntı",
            detayKosulMetni: "500 Kırıntı ile satın alınır",
            fbxAdi: "Kostum_KaderRahibesi",
            paletDosyaAdi: "Palet_Oyuncu_KaderRahibesi.png",
            materyalAdi: "M_Toon_Kostum_KaderRahibesi"),

        new KostumTanimi(
            id: "MahzenKacagi",
            ad: "Mahzen Kaçağı",
            aciklama: "Sahte Peygamber'in hücrelerinden koparılmış paslı zincirler ve yamalı tunik. Mahzen'in derinliklerinden sağ çıkanların nişanıdır.",
            kosulTuru: KostumKosulTuru.Mahzen19Bitir,
            fiyat: 0,
            kisaKosulMetni: "Mahzen 1-9'u bitir",
            detayKosulMetni: "Mahzen 1-9'u bitirince açılır",
            fbxAdi: "Kostum_MahzenKacagi",
            paletDosyaAdi: "Palet_Oyuncu_MahzenKacagi.png",
            materyalAdi: "M_Toon_Kostum_MahzenKacagi"),

        new KostumTanimi(
            id: "CurukOrmanPelerigi",
            ad: "Çürük Orman Peleriği",
            aciklama: "Ormanın zehirli yosunlarıyla örülmüş ağır pelerin. Çürük Cadı'yı yenenlerin omzunda karanlık sis gibi süzülür.",
            kosulTuru: KostumKosulTuru.CurukCadiYen,
            fiyat: 0,
            kisaKosulMetni: "Çürük Cadı'yı yen",
            detayKosulMetni: "Çürük Cadı'yı yenince açılır",
            fbxAdi: "Kostum_CurukOrmanPelerigi",
            paletDosyaAdi: "Palet_Oyuncu_CurukOrmanPelerigi.png",
            materyalAdi: "M_Toon_Kostum_CurukOrmanPelerigi")
    };

    /// <summary>Katalogdaki toplam kostüm sayısı.</summary>
    public static int Sayi => Hepsi.Length;

    /// <summary>Verilen kimlik geçerli bir kostüme karşılık geliyor mu?</summary>
    public static bool GecerliIdMi(string id)
    {
        return IndeksBul(id) >= 0;
    }

    /// <summary>Kimliğin katalogdaki indeksini döner; bulunamazsa -1.</summary>
    public static int IndeksBul(string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;

        for (int i = 0; i < Hepsi.Length; i++)
        {
            if (string.Equals(Hepsi[i].Id, id, StringComparison.Ordinal)) return i;
        }

        return -1;
    }

    /// <summary>Verilen kimliğe ait kostüm tanımını bulmaya çalışır.</summary>
    public static bool TryGet(string id, out KostumTanimi tanim)
    {
        int indeks = IndeksBul(id);
        if (indeks >= 0)
        {
            tanim = Hepsi[indeks];
            return true;
        }

        tanim = Hepsi[0];
        return false;
    }

    /// <summary>Verilen kimliğe ait kostüm tanımını döner; geçersizse Gezgin döner.</summary>
    public static KostumTanimi Get(string id)
    {
        return TryGet(id, out KostumTanimi tanim) ? tanim : Hepsi[0];
    }

    /// <summary>Kostüm Kader Kırıntısı ile satın alınabilir bir kostüm mü?</summary>
    public static bool SatinAlinabilirMi(string id)
    {
        return TryGet(id, out KostumTanimi tanim)
            && tanim.KosulTuru == KostumKosulTuru.Kirinti
            && tanim.Fiyat > 0;
    }

    /// <summary>Kostümün Kırıntı fiyatını döner (satın alınmıyorsa 0).</summary>
    public static int FiyatGetir(string id)
    {
        return TryGet(id, out KostumTanimi tanim) && tanim.KosulTuru == KostumKosulTuru.Kirinti
            ? tanim.Fiyat
            : 0;
    }

    /// <summary>Kostüm oyuncu için açık mı? (Gezgin her zaman açıktır.)</summary>
    public static bool AcikMi(string id, PlayerProgress progress = null)
    {
        if (!TryGet(id, out KostumTanimi tanim)) return false;
        if (tanim.KosulTuru == KostumKosulTuru.Baslangic) return true;

        PlayerProgress p = progress != null ? progress : PlayerProgress.Instance;
        return p != null && p.IsCostumeUnlocked(tanim.Id);
    }

    /// <summary>Kostümün açılma koşulu metnini (kısa veya detaylı) döner.</summary>
    public static string KosulMetni(string id, bool kisa = true)
    {
        if (!TryGet(id, out KostumTanimi tanim)) return string.Empty;
        return kisa ? tanim.KisaKosulMetni : tanim.DetayKosulMetni;
    }

    /// <summary>
    /// Kostüm kilitliyse neden kilitli olduğunu Türkçe metin olarak döner;
    /// kostüm zaten açıksa boş dizgi döner.
    /// </summary>
    public static string KilitNedeni(string id, PlayerProgress progress = null)
    {
        if (!TryGet(id, out KostumTanimi tanim)) return string.Empty;
        if (AcikMi(tanim.Id, progress)) return string.Empty;

        if (tanim.KosulTuru == KostumKosulTuru.Kirinti)
        {
            PlayerProgress p = progress != null ? progress : PlayerProgress.Instance;
            int mevcut = p != null ? p.Shards : 0;
            if (mevcut < tanim.Fiyat)
            {
                return (tanim.Fiyat - mevcut) + " Kırıntı eksik";
            }

            return tanim.Fiyat + " Kırıntı";
        }

        return tanim.DetayKosulMetni;
    }
}
