using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Elçi oyuncu modelini (Assets/Prototip/Models/Oyuncu/Elci.fbx) Unity'ye tam bağlayan editör kurucusu:
/// - ModelImporter (önce Humanoid dener; avatar geçersizse nedenini loglayıp Generic'e düşer; klipler JSON'dan
///   dilimlenir ve kök hareketi poza pişirilir).
/// - M_Toon_Oyuncu materyali (Palet_Oyuncu.png + BrokenDice/Toon, point filtre).
/// - Elci_UstGovde AvatarMask (Humanoid ise HumanPart, Generic ise üst gövde transform yolları).
/// - Elci.controller (Katman 0 TemelGovde + Katman 1 UstGovde Override maskeli).
/// - Sahnedeki Oyuncu nesnesine yerleştirme, collider (1.84 / 0.35), Gogus_Zar / El_R_Zar,
///   VurulmaParlamasi, AyakAltiGostergesi ve ElciAnimasyonKoprusu bağlantıları.
/// </summary>
public static class ElciModelKurucu
{
    public const string MenuYolu = "Zar Prototip/Görsel/Elçi Oyuncu Modelini Kur";
    public const string ElciFbxYolu = "Assets/Prototip/Models/Oyuncu/Elci.fbx";
    public const string ElciControllerYolu = "Assets/Prototip/Models/Oyuncu/Elci.controller";
    public const string UstGovdeMaskeYolu = "Assets/Prototip/Models/Oyuncu/Elci_UstGovde.mask";
    private const string OyuncuModelleriKlasoru = "Assets/Prototip/Models/Oyuncu";
    private const string OyuncuObjeMatYolu = "Assets/Prototip/Gorsel/Materials/M_Toon_OyuncuObjeleri.mat";

    public const float ElciBoy = 1.84f;
    public const float ElciYaricap = 0.35f;

    // Elci.fbx Unity uzayında +Z yönüne bakar (Gogus_Zar, Tunik_Etek_On, Toes_L doğrulandı).
    private const float ElciModelYawDuzeltme = 0f;

    // Animator parametre adları
    public const string ParamSpeed = "Speed";
    public const string ParamDash = "Dash";
    public const string ParamThrow = "Throw";
    public const string ParamRecall = "Recall";
    public const string ParamHit = "Hit";
    public const string ParamInteract = "Interact";
    public const string ParamReturn = "Return";
    public const string ParamDead = "Dead";
    public const string ParamIdleVar = "IdleVar";

    // Generic modda FBX hiyerarşisi okunamazsa kullanılacak yedek kemik yolları
    private static readonly string[] YedekTumKemikYollari =
    {
        "Elci_Armature",
        "Elci_Armature/Hips",
        "Elci_Armature/Hips/Spine",
        "Elci_Armature/Hips/Spine/Chest",
        "Elci_Armature/Hips/Spine/Chest/Gogus_Zar",
        "Elci_Armature/Hips/Spine/Chest/Neck",
        "Elci_Armature/Hips/Spine/Chest/Neck/Head",
        "Elci_Armature/Hips/Spine/Chest/Neck/Head/Maske_Uc",
        "Elci_Armature/Hips/Spine/Chest/Neck/Head/Sapka_Kenar",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_L",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_L/UpperArm_L",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_L/UpperArm_L/LowerArm_L",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_L/UpperArm_L/LowerArm_L/Hand_L",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_R",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_R/UpperArm_R",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_R/UpperArm_R/LowerArm_R",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_R/UpperArm_R/LowerArm_R/Hand_R",
        "Elci_Armature/Hips/Spine/Chest/Shoulder_R/UpperArm_R/LowerArm_R/Hand_R/El_R_Zar",
        "Elci_Armature/Hips/Tunik_Etek_Arka",
        "Elci_Armature/Hips/Tunik_Etek_On",
        "Elci_Armature/Hips/UpperLeg_L",
        "Elci_Armature/Hips/UpperLeg_L/LowerLeg_L",
        "Elci_Armature/Hips/UpperLeg_L/LowerLeg_L/Foot_L",
        "Elci_Armature/Hips/UpperLeg_L/LowerLeg_L/Foot_L/Toes_L",
        "Elci_Armature/Hips/UpperLeg_R",
        "Elci_Armature/Hips/UpperLeg_R/LowerLeg_R",
        "Elci_Armature/Hips/UpperLeg_R/LowerLeg_R/Foot_R",
        "Elci_Armature/Hips/UpperLeg_R/LowerLeg_R/Foot_R/Toes_R"
    };

    // =====================================================================
    // Editör Menüsü
    // =====================================================================

