using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Assets/Prototip/Models/Bosslar altındaki boss FBX'lerinden AnimatorController üretir.
/// Boss modelinde her gömülü klip için aynı adlı bir durum açılır (varsayılan Idle); geçişler
/// koddan BossAnimasyonKoprusu tarafından CrossFade ile yapılır, bu yüzden parametre / geçiş yoktur.
/// Idle klibi olmayan FBX'ler (boss mermileri: tek "Don" klibi) tek durumlu döngü kontrolcüsü alır.
/// </summary>
public static class BossAnimatorKurucu
{
    public const string BossModelKlasoru = "Assets/Prototip/Models/Bosslar";
    private const string MenuYolu = "Zar Prototip/Görsel/Boss Animatörlerini Kur";

    [MenuItem(MenuYolu, false, 113)]
    public static void BossAnimatorleriniKur()
    {
        if (!AssetDatabase.IsValidFolder(BossModelKlasoru))
        {
            Debug.LogWarning("[Boss Animatör Kurucu] Klasör bulunamadı: " + BossModelKlasoru);
            return;
        }

        string[] guidler = AssetDatabase.FindAssets("t:Model", new[] { BossModelKlasoru });
        int kurulan = 0;
        for (int i = 0; i < guidler.Length; i++)
        {
            string fbxYolu = AssetDatabase.GUIDToAssetPath(guidler[i]);
            if (!fbxYolu.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
            if (KontrolcuKurVeyaGuncelle(fbxYolu) != null) kurulan++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[Boss Animatör Kurucu] " + kurulan + " boss / mermi Animator Controller oluşturuldu/güncellendi.");
    }

    /// <summary>FBX yanına &lt;ModelAdi&gt;.controller kurar ya da günceller (GUID korunur).</summary>
    public static AnimatorController KontrolcuKurVeyaGuncelle(string fbxYolu)
    {
        if (string.IsNullOrEmpty(fbxYolu)) return null;

        List<AnimationClip> klipler = FbxKlipleriniOku(fbxYolu);
        if (klipler.Count == 0)
        {
            Debug.LogWarning("[Boss Animatör Kurucu] Klibi olmayan FBX atlandı: " + fbxYolu);
            return null;
        }

        string controllerYolu = Path.ChangeExtension(fbxYolu, ".controller").Replace('\\', '/');
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerYolu);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerYolu);
        else KontrolcuyuTemizle(controller);

        AnimatorStateMachine makine = controller.layers[0].stateMachine;
        AnimatorState varsayilan = null;
        for (int i = 0; i < klipler.Count; i++)
        {
            AnimationClip klip = klipler[i];
            AnimatorState durum = makine.AddState(klip.name, new Vector3(260f + (i % 3) * 240f, 40f + (i / 3) * 80f, 0f));
            durum.motion = klip;
            durum.writeDefaultValues = true;
            // Idle varsa varsayılan odur; yoksa ilk klip.
            if (varsayilan == null || klip.name == "Idle") varsayilan = durum;
        }

        makine.defaultState = varsayilan;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static List<AnimationClip> FbxKlipleriniOku(string fbxYolu)
    {
        List<AnimationClip> sonuc = new List<AnimationClip>();
        HashSet<string> adlar = new HashSet<string>(StringComparer.Ordinal);
        UnityEngine.Object[] altVarliklar = AssetDatabase.LoadAllAssetsAtPath(fbxYolu);
        for (int i = 0; i < altVarliklar.Length; i++)
        {
            if (!(altVarliklar[i] is AnimationClip klip)) continue;
            if (klip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
            if (adlar.Add(klip.name)) sonuc.Add(klip);
        }

        return sonuc;
    }

    private static void KontrolcuyuTemizle(AnimatorController controller)
    {
        for (int i = controller.parameters.Length - 1; i >= 0; i--)
        {
            controller.RemoveParameter(i);
        }

        if (controller.layers.Length == 0) controller.AddLayer("Base Layer");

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
