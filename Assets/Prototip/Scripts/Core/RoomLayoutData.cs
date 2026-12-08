using UnityEngine;

/// <summary>
/// Bir oda düzeninin hangi diyara uygun olduğunu belirtir.
/// </summary>
public enum RealmFit
{
    Mahzen,
    Orman,
    Ortak
}

/// <summary>
/// Izgara tabanlı zindan odası yerleşim verisi.
/// Her karakter 1x1 birimlik bir karoyu temsil eder; rows[0] kuzey (+Z) tarafıdır
/// ve ızgaranın merkezi odanın yerel orijinidir.
///
/// Genel oda karakterleri:
/// - '.' zemin | ' ' oda dışı (yok)
/// - 'V' boşluk: uçurum/çökmüş zemin (Mahzen) ya da karanlık bataklık çukuru (Orman); yürünemez, zemin karosu yok
/// - 'H' tehlike: çukur (Mahzen) / zehirli yeşil su (Orman); yürünebilir ama sürekli hasar verir
/// - 'G' güney giriş kapısı karoları (4 kare, en alt satırda, zemin sayılır)
/// - '1' ve '2' kuzey çıkış kapısı karoları (eski odalarda 3'lü, yeni çizimlerde 4'er kare; zemin sayılır)
/// - 'E' oyuncu giriş/doğma noktası | 'C' sandık noktası | 'S' düşman doğma noktası | 'B' boss/elit doğma noktası
/// - '#' duvar (eski odalar ve Sığınak iç duvarları; yeni normal/elit/boss odalarında yok)
/// - 'T' diken tuzağı karosu | 'P' sütun (eski odalar)
///
/// Sığınak'a özel karakterler:
/// - 'g' giriş kapısı (batı ucu) | 'Z' Tanrısal Zar | 'R' Kor (Zar'ın yanında)
/// - 'K' eğitim kuklası | 'O' Zar Tamircisi örsü | 'D' Tüccar dükkân kapısı (güney kenarı)
/// - 'F' Fısıltı Ruhu (kostüm odası) | 'M' Maskeli Yabancı kilitli nişi (6x3)
/// - 'N' zindan girişi (doğu kenarı, 4 kare) | 'i' iç kapılar (3 kare)
/// - 'E' oyuncu doğma (koridor içinde, girişe yakın) | '#' iç duvarlar
/// </summary>
[CreateAssetMenu(fileName = "YeniOdaDuzeni", menuName = "Broken Dice/Oda Düzeni")]
public class RoomLayoutData : ScriptableObject
{
    [Header("Kimlik ve Uygunluk")]
    [SerializeField, Tooltip("Oda düzeninin oyuncuya ve editörde görünen Türkçe adı.")]
    private string layoutName;

    [SerializeField, Tooltip("Bu düzenin kullanılabileceği oda türleri.")]
    private RoomKind[] suitableKinds;

    [SerializeField, Tooltip("Bu oda düzeninin hangi diyarda kullanılabileceği (Mahzen, Orman, Ortak).")]
    private RealmFit diyarUygunlugu = RealmFit.Ortak;

    [Header("Izgara Düzeni")]
    [SerializeField, TextArea(5, 40), Tooltip("Kuzeyden güneye oda satırları; her karakter 1x1 birimdir.")]
    private string[] rows;

    public string LayoutName => layoutName;
    public RoomKind[] SuitableKinds => suitableKinds;
    public RealmFit DiyarUygunlugu => diyarUygunlugu;
    public string[] Rows => rows;

    /// <summary>Izgaradaki en uzun satırın karakter cinsinden genişliği.</summary>
    public int Width
    {
        get
        {
            if (rows == null || rows.Length == 0) return 0;
            int enUzun = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] != null && rows[i].Length > enUzun)
                {
                    enUzun = rows[i].Length;
                }
            }
            return enUzun;
        }
    }

    /// <summary>Izgaranın satır sayısı cinsinden yüksekliği.</summary>
    public int Height => rows != null ? rows.Length : 0;
}
