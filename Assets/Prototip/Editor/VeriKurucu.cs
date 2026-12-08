using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Oyun içi veri ScriptableObject varlıklarını (Lütuflar, Oda Düzenleri, Diyarlar ve Zindanlar)
/// kodla üreten editör yardımcısı. Var olan varlıkların üzerine yazmaz.
/// </summary>
public static class VeriKurucu
{
    private const string VeriKlasoru = "Assets/Prototip/Data";
    private const string LutufKlasoru = VeriKlasoru + "/Lutuflar";
    private const string VeritabaniYolu = VeriKlasoru + "/LutufDatabase.asset";
    private const string EsyaKlasoru = VeriKlasoru + "/Esyalar";
    private const string EsyaVeritabaniYolu = VeriKlasoru + "/ItemDatabase.asset";
    private const string NpcKlasoru = VeriKlasoru + "/Npc";
    private const string DusmanKlasoru = VeriKlasoru + "/Dusmanlar";
    private const string BossKlasoru = VeriKlasoru + "/Bosslar";
    private const string OdaKlasoru = VeriKlasoru + "/Odalar";
    private const string CizimOdaKlasoru = OdaKlasoru + "/Cizim";
    private const string EskiOdaKlasoru = OdaKlasoru + "/_Eski";
    private const string DiyarKlasoru = VeriKlasoru + "/Diyarlar";
    private const string ZindanKlasoru = VeriKlasoru + "/Zindanlar";

    [InitializeOnLoadMethod]
    private static void EskiOdaGecisiniPlanla()
    {
        EditorApplication.delayCall += EskiOdaGecisiniKontrolEt;
    }