    /// <summary>
    /// Elçi FBX içe aktarma ayarlarını, M_Toon_Oyuncu materyalini, Elci_UstGovde maskesini,
    /// Elci.controller varlığını üretir ve açık sahnede Oyuncu varsa yerinde günceller.
    /// </summary>
    [MenuItem(MenuYolu, false, 119)]
    public static void ElciOyuncuModeliniKur()
    {
        bool objeMatYeni = AssetDatabase.LoadAssetAtPath<Material>(OyuncuObjeMatYolu) == null;

        if (!ElciVarliklariniHazirla(
            out bool humanoidModu,
            out Material elciMat,
            out AvatarMask ustGovdeMaske,
            out AnimatorController controller))
        {
            return;
        }

        // Zar/sandık/işaret/kırıntı FBX'leri M_Toon_OyuncuObjeleri materyaline geçsin.
        if (objeMatYeni)
        {
            OyuncuObjeFbxleriniYenile();
        }

        bool sahneGuncellendi = SahnedekiOyuncuyuGuncelle(elciMat, controller);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[Elçi Kurucu] Kurulum tamamlandı — Mod: " + (humanoidModu ? "Humanoid" : "Generic")
            + ", Maske: " + (ustGovdeMaske != null ? ustGovdeMaske.name : "yok")
            + ", Controller: " + (controller != null ? controller.name : "yok")
            + ", Sahne Oyuncu: " + (sahneGuncellendi ? "güncellendi" : "açık sahnede bulunamadı") + ".");
    }

    // =====================================================================
    // Varlık Hazırlama (PrototipSahneKurucu tarafından da çağrılır)
    // =====================================================================

    /// <summary>Elçi materyali, FBX importer, AvatarMask ve AnimatorController varlıklarını hazırlar.</summary>
    public static bool ElciVarliklariniHazirla()
    {
        return ElciVarliklariniHazirla(out _, out _, out _, out _);
    }

    /// <summary>Elçi varlıklarını hazırlar ve üretilen referansları döndürür.</summary>
    public static bool ElciVarliklariniHazirla(
        out bool humanoidModu,
        out Material elciMat,
        out AvatarMask ustGovdeMaske,
        out AnimatorController controller)
    {
        humanoidModu = false;
        ustGovdeMaske = null;
        controller = null;

        // 1) Materyal (Palet_Oyuncu.png -> M_Toon_Oyuncu)
        elciMat = GorselKurucu.OyuncuMalzemesiGarantile();

        // 2) ModelImporter (Humanoid -> geçersizse Generic + JSON klip dilimleme + Bake Into Pose)
        if (!ElciFbxImportEt(out humanoidModu))
        {
            return false;
        }

        // 3) Üst gövde AvatarMask (Avatar moduna göre HumanPart veya Transform yolu)
        ustGovdeMaske = UstGovdeMaskesiKur(humanoidModu);

        // 4) AnimatorController (Katman 0 TemelGovde + Katman 1 UstGovde)
        controller = ElciAnimatorControllerKur(ustGovdeMaske);

        AssetDatabase.SaveAssets();
        return controller != null;
    }

    // =====================================================================
    // 1) FBX İçe Aktarma (Humanoid -> Generic Yedek)
    // =====================================================================

    private static bool ElciFbxImportEt(out bool humanoidModu)
    {
        humanoidModu = false;

        ModelImporter importer = AssetImporter.GetAtPath(ElciFbxYolu) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[Elçi Kurucu] Elci.fbx bulunamadı: " + ElciFbxYolu);
            return false;
        }

        // Önce Humanoid dene (otomatik kemik eşlemesi + bu modelden avatar üretimi).
        importer.importCameras = false;
        importer.importLights = false;
        importer.globalScale = 1f;
        importer.useFileScale = true;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.importAnimation = true;
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.sourceAvatar = null;
        importer.autoGenerateAvatarMappingIfUnspecified = true;

        HumanDescription temizTanim = importer.humanDescription;
        temizTanim.human = Array.Empty<HumanBone>();
        temizTanim.skeleton = Array.Empty<SkeletonBone>();
        importer.humanDescription = temizTanim;

        importer.SaveAndReimport();

        Avatar avatar = ElciAvatarYukle();
        if (avatar != null && avatar.isValid && avatar.isHuman)
        {
            humanoidModu = true;
            Debug.Log("[Elçi Kurucu] Elci.fbx Humanoid avatar geçerli (isValid=true, isHuman=true).");
            return true;
        }

        // Humanoid avatar geçersizse nedenini yaz ve Generic'e geç.
        string neden;
        if (avatar == null)
        {
            neden = "Avatar alt varlığı üretilemedi (null)";
        }
        else if (!avatar.isValid)
        {
            neden = "Avatar geçersiz (isValid=false; kemik eşlemesi veya T-pose uyuşmazlığı)";
        }
        else
        {
            neden = "Avatar Humanoid olarak doğrulanamadı (isHuman=false)";
        }

        Debug.Log("[Elçi Kurucu] Humanoid içe aktarma başarısız (" + neden + "); Generic moda geçiliyor.");

        importer = AssetImporter.GetAtPath(ElciFbxYolu) as ModelImporter;
        if (importer != null)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.sourceAvatar = null;
            importer.motionNodeName = string.Empty;
            importer.importAnimation = true;
            importer.SaveAndReimport();
        }

        humanoidModu = false;
        return true;
    }

    private static Avatar ElciAvatarYukle()
    {
        UnityEngine.Object[] altVarliklar = AssetDatabase.LoadAllAssetsAtPath(ElciFbxYolu);
        for (int i = 0; i < altVarliklar.Length; i++)
        {
            if (altVarliklar[i] is Avatar av) return av;
        }
        return AssetDatabase.LoadAssetAtPath<Avatar>(ElciFbxYolu);
    }

    // =====================================================================
    // 2) AvatarMask (Elci_UstGovde)
    // =====================================================================

    private static AvatarMask UstGovdeMaskesiKur(bool humanoidModu)
    {
        AvatarMask maske = AssetDatabase.LoadAssetAtPath<AvatarMask>(UstGovdeMaskeYolu);
        bool yeni = maske == null;
        if (yeni)
        {
            maske = new AvatarMask { name = "Elci_UstGovde" };
        }

        if (humanoidModu)
        {
            // Humanoid: HumanPart bazlı üst gövde maskesi (kök ve bacaklar kapalı).
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
            maske.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);
            maske.transformCount = 0;
        }
        else
        {
            // Generic: FBX hiyerarşisindeki üst gövde kemik yolları açık, kök/bacak/etek kapalı.
            List<string> yollar = FbxTransformYollariniTopla();
            maske.transformCount = yollar.Count;
            for (int i = 0; i < yollar.Count; i++)
            {
                string yol = yollar[i];
                maske.SetTransformPath(i, yol);
                maske.SetTransformActive(i, GenericUstGovdeYoluMu(yol));
            }
        }

        if (yeni) AssetDatabase.CreateAsset(maske, UstGovdeMaskeYolu);
        else EditorUtility.SetDirty(maske);

        return AssetDatabase.LoadAssetAtPath<AvatarMask>(UstGovdeMaskeYolu);
    }

    private static List<string> FbxTransformYollariniTopla()
    {
        List<string> sonuc = new List<string>();
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ElciFbxYolu);
        if (fbx != null)
        {
            TransformYollariniEkle(fbx.transform, string.Empty, sonuc);
        }

        if (sonuc.Count == 0)
        {
            sonuc.AddRange(YedekTumKemikYollari);
        }

        return sonuc;
    }

    private static void TransformYollariniEkle(Transform ebeveyn, string onEk, List<string> hedef)
    {
        for (int i = 0; i < ebeveyn.childCount; i++)
        {
            Transform cocuk = ebeveyn.GetChild(i);
            string yol = string.IsNullOrEmpty(onEk) ? cocuk.name : (onEk + "/" + cocuk.name);
            hedef.Add(yol);
            TransformYollariniEkle(cocuk, yol, hedef);
        }
    }

    /// <summary>
    /// Spine ve altındaki tüm üst gövde düğümleri (Spine, Chest, Neck, Head, Shoulder/UpperArm/LowerArm/Hand L/R,
    /// Gogus_Zar, El_R_Zar, Maske_Uc, Sapka_Kenar) için true döner.
    /// </summary>
    private static bool GenericUstGovdeYoluMu(string yol)
    {
        if (string.IsNullOrEmpty(yol)) return false;
        return yol.IndexOf("/Spine", StringComparison.Ordinal) >= 0
            || string.Equals(yol, "Spine", StringComparison.Ordinal);
    }

    // =====================================================================
    // 3) Animator Controller (Elci.controller)
    // =====================================================================

    private static AnimatorController ElciAnimatorControllerKur(AvatarMask ustGovdeMaske)
    {
        Dictionary<string, AnimationClip> klipler = FbxKlipleriniOku(ElciFbxYolu);
        if (klipler.Count == 0)
        {
            Debug.LogError("[Elçi Kurucu] Elci.fbx içinde dilimlenmiş animasyon klibi bulunamadı.");
            return null;
        }

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ElciControllerYolu);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ElciControllerYolu);
        }
        else
        {
            KontrolcuyuTemizle(controller);
        }

        // Parametreler
        controller.AddParameter(ParamSpeed, AnimatorControllerParameterType.Float);
        controller.AddParameter(ParamDash, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamThrow, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamRecall, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamHit, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamInteract, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamReturn, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(ParamDead, AnimatorControllerParameterType.Bool);
        controller.AddParameter(ParamIdleVar, AnimatorControllerParameterType.Int);

        // Katman 0: TemelGovde
        AnimatorControllerLayer[] katmanlar = controller.layers;
        katmanlar[0].name = "TemelGovde";
        katmanlar[0].defaultWeight = 1f;
        katmanlar[0].blendingMode = AnimatorLayerBlendingMode.Override;
        katmanlar[0].syncedLayerIndex = -1;
        controller.layers = katmanlar;

        AnimatorStateMachine temelSm = controller.layers[0].stateMachine;
        TemelGovdeKatmaniniKur(temelSm, klipler);

        // Katman 1: UstGovde (Avatar Mask: Elci_UstGovde, weight 1, Override, sync yok)
        controller.AddLayer("UstGovde");
        katmanlar = controller.layers;
        katmanlar[1].avatarMask = ustGovdeMaske;
        katmanlar[1].defaultWeight = 1f;
        katmanlar[1].blendingMode = AnimatorLayerBlendingMode.Override;
        katmanlar[1].syncedLayerIndex = -1;
        controller.layers = katmanlar;

        AnimatorStateMachine ustSm = controller.layers[1].stateMachine;
        UstGovdeKatmaniniKur(ustSm, klipler);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void TemelGovdeKatmaniniKur(AnimatorStateMachine sm, Dictionary<string, AnimationClip> klipler)
    {
        AnimatorState sIdle = DurumEkle(sm, "Idle", KlipAl(klipler, "Idle"), new Vector3(260f, 80f, 0f));
        AnimatorState sIdleVar1 = DurumEkle(sm, "Idle_Var1", KlipAl(klipler, "Idle_Var1"), new Vector3(520f, -20f, 0f));
        AnimatorState sIdleVar2 = DurumEkle(sm, "Idle_Var2", KlipAl(klipler, "Idle_Var2"), new Vector3(520f, 60f, 0f));
        AnimatorState sRun = DurumEkle(sm, "Run", KlipAl(klipler, "Run"), new Vector3(260f, 200f, 0f));
        AnimatorState sDash = DurumEkle(sm, "Dash", KlipAl(klipler, "Dash"), new Vector3(520f, 160f, 0f));
        AnimatorState sHit = DurumEkle(sm, "Hit", KlipAl(klipler, "Hit"), new Vector3(520f, 260f, 0f));
        AnimatorState sInteract = DurumEkle(sm, "Interact", KlipAl(klipler, "Interact"), new Vector3(520f, 340f, 0f));
        AnimatorState sSiginakDonus = DurumEkle(sm, "Siginak_Donus", KlipAl(klipler, "Siginak_Donus"), new Vector3(520f, 420f, 0f));
        AnimatorState sDeath = DurumEkle(sm, "Death", KlipAl(klipler, "Death"), new Vector3(520f, 500f, 0f));

        sm.defaultState = sIdle;

        // Idle <-> Run (Speed)
        AnimatorStateTransition tIdleRun = GecisEkle(sIdle, sRun, false, 0f, 0.08f);
        tIdleRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, ParamSpeed);

        AnimatorStateTransition tRunIdle = GecisEkle(sRun, sIdle, false, 0f, 0.10f);
        tRunIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, ParamSpeed);

        // Idle -> Idle_Var1 / Idle_Var2 (IdleVar == 1 veya 2)
        AnimatorStateTransition tIdleVar1 = GecisEkle(sIdle, sIdleVar1, false, 0f, 0.15f);
        tIdleVar1.AddCondition(AnimatorConditionMode.Equals, 1f, ParamIdleVar);
        tIdleVar1.AddCondition(AnimatorConditionMode.Less, 0.1f, ParamSpeed);
        tIdleVar1.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        AnimatorStateTransition tIdleVar2 = GecisEkle(sIdle, sIdleVar2, false, 0f, 0.15f);
        tIdleVar2.AddCondition(AnimatorConditionMode.Equals, 2f, ParamIdleVar);
        tIdleVar2.AddCondition(AnimatorConditionMode.Less, 0.1f, ParamSpeed);
        tIdleVar2.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        // Idle_Var1 / Idle_Var2 -> Idle (bitince) veya Run (hareket başlayınca)
        GecisEkle(sIdleVar1, sIdle, true, 0.95f, 0.15f);
        GecisEkle(sIdleVar2, sIdle, true, 0.95f, 0.15f);

        AnimatorStateTransition tVar1Run = GecisEkle(sIdleVar1, sRun, false, 0f, 0.08f);
        tVar1Run.AddCondition(AnimatorConditionMode.Greater, 0.1f, ParamSpeed);

        AnimatorStateTransition tVar2Run = GecisEkle(sIdleVar2, sRun, false, 0f, 0.08f);
        tVar2Run.AddCondition(AnimatorConditionMode.Greater, 0.1f, ParamSpeed);

        // Idle / Run / Idle_Var -> Dash (Dash tetikleyici)
        AnimatorState[] dashKaynaklari = { sIdle, sRun, sIdleVar1, sIdleVar2, sHit };
        for (int i = 0; i < dashKaynaklari.Length; i++)
        {
            AnimatorStateTransition tDash = GecisEkle(dashKaynaklari[i], sDash, false, 0f, 0.04f);
            tDash.AddCondition(AnimatorConditionMode.If, 0f, ParamDash);
            tDash.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);
        }

        // Dash -> Run / Idle (çıkış süresiyle geri)
        AnimatorStateTransition tDashRun = GecisEkle(sDash, sRun, true, 0.85f, 0.06f);
        tDashRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, ParamSpeed);
        GecisEkle(sDash, sIdle, true, 0.85f, 0.06f);

        // AnyState -> Hit (kısa, ölüm değilse)
        AnimatorStateTransition tAnyHit = AnyGecisEkle(sm, sHit, 0.04f, true);
        tAnyHit.AddCondition(AnimatorConditionMode.If, 0f, ParamHit);
        tAnyHit.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        AnimatorStateTransition tHitRun = GecisEkle(sHit, sRun, true, 0.85f, 0.08f);
        tHitRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, ParamSpeed);
        GecisEkle(sHit, sIdle, true, 0.85f, 0.08f);

        // AnyState -> Interact (etkileşim; bitince Idle, koşulursa Run)
        AnimatorStateTransition tAnyInteract = AnyGecisEkle(sm, sInteract, 0.08f, false);
        tAnyInteract.AddCondition(AnimatorConditionMode.If, 0f, ParamInteract);
        tAnyInteract.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        AnimatorStateTransition tInteractRun = GecisEkle(sInteract, sRun, false, 0f, 0.08f);
        tInteractRun.AddCondition(AnimatorConditionMode.Greater, 0.15f, ParamSpeed);
        GecisEkle(sInteract, sIdle, true, 0.92f, 0.12f);

        // AnyState -> Siginak_Donus (Return tetikleyici; sonunda Idle)
        AnimatorStateTransition tAnyReturn = AnyGecisEkle(sm, sSiginakDonus, 0.08f, true);
        tAnyReturn.AddCondition(AnimatorConditionMode.If, 0f, ParamReturn);
        tAnyReturn.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        AnimatorStateTransition tReturnRun = GecisEkle(sSiginakDonus, sRun, false, 0f, 0.10f);
        tReturnRun.AddCondition(AnimatorConditionMode.Greater, 0.15f, ParamSpeed);
        GecisEkle(sSiginakDonus, sIdle, true, 0.95f, 0.15f);

        // AnyState -> Death (Dead=true; çıkış yok, bitince son kareyi tutar)
        AnimatorStateTransition tAnyDeath = AnyGecisEkle(sm, sDeath, 0.05f, false);
        tAnyDeath.AddCondition(AnimatorConditionMode.If, 0f, ParamDead);
    }

    private static void UstGovdeKatmaniniKur(AnimatorStateMachine sm, Dictionary<string, AnimationClip> klipler)
    {
        AnimatorState sBos = DurumEkle(sm, "Bos", null, new Vector3(260f, 100f, 0f));
        AnimatorState sThrow = DurumEkle(sm, "Throw", KlipAl(klipler, "Throw"), new Vector3(540f, 40f, 0f));
        AnimatorState sRecall = DurumEkle(sm, "Recall", KlipAl(klipler, "Recall"), new Vector3(540f, 170f, 0f));

        sm.defaultState = sBos;

        // Bos / Recall / Throw -> Throw (hızlı ~0.03 sn, kendi kendine tekrar edilebilir: Throw -> Throw)
        AnimatorStateTransition tBosThrow = GecisEkle(sBos, sThrow, false, 0f, 0.03f);
        tBosThrow.AddCondition(AnimatorConditionMode.If, 0f, ParamThrow);
        tBosThrow.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        AnimatorStateTransition tThrowSelf = GecisEkle(sThrow, sThrow, false, 0f, 0.03f);
        tThrowSelf.canTransitionToSelf = true;
        tThrowSelf.AddCondition(AnimatorConditionMode.If, 0f, ParamThrow);
        tThrowSelf.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        AnimatorStateTransition tRecallThrow = GecisEkle(sRecall, sThrow, false, 0f, 0.03f);
        tRecallThrow.AddCondition(AnimatorConditionMode.If, 0f, ParamThrow);
        tRecallThrow.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        GecisEkle(sThrow, sBos, true, 0.92f, 0.06f);

        // Bos / Recall -> Recall
        AnimatorStateTransition tBosRecall = GecisEkle(sBos, sRecall, false, 0f, 0.05f);
        tBosRecall.AddCondition(AnimatorConditionMode.If, 0f, ParamRecall);
        tBosRecall.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        AnimatorStateTransition tRecallSelf = GecisEkle(sRecall, sRecall, false, 0f, 0.04f);
        tRecallSelf.canTransitionToSelf = true;
        tRecallSelf.AddCondition(AnimatorConditionMode.If, 0f, ParamRecall);
        tRecallSelf.AddCondition(AnimatorConditionMode.IfNot, 0f, ParamDead);

        GecisEkle(sRecall, sBos, true, 0.92f, 0.08f);

        // Ölümde üst gövde katmanı hemen boş duruma döner ki tüm gövde Death klibi tam oynasın.
        AnimatorStateTransition tAnyOlumBos = AnyGecisEkle(sm, sBos, 0.04f, false);
        tAnyOlumBos.AddCondition(AnimatorConditionMode.If, 0f, ParamDead);
    }

    // =====================================================================
    // 4) Model Yerleştirme ve Sahne Bağlantısı
    // =====================================================================

    /// <summary>
    /// Verilen "Model" kökü altındaki eski görselleri temizleyip Elci.fbx örneğini ölçek 1, y=0'da kurar;
    /// M_Toon_Oyuncu materyalini tüm mesh'lere atar (her kostüm parçası ayrı Renderer kalır),
    /// Animator'ı bağlar ve Gogus_Zar / El_R_Zar düğümleri ile renderer dizisini döndürür.
    /// </summary>
    public static bool ElciModeliniYerlestir(
        Transform modelKok,
        out Animator elciAnimator,
        out Transform gogusZar,
        out Transform elRZar,
        out Renderer[] rendererlar)
    {
        elciAnimator = null;
        gogusZar = null;
        elRZar = null;
        rendererlar = Array.Empty<Renderer>();

        if (modelKok == null) return false;

        GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ElciFbxYolu);
        if (fbxAsset == null)
        {
            Debug.LogError("[Elçi Kurucu] Elci.fbx yüklenemedi: " + ElciFbxYolu);
            return false;
        }

        Material elciMat = GorselKurucu.OyuncuMalzemesiGarantile();
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ElciControllerYolu);
        if (controller == null)
        {
            ElciVarliklariniHazirla(out _, out elciMat, out _, out AnimatorController yeniController);
            controller = yeniController;
        }

        modelKok.localPosition = Vector3.zero;
        modelKok.localRotation = Quaternion.Euler(0f, ElciModelYawDuzeltme, 0f);
        modelKok.localScale = Vector3.one;

        for (int i = modelKok.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.DestroyImmediate(modelKok.GetChild(i).gameObject);
        }

        GameObject ornek = PrefabUtility.InstantiatePrefab(fbxAsset, modelKok) as GameObject;
        if (ornek == null)
        {
            ornek = UnityEngine.Object.Instantiate(fbxAsset, modelKok);
        }

        ornek.name = "Elci";
        ornek.transform.localPosition = Vector3.zero;
        // FBX kök dönüşü korunur; ölçek 1, ayaklar kökte y = 0'dadır.
        ornek.transform.localRotation = fbxAsset.transform.localRotation;
        ornek.transform.localScale = Vector3.one;

        // ModelKontrol kuralı: Model altında hiçbir collider kalmamalı.
        Collider[] modelColliderlari = modelKok.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < modelColliderlari.Length; i++)
        {
            if (modelColliderlari[i] != null) UnityEngine.Object.DestroyImmediate(modelColliderlari[i]);
        }

        // Tüm Elçi mesh'lerine (11 ayrı SkinnedMeshRenderer) M_Toon_Oyuncu ata; her mesh ayrı Renderer kalır.
        Renderer[] hamRendererlar = ornek.GetComponentsInChildren<Renderer>(true);
        List<Renderer> elciRendererListesi = new List<Renderer>(hamRendererlar.Length);
        for (int i = 0; i < hamRendererlar.Length; i++)
        {
            Renderer r = hamRendererlar[i];
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;

            if (elciMat != null)
            {
                Material[] slotlar = r.sharedMaterials;
                if (slotlar != null && slotlar.Length > 1)
                {
                    for (int s = 0; s < slotlar.Length; s++) slotlar[s] = elciMat;
                    r.sharedMaterials = slotlar;
                }
                else
                {
                    r.sharedMaterial = elciMat;
                }
            }

            elciRendererListesi.Add(r);
        }
        rendererlar = elciRendererListesi.ToArray();

        // Animator bağla (root motion kapalı)
        elciAnimator = ornek.GetComponent<Animator>();
        if (elciAnimator == null) elciAnimator = ornek.AddComponent<Animator>();
        elciAnimator.runtimeAnimatorController = controller;
        elciAnimator.applyRootMotion = false;
        elciAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        // Gogus_Zar (Chest altında) ve El_R_Zar (Hand_R altında) düğümlerini bul.
        gogusZar = AltNesneBul(ornek.transform, "Gogus_Zar");
        elRZar = AltNesneBul(ornek.transform, "El_R_Zar");

        if (gogusZar == null) Debug.LogWarning("[Elçi Kurucu] Elci.fbx içinde 'Gogus_Zar' düğümü bulunamadı.");
        if (elRZar == null) Debug.LogWarning("[Elçi Kurucu] Elci.fbx içinde 'El_R_Zar' düğümü bulunamadı.");

        return true;
    }

    private static bool SahnedekiOyuncuyuGuncelle(Material elciMat, AnimatorController controller)
    {
        PlayerController kontrol = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (kontrol == null) return false;

        GameObject kok = kontrol.gameObject;

        // CharacterController'ı ~1.84 boy ve ~0.35 yarıçapa hizala.
        if (kok.TryGetComponent(out CharacterController cc))
        {
            cc.height = ElciBoy;
            cc.radius = ElciYaricap;
            cc.center = new Vector3(0f, ElciBoy * 0.5f, 0f);
        }

        Transform modelTransform = kok.transform.Find("Model");
        if (modelTransform == null)
        {
            GameObject modelGo = new GameObject("Model");
            modelGo.transform.SetParent(kok.transform, false);
            modelTransform = modelGo.transform;
        }

        if (!ElciModeliniYerlestir(
            modelTransform,
            out Animator elciAnimator,
            out Transform gogusZar,
            out Transform elRZar,
            out Renderer[] rendererlar))
        {
            return false;
        }

        // Eski sabit GogusNoktasi yerine Gogus_Zar bağla (Gogus_Zar yoksa eski noktayı koru).
        Transform aktifGogus = gogusZar != null ? gogusZar : kok.transform.Find("GogusNoktasi");

        SerializedObject kontrolSo = new SerializedObject(kontrol);
        SerializedProperty chestProp = kontrolSo.FindProperty("chestPoint");
        if (chestProp != null && aktifGogus != null) chestProp.objectReferenceValue = aktifGogus;
        kontrolSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(kontrol);

        // DiceManager: ChestPoint = Gogus_Zar, ThrowOrigin = El_R_Zar
        DiceManager zarYoneticisi = UnityEngine.Object.FindFirstObjectByType<DiceManager>();
        if (zarYoneticisi != null)
        {
            SerializedObject zarSo = new SerializedObject(zarYoneticisi);
            SerializedProperty dmChest = zarSo.FindProperty("chestPoint");
            if (dmChest != null && aktifGogus != null) dmChest.objectReferenceValue = aktifGogus;
            SerializedProperty dmThrow = zarSo.FindProperty("throwOrigin");
            if (dmThrow != null && elRZar != null) dmThrow.objectReferenceValue = elRZar;
            zarSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(zarYoneticisi);
        }

        // PlayerHealth: bodyRenderers = Elçi'nin 11 SkinnedMeshRenderer'ı
        PlayerHealth can = kok.GetComponent<PlayerHealth>();
        if (can != null)
        {
            SerializedObject canSo = new SerializedObject(can);
            SerializedProperty diziProp = canSo.FindProperty("bodyRenderers");
            if (diziProp != null)
            {
                diziProp.arraySize = rendererlar.Length;
                for (int i = 0; i < rendererlar.Length; i++)
                {
                    diziProp.GetArrayElementAtIndex(i).objectReferenceValue = rendererlar[i];
                }
            }
            canSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(can);
        }

        // VurulmaParlamasi (beyaz parlama tüm Elçi SkinnedMeshRenderer'larını kapsar)
        VurulmaParlamasi parlama = kok.GetComponent<VurulmaParlamasi>();
        if (parlama == null) parlama = kok.AddComponent<VurulmaParlamasi>();
        EditorUtility.SetDirty(parlama);

        // AyakAltiGostergesi yarıçapını yeni CharacterController'a (0.35) göre güncelle.
        AyakAltiGostergesi ayak = kok.GetComponentInChildren<AyakAltiGostergesi>(true);
        if (ayak != null)
        {
            ayak.OlcegiGuncelle();
            EditorUtility.SetDirty(ayak);
        }

        // ElciAnimasyonKoprusu bileşenini kur ve tüm referansları bağla.
        PlayerInteractor etkilesim = kok.GetComponent<PlayerInteractor>();
        DungeonManager zindan = UnityEngine.Object.FindFirstObjectByType<DungeonManager>();
        ElciAnimasyonKoprusu kopru = kok.GetComponent<ElciAnimasyonKoprusu>();
        if (kopru == null) kopru = kok.AddComponent<ElciAnimasyonKoprusu>();

        SerializedObject kopruSo = new SerializedObject(kopru);
        AlanBagla(kopruSo, "animator", elciAnimator);
        AlanBagla(kopruSo, "modelKok", modelTransform);
        AlanBagla(kopruSo, "playerController", kontrol);
        AlanBagla(kopruSo, "playerHealth", can);
        AlanBagla(kopruSo, "playerInteractor", etkilesim);
        AlanBagla(kopruSo, "diceManager", zarYoneticisi);
        AlanBagla(kopruSo, "dungeonManager", zindan);
        kopruSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(kopru);

        Scene sahne = kok.scene;
        if (sahne.IsValid()) EditorSceneManager.MarkSceneDirty(sahne);
        return true;
    }

    /// <summary>Zar/sandık/işaret/kırıntı FBX'lerini M_Toon_OyuncuObjeleri ile yeniden eşler.</summary>
    private static void OyuncuObjeFbxleriniYenile()
    {
        if (!AssetDatabase.IsValidFolder(OyuncuModelleriKlasoru)) return;

        string[] guidler = AssetDatabase.FindAssets("t:Model", new[] { OyuncuModelleriKlasoru });
        for (int i = 0; i < guidler.Length; i++)
        {
            string yol = AssetDatabase.GUIDToAssetPath(guidler[i]).Replace('\\', '/');
            if (!yol.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(yol, ElciFbxYolu, StringComparison.OrdinalIgnoreCase)) continue;
            AssetDatabase.ImportAsset(yol, ImportAssetOptions.ForceUpdate);
        }
    }

    // =====================================================================
    // Yardımcılar
    // =====================================================================

    private static Dictionary<string, AnimationClip> FbxKlipleriniOku(string fbxYolu)
    {
        Dictionary<string, AnimationClip> sonuc = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        UnityEngine.Object[] altVarliklar = AssetDatabase.LoadAllAssetsAtPath(fbxYolu);
        for (int i = 0; i < altVarliklar.Length; i++)
        {
            if (altVarliklar[i] is AnimationClip klip && !klip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
            {
                sonuc[klip.name] = klip;
            }
        }
        return sonuc;
    }

    private static AnimationClip KlipAl(Dictionary<string, AnimationClip> klipler, string ad)
    {
        if (klipler.TryGetValue(ad, out AnimationClip klip)) return klip;
        Debug.LogWarning("[Elçi Kurucu] Beklenen animasyon klibi bulunamadı: " + ad);
        return null;
    }

    private static AnimatorState DurumEkle(AnimatorStateMachine sm, string ad, AnimationClip klip, Vector3 konum)
    {
        AnimatorState durum = sm.AddState(ad, konum);
        durum.motion = klip;
        durum.writeDefaultValues = true;
        return durum;
    }

    private static AnimatorStateTransition GecisEkle(
        AnimatorState kaynak,
        AnimatorState hedef,
        bool cikisZamaniVar,
        float cikisZamani,
        float sure)
    {
        AnimatorStateTransition t = kaynak.AddTransition(hedef);
        t.hasExitTime = cikisZamaniVar;
        t.exitTime = cikisZamani;
        t.duration = sure;
        t.hasFixedDuration = true;
        return t;
    }

    private static AnimatorStateTransition AnyGecisEkle(
        AnimatorStateMachine sm,
        AnimatorState hedef,
        float sure,
        bool kendineGecis)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(hedef);
        t.hasExitTime = false;
        t.duration = sure;
        t.hasFixedDuration = true;
        t.canTransitionToSelf = kendineGecis;
        return t;
    }

    private static void KontrolcuyuTemizle(AnimatorController controller)
    {
        for (int i = controller.parameters.Length - 1; i >= 0; i--)
        {
            controller.RemoveParameter(i);
        }

        for (int i = controller.layers.Length - 1; i >= 1; i--)
        {
            controller.RemoveLayer(i);
        }

        if (controller.layers.Length == 0)
        {
            controller.AddLayer("TemelGovde");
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

    private static Transform AltNesneBul(Transform kok, string arananAd)
    {
        if (kok == null || string.IsNullOrEmpty(arananAd)) return null;
        for (int i = 0; i < kok.childCount; i++)
        {
            Transform cocuk = kok.GetChild(i);
            if (string.Equals(cocuk.name, arananAd, StringComparison.Ordinal)) return cocuk;
            Transform bulunan = AltNesneBul(cocuk, arananAd);
            if (bulunan != null) return bulunan;
        }
        return null;
    }

    private static void AlanBagla(SerializedObject so, string alanAdi, UnityEngine.Object deger)
    {
        SerializedProperty prop = so.FindProperty(alanAdi);
        if (prop != null) prop.objectReferenceValue = deger;
    }
}
