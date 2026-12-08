using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Assets/Prototip/Models/Dusmanlar altındaki FBX düşman modellerinden, gömülü klip adlarına
/// göre standart AnimatorController varlıklarını otomatik üreten genel editör aracı.
/// Durumlar: Idle, Walk (Yuruyor), Attack_Windup (Hazirlik), Attack (Saldiri),
/// Hit (Vurulma), Death (Olum — çıkışsız).
/// </summary>
[InitializeOnLoad]
public static class DusmanAnimatorKurucu
{
    private const string MenuYolu = "Zar Prototip/Görsel/Düşman Animatörlerini Kur";
    private const string DusmanModelKlasoru = "Assets/Prototip/Models/Dusmanlar";
    private const string IskeletFbxYolu = DusmanModelKlasoru + "/IskeletGardiyan.fbx";
    private const string IskeletControllerYolu = DusmanModelKlasoru + "/IskeletGardiyan.controller";
    private const string IskeletPrefabYolu = "Assets/Prototip/Prefabs/Dusman_IskeletGardiyan.prefab";

    // Standart parametre adları
    public const string ParamYuruyor = "Yuruyor";
    public const string ParamHazirlik = "Hazirlik";
    public const string ParamSaldiri = "Saldiri";
    public const string ParamVurulma = "Vurulma";
    public const string ParamOlum = "Olum";

    // Standart klip/durum adları
    private const string KlipIdle = "Idle";
    private const string KlipWalk = "Walk";
    private const string KlipWindup = "Attack_Windup";
    private const string KlipAttack = "Attack";
    private const string KlipHit = "Hit";
    private const string KlipDeath = "Death";

    static DusmanAnimatorKurucu()
    {
        // FBX içe aktarıldıysa ancak controller veya prefab henüz güncel değilse bir kez otomatik kur.
        EditorApplication.delayCall += EksikGardiyanKurulumunuTamamla;
    }