    private static void EskiOdaGecisiniKontrolEt()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            return;
        }

        int tasinan = EskiOdalariTasi();
        int guncellenen = NormalCizimOdaTurleriniGuncelle();
        if (tasinan > 0 || guncellenen > 0)
        {
            AssetDatabase.SaveAssets();
        }
    }

    private const string KovalayanPrefabYolu = "Assets/Prototip/Prefabs/Kovalayan.prefab";
    private const string MermiAtanPrefabYolu = "Assets/Prototip/Prefabs/MermiAtan.prefab";
    private const string BossPrefabYolu = "Assets/Prototip/Prefabs/Boss.prefab";
    private const string IskeletPrefabYolu = "Assets/Prototip/Prefabs/Dusman_IskeletGardiyan.prefab";
    private const string MahkumPrefabYolu = "Assets/Prototip/Prefabs/Dusman_ZincirliMahkum.prefab";
    private const string MantarPrefabYolu = "Assets/Prototip/Prefabs/Dusman_MantarKulu.prefab";
    private const string KusPrefabYolu = "Assets/Prototip/Prefabs/Dusman_DikenKusu.prefab";
    private const string ZarUstasiPrefabYolu = "Assets/Prototip/Prefabs/Boss_ZarUstasi.prefab";
    private const string PeygamberPrefabYolu = "Assets/Prototip/Prefabs/Boss_SahtePeygamber.prefab";
    private const string CadiPrefabYolu = "Assets/Prototip/Prefabs/Boss_CurukCadi.prefab";

    private readonly struct LutufTanimi
    {
        public readonly string Id;
        public readonly string Ad;
        public readonly string EtkiMetni;
        public readonly string Lezzet;
        public readonly StatType Stat;
        public readonly int Seviye;
        public readonly BuffId Etki;
        public readonly float Deger;

        public LutufTanimi(
            string id,
            string ad,
            string etkiMetni,
            string lezzet,
            StatType stat,
            int seviye,
            BuffId etki,
            float deger)
        {
            Id = id;
            Ad = ad;
            EtkiMetni = etkiMetni;
            Lezzet = lezzet;
            Stat = stat;
            Seviye = seviye;
            Etki = etki;
            Deger = deger;
        }
    }

    private static readonly LutufTanimi[] Tanimlar =
    {
        // 1
        new LutufTanimi(
            "kor_talih",
            "Kör Talih",
            "En düşük atış 1 değil 2'dir.",
            "Şans da acıyabilir.",
            StatType.Intellect, 1,
            BuffId.MinRollBonus, 1f),

        // 2
        new LutufTanimi(
            "cabuk_el",
            "Çabuk El",
            "Zar dönme süresi %40 kısalır.",
            "Hile değil, sadece aceleci parmaklar.",
            StatType.Agility, 1,
            BuffId.QuickHand, 1f),

        // 3
        new LutufTanimi(
            "gudum",
            "Güdüm",
            "Zar uçarken en yakın düşmana hafifçe yönelir.",
            "Kader kimi aradığını hep bilir.",
            StatType.Intellect, 3,
            BuffId.Homing, 1f),

        // 4
        new LutufTanimi(
            "patlama",
            "Patlama",
            "Sonuçta 3 birimdeki diğer düşmanlar hasarın %50'sini alır.",
            "Kalabalıkta durmak hiç iyi fikir olmadı.",
            StatType.Strength, 4,
            BuffId.Blast, 1f),

        // 5
        new LutufTanimi(
            "sekme",
            "Sekme",
            "Zar duvardan 1 kez sekip yoluna devam eder.",
            "Taş duvarlar bile kavgaya karışır.",
            StatType.Agility, 3,
            BuffId.Bounce, 1f),

        // 6
        new LutufTanimi(
            "ikinci_sans",
            "İkinci Şans",
            "En düşük yüz gelirse zar 1 kez daha döner.",
            "Aynı hatayı iki kez görmek için.",
            StatType.Intellect, 5,
            BuffId.SecondChance, 1f),

        // 7
        new LutufTanimi(
            "hayalet_zar",
            "Hayalet Zar",
            "Zar duvarların içinden geçer.",
            "Siper, korkakların tesellisidir.",
            StatType.Agility, 6,
            BuffId.Ghost, 1f),

        // 8
        new LutufTanimi(
            "zincir",
            "Zincir",
            "Hasardan sonra zar 6 birimdeki başka 1 düşmana sıçrar.",
            "Biri düşerse yanındaki de borçlu kalır.",
            StatType.Intellect, 7,
            BuffId.Chain, 1f),

        // 9
        new LutufTanimi(
            "yikim",
            "Yıkım",
            "Tüm zar hasarı ×2 olur.",
            "İncelik, kılıcı körelenlerin bahanesidir.",
            StatType.Strength, 8,
            BuffId.Ruin, 1f),

        // 10
        new LutufTanimi(
            "keskin_kose",
            "Keskin Köşe",
            "Tüm zar hasarı +%15 artar.",
            "Yontulmamış kemik daha çok acıtır.",
            StatType.Strength, 1,
            BuffId.DamagePercent, 0.15f),

        // 11
        new LutufTanimi(
            "agir_el",
            "Ağır El",
            "Tüm zar hasarı +%30 artar.",
            "Kibar atışlar mezar doldurmaz.",
            StatType.Strength, 6,
            BuffId.DamagePercent, 0.30f),

        // 12
        new LutufTanimi(
            "catlak_goz",
            "Çatlak Göz",
            "Kritik eşiği 1 yüz düşer.",
            "Kusurlu bakan, zayıf yeri daha çabuk seçer.",
            StatType.Intellect, 4,
            BuffId.CritThresholdMinus, 1f),

        // 13
        new LutufTanimi(
            "celladin_hukmu",
            "Celladın Hükmü",
            "Kritik hasar çarpanı +1 artar (kritik ×3).",
            "Temyiz hakkı zindanda geçmez.",
            StatType.Strength, 10,
            BuffId.CritDamagePlus, 1f),

        // 14
        new LutufTanimi(
            "ruzgar_izi",
            "Rüzgâr İzi",
            "Zar gidiş ve dönüş hızı +%20 artar.",
            "Geri dönen şey her zaman daha sert vurur.",
            StatType.Agility, 2,
            BuffId.DiceSpeedPercent, 0.20f),

        // 15
        new LutufTanimi(
            "kisa_karar",
            "Kısa Karar",
            "Zar dönme süresi %25 kısalır.",
            "Tereddüt ölülerin lüksüdür.",
            StatType.Intellect, 2,
            BuffId.RollTimePercent, 0.25f),

        // 16
        new LutufTanimi(
            "inatci_kirik",
            "İnatçı Kırık",
            "Çatlak zar yerde +2 sn daha uzun kalır.",
            "Parçalansa da vazgeçmeyi bilmez.",
            StatType.Endurance, 1,
            BuffId.CrackedLifetimePlus, 2f),

        // 17
        new LutufTanimi(
            "demir_kabuk",
            "Demir Kabuk",
            "Vurulunca +0,4 sn ek dokunulmazlık kazanırsın.",
            "Acıyı hissetmek için önce durman gerekir.",
            StatType.Endurance, 3,
            BuffId.InvulnPlus, 0.4f),

        // 18
        new LutufTanimi(
            "kader_toplayici",
            "Kader Toplayıcı",
            "Kazanılan Kader Kırıntısı +%25 artar.",
            "Küllerin arasından bile payını çıkarır.",
            StatType.Endurance, 2,
            BuffId.ShardBonusPercent, 0.25f),

        // 19
        new LutufTanimi(
            "golge_adimi",
            "Gölge Adımı",
            "Kaçınma bekleme süresi %30 kısalır.",
            "Vurulmadığın sürece haklı sayılırsın.",
            StatType.Agility, 4,
            BuffId.DashCooldownPercent, 0.30f),

        // 20
        new LutufTanimi(
            "kucuk_yuzun_ofkesi",
            "Küçük Yüzün Öfkesi",
            "Yüz sayısının yarısı ve altındaki atışlar +%50 hasar verir.",
            "Düşük gelen zarın da bir hıncı vardır.",
            StatType.Strength, 2,
            BuffId.LowRollDamagePercent, 0.5f)
    };

    /// <summary>
    /// 20 temel Lütuf varlığını yoksa oluşturur, ardından Lütuf veritabanını
    /// klasördeki tüm LütufData varlıklarıyla doldurup döner.
    /// </summary>
    public static LutufDatabase LutufVeritabani()
    {
        KlasorGarantile(LutufKlasoru);

        for (int i = 0; i < Tanimlar.Length; i++)
        {
            LutufAssetGarantile(Tanimlar[i]);
        }

        LutufDatabase veritabani = AssetDatabase.LoadAssetAtPath<LutufDatabase>(VeritabaniYolu);
        if (veritabani == null)
        {
            veritabani = ScriptableObject.CreateInstance<LutufDatabase>();
            AssetDatabase.CreateAsset(veritabani, VeritabaniYolu);
        }

        List<LutufData> tumLutuflar = KlasordekiLutuflariTopla();

        SerializedObject so = new SerializedObject(veritabani);
        SerializedProperty liste = so.FindProperty("all");
        if (liste != null)
        {
            liste.arraySize = tumLutuflar.Count;
            for (int i = 0; i < tumLutuflar.Count; i++)
            {
                liste.GetArrayElementAtIndex(i).objectReferenceValue = tumLutuflar[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(veritabani);
        AssetDatabase.SaveAssets();
        return veritabani;
    }

    private static void LutufAssetGarantile(LutufTanimi tanim)
    {
        string yol = LutufKlasoru + "/" + tanim.Id + ".asset";
        if (AssetDatabase.LoadAssetAtPath<LutufData>(yol) != null) return;

        LutufData varlik = ScriptableObject.CreateInstance<LutufData>();
        AssetDatabase.CreateAsset(varlik, yol);

        SerializedObject so = new SerializedObject(varlik);
        AyarlaMetin(so, "id", tanim.Id);
        AyarlaMetin(so, "displayName", tanim.Ad);
        AyarlaMetin(so, "effectText", tanim.EtkiMetni);
        AyarlaMetin(so, "flavor", tanim.Lezzet);
        AyarlaEnum(so, "requiredStat", (int)tanim.Stat);
        AyarlaTamSayi(so, "requiredLevel", tanim.Seviye);
        AyarlaEnum(so, "effect", (int)tanim.Etki);
        AyarlaSayi(so, "value", tanim.Deger);
        AyarlaRenk(so, "color", StatRengi(tanim.Stat));
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(varlik);
    }

    private static List<LutufData> KlasordekiLutuflariTopla()
    {
        string[] guidler = AssetDatabase.FindAssets("t:LutufData", new[] { LutufKlasoru });
        List<LutufData> sonuc = new List<LutufData>(guidler.Length);

        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]);
            LutufData asset = AssetDatabase.LoadAssetAtPath<LutufData>(yol);
            if (asset != null) sonuc.Add(asset);
        }

        // Bilinen 20 Lütuf tanım sırasına göre, sonradan eklenenler ada göre sıralanır.
        sonuc.Sort((a, b) =>
        {
            int siraA = TanimSirasi(a.Id);
            int siraB = TanimSirasi(b.Id);
            if (siraA != siraB) return siraA.CompareTo(siraB);
            return string.CompareOrdinal(a.name, b.name);
        });

        return sonuc;
    }

    private static int TanimSirasi(string id)
    {
        for (int i = 0; i < Tanimlar.Length; i++)
        {
            if (string.Equals(Tanimlar[i].Id, id, StringComparison.Ordinal)) return i;
        }
        return Tanimlar.Length;
    }

    private static Color StatRengi(StatType stat)
    {
        switch (stat)
        {
            case StatType.Strength: return new Color(0.88f, 0.28f, 0.26f, 1f);
            case StatType.Agility: return new Color(0.35f, 0.82f, 0.45f, 1f);
            case StatType.Intellect: return new Color(0.36f, 0.62f, 0.96f, 1f);
            default: return new Color(0.82f, 0.50f, 0.24f, 1f);
        }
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

    private static void AyarlaMetin(SerializedObject so, string alan, string deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.stringValue = deger;
    }

    private static void AyarlaTamSayi(SerializedObject so, string alan, int deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.intValue = deger;
    }

    private static void AyarlaSayi(SerializedObject so, string alan, float deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.floatValue = deger;
    }

    private static void AyarlaEnum(SerializedObject so, string alan, int deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.enumValueIndex = deger;
    }

    private static void AyarlaRenk(SerializedObject so, string alan, Color deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.colorValue = deger;
    }

    private static void AyarlaBool(SerializedObject so, string alan, bool deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.boolValue = deger;
    }

    private static void AyarlaNesne(SerializedObject so, string alan, UnityEngine.Object deger)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p != null) p.objectReferenceValue = deger;
    }

    private static bool BosReferansiDoldur(SerializedObject so, string alan, UnityEngine.Object deger)
    {
        if (deger == null) return false;
        SerializedProperty p = so.FindProperty(alan);
        if (p == null || p.objectReferenceValue != null) return false;
        p.objectReferenceValue = deger;
        return true;
    }

    private static void AyarlaMetinDizisi(SerializedObject so, string alan, string[] degerler)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p == null || degerler == null) return;

        p.arraySize = degerler.Length;
        for (int i = 0; i < degerler.Length; i++)
        {
            p.GetArrayElementAtIndex(i).stringValue = degerler[i];
        }
    }

    private static void AyarlaEnumDizisi(SerializedObject so, string alan, RoomKind[] degerler)
    {
        SerializedProperty p = so.FindProperty(alan);
        if (p == null || degerler == null) return;

        p.arraySize = degerler.Length;
        for (int i = 0; i < degerler.Length; i++)
        {
            p.GetArrayElementAtIndex(i).enumValueIndex = (int)degerler[i];
        }
    }

    private static Color HexRenk(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color renk) ? renk : Color.white;
    }

    // -------------------------------------------------------------------------
    // Oda Düzenleri (9 adet, Hades tarzı düzensiz ızgaralar)
    // -------------------------------------------------------------------------

    private readonly struct OdaTanimi
    {
        public readonly string DosyaAdi;
        public readonly string Ad;
        public readonly RoomKind[] Turler;
        public readonly string[] Satirlar;

        public OdaTanimi(string dosyaAdi, string ad, RoomKind[] turler, string[] satirlar)
        {
            DosyaAdi = dosyaAdi;
            Ad = ad;
            Turler = turler;
            Satirlar = satirlar;
        }
    }

    private static readonly OdaTanimi[] OdaTanimlari =
    {
        // 1 — Mahzen Koridoru (24x20, Dövüş, girintili koridor, 2 kapı, 6 'S', 1 'C')
        new OdaTanimi(
            "Oda_01_MahzenKoridoru",
            "Mahzen Koridoru",
            new[] { RoomKind.Combat },
            new[]
            {
                "      #####111#####     ",
                "      #...........#     ",
                "    ###...P...P...###   ",
                "    #..S....C....S..#   ",
                "  ###...............####",
                "  #....P.........P.....#",
                "  #..S.................2",
                "  #....................2",
                "  #.......P...P........2",
                "  ####...............###",
                "     #..S.........S..#  ",
                "  ####...............#  ",
                "  #......P.....P.....#  ",
                "  #..................###",
                "  #..................S.#",
                "  ####..............####",
                "     #..............#   ",
                "     #......E.......#   ",
                "     #..............#   ",
                "     ################   "
            }),

        // 2 — Kırık Haç (24x22, Dövüş, asimetrik haç, 2 kapı, 6 'S', 1 'C')
        new OdaTanimi(
            "Oda_02_KirikHac",
            "Kırık Haç",
            new[] { RoomKind.Combat },
            new[]
            {
                "       ####111####      ",
                "       #.........#      ",
                "       #..S...S..#      ",
                "       #.........#      ",
                "     ###...P.P...###    ",
                "######.............#####",
                "#......................#",
                "2......P.........P.....#",
                "2..S...............S...#",
                "2......................#",
                "#..........C...........#",
                "#......................#",
                "###....P.........P...###",
                "  #..S.............S.#  ",
                "  ######.........#####  ",
                "       #.........#      ",
                "       #...P.P...#      ",
                "       #.........#      ",
                "       #....E....#      ",
                "       #.........#      ",
                "       #.........#      ",
                "       ###########      "
            }),

        // 3 — Çökük Salon (24x21, Dövüş, kuzeybatısı çökmüş L şekli, 2 kapı, 6 'S', 1 'C')
        new OdaTanimi(
            "Oda_03_CokukSalon",
            "Çökük Salon",
            new[] { RoomKind.Combat },
            new[]
            {
                "           ####111####  ",
                "           #.........#  ",
                "           #..S...S..#  ",
                "           #.........#  ",
                "           #...P.P...###",
                "           #...........#",
                "           #.....C.....2",
                "           #...........2",
                "           #...P...S...2",
                "           #...........#",
                "   #########.........###",
                "  ##.................#  ",
                "  #...S....P.........#  ",
                "  #..................#  ",
                "  #..................#  ",
                "  #......P.....P..S..#  ",
                "  #..................#  ",
                "  ###..S............##  ",
                "    #......E........#   ",
                "    #...............#   ",
                "    #################   "
            }),

        // 4 — Kemik Avlusu (26x22, Dövüş, ortada boşluk çukur adası, 2 kapı, 6 'S', 1 'C')
        new OdaTanimi(
            "Oda_04_KemikAvlusu",
            "Kemik Avlusu",
            new[] { RoomKind.Combat },
            new[]
            {
                "     ######111######      ",
                "     #.............#      ",
                "   ###..S.......S..###    ",
                "   #.................#    ",
                " ###....P.......P....###  ",
                " #.....................## ",
                " #..S....########.......##",
                " #.......#      #........2",
                " #.......#      #........2",
                " #...P...#      #...P....2",
                " #.......#      #.......##",
                " #.......#      #.......# ",
                " #.......########...S...# ",
                " #..S...................# ",
                " #..........C...........# ",
                " ###....P.......P.....### ",
                "   #..................#   ",
                "   ###..S...........###   ",
                "     #..............#     ",
                "     #......E.......#     ",
                "     #..............#     ",
                "     ################     "
            }),

        // 5 — Elit Mahzen (23x21, Elit, 1 kapı '1', ortada 'B', 6 'S', 1 'C')
        new OdaTanimi(
            "Oda_05_ElitMahzen",
            "Elit Mahzen",
            new[] { RoomKind.Elite },
            new[]
            {
                "      ####111####      ",
                "      #.........#      ",
                "    ###.........###    ",
                "    #......C......#    ",
                "  ###.............###  ",
                "  #..S...........S..#  ",
                "  #....P.......P....#  ",
                "###.................###",
                "#.....................#",
                "#..S...............S..#",
                "#..........B..........#",
                "#.....................#",
                "#.....................#",
                "###.................###",
                "  #....P.......P....#  ",
                "  #..S...........S..#  ",
                "  ###.............###  ",
                "    #.............#    ",
                "    ###....E....###    ",
                "      #.........#      ",
                "      ###########      "
            }),

        // 6 — Sessiz Oda (16x16, Boş + Ödül, küçük kesik köşeli oda, 2 kapı, 1 'C')
        new OdaTanimi(
            "Oda_06_SessizOda",
            "Sessiz Oda",
            new[] { RoomKind.Empty, RoomKind.Reward },
            new[]
            {
                "    ###111###   ",
                "   ##.......##  ",
                "  ##.........## ",
                " ##...........##",
                " #...P.....P...#",
                " #.............2",
                " #......C......2",
                " #.............2",
                " #.............#",
                " #.............#",
                " ##...........##",
                "  #...........# ",
                "  ##....E....## ",
                "   #.........#  ",
                "   ##.......##  ",
                "    #########   "
            }),

        // 7 — Diken Geçidi (20x26, Tuzaklı, uzun geçit, güvenli yollu 'T' dizileri, 2 kapı, sonda 'C')
        new OdaTanimi(
            "Oda_07_DikenGecidi",
            "Diken Geçidi",
            new[] { RoomKind.Trap },
            new[]
            {
                "     ####111####    ",
                "     #.........#    ",
                "   ###.........###  ",
                "   #.............###",
                "   #......C........2",
                "   #...............2",
                "   ####...P........2",
                "      #..........###",
                "   ####.TTT..TTT.#  ",
                "   #....TTT..TTT.#  ",
                "   #.............#  ",
                "   #..TTT....TT..###",
                "   #..TTT........T.#",
                "   #.....P....TT.T.#",
                "  ##.............###",
                "  #.TT...TTT..TT.#  ",
                "  #.TT...TTT..TT.#  ",
                "  #..............#  ",
                "  ###..TTT..TTT..#  ",
                "    #..TTT..TTT.##  ",
                "    #...........#   ",
                "   ##....P......##  ",
                "   #.............#  ",
                "   #......E......#  ",
                "   #.............#  ",
                "   ###############  "
            }),

        // 8 — Ödül Odası (18x16, Ödül + Boş, küçük yuvarlağımsı oda, 2 kapı, ortada 'C')
        new OdaTanimi(
            "Oda_08_OdulOdasi",
            "Ödül Odası",
            new[] { RoomKind.Reward, RoomKind.Empty },
            new[]
            {
                "     ###111###    ",
                "   ###.......###  ",
                "  ##...........## ",
                " ##.............##",
                " #....P.....P....#",
                "##...............#",
                "2................#",
                "2.......C........#",
                "2................#",
                "##...............#",
                " #....P.....P....#",
                " ##.............##",
                "  ##...........## ",
                "   ##....E....##  ",
                "    ##.......##   ",
                "     #########    "
            }),

        // 9 — Kader Arenası (28x28, Boss Arenası, 1 kapı '1', ortada 'B', 4 'S', 8 'P', 1 'C')
        new OdaTanimi(
            "Oda_09_KaderArenasi",
            "Kader Arenası",
            new[] { RoomKind.BossArena },
            new[]
            {
                "        #####111#####       ",
                "        #...........#       ",
                "      ###...........###     ",
                "    ###...............###   ",
                "   ##...................##  ",
                "  ##..........C..........## ",
                " ##....S.............S....##",
                " #.........................#",
                "##......P...........P......#",
                "#..........................#",
                "#..........................#",
                "#....P................P....#",
                "#..........................#",
                "#.............B............#",
                "#..........................#",
                "#..........................#",
                "#....P................P....#",
                "#..........................#",
                "##......P...........P......#",
                " #.........................#",
                " ##....S.............S....##",
                "  ##.....................## ",
                "   ##...................##  ",
                "    ###...............###   ",
                "      ###.....E.....###     ",
                "        #...........#       ",
                "        #...........#       ",
                "        #############       "
            })
    };

    /// <summary>
    /// 9 adet oda düzeni varlığını Assets/Prototip/Data/Odalar altında yoksa oluşturur;
    /// zaten var olan varlıklara dokunmadan tüm diziyi döner.
    /// </summary>
    public static RoomLayoutData[] OdaDuzenleri()
    {
        KlasorGarantile(OdaKlasoru);

        RoomLayoutData[] sonuc = new RoomLayoutData[OdaTanimlari.Length];
        bool degisiklikVar = false;

        for (int i = 0; i < OdaTanimlari.Length; i++)
        {
            OdaTanimi tanim = OdaTanimlari[i];
            string yol = OdaKlasoru + "/" + tanim.DosyaAdi + ".asset";
            RoomLayoutData varlik = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(yol);

            if (varlik == null)
            {
                varlik = ScriptableObject.CreateInstance<RoomLayoutData>();
                AssetDatabase.CreateAsset(varlik, yol);

                SerializedObject so = new SerializedObject(varlik);
                AyarlaMetin(so, "layoutName", tanim.Ad);
                AyarlaEnumDizisi(so, "suitableKinds", tanim.Turler);
                AyarlaMetinDizisi(so, "rows", tanim.Satirlar);
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(varlik);
                degisiklikVar = true;
            }

            sonuc[i] = varlik;
        }

        if (degisiklikVar)
        {
            AssetDatabase.SaveAssets();
        }

        return sonuc;
    }

    /// <summary>
    /// Eski 9 oda varlığını (Data/Odalar/Oda_01_..*.asset) GUID'lerini koruyarak
    /// Data/Odalar/_Eski/ altına taşır. Zaten taşınmışlarsa işlem yapmaz.
    /// </summary>
    public static int EskiOdalariTasi()
    {
        if (!AssetDatabase.IsValidFolder(OdaKlasoru)) return 0;

        string[] guidler = AssetDatabase.FindAssets("t:RoomLayoutData", new[] { OdaKlasoru });
        List<string> tasinacaklar = new List<string>();

        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]).Replace('\\', '/');
            string klasor = Path.GetDirectoryName(yol)?.Replace('\\', '/');
            if (!string.Equals(klasor, OdaKlasoru, StringComparison.OrdinalIgnoreCase)) continue;

            string dosyaAdi = Path.GetFileName(yol);
            if (dosyaAdi.StartsWith("Oda_0", StringComparison.OrdinalIgnoreCase))
            {
                tasinacaklar.Add(yol);
            }
        }

        if (tasinacaklar.Count == 0) return 0;

        KlasorGarantile(EskiOdaKlasoru);
        int tasinan = 0;
        for (int i = 0; i < tasinacaklar.Count; i++)
        {
            string kaynak = tasinacaklar[i];
            string hedef = EskiOdaKlasoru + "/" + Path.GetFileName(kaynak);
            string hata = AssetDatabase.MoveAsset(kaynak, hedef);
            if (string.IsNullOrEmpty(hata))
            {
                tasinan++;
            }
            else
            {
                Debug.LogWarning("[Veri Kurucu] Eski oda taşınamadı: " + kaynak + " -> " + hata);
            }
        }

        if (tasinan > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("[Veri Kurucu] " + tasinan + " eski oda varlığı " + EskiOdaKlasoru + " altına taşındı.");
        }

        return tasinan;
    }

    /// <summary>
    /// Çizim normal odalarının (1A..6F) yalnızca Combat yerine Combat/Empty/Trap/Reward
    /// türlerini desteklemesini garantiler.
    /// </summary>
    public static int NormalCizimOdaTurleriniGuncelle()
    {
        if (!AssetDatabase.IsValidFolder(CizimOdaKlasoru)) return 0;

        RoomKind[] normalTurler = { RoomKind.Combat, RoomKind.Empty, RoomKind.Trap, RoomKind.Reward };
        string[] guidler = AssetDatabase.FindAssets("t:RoomLayoutData", new[] { CizimOdaKlasoru });
        int guncellenen = 0;

        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]);
            RoomLayoutData varlik = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(yol);
            if (varlik == null || SiginakDuzeniMi(varlik)) continue;

            RoomKind[] turler = varlik.SuitableKinds;
            if (turler != null && turler.Length == 1 && turler[0] == RoomKind.Combat)
            {
                SerializedObject so = new SerializedObject(varlik);
                AyarlaEnumDizisi(so, "suitableKinds", normalTurler);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(varlik);
                guncellenen++;
            }
        }

        return guncellenen;
    }

    /// <summary>
    /// Assets/Prototip/Data/Odalar/Cizim altındaki 44 zindan oda düzenini (36 normal,
    /// 4 elit, 4 boss; Sığınak hariç) kararlı sırayla yükler. Yoksa CizimOdaKurucu ile üretir.
    /// </summary>
    public static RoomLayoutData[] CizimOdaDuzenleri()
    {
        EskiOdalariTasi();

        if (!AssetDatabase.IsValidFolder(CizimOdaKlasoru)
            || AssetDatabase.FindAssets("t:RoomLayoutData", new[] { CizimOdaKlasoru }).Length == 0)
        {
            CizimOdaKurucu.CizimOdaDuzenleriniOlustur();
        }

        NormalCizimOdaTurleriniGuncelle();

        string[] guidler = AssetDatabase.FindAssets("t:RoomLayoutData", new[] { CizimOdaKlasoru });
        List<RoomLayoutData> liste = new List<RoomLayoutData>(guidler.Length);

        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]);
            RoomLayoutData varlik = AssetDatabase.LoadAssetAtPath<RoomLayoutData>(yol);
            if (varlik == null || SiginakDuzeniMi(varlik)) continue;
            liste.Add(varlik);
        }

        // Normal (1A..6F) -> Elit (E1..E4) -> Boss (B1..B4) kararlı sıralama.
        liste.Sort((a, b) =>
        {
            int grupA = CizimOdaGrupSirasi(a.name);
            int grupB = CizimOdaGrupSirasi(b.name);
            if (grupA != grupB) return grupA.CompareTo(grupB);
            return string.CompareOrdinal(a.name, b.name);
        });

        return liste.ToArray();
    }

    private static bool SiginakDuzeniMi(RoomLayoutData varlik)
    {
        if (varlik == null) return true;
        return string.Equals(varlik.name, "Oda_Siginak", StringComparison.OrdinalIgnoreCase)
            || string.Equals(varlik.name, "Siginak", StringComparison.OrdinalIgnoreCase);
    }

    private static int CizimOdaGrupSirasi(string varlikAdi)
    {
        if (string.IsNullOrEmpty(varlikAdi)) return 3;
        string id = varlikAdi.StartsWith("Oda_", StringComparison.OrdinalIgnoreCase)
            ? varlikAdi.Substring(4)
            : varlikAdi;
        if (id.Length > 0 && char.IsDigit(id[0])) return 0; // Normal (1A..6F)
        if (id.StartsWith("E", StringComparison.OrdinalIgnoreCase)) return 1; // Elit (E1..E4)
        if (id.StartsWith("B", StringComparison.OrdinalIgnoreCase)) return 2; // Boss (B1..B4)
        return 3;
    }

    // -------------------------------------------------------------------------
    // Diyarlar ve Zindanlar (2 Diyar x 9 Zindan)
    // -------------------------------------------------------------------------

    private readonly struct DiyarTanimi
    {
        public readonly string DosyaAdi;
        public readonly string Ad;
        public readonly int Indeks;
        public readonly string ZeminHex;
        public readonly string DuvarHex;
        public readonly string IsikHex;
        public readonly int ParcaIndeksi;
        public readonly string YakinDusmanYolu;
        public readonly string UzakDusmanYolu;

        public DiyarTanimi(
            string dosyaAdi,
            string ad,
            int indeks,
            string zeminHex,
            string duvarHex,
            string isikHex,
            int parcaIndeksi,
            string yakinDusmanYolu,
            string uzakDusmanYolu)
        {
            DosyaAdi = dosyaAdi;
            Ad = ad;
            Indeks = indeks;
            ZeminHex = zeminHex;
            DuvarHex = duvarHex;
            IsikHex = isikHex;
            ParcaIndeksi = parcaIndeksi;
            YakinDusmanYolu = yakinDusmanYolu;
            UzakDusmanYolu = uzakDusmanYolu;
        }
    }

    private static readonly DiyarTanimi[] DiyarTanimlari =
    {
        new DiyarTanimi("Mahzen", "Mahzen", 0, "#2A2E33", "#1C2024", "#5BD46A", 0, IskeletPrefabYolu, MahkumPrefabYolu),
        new DiyarTanimi("CurukOrman", "Çürük Orman", 1, "#2B2433", "#1F2A1E", "#B98AD8", 1, MantarPrefabYolu, KusPrefabYolu)
    };

    private const int DiyarBasinaZindan = 9;

    /// <summary>
    /// 2 diyar (Mahzen, Çürük Orman) ve her biri için 9 zindan varlığını yoksa oluşturur;
    /// zaten varsa boş veya eski Kovalayan/MermiAtan referanslarını yeni düşmanlarla güncelleyip diyar dizisini döner.
    /// </summary>
    public static RealmData[] Diyarlar()
    {
        KlasorGarantile(DiyarKlasoru);
        KlasorGarantile(ZindanKlasoru);

        GameObject eskiKovalayan = AssetDatabase.LoadAssetAtPath<GameObject>(KovalayanPrefabYolu);
        GameObject eskiMermiAtan = AssetDatabase.LoadAssetAtPath<GameObject>(MermiAtanPrefabYolu);
        GameObject eskiBossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabYolu);
        GameObject zarUstasiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZarUstasiPrefabYolu);
        GameObject peygamberPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PeygamberPrefabYolu);
        GameObject cadiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CadiPrefabYolu);

        RealmData[] diyarlar = new RealmData[DiyarTanimlari.Length];

        for (int r = 0; r < DiyarTanimlari.Length; r++)
        {
            DiyarTanimi tanim = DiyarTanimlari[r];
            GameObject yakinDusman = AssetDatabase.LoadAssetAtPath<GameObject>(tanim.YakinDusmanYolu);
            GameObject uzakDusman = AssetDatabase.LoadAssetAtPath<GameObject>(tanim.UzakDusmanYolu);

            string diyarYolu = DiyarKlasoru + "/" + tanim.DosyaAdi + ".asset";
            RealmData diyar = AssetDatabase.LoadAssetAtPath<RealmData>(diyarYolu);
            bool yeniDiyar = diyar == null;

            if (yeniDiyar)
            {
                diyar = ScriptableObject.CreateInstance<RealmData>();
                AssetDatabase.CreateAsset(diyar, diyarYolu);

                SerializedObject diyarSo = new SerializedObject(diyar);
                AyarlaMetin(diyarSo, "realmName", tanim.Ad);
                AyarlaTamSayi(diyarSo, "realmIndex", tanim.Indeks);
                AyarlaRenk(diyarSo, "floorColor", HexRenk(tanim.ZeminHex));
                AyarlaRenk(diyarSo, "wallColor", HexRenk(tanim.DuvarHex));
                AyarlaRenk(diyarSo, "lightColor", HexRenk(tanim.IsikHex));
                AyarlaNesne(diyarSo, "meleeEnemy", yakinDusman != null ? yakinDusman : eskiKovalayan);
                AyarlaNesne(diyarSo, "rangedEnemy", uzakDusman != null ? uzakDusman : eskiMermiAtan);
                AyarlaNesne(diyarSo, "eliteEnemy", null);
                AyarlaSayi(diyarSo, "rangedRatio", 0.35f);
                AyarlaTamSayi(diyarSo, "fragmentIndex", tanim.ParcaIndeksi);
                diyarSo.ApplyModifiedPropertiesWithoutUndo();
            }

            DungeonData[] zindanlar = new DungeonData[DiyarBasinaZindan];
            for (int i = 0; i < DiyarBasinaZindan; i++)
            {
                zindanlar[i] = ZindanAssetGarantile(
                    diyar, r, i, eskiBossPrefab, zarUstasiPrefab, peygamberPrefab, cadiPrefab);
            }

            // Var olan diyarda boş veya eski Kovalayan/MermiAtan referanslarını güncelle; zindan dizisini bağla.
            SerializedObject bagSo = new SerializedObject(diyar);
            bool diyarDegisti = yeniDiyar;

            if (!yeniDiyar)
            {
                diyarDegisti |= BosVeyaEskiDusmanReferansiniGuncelle(
                    bagSo, "meleeEnemy", yakinDusman, eskiKovalayan, eskiMermiAtan);
                diyarDegisti |= BosVeyaEskiDusmanReferansiniGuncelle(
                    bagSo, "rangedEnemy", uzakDusman, eskiKovalayan, eskiMermiAtan);
            }

            SerializedProperty zindanListesi = bagSo.FindProperty("dungeons");
            if (zindanListesi != null)
            {
                if (zindanListesi.arraySize != DiyarBasinaZindan)
                {
                    zindanListesi.arraySize = DiyarBasinaZindan;
                    diyarDegisti = true;
                }

                for (int i = 0; i < DiyarBasinaZindan; i++)
                {
                    SerializedProperty eleman = zindanListesi.GetArrayElementAtIndex(i);
                    if (eleman.objectReferenceValue == null && zindanlar[i] != null)
                    {
                        eleman.objectReferenceValue = zindanlar[i];
                        diyarDegisti = true;
                    }
                }
            }

            if (diyarDegisti)
            {
                bagSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(diyar);
            }

            diyarlar[r] = diyar;
        }

        AssetDatabase.SaveAssets();
        return diyarlar;
    }

    private static DungeonData ZindanAssetGarantile(
        RealmData diyar,
        int r,
        int i,
        GameObject eskiBossPrefab,
        GameObject zarUstasiPrefab,
        GameObject peygamberPrefab,
        GameObject cadiPrefab)
    {
        string yol = ZindanKlasoru + "/Zindan_" + (r + 1) + "_" + (i + 1) + ".asset";
        DungeonData varlik = AssetDatabase.LoadAssetAtPath<DungeonData>(yol);
        bool bossZindani = i == DiyarBasinaZindan - 1;

        GameObject hedeflenenBoss = ZindanBossPrefabiSec(r, i, bossZindani, eskiBossPrefab, peygamberPrefab, cadiPrefab);
        GameObject hedeflenenElit = (r == 0 && i == 7) ? zarUstasiPrefab : null;

        if (varlik != null)
        {
            SerializedObject mevcutSo = new SerializedObject(varlik);
            bool degisti = BosReferansiDoldur(mevcutSo, "realm", diyar);

            if (hedeflenenBoss != null)
            {
                degisti |= BosVeyaEskiBossReferansiniGuncelle(
                    mevcutSo, "bossPrefab", hedeflenenBoss, eskiBossPrefab);
            }

            if (hedeflenenElit != null)
            {
                degisti |= BosVeyaEskiBossReferansiniGuncelle(
                    mevcutSo, "eliteOverridePrefab", hedeflenenElit, eskiBossPrefab);
            }

            if (degisti)
            {
                mevcutSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(varlik);
            }

            return varlik;
        }

        varlik = ScriptableObject.CreateInstance<DungeonData>();
        AssetDatabase.CreateAsset(varlik, yol);

        int dovusOdasi = i < 8 ? 3 + i / 3 : (r == 0 ? 2 : 3);
        int dusmanAlt = 2 + i / 2 + r;
        int dusmanUst = dusmanAlt + 2;
        float canCarpani = Mathf.Round((1f + 0.1f * i + 0.5f * r) * 100f) / 100f;
        int kirintiOdulu = 40 + 10 * i + 40 * r + (bossZindani ? 100 : 0);
        bool parcaVerir = bossZindani && r == 1;
        BossBaslikGetir(r, i, out string bossBaslik, out string bossAltBaslik);

        SerializedObject so = new SerializedObject(varlik);
        AyarlaNesne(so, "realm", diyar);
        AyarlaTamSayi(so, "index", i);
        AyarlaTamSayi(so, "combatRooms", dovusOdasi);
        AyarlaBool(so, "isBossDungeon", bossZindani);
        AyarlaTamSayi(so, "enemiesMin", dusmanAlt);
        AyarlaTamSayi(so, "enemiesMax", dusmanUst);
        AyarlaSayi(so, "enemyHealthMultiplier", canCarpani);
        AyarlaSayi(so, "nonCombatChance", 0.25f);
        AyarlaTamSayi(so, "shardReward", kirintiOdulu);
        AyarlaBool(so, "grantsFragment", parcaVerir);
        AyarlaNesne(so, "bossPrefab", hedeflenenBoss);
        AyarlaNesne(so, "eliteOverridePrefab", hedeflenenElit);
        AyarlaMetin(so, "bossTitle", bossBaslik);
        AyarlaMetin(so, "bossSubtitle", bossAltBaslik);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(varlik);
        return varlik;
    }

    private static GameObject ZindanBossPrefabiSec(
        int r,
        int i,
        bool bossZindani,
        GameObject eskiBossPrefab,
        GameObject peygamberPrefab,
        GameObject cadiPrefab)
    {
        if (r == 0 && i == 8) return peygamberPrefab != null ? peygamberPrefab : eskiBossPrefab;
        if (r == 1 && i == 8) return cadiPrefab != null ? cadiPrefab : eskiBossPrefab;
        return bossZindani ? eskiBossPrefab : null;
    }

    private static void BossBaslikGetir(int r, int i, out string baslik, out string altBaslik)
    {
        if (r == 0 && i == 8)
        {
            baslik = "SAHTE PEYGAMBER";
            altBaslik = "Yozlaşmış Dindar";
            return;
        }

        if (r == 1 && i == 8)
        {
            baslik = "ÇÜRÜK CADI";
            altBaslik = "Kızının Gölgesi";
            return;
        }

        if (r == 0 && i == 7)
        {
            baslik = "ZAR USTASI";
            altBaslik = "Huysuz Oymacı";
            return;
        }

        baslik = string.Empty;
        altBaslik = string.Empty;
    }

    // -------------------------------------------------------------------------
    // Eşyalar (7 kalıcı pasif eşya + ItemDatabase)
    // -------------------------------------------------------------------------

    private readonly struct EsyaTanimi
    {
        public readonly string Id;
        public readonly string Ad;
        public readonly string EtkiMetni;
        public readonly string Lezzet;
        public readonly ItemId Etki;
        public readonly StatType Stat;
        public readonly int Seviye;
        public readonly int Fiyat;
        public readonly Color Renk;

        public EsyaTanimi(
            string id,
            string ad,
            string etkiMetni,
            string lezzet,
            ItemId etki,
            StatType stat,
            int seviye,
            int fiyat,
            Color renk)
        {
            Id = id;
            Ad = ad;
            EtkiMetni = etkiMetni;
            Lezzet = lezzet;
            Etki = etki;
            Stat = stat;
            Seviye = seviye;
            Fiyat = fiyat;
            Renk = renk;
        }
    }

    private static readonly EsyaTanimi[] EsyaTanimlari =
    {
        new EsyaTanimi(
            "pasli_hancer",
            "Paslı Hançer",
            "Tüm zar hasarı +%20",
            "Pas değil o, eski sahiplerinin anısı.",
            ItemId.RustyDagger,
            StatType.Strength, 1, 80,
            new Color(1f, 0.45f, 0.32f, 1f)),

        new EsyaTanimi(
            "siradan_kilic",
            "Sıradan Kılıç",
            "Sonuç, en yüksek yüzün bir altıysa +%50 hasar",
            "Sıradan görünür; ta ki son yüzü kıl payı kaçırana kadar.",
            ItemId.PlainSword,
            StatType.Strength, 3, 150,
            new Color(1f, 0.62f, 0.3f, 1f)),

        new EsyaTanimi(
            "cevik_eldiven",
            "Çevik Eldiven",
            "Zar gidiş ve dönüş hızı +%40",
            "Takanın eli bazen kendi başına da atış yapar. Küçük kusur.",
            ItemId.SwiftGauntlet,
            StatType.Agility, 2, 120,
            new Color(0.45f, 1f, 0.6f, 1f)),

        new EsyaTanimi(
            "yedek_zar_kesesi",
            "Yedek Zar Kesesi",
            "Zar sayısı +1",
            "İçinden arada tıkırtı gelir, ama zarlar genelde uysaldır.",
            ItemId.SpareDiceBag,
            StatType.Endurance, 3, 300,
            new Color(0.5f, 0.9f, 1f, 1f)),

        new EsyaTanimi(
            "kor_tasi",
            "Kor Taşı",
            "Vurulan düşman 3 sn boyunca saniyede 10 yanar",
            "Cebinde taşıma; önceki alıcı hâlâ pantolonsuz geziyor.",
            ItemId.EmberStone,
            StatType.Intellect, 3, 180,
            new Color(1f, 0.58f, 0.15f, 1f)),

        new EsyaTanimi(
            "sans_tilsimi",
            "Şans Tılsımı",
            "En yüksek yüzün bir altı da kritik sayılır",
            "Lanetli değil, sadece çok seçici bir şans getirir.",
            ItemId.LuckCharm,
            StatType.Intellect, 2, 160,
            new Color(0.82f, 0.6f, 1f, 1f)),

        new EsyaTanimi(
            "kemik_yuzuk",
            "Kemik Yüzük",
            "Zar daha hızlı döner ve uçar.",
            "Önceki sahibi hâlâ arıyor.",
            ItemId.BoneRing,
            StatType.Agility, 4, 260,
            new Color(0.88f, 0.85f, 0.78f, 1f))
    };

    /// <summary>
    /// 7 kalıcı eşya varlığını Assets/Prototip/Data/Esyalar altında yoksa oluşturur,
    /// ardından ItemDatabase.asset'i klasördeki bütün ItemData varlıklarıyla doldurup döner.
    /// </summary>
    public static ItemDatabase EsyaVeritabani()
    {
        KlasorGarantile(EsyaKlasoru);

        for (int i = 0; i < EsyaTanimlari.Length; i++)
        {
            EsyaAssetGarantile(EsyaTanimlari[i]);
        }

        ItemDatabase veritabani = AssetDatabase.LoadAssetAtPath<ItemDatabase>(EsyaVeritabaniYolu);
        if (veritabani == null)
        {
            veritabani = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(veritabani, EsyaVeritabaniYolu);
        }

        List<ItemData> tumEsyalar = KlasordekiEsyalariTopla();

        SerializedObject so = new SerializedObject(veritabani);
        SerializedProperty liste = so.FindProperty("items");
        if (liste != null)
        {
            liste.arraySize = tumEsyalar.Count;
            for (int i = 0; i < tumEsyalar.Count; i++)
            {
                liste.GetArrayElementAtIndex(i).objectReferenceValue = tumEsyalar[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorUtility.SetDirty(veritabani);
        AssetDatabase.SaveAssets();
        return veritabani;
    }

    private static void EsyaAssetGarantile(EsyaTanimi tanim)
    {
        string yol = EsyaKlasoru + "/" + tanim.Id + ".asset";
        if (AssetDatabase.LoadAssetAtPath<ItemData>(yol) != null) return;

        ItemData varlik = ScriptableObject.CreateInstance<ItemData>();
        AssetDatabase.CreateAsset(varlik, yol);

        SerializedObject so = new SerializedObject(varlik);
        AyarlaMetin(so, "id", tanim.Id);
        AyarlaMetin(so, "displayName", tanim.Ad);
        AyarlaMetin(so, "effectText", tanim.EtkiMetni);
        AyarlaMetin(so, "flavor", tanim.Lezzet);
        AyarlaEnum(so, "effect", (int)tanim.Etki);
        AyarlaEnum(so, "requiredStat", (int)tanim.Stat);
        AyarlaTamSayi(so, "requiredLevel", tanim.Seviye);
        AyarlaTamSayi(so, "price", tanim.Fiyat);
        AyarlaRenk(so, "color", tanim.Renk);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(varlik);
    }

    private static List<ItemData> KlasordekiEsyalariTopla()
    {
        string[] guidler = AssetDatabase.FindAssets("t:ItemData", new[] { EsyaKlasoru });
        List<ItemData> sonuc = new List<ItemData>(guidler.Length);

        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]);
            ItemData asset = AssetDatabase.LoadAssetAtPath<ItemData>(yol);
            if (asset != null) sonuc.Add(asset);
        }

        sonuc.Sort((a, b) =>
        {
            int siraA = EsyaTanimSirasi(a.Id);
            int siraB = EsyaTanimSirasi(b.Id);
            if (siraA != siraB) return siraA.CompareTo(siraB);
            return string.CompareOrdinal(a.name, b.name);
        });

        return sonuc;
    }

    private static int EsyaTanimSirasi(string id)
    {
        for (int i = 0; i < EsyaTanimlari.Length; i++)
        {
            if (string.Equals(EsyaTanimlari[i].Id, id, StringComparison.Ordinal)) return i;
        }
        return EsyaTanimlari.Length;
    }

    // -------------------------------------------------------------------------
    // Son Sığınak NPC Verileri (5 NPC)
    // -------------------------------------------------------------------------

    private readonly struct NpcTanimi
    {
        public readonly string DosyaAdi;
        public readonly string Ad;
        public readonly string Unvan;
        public readonly NpcRole Rol;
        public readonly Color Renk;
        public readonly string[] Selamlar;
        public readonly string[] SatinAlmalar;
        public readonly string[] YetersizKirinti;

        public NpcTanimi(
            string dosyaAdi,
            string ad,
            string unvan,
            NpcRole rol,
            Color renk,
            string[] selamlar,
            string[] satinAlmalar,
            string[] yetersizKirinti)
        {
            DosyaAdi = dosyaAdi;
            Ad = ad;
            Unvan = unvan;
            Rol = rol;
            Renk = renk;
            Selamlar = selamlar;
            SatinAlmalar = satinAlmalar;
            YetersizKirinti = yetersizKirinti;
        }
    }

    private static readonly NpcTanimi[] NpcTanimlari =
    {
        new NpcTanimi(
            "Npc_Egitmen",
            "Eğitmen",
            "Emekli olmayan şövalye hayaleti",
            NpcRole.Egitmen,
            new Color(0.55f, 0.74f, 0.94f, 1f),
            new[]
            {
                "Yine mi öldün? Ben de öldüm, bak ne kadar iyiyim.",
                "Omuzların düşük, Elçi. Ölüler bile daha dik durur.",
                "Zarın dönmeden sen düşüyorsan sorun zarda değil.",
                "Kader Kırıntısı cepte paslanır; bileğe harca şunu.",
                "Emekli olabilirdim. Ama biri sana ayakta kalmayı öğretmeli.",
                "Yedi parça kolay toplanmaz; önce sen parçalanma yeter."
            },
            new[]
            {
                "İşte böyle! Şimdi en azından daha sert düşersin.",
                "Gördün mü? Kemiklerin bile teşekkür ediyor.",
                "Güzel yatırım, Elçi. Bakalım aşağıda ne kadar dayanacak."
            },
            new[]
            {
                "Kırıntın yetmiyor. Mahzen'de bedava dağıtmıyorlar tabii.",
                "Cebin boş, ama hevesin tam. Önce biraz Kırıntı topla.",
                "Eğitim veresiye olmaz; hayalet de olsam hesap bilirim."
            }),

        new NpcTanimi(
            "Npc_Tuccar",
            "Tüccar",
            "Fazla neşeli gezgin",
            NpcRole.Tuccar,
            new Color(0.95f, 0.58f, 0.25f, 1f),
            new[]
            {
                "Lanetli mi? Hayır hayır, 'karakterli' diyelim.",
                "Hoş geldin, Elçi! Önceki sahipleri hiç şikâyet etmedi. Edemedi.",
                "İade yok, garanti yok; ama bak ne güzel parlıyorlar!",
                "Sığınak kasvetli diye tezgâh da mı somurtsun canım?",
                "Kader Kırıntısı getir, ben de sana küçük mucizeler vereyim.",
                "Bazı eşyalar geceleri fısıldar; uyku tutmazsa sohbet edersin."
            },
            new[]
            {
                "Harika seçim! Parmaklarını saymayı unutma, olur mu?",
                "Hayırlı olsun, Elçi! Kırıntıların emin ellerde.",
                "Güle güle kullan! Peşinden gelen olursa beni tanımıyorsun."
            },
            new[]
            {
                "Ah, Kırıntın eksik! Pazarlık yapardım ama eşyalar alınır.",
                "Cebinde sadece toz var, Elçi. Biraz daha Kırıntı getir.",
                "Bedava verseydim lanetleri tutmazdı, inan bana!"
            }),

        new NpcTanimi(
            "Npc_ZarUstasi",
            "Zar Ustası",
            "Huysuz yaşlı oymacı",
            NpcRole.ZarUstasi,
            new Color(0.89f, 0.86f, 0.78f, 1f),
            new[]
            {
                "Kırma şunu bir daha. Kemik bedava değil.",
                "Seni öldüremedim diye Peygamber beni duvara fırlattı. Şimdi sana oyuyorum.",
                "Dört yüzle kader mi yazılır? Getir de adam edeyim.",
                "Ellerim titrer sanma, Elçi. Asıl titreyen senin atışların.",
                "Her yeni yüz biraz daha kemik, biraz daha zahmet demek.",
                "Peygamber hileli zar istedi, vermedim. Sana da vermem."
            },
            new[]
            {
                "Al bakalım. Düzgün at, emeğimi ziyan etme.",
                "Kenarı keskin, dengesi tam. İşini görür.",
                "Bir yüz daha oyuldu. Şimdi bahanen kalmadı, Elçi."
            },
            new[]
            {
                "Kırıntısız bıçak bile bilemem. Git, topla da gel.",
                "Bu kadar Kırıntıya ancak köşesini törpülerim.",
                "Eksik ödeme getirme; Peygamber de öyle yapardı."
            }),

        new NpcTanimi(
            "Npc_FisiltiRuhu",
            "Fısıltı Ruhu",
            "Hikâye bekçisi",
            NpcRole.FisiltiRuhu,
            new Color(0.72f, 0.58f, 0.88f, 1f),
            new[]
            {
                "Tanrısal Zar yedi parçaya bölündü; her parça bir diyarı zehirledi.",
                "Yedi diyarın kapısı bu kırık tapınakta açılır, Elçi. Sığınak son eşik.",
                "Mahzen'de Sahte Peygamber, olmayan bir tanrının adına kalabalıkları kandırır.",
                "Çürük Orman'da kökler bile unutamaz; orada yas, toprağa karışmış bir zehirdir.",
                "Çürük Cadı kızını kurtarmak istedi; yasak çareler ikisini de gölgeye çevirdi.",
                "Her parçayı sunağa koyduğunda zar susmayı bırakır; ama ne söyleyeceğini bilmem."
            },
            Array.Empty<string>(),
            Array.Empty<string>()),

        new NpcTanimi(
            "Npc_Tilki",
            "Tilki",
            "Tarafsız gözcü",
            NpcRole.Tilki,
            new Color(0.86f, 0.34f, 0.24f, 1f),
            new[]
            {
                "Yedi parça, tek el. Hangisi seni tutuyor?",
                "Ölüler konuşur, taşlar dinler. Ben sadece bakarım.",
                "Aynı zar iki kez düşmez; düşen hep sensin.",
                "Üç adım ileri, bir gölge geri. Koku tanıdık.",
                "Taç kırıldığında gölgesi ikiye bölünür, Elçi.",
                "Kuyruğumda kül var; senin adımlarında hâlâ ateş."
            },
            Array.Empty<string>(),
            Array.Empty<string>())
    };

    /// <summary>
    /// 5 Son Sığınak NPC varlığını Assets/Prototip/Data/Npc altında yoksa oluşturur;
    /// var olanlara dokunmadan tüm diziyi döner.
    /// </summary>
    public static NpcData[] NpcVerileri()
    {
        KlasorGarantile(NpcKlasoru);

        NpcData[] sonuc = new NpcData[NpcTanimlari.Length];
        bool degisiklikVar = false;

        for (int i = 0; i < NpcTanimlari.Length; i++)
        {
            NpcTanimi tanim = NpcTanimlari[i];
            string yol = NpcKlasoru + "/" + tanim.DosyaAdi + ".asset";
            NpcData varlik = AssetDatabase.LoadAssetAtPath<NpcData>(yol);

            if (varlik == null)
            {
                varlik = ScriptableObject.CreateInstance<NpcData>();
                AssetDatabase.CreateAsset(varlik, yol);

                SerializedObject so = new SerializedObject(varlik);
                AyarlaMetin(so, "npcName", tanim.Ad);
                AyarlaMetin(so, "title", tanim.Unvan);
                AyarlaEnum(so, "role", (int)tanim.Rol);
                AyarlaRenk(so, "color", tanim.Renk);
                AyarlaMetinDizisi(so, "greetLines", tanim.Selamlar);
                AyarlaMetinDizisi(so, "purchaseLines", tanim.SatinAlmalar);
                AyarlaMetinDizisi(so, "poorLines", tanim.YetersizKirinti);
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(varlik);
                degisiklikVar = true;
            }

            sonuc[i] = varlik;
        }

        if (degisiklikVar)
        {
            AssetDatabase.SaveAssets();
        }

        return sonuc;
    }

    // -------------------------------------------------------------------------
    // Düşman Verileri (4 temel düşman: Mahzen + Çürük Orman)
    // -------------------------------------------------------------------------

    private readonly struct DusmanTanimi
    {
        public readonly string DosyaAdi;
        public readonly string Ad;
        public readonly int AzamiCan;
        public readonly float HareketHizi;
        public readonly float SaldiriMenzili;
        public readonly float UyariSuresi;
        public readonly float SaldiriBekleme;
        public readonly EnemyAttackKind SaldiriBicimi;
        public readonly float SupurmeAcisi;
        public readonly float AlanYaricapi;
        public readonly float TercihMesafe;
        public readonly float MermiHizi;
        public readonly int MermiSayisi;
        public readonly float YayilimAcisi;
        public readonly int KirintiOdulu;
        public readonly string GovdeHex;

        public DusmanTanimi(
            string dosyaAdi,
            string ad,
            int azamiCan,
            float hareketHizi,
            float saldiriMenzili,
            float uyariSuresi,
            float saldiriBekleme,
            EnemyAttackKind saldiriBicimi,
            float supurmeAcisi,
            float alanYaricapi,
            float tercihMesafe,
            float mermiHizi,
            int mermiSayisi,
            float yayilimAcisi,
            int kirintiOdulu,
            string govdeHex)
        {
            DosyaAdi = dosyaAdi;
            Ad = ad;
            AzamiCan = azamiCan;
            HareketHizi = hareketHizi;
            SaldiriMenzili = saldiriMenzili;
            UyariSuresi = uyariSuresi;
            SaldiriBekleme = saldiriBekleme;
            SaldiriBicimi = saldiriBicimi;
            SupurmeAcisi = supurmeAcisi;
            AlanYaricapi = alanYaricapi;
            TercihMesafe = tercihMesafe;
            MermiHizi = mermiHizi;
            MermiSayisi = mermiSayisi;
            YayilimAcisi = yayilimAcisi;
            KirintiOdulu = kirintiOdulu;
            GovdeHex = govdeHex;
        }
    }

    private static readonly Color VarsayilanUyariRengi = new Color(1f, 0.25f, 0.2f, 0.55f);

    private static readonly DusmanTanimi[] DusmanTanimlari =
    {
        // Mahzen — yakın dövüşçü
        new DusmanTanimi(
            "Dusman_IskeletGardiyan",
            "İskelet Gardiyan",
            45, 3.6f, 1.9f, 0.6f, 1.3f,
            EnemyAttackKind.Sweep,
            110f, 2.5f, 7f, 7f, 1, 30f,
            4, "#C8C2B0"),

        // Mahzen — menzilli
        new DusmanTanimi(
            "Dusman_ZincirliMahkum",
            "Zincirli Mahkûm",
            35, 2.8f, 9f, 0.7f, 2.2f,
            EnemyAttackKind.Single,
            100f, 2.5f, 7f, 7f, 1, 30f,
            4, "#6B5A4A"),

        // Çürük Orman — yakın dövüşçü
        new DusmanTanimi(
            "Dusman_MantarKulu",
            "Mantar Kulu",
            80, 2.4f, 2.8f, 0.9f, 2.0f,
            EnemyAttackKind.Slam,
            100f, 2.6f, 7f, 7f, 1, 30f,
            6, "#8A6FA0"),

        // Çürük Orman — menzilli
        new DusmanTanimi(
            "Dusman_DikenKusu",
            "Diken Kuşu",
            30, 4.2f, 10f, 0.6f, 2.4f,
            EnemyAttackKind.Spread,
            100f, 2.5f, 8f, 8f, 3, 30f,
            5, "#9FB04A")
    };

    /// <summary>
    /// 4 temel düşman veri varlığını Assets/Prototip/Data/Dusmanlar altında yoksa oluşturur;
    /// zaten var olan varlıklara dokunmadan tüm diziyi döner.
    /// </summary>
    public static EnemyData[] DusmanVerileri()
    {
        KlasorGarantile(DusmanKlasoru);

        EnemyData[] sonuc = new EnemyData[DusmanTanimlari.Length];
        bool degisiklikVar = false;

        for (int i = 0; i < DusmanTanimlari.Length; i++)
        {
            DusmanTanimi tanim = DusmanTanimlari[i];
            string yol = DusmanKlasoru + "/" + tanim.DosyaAdi + ".asset";
            EnemyData varlik = AssetDatabase.LoadAssetAtPath<EnemyData>(yol);

            if (varlik == null)
            {
                varlik = ScriptableObject.CreateInstance<EnemyData>();
                AssetDatabase.CreateAsset(varlik, yol);

                SerializedObject so = new SerializedObject(varlik);
                AyarlaMetin(so, "displayName", tanim.Ad);
                AyarlaTamSayi(so, "maxHealth", tanim.AzamiCan);
                AyarlaSayi(so, "moveSpeed", tanim.HareketHizi);
                AyarlaSayi(so, "attackRange", tanim.SaldiriMenzili);
                AyarlaSayi(so, "telegraphTime", tanim.UyariSuresi);
                AyarlaSayi(so, "attackCooldown", tanim.SaldiriBekleme);
                AyarlaEnum(so, "attackKind", (int)tanim.SaldiriBicimi);
                AyarlaSayi(so, "sweepAngle", tanim.SupurmeAcisi);
                AyarlaSayi(so, "aoeRadius", tanim.AlanYaricapi);
                AyarlaSayi(so, "preferredRange", tanim.TercihMesafe);
                AyarlaSayi(so, "projectileSpeed", tanim.MermiHizi);
                AyarlaTamSayi(so, "projectileCount", tanim.MermiSayisi);
                AyarlaSayi(so, "spreadAngle", tanim.YayilimAcisi);
                AyarlaTamSayi(so, "shardReward", tanim.KirintiOdulu);
                AyarlaRenk(so, "bodyColor", HexRenk(tanim.GovdeHex));
                AyarlaRenk(so, "telegraphColor", VarsayilanUyariRengi);
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(varlik);
                degisiklikVar = true;
            }

            sonuc[i] = varlik;
        }

        if (degisiklikVar)
        {
            AssetDatabase.SaveAssets();
        }

        return sonuc;
    }

    private static bool BosVeyaEskiDusmanReferansiniGuncelle(
        SerializedObject so,
        string alan,
        GameObject yeniPrefab,
        GameObject eskiKovalayan,
        GameObject eskiMermiAtan)
    {
        if (yeniPrefab == null) return false;
        SerializedProperty p = so.FindProperty(alan);
        if (p == null) return false;

        UnityEngine.Object mevcut = p.objectReferenceValue;
        bool degistir = mevcut == null
            || mevcut == eskiKovalayan
            || mevcut == eskiMermiAtan
            || string.Equals(mevcut.name, "Kovalayan", StringComparison.Ordinal)
            || string.Equals(mevcut.name, "MermiAtan", StringComparison.Ordinal);

        if (!degistir || mevcut == yeniPrefab) return false;

        p.objectReferenceValue = yeniPrefab;
        return true;
    }

    private static bool BosVeyaEskiBossReferansiniGuncelle(
        SerializedObject so,
        string alan,
        GameObject yeniPrefab,
        GameObject eskiBossPrefab)
    {
        if (yeniPrefab == null) return false;
        SerializedProperty p = so.FindProperty(alan);
        if (p == null) return false;

        UnityEngine.Object mevcut = p.objectReferenceValue;
        bool degistir = mevcut == null
            || mevcut == eskiBossPrefab
            || string.Equals(mevcut.name, "Boss", StringComparison.Ordinal);

        if (!degistir || mevcut == yeniPrefab) return false;

        p.objectReferenceValue = yeniPrefab;
        return true;
    }

    // -------------------------------------------------------------------------
    // Boss Verileri (3 boss: Zar Ustası, Sahte Peygamber, Çürük Cadı)
    // -------------------------------------------------------------------------

    private enum BossCagirmaTipi
    {
        Yok,
        Iskelet,
        Mantar
    }

    private readonly struct BossTanimi
    {
        public readonly string DosyaAdi;
        public readonly string Ad;
        public readonly string Baslik;
        public readonly string AltBaslik;
        public readonly int AzamiCan;
        public readonly float HareketHizi;
        public readonly string GovdeHex;
        public readonly float UyariSuresi;
        public readonly float SaldiriAraligi;
        public readonly bool HucumKullan;
        public readonly bool CemberKullan;
        public readonly int CemberSayisi;
        public readonly bool YelpazeKullan;
        public readonly int YelpazeSayisi;
        public readonly float YelpazeAcisi;
        public readonly bool CagirmaKullan;
        public readonly BossCagirmaTipi CagirmaTipi;
        public readonly int CagirmaSayisi;
        public readonly float FazEsigi;
        public readonly BossPhaseMode FazModu;
        public readonly float Faz2HizCarpani;
        public readonly float KacisToparlanmaSuresi;
        public readonly int KirintiOdulu;
        public readonly string FazSozu;

        public BossTanimi(
            string dosyaAdi,
            string ad,
            string baslik,
            string altBaslik,
            int azamiCan,
            float hareketHizi,
            string govdeHex,
            float uyariSuresi,
            float saldiriAraligi,
            bool hucumKullan,
            bool cemberKullan,
            int cemberSayisi,
            bool yelpazeKullan,
            int yelpazeSayisi,
            float yelpazeAcisi,
            bool cagirmaKullan,
            BossCagirmaTipi cagirmaTipi,
            int cagirmaSayisi,
            float fazEsigi,
            BossPhaseMode fazModu,
            float faz2HizCarpani,
            float kacisToparlanmaSuresi,
            int kirintiOdulu,
            string fazSozu)
        {
            DosyaAdi = dosyaAdi;
            Ad = ad;
            Baslik = baslik;
            AltBaslik = altBaslik;
            AzamiCan = azamiCan;
            HareketHizi = hareketHizi;
            GovdeHex = govdeHex;
            UyariSuresi = uyariSuresi;
            SaldiriAraligi = saldiriAraligi;
            HucumKullan = hucumKullan;
            CemberKullan = cemberKullan;
            CemberSayisi = cemberSayisi;
            YelpazeKullan = yelpazeKullan;
            YelpazeSayisi = yelpazeSayisi;
            YelpazeAcisi = yelpazeAcisi;
            CagirmaKullan = cagirmaKullan;
            CagirmaTipi = cagirmaTipi;
            CagirmaSayisi = cagirmaSayisi;
            FazEsigi = fazEsigi;
            FazModu = fazModu;
            Faz2HizCarpani = faz2HizCarpani;
            KacisToparlanmaSuresi = kacisToparlanmaSuresi;
            KirintiOdulu = kirintiOdulu;
            FazSozu = fazSozu;
        }
    }

    private static readonly BossTanimi[] BossTanimlari =
    {
        // 1-8 Mini boss: canı yarıya inince kaçar, Kırıntı bırakır.
        new BossTanimi(
            "Boss_ZarUstasi",
            "Zar Ustası",
            "ZAR USTASI",
            "Huysuz Oymacı",
            280, 3.2f, "#D8D0BC",
            0.7f, 1.6f,
            true,
            false, 12,
            true, 5, 50f,
            false, BossCagirmaTipi.Yok, 2,
            0.5f, BossPhaseMode.Flee, 1.3f, 4f,
            60,
            "ZAR USTASI: Kırma şunu bir daha... Ben bu işe kemik koymam!"),

        // 1-9 Mahzen boss'u: yarıda sersemler, Zar Ustası kaçış yolunu açar.
        new BossTanimi(
            "Boss_SahtePeygamber",
            "Sahte Peygamber",
            "SAHTE PEYGAMBER",
            "Yozlaşmış Dindar",
            600, 2.8f, "#7A1F24",
            0.7f, 1.6f,
            true,
            true, 14,
            false, 5, 50f,
            true, BossCagirmaTipi.Iskelet, 2,
            0.5f, BossPhaseMode.ScriptedEscape, 1.3f, 4f,
            0,
            "SAHTE PEYGAMBER: Beceriksiz oymacı! Onu sen bile öldüremedin!"),

        // 2-9 Çürük Orman boss'u: yarıda öfkelenir, yenilince parça verir.
        new BossTanimi(
            "Boss_CurukCadi",
            "Çürük Cadı",
            "ÇÜRÜK CADI",
            "Kızının Gölgesi",
            750, 2.6f, "#5E6B3A",
            0.7f, 1.6f,
            false,
            true, 16,
            true, 5, 60f,
            true, BossCagirmaTipi.Mantar, 1,
            0.5f, BossPhaseMode.Enrage, 1.3f, 4f,
            150,
            "ÇÜRÜK CADI: Kızım için... her şeyi çürütürüm!")
    };

    /// <summary>
    /// 3 boss veri varlığını (Zar Ustası, Sahte Peygamber, Çürük Cadı)
    /// Assets/Prototip/Data/Bosslar altında yoksa oluşturur; varsa yalnızca boş
    /// summonPrefab referansını doldurup tüm diziyi döner.
    /// </summary>
    public static BossData[] BossVerileri(GameObject iskeletPrefabi, GameObject mantarPrefabi)
    {
        KlasorGarantile(BossKlasoru);

        if (iskeletPrefabi == null) iskeletPrefabi = AssetDatabase.LoadAssetAtPath<GameObject>(IskeletPrefabYolu);
        if (mantarPrefabi == null) mantarPrefabi = AssetDatabase.LoadAssetAtPath<GameObject>(MantarPrefabYolu);

        BossData[] sonuc = new BossData[BossTanimlari.Length];
        bool degisiklikVar = false;

        for (int i = 0; i < BossTanimlari.Length; i++)
        {
            BossTanimi tanim = BossTanimlari[i];
            GameObject cagrilanPrefab = BossCagirmaPrefabiSec(tanim.CagirmaTipi, iskeletPrefabi, mantarPrefabi);

            string yol = BossKlasoru + "/" + tanim.DosyaAdi + ".asset";
            BossData varlik = AssetDatabase.LoadAssetAtPath<BossData>(yol);

            if (varlik == null)
            {
                varlik = ScriptableObject.CreateInstance<BossData>();
                AssetDatabase.CreateAsset(varlik, yol);

                SerializedObject so = new SerializedObject(varlik);
                AyarlaMetin(so, "bossName", tanim.Ad);
                AyarlaMetin(so, "title", tanim.Baslik);
                AyarlaMetin(so, "subtitle", tanim.AltBaslik);
                AyarlaTamSayi(so, "maxHealth", tanim.AzamiCan);
                AyarlaSayi(so, "moveSpeed", tanim.HareketHizi);
                AyarlaRenk(so, "bodyColor", HexRenk(tanim.GovdeHex));
                AyarlaSayi(so, "telegraphTime", tanim.UyariSuresi);
                AyarlaSayi(so, "attackInterval", tanim.SaldiriAraligi);
                AyarlaBool(so, "useCharge", tanim.HucumKullan);
                AyarlaBool(so, "useRing", tanim.CemberKullan);
                AyarlaTamSayi(so, "ringCount", tanim.CemberSayisi);
                AyarlaBool(so, "useSpread", tanim.YelpazeKullan);
                AyarlaTamSayi(so, "spreadCount", tanim.YelpazeSayisi);
                AyarlaSayi(so, "spreadAngle", tanim.YelpazeAcisi);
                AyarlaBool(so, "useSummon", tanim.CagirmaKullan);
                AyarlaNesne(so, "summonPrefab", cagrilanPrefab);
                AyarlaTamSayi(so, "summonCount", tanim.CagirmaSayisi);
                AyarlaSayi(so, "phaseThreshold", tanim.FazEsigi);
                AyarlaEnum(so, "phaseMode", (int)tanim.FazModu);
                AyarlaSayi(so, "phase2SpeedMultiplier", tanim.Faz2HizCarpani);
                AyarlaSayi(so, "escapeRecoverDelay", tanim.KacisToparlanmaSuresi);
                AyarlaTamSayi(so, "shardReward", tanim.KirintiOdulu);
                AyarlaMetin(so, "phaseLine", tanim.FazSozu);
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorUtility.SetDirty(varlik);
                degisiklikVar = true;
            }
            else if (cagrilanPrefab != null)
            {
                SerializedObject mevcutSo = new SerializedObject(varlik);
                if (BosReferansiDoldur(mevcutSo, "summonPrefab", cagrilanPrefab))
                {
                    mevcutSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(varlik);
                    degisiklikVar = true;
                }
            }

            sonuc[i] = varlik;
        }

        if (degisiklikVar)
        {
            AssetDatabase.SaveAssets();
        }

        return sonuc;
    }

    private static GameObject BossCagirmaPrefabiSec(
        BossCagirmaTipi tip,
        GameObject iskeletPrefabi,
        GameObject mantarPrefabi)
    {
        switch (tip)
        {
            case BossCagirmaTipi.Iskelet: return iskeletPrefabi;
            case BossCagirmaTipi.Mantar: return mantarPrefabi;
            default: return null;
        }
    }
}
