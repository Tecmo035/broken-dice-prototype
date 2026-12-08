using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Harita çizimlerinden üretilen ASCII .txt ızgaralarını ve odalar_meta.json
/// üst verisini okuyarak Assets/Prototip/Data/Odalar/Cizim altında
/// <see cref="RoomLayoutData"/> ScriptableObject varlıklarını oluşturur/günceller.
/// Mevcut 9 oda varlığına ve oyun akışına dokunmaz.
/// </summary>
public static class CizimOdaKurucu
{
    private const string CizimKlasoru = "Assets/Prototip/Data/OdaCizimleri";
    private const string MetaYolu = CizimKlasoru + "/odalar_meta.json";
    private const string HedefKlasor = "Assets/Prototip/Data/Odalar/Cizim";

    private struct OdaMeta
    {
        public string Id;
        public string Ad;
        public string Tip;
        public string Diyar;
    }

    [MenuItem("Zar Prototip/Görsel/Çizim Oda Düzenlerini Oluştur", false, 200)]
    public static void CizimOdaDuzenleriniOlustur()
    {
        if (!File.Exists(MetaYolu))
        {
            Debug.LogError("[Zar Prototip] Meta dosyası bulunamadı: " + MetaYolu);
            return;
        }

        string hamJson = File.ReadAllText(MetaYolu, Encoding.UTF8);
        List<OdaMeta> kayitlar = MetaListesiniOku(hamJson);
        if (kayitlar.Count == 0)
        {
            Debug.LogWarning("[Zar Prototip] odalar_meta.json içinde okunabilir oda kaydı bulunamadı.");
            return;
        }

        KlasorGarantile(HedefKlasor);

        int olusturulan = 0;
        int guncellenen = 0;
        int atlanan = 0;

        for (int i = 0; i < kayitlar.Count; i++)
        {
            OdaMeta meta = kayitlar[i];
            if (string.IsNullOrEmpty(meta.Id))
            {
                atlanan++;
                continue;
            }

            string txtYolu = CizimKlasoru + "/" + meta.Id + ".txt";
            if (!File.Exists(txtYolu))
            {
                Debug.LogWarning("[Zar Prototip] Oda çizim dosyası eksik, atlandı: " + txtYolu);
                atlanan++;
                continue;
            }

            string[] satirlar = SatirlariOku(txtYolu);
            if (satirlar.Length == 0)
            {
                Debug.LogWarning("[Zar Prototip] Oda çizim dosyası boş, atlandı: " + txtYolu);
                atlanan++;
                continue;
            }

            string assetYolu = HedefKlasor + "/Oda_" + meta.Id + ".asset";
            RoomLayoutData varlik = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(assetYolu);
            bool yeni = varlik == null;

            if (yeni)
            {
                varlik = ScriptableObject.CreateInstance<RoomLayoutData>();
                AssetDatabase.CreateAsset(varlik, assetYolu);
                olusturulan++;
            }
            else
            {
                guncellenen++;
            }

            string gorunenAd = !string.IsNullOrEmpty(meta.Ad) ? meta.Ad : meta.Id;
            RoomKind[] turler = TipiOdaTurlerineCevir(meta.Tip);
            RealmFit diyar = DiyariCevir(meta.Diyar);

            SerializedObject so = new SerializedObject(varlik);

            SerializedProperty adProp = so.FindProperty("layoutName");
            if (adProp != null) adProp.stringValue = gorunenAd;

            SerializedProperty turProp = so.FindProperty("suitableKinds");
            if (turProp != null)
            {
                turProp.arraySize = turler.Length;
                for (int t = 0; t < turler.Length; t++)
                {
                    turProp.GetArrayElementAtIndex(t).enumValueIndex = (int)turler[t];
                }
            }

            SerializedProperty diyarProp = so.FindProperty("diyarUygunlugu");
            if (diyarProp != null) diyarProp.enumValueIndex = (int)diyar;

            SerializedProperty satirProp = so.FindProperty("rows");
            if (satirProp != null)
            {
                satirProp.arraySize = satirlar.Length;
                for (int r = 0; r < satirlar.Length; r++)
                {
                    satirProp.GetArrayElementAtIndex(r).stringValue = satirlar[r];
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(varlik);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(string.Format(
            "[Zar Prototip] Çizim oda düzenleri işlendi -> {0} (oluşturulan: {1}, güncellenen: {2}, atlanan: {3})",
            HedefKlasor, olusturulan, guncellenen, atlanan));
    }

    private static string[] SatirlariOku(string txtYolu)
    {
        string icerik = File.ReadAllText(txtYolu, Encoding.UTF8);
        if (string.IsNullOrEmpty(icerik)) return Array.Empty<string>();

        // Satır sonu boşluklarını koruyarak yalnızca CR/LF kırılımlarını ayır
        string[] ham = icerik.Split('\n');
        int bitis = ham.Length;
        while (bitis > 0 && ham[bitis - 1].TrimEnd('\r').Length == 0)
        {
            bitis--;
        }

        string[] sonuc = new string[bitis];
        for (int i = 0; i < bitis; i++)
        {
            sonuc[i] = ham[i].TrimEnd('\r');
        }
        return sonuc;
    }

    private static RoomKind[] TipiOdaTurlerineCevir(string tip)
    {
        if (string.Equals(tip, "Normal", StringComparison.OrdinalIgnoreCase))
        {
            // Normal çizim odaları dövüş, boş, tuzaklı ve ödül odası olarak kullanılabilir.
            return new[] { RoomKind.Combat, RoomKind.Empty, RoomKind.Trap, RoomKind.Reward };
        }
        if (string.Equals(tip, "Elit", StringComparison.OrdinalIgnoreCase))
        {
            return new[] { RoomKind.Elite };
        }
        if (string.Equals(tip, "Boss", StringComparison.OrdinalIgnoreCase))
        {
            return new[] { RoomKind.BossArena };
        }
        // Sığınak ve diğer özel planlar rastgele zindan odası olarak seçilmez
        return Array.Empty<RoomKind>();
    }

    private static RealmFit DiyariCevir(string diyar)
    {
        if (string.Equals(diyar, "Mahzen", StringComparison.OrdinalIgnoreCase)) return RealmFit.Mahzen;
        if (string.Equals(diyar, "Orman", StringComparison.OrdinalIgnoreCase)) return RealmFit.Orman;
        return RealmFit.Ortak;
    }

    private static void KlasorGarantile(string yol)
    {
        if (string.IsNullOrEmpty(yol) || yol == "Assets") return;
        if (AssetDatabase.IsValidFolder(yol)) return;

        string ebeveyn = Path.GetDirectoryName(yol);
        if (string.IsNullOrEmpty(ebeveyn)) return;
        ebeveyn = ebeveyn.Replace('\\', '/');

        KlasorGarantile(ebeveyn);
        AssetDatabase.CreateFolder(ebeveyn, Path.GetFileName(yol));
    }

    // -------------------------------------------------------------------------
    // Bağımlılıksız mini JSON okuyucu (odalar_meta.json üst düzey dizisi için)
    // -------------------------------------------------------------------------

    private static List<OdaMeta> MetaListesiniOku(string json)
    {
        List<OdaMeta> sonuc = new List<OdaMeta>();
        int pos = 0;
        BoslukAtla(json, ref pos);
        if (pos >= json.Length || json[pos] != '[') return sonuc;
        pos++; // '['

        while (pos < json.Length)
        {
            BoslukAtla(json, ref pos);
            if (pos >= json.Length || json[pos] == ']') break;

            if (json[pos] == '{')
            {
                OdaMeta meta = NesneOku(json, ref pos);
                sonuc.Add(meta);
            }
            else
            {
                DegerAtla(json, ref pos);
            }

            BoslukAtla(json, ref pos);
            if (pos < json.Length && json[pos] == ',') pos++;
        }

        return sonuc;
    }

    private static OdaMeta NesneOku(string json, ref int pos)
    {
        OdaMeta meta = new OdaMeta();
        pos++; // '{'

        while (pos < json.Length)
        {
            BoslukAtla(json, ref pos);
            if (pos >= json.Length || json[pos] == '}')
            {
                if (pos < json.Length) pos++;
                break;
            }

            string anahtar = MetinOku(json, ref pos);
            BoslukAtla(json, ref pos);
            if (pos < json.Length && json[pos] == ':') pos++;
            BoslukAtla(json, ref pos);

            if (anahtar == "id" && pos < json.Length && json[pos] == '"')
            {
                meta.Id = MetinOku(json, ref pos);
            }
            else if (anahtar == "ad" && pos < json.Length && json[pos] == '"')
            {
                meta.Ad = MetinOku(json, ref pos);
            }
            else if (anahtar == "tip" && pos < json.Length && json[pos] == '"')
            {
                meta.Tip = MetinOku(json, ref pos);
            }
            else if (anahtar == "diyar" && pos < json.Length && json[pos] == '"')
            {
                meta.Diyar = MetinOku(json, ref pos);
            }
            else
            {
                DegerAtla(json, ref pos);
            }

            BoslukAtla(json, ref pos);
            if (pos < json.Length && json[pos] == ',') pos++;
        }

        return meta;
    }

    private static string MetinOku(string json, ref int pos)
    {
        if (pos >= json.Length || json[pos] != '"') return string.Empty;
        pos++; // açılış '"'
        StringBuilder sb = new StringBuilder();

        while (pos < json.Length)
        {
            char c = json[pos++];
            if (c == '"') break;
            if (c == '\\' && pos < json.Length)
            {
                char esc = json[pos++];
                switch (esc)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (pos + 4 <= json.Length)
                        {
                            string hex = json.Substring(pos, 4);
                            if (int.TryParse(hex, System.Globalization.NumberStyles.HexNumber,
                                System.Globalization.CultureInfo.InvariantCulture, out int kod))
                            {
                                sb.Append((char)kod);
                            }
                            pos += 4;
                        }
                        break;
                    default:
                        sb.Append(esc);
                        break;
                }
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static void DegerAtla(string json, ref int pos)
    {
        BoslukAtla(json, ref pos);
        if (pos >= json.Length) return;

        char c = json[pos];
        if (c == '"')
        {
            MetinOku(json, ref pos);
        }
        else if (c == '{')
        {
            pos++;
            int derinlik = 1;
            while (pos < json.Length && derinlik > 0)
            {
                if (json[pos] == '"') { MetinOku(json, ref pos); continue; }
                if (json[pos] == '{') derinlik++;
                else if (json[pos] == '}') derinlik--;
                pos++;
            }
        }
        else if (c == '[')
        {
            pos++;
            int derinlik = 1;
            while (pos < json.Length && derinlik > 0)
            {
                if (json[pos] == '"') { MetinOku(json, ref pos); continue; }
                if (json[pos] == '[') derinlik++;
                else if (json[pos] == ']') derinlik--;
                pos++;
            }
        }
        else
        {
            while (pos < json.Length && json[pos] != ',' && json[pos] != '}' && json[pos] != ']' && !char.IsWhiteSpace(json[pos]))
            {
                pos++;
            }
        }
    }

    private static void BoslukAtla(string json, ref int pos)
    {
        while (pos < json.Length && char.IsWhiteSpace(json[pos])) pos++;
    }
}