    [MenuItem(MenuYolu, false, 110)]
    public static void DusmanAnimatorleriniKur()
    {
        if (!AssetDatabase.IsValidFolder(DusmanModelKlasoru))
        {
            Debug.LogWarning("[Düşman Animatör Kurucu] Klasör bulunamadı: " + DusmanModelKlasoru);
            return;
        }

        string[] guidler = AssetDatabase.FindAssets("t:Model", new[] { DusmanModelKlasoru });
        int kurulan = 0;

        for (int i = 0; i < guidler.Length; i++)
        {
            string fbxYolu = AssetDatabase.GUIDToAssetPath(guidler[i]);
            if (!fbxYolu.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

            AnimatorController controller = AnimatorKontrolcuKurVeyaGuncelle(fbxYolu);
            if (controller != null) kurulan++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Düşman Animatör Kurucu] " + kurulan + " düşman Animator Controller oluşturuldu/güncellendi.");
    }

    /// <summary>
    /// Verilen FBX yolundaki gömülü animasyon kliplerini okuyarak aynı klasöre
    /// <ModelAdi>.controller varlığını oluşturur veya günceller.
    /// </summary>
    public static AnimatorController AnimatorKontrolcuKurVeyaGuncelle(string fbxYolu)
    {
        if (string.IsNullOrEmpty(fbxYolu)) return null;

        Dictionary<string, AnimationClip> klipler = FbxKlipleriniOku(fbxYolu);
        if (klipler.Count == 0)
        {
            Debug.LogWarning("[Düşman Animatör Kurucu] Klibi olmayan FBX atlandı: " + fbxYolu);
            return null;
        }

        string controllerYolu = Path.ChangeExtension(fbxYolu, ".controller").Replace('\\', '/');

        // Idle klibi olmayan (ör. mermi modelleri: tek "Don" klibi) FBX'ler için tek durumlu döngü kontrolcüsü.
        if (!klipler.ContainsKey(KlipIdle))
        {
            return TekKlipKontrolcusuKur(controllerYolu, klipler);
        }

        // Temiz ve deterministik geçişler için eski varsa silip yeniden kur (veya sıfırla).
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerYolu);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerYolu);
        }
        else
        {
            KontrolcuyuTemizle(controller);
        }

        // Parametreler
        controller.AddParameter(ParamYuruyor, AnimatorControllerParameterType.Bool);
        controller.AddParameter(ParamHazirlik, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamSaldiri, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamVurulma, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamOlum, AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine makine = controller.layers[0].stateMachine;

        // Durumlar
        AnimatorState sIdle = DurumEkle(makine, KlipIdle, KlipAl(klipler, KlipIdle), new Vector3(260f, 40f, 0f));
        AnimatorState sWalk = DurumEkle(makine, KlipWalk, KlipAl(klipler, KlipWalk), new Vector3(260f, 140f, 0f));
        AnimatorState sWindup = DurumEkle(makine, KlipWindup, KlipAl(klipler, KlipWindup), new Vector3(540f, -20f, 0f));
        AnimatorState sAttack = DurumEkle(makine, KlipAttack, KlipAl(klipler, KlipAttack), new Vector3(540f, 80f, 0f));
        AnimatorState sHit = DurumEkle(makine, KlipHit, KlipAl(klipler, KlipHit), new Vector3(540f, 180f, 0f));
        AnimatorState sDeath = DurumEkle(makine, KlipDeath, KlipAl(klipler, KlipDeath), new Vector3(540f, 280f, 0f));

        makine.defaultState = sIdle;

        // Idle <-> Walk (bool Yuruyor)
        AnimatorStateTransition tIdleWalk = sIdle.AddTransition(sWalk);
        tIdleWalk.hasExitTime = false;
        tIdleWalk.duration = 0.12f;
        tIdleWalk.AddCondition(AnimatorConditionMode.If, 0f, ParamYuruyor);

        AnimatorStateTransition tWalkIdle = sWalk.AddTransition(sIdle);
        tWalkIdle.hasExitTime = false;
        tWalkIdle.duration = 0.12f;
        tWalkIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamYuruyor);

        // AnyState -> Attack_Windup (trigger Hazirlik)
        AnimatorStateTransition tAnyWindup = makine.AddAnyStateTransition(sWindup);
        tAnyWindup.hasExitTime = false;
        tAnyWindup.duration = 0.08f;
        tAnyWindup.canTransitionToSelf = false;
        tAnyWindup.AddCondition(AnimatorConditionMode.If, 0f, ParamHazirlik);

        // Attack_Windup -> Attack (trigger Saldiri)
        AnimatorStateTransition tWindupAttack = sWindup.AddTransition(sAttack);
        tWindupAttack.hasExitTime = false;
        tWindupAttack.duration = 0.05f;
        tWindupAttack.AddCondition(AnimatorConditionMode.If, 0f, ParamSaldiri);

        // AnyState -> Attack (yedek: hazırlık atlanırsa doğrudan vuruş)
        AnimatorStateTransition tAnyAttack = makine.AddAnyStateTransition(sAttack);
        tAnyAttack.hasExitTime = false;
        tAnyAttack.duration = 0.05f;
        tAnyAttack.canTransitionToSelf = false;
        tAnyAttack.AddCondition(AnimatorConditionMode.If, 0f, ParamSaldiri);

        // Attack -> Idle (çıkış zamanı ile dönüş)
        AnimatorStateTransition tAttackIdle = sAttack.AddTransition(sIdle);
        tAttackIdle.hasExitTime = true;
        tAttackIdle.exitTime = 0.90f;
        tAttackIdle.duration = 0.10f;

        // AnyState -> Hit (trigger Vurulma)
        AnimatorStateTransition tAnyHit = makine.AddAnyStateTransition(sHit);
        tAnyHit.hasExitTime = false;
        tAnyHit.duration = 0.05f;
        tAnyHit.canTransitionToSelf = true;
        tAnyHit.AddCondition(AnimatorConditionMode.If, 0f, ParamVurulma);

        // Hit -> Idle (çıkış zamanı ile dönüş)
        AnimatorStateTransition tHitIdle = sHit.AddTransition(sIdle);
        tHitIdle.hasExitTime = true;
        tHitIdle.exitTime = 0.85f;
        tHitIdle.duration = 0.10f;

        // AnyState -> Death (trigger Olum, çıkışsız!)
        AnimatorStateTransition tAnyDeath = makine.AddAnyStateTransition(sDeath);
        tAnyDeath.hasExitTime = false;
        tAnyDeath.duration = 0.05f;
        tAnyDeath.canTransitionToSelf = false;
        tAnyDeath.AddCondition(AnimatorConditionMode.If, 0f, ParamOlum);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    /// <summary>
    /// Tek (ilk bulunan) klibi varsayılan durum olarak oynatan, parametresiz kontrolcü üretir.
    /// Mermi gibi yalnızca sürekli dönen modeller için kullanılır.
    /// </summary>
    private static AnimatorController TekKlipKontrolcusuKur(string controllerYolu, Dictionary<string, AnimationClip> klipler)
    {
        AnimationClip klip = null;
        string klipAdi = null;
        foreach (KeyValuePair<string, AnimationClip> cift in klipler)
        {
            klipAdi = cift.Key;
            klip = cift.Value;
            break;
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerYolu);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(controllerYolu);
        }
        else
        {
            KontrolcuyuTemizle(controller);
        }

        AnimatorStateMachine makine = controller.layers[0].stateMachine;
        AnimatorState durum = DurumEkle(makine, klipAdi, klip, new Vector3(260f, 40f, 0f));
        makine.defaultState = durum;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    /// <summary>Controller zaten varsa yükler, yoksa FBX'ten üretir.</summary>
    public static AnimatorController AnimatorKontrolcuYukleVeyaKur(string fbxYolu)
    {
        if (string.IsNullOrEmpty(fbxYolu)) return null;
        string controllerYolu = Path.ChangeExtension(fbxYolu, ".controller").Replace('\\', '/');
        AnimatorController mevcut = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerYolu);
        if (mevcut != null) return mevcut;
        return AnimatorKontrolcuKurVeyaGuncelle(fbxYolu);
    }

    private static void EksikGardiyanKurulumunuTamamla()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(IskeletFbxYolu) == null) return;

        bool controllerEksik = AssetDatabase.LoadAssetAtPath<AnimatorController>(IskeletControllerYolu) == null;
        if (controllerEksik)
        {
            AnimatorController kurulan = AnimatorKontrolcuKurVeyaGuncelle(IskeletFbxYolu);
            if (kurulan != null) AssetDatabase.SaveAssets();
        }

        // Prefab hâlâ eski greybox (Model/Kafatasi) içeriyorsa veya köprü eksikse otomatik güncelle.
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IskeletPrefabYolu);
        bool prefabGuncelle = prefab == null
            || prefab.GetComponent<DusmanAnimasyonKoprusu>() == null
            || prefab.transform.Find("Model/Kafatasi") != null;

        if (prefabGuncelle && AssetDatabase.LoadAssetAtPath<AnimatorController>(IskeletControllerYolu) != null)
        {
            PrototipSahneKurucu.IskeletGardiyanPrefabiniGuncelle();
        }
    }

    private static Dictionary<string, AnimationClip> FbxKlipleriniOku(string fbxYolu)
    {
        Dictionary<string, AnimationClip> sonuc = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        UnityEngine.Object[] altVarliklar = AssetDatabase.LoadAllAssetsAtPath(fbxYolu);

        for (int i = 0; i < altVarliklar.Length; i++)
        {
            if (altVarliklar[i] is AnimationClip klip)
            {
                if (klip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                sonuc[klip.name] = klip;
            }
        }

        return sonuc;
    }

    private static AnimationClip KlipAl(Dictionary<string, AnimationClip> klipler, string ad)
    {
        if (klipler.TryGetValue(ad, out AnimationClip bulunan)) return bulunan;
        return null;
    }

    private static AnimatorState DurumEkle(AnimatorStateMachine makine, string ad, AnimationClip klip, Vector3 konum)
    {
        AnimatorState durum = makine.AddState(ad, konum);
        durum.motion = klip;
        durum.writeDefaultValues = true;
        return durum;
    }

    private static void KontrolcuyuTemizle(AnimatorController controller)
    {
        for (int i = controller.parameters.Length - 1; i >= 0; i--)
        {
            controller.RemoveParameter(i);
        }

        if (controller.layers.Length == 0)
        {
            controller.AddLayer("Base Layer");
        }

        AnimatorStateMachine makine = controller.layers[0].stateMachine;
        AnimatorStateTransition[] anyGecisler = makine.anyStateTransitions;
        for (int i = anyGecisler.Length - 1; i >= 0; i--)
        {
            makine.RemoveAnyStateTransition(anyGecisler[i]);
        }

        ChildAnimatorState[] durumlar = makine.states;
        for (int i = durumlar.Length - 1; i >= 0; i--)
        {
            makine.RemoveState(durumlar[i].state);
        }
    }
}
