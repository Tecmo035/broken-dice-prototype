using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// JSON olarak diske yazılan kalıcı oyuncu ilerleme verisi.
/// </summary>
[Serializable]
public class SaveData
{
    public const int RealmCount = 7;
    public const int CurrentVersion = 1;

    public int strength = 1;
    public int agility = 1;
    public int intellect = 1;
    public int endurance = 1;
    public int shards;
    public int faceTier;

    /// <summary>Diyar başına tamamlanan en yüksek zindan indeksi (7 eleman; -1 = hiç).</summary>
    public int[] highestCompletedDungeon;

    /// <summary>Diyarlardan toplanan parçalar (7 eleman).</summary>
    public bool[] fragments;

    /// <summary>Sahip olunan eşya kimlikleri.</summary>
    public List<string> ownedItems;

    /// <summary>Görülmüş diyalog, öğretici ve tek seferlik olay bayrakları.</summary>
    public List<string> seenFlags;

    /// <summary>Açılmış kostüm kimlikleri ("Gezgin" her zaman dahildir).</summary>
    public List<string> unlockedCostumes;

    /// <summary>Oyuncunun seçili (giyili) kostüm kimliği.</summary>
    public string selectedCostume = KostumKatalogu.VarsayilanKostumId;

    /// <summary>Sığınak'a girince bildirimi gösterilecek yeni açılmış kostüm kimlikleri.</summary>
    public List<string> pendingCostumeNotifications;

    public int version = CurrentVersion;

    public SaveData()
    {
        EnsureIntegrity();
    }

    /// <summary>Varsayılan yeni kayıt üretir (4 stat 1, tüm zindanlar -1, tüm parçalar false).</summary>
    public static SaveData CreateDefault()
    {
        SaveData data = new SaveData();
        data.strength = 1;
        data.agility = 1;
        data.intellect = 1;
        data.endurance = 1;
        data.EnsureIntegrity();
        return data;
    }

    /// <summary>
    /// Eski sürümden ya da eksik JSON'dan okunan veride dizi boyutlarını,
    /// null listeleri ve sınır dışı temel değerleri onarır.
    /// </summary>
    public void EnsureIntegrity()
    {
        if (strength < 0) strength = 0;
        if (agility < 0) agility = 0;
        if (intellect < 0) intellect = 0;
        if (endurance < 0) endurance = 0;
        if (shards < 0) shards = 0;
        if (faceTier < 0) faceTier = 0;
        if (version <= 0) version = CurrentVersion;

        if (highestCompletedDungeon == null || highestCompletedDungeon.Length != RealmCount)
        {
            int[] fixedDungeons = new int[RealmCount];
            for (int i = 0; i < RealmCount; i++)
            {
                fixedDungeons[i] = highestCompletedDungeon != null && i < highestCompletedDungeon.Length
                    ? highestCompletedDungeon[i]
                    : -1;
            }
            highestCompletedDungeon = fixedDungeons;
        }

        if (fragments == null || fragments.Length != RealmCount)
        {
            bool[] fixedFragments = new bool[RealmCount];
            if (fragments != null)
            {
                int copyCount = Math.Min(fragments.Length, RealmCount);
                for (int i = 0; i < copyCount; i++)
                {
                    fixedFragments[i] = fragments[i];
                }
            }
            fragments = fixedFragments;
        }

        if (ownedItems == null) ownedItems = new List<string>();
        if (seenFlags == null) seenFlags = new List<string>();

        // Kostüm verisi eksikse (eski kayıtlar) varsayılanlarla geriye uyumlu tamamlanır.
        if (unlockedCostumes == null) unlockedCostumes = new List<string>();
        if (!unlockedCostumes.Contains(KostumKatalogu.VarsayilanKostumId))
        {
            unlockedCostumes.Insert(0, KostumKatalogu.VarsayilanKostumId);
        }

        if (string.IsNullOrEmpty(selectedCostume)
            || !KostumKatalogu.GecerliIdMi(selectedCostume)
            || !unlockedCostumes.Contains(selectedCostume))
        {
            selectedCostume = KostumKatalogu.VarsayilanKostumId;
        }

        if (pendingCostumeNotifications == null) pendingCostumeNotifications = new List<string>();
    }
}

/// <summary>
/// JSON tabanlı kalıcı kayıt yöneticisi.
/// Dosyayı doğrudan üzerine yazmak yerine önce geçici (.tmp) dosyaya yazıp
/// ardından hedefle değiştirerek elektrik kesintisi / çökme bozulmalarını önler.
/// </summary>
public static class SaveSystem
{
    private const string FileName = "brokendice_kayit.json";

    /// <summary>Kayıt dosyasının tam yolu.</summary>
    public static string Path => System.IO.Path.Combine(Application.persistentDataPath, FileName);

    /// <summary>Diskte kayıt dosyası var mı?</summary>
    public static bool Exists => File.Exists(Path);

    /// <summary>
    /// Kaydı diskten okur. Dosya yoksa veya bozuksa boyutları düzgün
    /// yeni bir varsayılan SaveData döner.
    /// </summary>
    public static SaveData Load()
    {
        if (TryLoad(out SaveData data)) return data;
        return SaveData.CreateDefault();
    }

    /// <summary>
    /// Diskten geçerli bir kayıt okumayı dener. Başarısız olursa data varsayılan
    /// SaveData olarak döner ve metot false verir.
    /// </summary>
    public static bool TryLoad(out SaveData data)
    {
        string path = Path;
        if (!File.Exists(path))
        {
            data = SaveData.CreateDefault();
            return false;
        }

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
            {
                data = SaveData.CreateDefault();
                return false;
            }

            SaveData parsed = JsonUtility.FromJson<SaveData>(json);
            if (parsed == null)
            {
                data = SaveData.CreateDefault();
                return false;
            }

            parsed.EnsureIntegrity();
            data = parsed;
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SaveSystem] Kayıt okunamadı, varsayılana dönülüyor: " + ex.Message);
            data = SaveData.CreateDefault();
            return false;
        }
    }

    /// <summary>Veriyi güvenli biçimde JSON olarak diske yazar (önce .tmp, sonra Replace/Move).</summary>
    public static void Save(SaveData data)
    {
        if (data == null) return;

        data.EnsureIntegrity();

        string targetPath = Path;
        string tempPath = targetPath + ".tmp";

        try
        {
            string directory = System.IO.Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonUtility.ToJson(data, true);
            File.WriteAllText(tempPath, json, Encoding.UTF8);

            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, null);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[SaveSystem] Kayıt yazılamadı: " + ex.Message);
            TryDeleteFile(tempPath);
        }
    }

    /// <summary>Diskteki kayıt dosyasını (ve varsa artık .tmp dosyasını) siler.</summary>
    public static void Delete()
    {
        string targetPath = Path;
        TryDeleteFile(targetPath);
        TryDeleteFile(targetPath + ".tmp");
    }

    private static void TryDeleteFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath)) File.Delete(filePath);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SaveSystem] Dosya silinemedi (" + filePath + "): " + ex.Message);
        }
    }
}
