using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Sığınak NPC FBX modellerinden genel Animator Controller üreten ve
/// <see cref="ModelTak"/> çağrısıyla ilkel NPC yer tutucularını gerçek FBX modelleri,
/// <see cref="Animator"/>, <see cref="NpcAnimasyon"/> ve role özel efektlerle değiştiren editör kurucusu.
/// </summary>
[InitializeOnLoad]
public static class NpcModelKurucu
{
    private const string MenuYolu = "Zar Prototip/Görsel/NPC Animatörlerini Kur";
    private const string NpcModellerKlasoru = "Assets/Prototip/Models/Npc";
    private const string GorselMalzemeKlasoru = "Assets/Prototip/Gorsel/Materials";
    private const string KivilcimMalzemeYolu = GorselMalzemeKlasoru + "/M_Kivilcim_Kor.mat";

    private const string ParamRastgeleIdle = "RastgeleIdle";
    private const string ParamIdleNo = "IdleNo";
    private const string ParamKonus = "Konus";

    private static readonly Color KorTuruncu = new Color(0.79f, 0.46f, 0.24f, 1f);
    private static readonly Color KorParlak = new Color(1.0f, 0.62f, 0.26f, 1f);

    static NpcModelKurucu()
    {
        // Kor FBX'i içe aktarıldıysa ancak .controller henüz üretilmediyse bir kez otomatik oluştur.
        EditorApplication.delayCall += EksikAnimatorleriKontrolEt;
    }

    private static void EksikAnimatorleriKontrolEt()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!AssetDatabase.IsValidFolder(NpcModellerKlasoru)) return;

        string[] fbxler = NpcFbxYollariniBul();
        bool degisti = false;
        for (int i = 0; i < fbxler.Length; i++)
        {
            string controllerYolu = Path.ChangeExtension(fbxler[i], ".controller");
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerYolu) == null)
            {
                if (ControllerOlusturVeyaGuncelle(fbxler[i]) != null)
                {
                    degisti = true;
                }
            }
        }

        if (degisti)
        {
            AssetDatabase.SaveAssets();
        }
    }

    // =====================================================================
    // Editör Menüsü: Tüm NPC FBX'leri için genel Animator Controller üretimi
    // =====================================================================

    /// <summary>
    /// Assets/Prototip/Models/Npc altındaki tüm FBX modelleri için kliplerden
    /// standart NPC Animator Controller varlıklarını oluşturur/günceller.
    /// </summary>
    [MenuItem(MenuYolu, false, 110)]
    public static void NpcAnimatorleriniKur()
    {
        if (!AssetDatabase.IsValidFolder(NpcModellerKlasoru))
        {
            Debug.LogWarning("[NPC Model Kurucu] Klasör bulunamadı: " + NpcModellerKlasoru);
            return;
        }

        string[] fbxYollari = NpcFbxYollariniBul();
        if (fbxYollari.Length == 0)
        {
            Debug.LogWarning("[NPC Model Kurucu] " + NpcModellerKlasoru + " içinde FBX modeli bulunamadı.");
            return;
        }

        int kurulan = 0;
        for (int i = 0; i < fbxYollari.Length; i++)
        {
            if (ControllerOlusturVeyaGuncelle(fbxYollari[i]) != null)
            {
                kurulan++;
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[NPC Model Kurucu] " + kurulan + " NPC Animator Controller kuruldu/güncellendi.");
    }

    // =====================================================================
    // Sahne Kurucu Kancası (SiginakKurucu.NpcModeliKur tarafından çağrılır)
    // =====================================================================

    /// <summary>
    /// Verilen NPC rolü için FBX modeli varsa <paramref name="model"/> altındaki eski
    /// ilkel görselleri siler, FBX örneğini yerleştirir, Animator + NpcAnimasyon ve
    /// role özel efektleri ekler ve <c>true</c> döner. FBX yoksa <c>false</c> döner.
    /// </summary>
    public static bool ModelTak(NpcRole rol, Transform model)
    {
        if (model == null) return false;

        string fbxYolu = RolIcinFbxYolu(rol);
        if (string.IsNullOrEmpty(fbxYolu)) return false;

        GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxYolu);
        if (fbxPrefab == null) return false;

        // Mevcut ilkel yer tutucu çocukları temizle.
        for (int i = model.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.DestroyImmediate(model.GetChild(i).gameObject);
        }

        // FBX örneğini prefab bağlantısını koruyarak "Model" altına yerleştir.
        GameObject ornek = PrefabUtility.InstantiatePrefab(fbxPrefab, model) as GameObject;
        if (ornek == null)
        {
            ornek = UnityEngine.Object.Instantiate(fbxPrefab, model);
        }
        ornek.name = Path.GetFileNameWithoutExtension(fbxYolu);
        ornek.transform.localPosition = Vector3.zero;
        // FBX kök düğümü eksen dönüşü taşır (bake_space=False); sıfırlanırsa model yan yatar
        ornek.transform.localRotation = fbxPrefab.transform.localRotation;
        ornek.transform.localScale = Vector3.one;

        // ModelKontrol kuralı: "Model" altında hiçbir collider kalmamalı.
        Collider[] colliderlar = ornek.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliderlar.Length; i++)
        {
            UnityEngine.Object.DestroyImmediate(colliderlar[i]);
        }

        // Animator Controller'ı garantile ve bağla.
        RuntimeAnimatorController controller = ControllerGarantile(fbxYolu);
        Animator anim = ornek.GetComponent<Animator>();
        if (anim == null) anim = ornek.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        // Genel NPC animasyon ve prosedürel bakış bileşenini bağla.
        NpcAnimasyon npcAnim = ornek.GetComponent<NpcAnimasyon>();
        if (npcAnim == null) npcAnim = ornek.AddComponent<NpcAnimasyon>();

        int varyasyonSayisi = VaryasyonSayisiniBul(fbxYolu);
        Transform kafa = AltNesneBul(ornek.transform, "Kafa");

        SerializedObject so = new SerializedObject(npcAnim);
        so.FindProperty("animator").objectReferenceValue = anim;
        so.FindProperty("kafa").objectReferenceValue = kafa;
        so.FindProperty("idleVaryasyonSayisi").intValue = varyasyonSayisi;

        // Role özel NpcAnimasyon ayarları
        switch (rol)
        {
            case NpcRole.FisiltiRuhu:
                // Saydamlık nefes gibi artıp azalır; Idle_Var1'de kaybolup biraz ötede belirir.
                so.FindProperty("saydamlikNabziAcik").boolValue = true;
                so.FindProperty("kaybolmaAcik").boolValue = true;
                so.FindProperty("kaybolmaDurumAdi").stringValue = "Idle_Var1";
                break;
            case NpcRole.MaskeliYabanci:
                // Neredeyse hiç kıpırdamaz: varyasyonlar seyrek, bakış yavaş.
                so.FindProperty("minRastgeleBekleme").floatValue = 12f;
                so.FindProperty("maxRastgeleBekleme").floatValue = 24f;
                so.FindProperty("bakisHizi").floatValue = 2f;
                break;
            case NpcRole.ZarUstasi:
                // Örs kıvılcımı: Idle vuruşları (kare 18 ve 54 / 72) ve Talk vuruşu (kare 20 / 40).
                ParticleSystem kivilcim = OrsKivilcimiKur(ornek.transform);
                so.FindProperty("efektSistemi").objectReferenceValue = kivilcim;
                SerializedProperty liste = so.FindProperty("zamanliEfektler");
                liste.arraySize = 3;
                ZamanliEfektYaz(liste.GetArrayElementAtIndex(0), "Idle", 18f / 72f, 9);
                ZamanliEfektYaz(liste.GetArrayElementAtIndex(1), "Idle", 54f / 72f, 7);
                ZamanliEfektYaz(liste.GetArrayElementAtIndex(2), "Talk", 20f / 40f, 16);
                break;
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        // Role özel sahne efektleri (Kor'un kuyruk ucunda kor kıvılcımları + çok zayıf nokta ışık).
        if (rol == NpcRole.Tilki)
        {
            KorKuyrukEfektleriKur(ornek.transform);
        }

        EditorUtility.SetDirty(ornek);
        return true;
    }

    /// <summary>NPC rolünü karşılık gelen FBX varlık yoluna eşler.</summary>
    public static string RolIcinFbxYolu(NpcRole rol)
    {
        switch (rol)
        {
            case NpcRole.Tilki:
                return NpcModellerKlasoru + "/Kor.fbx";
            case NpcRole.Egitmen:
                return NpcModellerKlasoru + "/Egitmen.fbx";
            case NpcRole.Tuccar:
                return NpcModellerKlasoru + "/Tuccar.fbx";
            case NpcRole.ZarUstasi:
                return NpcModellerKlasoru + "/ZarUstasi.fbx";
            case NpcRole.FisiltiRuhu:
                return NpcModellerKlasoru + "/FisiltiRuhu.fbx";
            case NpcRole.MaskeliYabanci:
                return NpcModellerKlasoru + "/MaskeliYabanci.fbx";
            default:
                return null;
        }
    }

    // =====================================================================
    // Genel Animator Controller Üreticisi
    // =====================================================================

    private static RuntimeAnimatorController ControllerGarantile(string fbxYolu)
    {
        string controllerYolu = Path.ChangeExtension(fbxYolu, ".controller");
        RuntimeAnimatorController mevcut = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerYolu);
        if (mevcut != null) return mevcut;

        return ControllerOlusturVeyaGuncelle(fbxYolu);
    }

    /// <summary>
    /// Verilen FBX dosyasındaki kliplerden (Idle, Idle_Var1, Idle_Var2..., Talk)
    /// aynı klasörde aynı adlı Animator Controller üretir veya günceller.
    /// </summary>
    public static AnimatorController ControllerOlusturVeyaGuncelle(string fbxYolu)
    {
        Dictionary<string, AnimationClip> klipler = FbxKlipleriniYukle(fbxYolu);
        if (klipler.Count == 0)
        {
            Debug.LogWarning("[NPC Model Kurucu] FBX içinde animasyon klibi bulunamadı: " + fbxYolu);
            return null;
        }

        string controllerYolu = Path.ChangeExtension(fbxYolu, ".controller");
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerYolu) != null)
        {
            AssetDatabase.DeleteAsset(controllerYolu);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerYolu);

        // Standart NPC parametreleri
        controller.AddParameter(ParamRastgeleIdle, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamIdleNo, AnimatorControllerParameterType.Int);
        controller.AddParameter(ParamKonus, AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // 1) Varsayılan Idle durumu
        klipler.TryGetValue("Idle", out AnimationClip idleKlip);
        AnimatorState idleDurum = sm.AddState("Idle", new Vector3(260f, 120f, 0f));
        idleDurum.motion = idleKlip;
        sm.defaultState = idleDurum;

        // 2) Tüm Idle_VarN klipleri (Idle_Var1, Idle_Var2, ...)
        List<KeyValuePair<int, AnimationClip>> varyasyonlar = new List<KeyValuePair<int, AnimationClip>>();
        foreach (KeyValuePair<string, AnimationClip> kv in klipler)
        {
            if (!kv.Key.StartsWith("Idle_Var", StringComparison.OrdinalIgnoreCase)) continue;
            string sayiKismi = kv.Key.Substring("Idle_Var".Length);
            if (int.TryParse(sayiKismi, out int no) && no > 0)
            {
                varyasyonlar.Add(new KeyValuePair<int, AnimationClip>(no, kv.Value));
            }
        }
        varyasyonlar.Sort((a, b) => a.Key.CompareTo(b.Key));

        for (int i = 0; i < varyasyonlar.Count; i++)
        {
            int no = varyasyonlar[i].Key;
            AnimationClip klip = varyasyonlar[i].Value;

            AnimatorState varDurum = sm.AddState(klip.name, new Vector3(540f, 40f + i * 90f, 0f));
            varDurum.motion = klip;

            // Idle -> Idle_VarN (RastgeleIdle tetik + IdleNo == N)
            AnimatorStateTransition gecis = idleDurum.AddTransition(varDurum);
            gecis.hasExitTime = false;
            gecis.duration = 0.15f;
            gecis.hasFixedDuration = true;
            gecis.AddCondition(AnimatorConditionMode.If, 0f, ParamRastgeleIdle);
            gecis.AddCondition(AnimatorConditionMode.Equals, no, ParamIdleNo);

            // Idle_VarN -> Idle (bitince otomatik dönüş)
            AnimatorStateTransition donus = varDurum.AddTransition(idleDurum);
            donus.hasExitTime = true;
            donus.exitTime = 0.95f;
            donus.duration = 0.15f;
            donus.hasFixedDuration = true;
        }

        // 3) Talk durumu (her durumdan Konus tetiğiyle kesilip oynar, bitince Idle'a döner)
        if (klipler.TryGetValue("Talk", out AnimationClip talkKlip))
        {
            AnimatorState talkDurum = sm.AddState("Talk", new Vector3(260f, -40f, 0f));
            talkDurum.motion = talkKlip;

            AnimatorStateTransition konusGecis = sm.AddAnyStateTransition(talkDurum);
            konusGecis.hasExitTime = false;
            konusGecis.duration = 0.08f;
            konusGecis.hasFixedDuration = true;
            konusGecis.canTransitionToSelf = true;
            konusGecis.AddCondition(AnimatorConditionMode.If, 0f, ParamKonus);

            AnimatorStateTransition konusDonus = talkDurum.AddTransition(idleDurum);
            konusDonus.hasExitTime = true;
            konusDonus.exitTime = 0.95f;
            konusDonus.duration = 0.15f;
            konusDonus.hasFixedDuration = true;
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    // =====================================================================
    // Kor'a Özel Kuyruk Ucu Efektleri (Kıvılcım Parçacığı + Zayıf Nokta Işık)
    // =====================================================================

    private static void KorKuyrukEfektleriKur(Transform korKok)
    {
        Transform kuyrukUcu = AltNesneBul(korKok, "KuyrukUcu");
        Transform hedef = kuyrukUcu != null ? kuyrukUcu : korKok;

        // 1) Kuyruk ucundan seyrek, yukarı süzülen kor turuncu kıvılcım parçacık sistemi
        GameObject kivilcimGo = new GameObject("KuyrukKivilcim");
        kivilcimGo.transform.SetParent(hedef, false);
        kivilcimGo.transform.localPosition = Vector3.zero;
        kivilcimGo.transform.localRotation = Quaternion.identity;

        ParticleSystem ps = kivilcimGo.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule ana = ps.main;
        ana.loop = true;
        ana.playOnAwake = true;
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.062f);
        ana.startColor = new ParticleSystem.MinMaxGradient(KorParlak, KorTuruncu);
        ana.gravityModifier = 0f;
        ana.maxParticles = 24;

        ParticleSystem.EmissionModule emisyon = ps.emission;
        emisyon.enabled = true;
        emisyon.rateOverTime = 4.5f;

        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.enabled = true;
        sekil.shapeType = ParticleSystemShapeType.Sphere;
        sekil.radius = 0.07f;

        // Kıvılcımlar dünya uzayında yavaşça yukarı süzülür ve hafifçe savrulur.
        ParticleSystem.VelocityOverLifetimeModule hiz = ps.velocityOverLifetime;
        hiz.enabled = true;
        hiz.space = ParticleSystemSimulationSpace.World;
        hiz.x = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);
        hiz.y = new ParticleSystem.MinMaxCurve(0.26f, 0.48f);
        hiz.z = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);

        ParticleSystem.SizeOverLifetimeModule boyut = ps.sizeOverLifetime;
        boyut.enabled = true;
        boyut.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.4f),
            new Keyframe(0.2f, 1f),
            new Keyframe(1f, 0f)));

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(KorParlak, 0f), new GradientColorKey(KorTuruncu, 0.65f), new GradientColorKey(new Color(0.55f, 0.20f, 0.08f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.15f), new GradientAlphaKey(0f, 1f) });
        renk.color = g;

        ParticleSystemRenderer psr = kivilcimGo.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = KivilcimMalzemesiGarantile();
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        // 2) Kuyruk ucunda çok zayıf kor turuncu nokta ışık (menzil 1,5)
        GameObject isikGo = new GameObject("KuyrukIsik");
        isikGo.transform.SetParent(hedef, false);
        isikGo.transform.localPosition = Vector3.zero;

        Light isik = isikGo.AddComponent<Light>();
        isik.type = LightType.Point;
        isik.color = KorTuruncu;
        isik.range = 1.5f;
        isik.intensity = 0.85f;
        isik.shadows = LightShadows.None;
    }

    // =====================================================================
    // Zar Ustası'na Özel Örs Kıvılcımı (NpcAnimasyon zamanlı efektleriyle patlatılır)
    // =====================================================================

    private static ParticleSystem OrsKivilcimiKur(Transform ustaKok)
    {
        // Örs düğümünün dünya konumundan zarın üstüne yerleştir (yerel eksenler -90° X taşır, dünya uzayı kullanılır).
        Transform ors = AltNesneBul(ustaKok, "Ors");
        GameObject go = new GameObject("OrsKivilcim");
        go.transform.SetParent(ors != null ? ors : ustaKok, false);
        go.transform.position = (ors != null ? ors.position : ustaKok.position) + Vector3.up * 0.92f;
        go.transform.rotation = Quaternion.LookRotation(Vector3.up);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule ana = ps.main;
        ana.loop = false;
        ana.playOnAwake = false;
        ana.duration = 1f;
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        ana.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f);
        ana.startColor = new ParticleSystem.MinMaxGradient(KorParlak, KorTuruncu);
        ana.gravityModifier = 1.6f;
        ana.maxParticles = 64;

        ParticleSystem.EmissionModule emisyon = ps.emission;
        emisyon.enabled = true;
        emisyon.rateOverTime = 0f;

        // Yukarı doğru geniş koni: vuruşta zar üstünden saçılan kıvılcımlar
        ParticleSystem.ShapeModule sekil = ps.shape;
        sekil.enabled = true;
        sekil.shapeType = ParticleSystemShapeType.Cone;
        sekil.angle = 55f;
        sekil.radius = 0.04f;

        ParticleSystem.SizeOverLifetimeModule boyut = ps.sizeOverLifetime;
        boyut.enabled = true;
        boyut.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

        ParticleSystem.ColorOverLifetimeModule renk = ps.colorOverLifetime;
        renk.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(KorParlak, 0f), new GradientColorKey(KorTuruncu, 0.6f), new GradientColorKey(new Color(0.5f, 0.18f, 0.06f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.9f, 0.5f), new GradientAlphaKey(0f, 1f) });
        renk.color = g;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.sharedMaterial = KivilcimMalzemesiGarantile();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.04f;
            psr.lengthScale = 1.5f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }
        return ps;
    }

    private static void ZamanliEfektYaz(SerializedProperty eleman, string durum, float an, int sayi)
    {
        eleman.FindPropertyRelative("durumAdi").stringValue = durum;
        eleman.FindPropertyRelative("normalizeZaman").floatValue = an;
        eleman.FindPropertyRelative("parcacikSayisi").intValue = sayi;
    }

    private static Material KivilcimMalzemesiGarantile()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(KivilcimMalzemeYolu);
        if (mat != null) return mat;

        KlasorGarantile(GorselMalzemeKlasoru);

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");

        mat = new Material(shader) { name = "M_Kivilcim_Kor" };

        // HDR parlak kor turuncu: URP Bloom eşiğini hafifçe aşarak yumuşak kor parıltısı verir.
        Color hdrKor = new Color(2.4f, 1.25f, 0.48f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrKor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrKor);
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", hdrKor);

        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);

        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_EMISSION");
        mat.renderQueue = (int)RenderQueue.Transparent;

        AssetDatabase.CreateAsset(mat, KivilcimMalzemeYolu);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    private static string[] NpcFbxYollariniBul()
    {
        string[] guidler = AssetDatabase.FindAssets("t:Model", new[] { NpcModellerKlasoru });
        List<string> liste = new List<string>(guidler.Length);
        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]);
            if (!string.IsNullOrEmpty(yol) && yol.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                liste.Add(yol);
            }
        }
        liste.Sort(StringComparer.OrdinalIgnoreCase);
        return liste.ToArray();
    }

    private static Dictionary<string, AnimationClip> FbxKlipleriniYukle(string fbxYolu)
    {
        Dictionary<string, AnimationClip> sonuc = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        UnityEngine.Object[] altVarliklar = AssetDatabase.LoadAllAssetsAtPath(fbxYolu);
        for (int i = 0; i < altVarliklar.Length; i++)
        {
            if (altVarliklar[i] is AnimationClip klip && !klip.name.StartsWith("__preview__", StringComparison.Ordinal))
            {
                sonuc[klip.name] = klip;
            }
        }
        return sonuc;
    }

    private static int VaryasyonSayisiniBul(string fbxYolu)
    {
        Dictionary<string, AnimationClip> klipler = FbxKlipleriniYukle(fbxYolu);
        int enYuksek = 0;
        foreach (string ad in klipler.Keys)
        {
            if (!ad.StartsWith("Idle_Var", StringComparison.OrdinalIgnoreCase)) continue;
            if (int.TryParse(ad.Substring("Idle_Var".Length), out int no) && no > enYuksek)
            {
                enYuksek = no;
            }
        }
        return enYuksek > 0 ? enYuksek : 2;
    }

    private static Transform AltNesneBul(Transform kok, string arananAd)
    {
        if (kok == null || string.IsNullOrEmpty(arananAd)) return null;
        for (int i = 0; i < kok.childCount; i++)
        {
            Transform c = kok.GetChild(i);
            if (c.name == arananAd) return c;
            Transform b = AltNesneBul(c, arananAd);
            if (b != null) return b;
        }
        return null;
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
}
