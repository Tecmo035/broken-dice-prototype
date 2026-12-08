#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

/// <summary>
/// <see cref="FragmanKayit"/> için editör derlemesinde çalışan Unity Recorder köprüsü.
/// <c>UnityEditor.Recorder</c> API'sini kullanarak 1920x1080, 60 fps, H.264 MP4
/// (Game View kaynağı, ses kapalı) klip kaydı başlatır ve durdurur.
/// </summary>
[InitializeOnLoad]
public static class FragmanKayitEditor
{
    private static RecorderController kayitDenetleyici;
    private static RecorderControllerSettings denetleyiciAyarlari;
    private static MovieRecorderSettings filmAyarlari;

    static FragmanKayitEditor()
    {
        KancalariBagla();
        EditorApplication.playModeStateChanged -= PlayModuDegisti;
        EditorApplication.playModeStateChanged += PlayModuDegisti;
    }

    private static void KancalariBagla()
    {
        FragmanKayit.KlipBaslatKancasi = KlipBaslatIc;
        FragmanKayit.KlipDurdurKancasi = KlipDurdurIc;
        FragmanKayit.KayitSuruyorKancasi = KayitSuruyorIc;
    }

    private static bool KayitSuruyorIc()
    {
        return kayitDenetleyici != null && kayitDenetleyici.IsRecording();
    }

    private static bool KlipBaslatIc(string dosyaAdiUzantisiz, string klasor)
    {
        if (KayitSuruyorIc())
        {
            Debug.LogWarning("[FragmanKayit] Zaten süren bir kayıt var; önce durduruluyor.");
            KlipDurdurIc();
        }

        try
        {
            Directory.CreateDirectory(klasor);

            denetleyiciAyarlari = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            filmAyarlari = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            filmAyarlari.name = "Fragman_MP4_Kayit";
            filmAyarlari.Enabled = true;

            // Uzantı (.mp4) Recorder tarafından otomatik eklenir.
            filmAyarlari.OutputFile = Path.Combine(klasor, dosyaAdiUzantisiz).Replace('\\', '/');

            // H.264 MP4 yüksek kalite kodlama.
            filmAyarlari.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };

            // Game View kaynağı, 1920x1080 sabit çıkış.
            filmAyarlari.ImageInputSettings = new GameViewInputSettings
            {
                OutputWidth = 1920,
                OutputHeight = 1080
            };

            // Fragman kliplerinde ses kaydı kapalı.
            filmAyarlari.AudioInputSettings.PreserveAudio = false;

            denetleyiciAyarlari.AddRecorderSettings(filmAyarlari);
            denetleyiciAyarlari.SetRecordModeToManual();
            denetleyiciAyarlari.FrameRate = 60.0f;
            denetleyiciAyarlari.CapFrameRate = true;

            kayitDenetleyici = new RecorderController(denetleyiciAyarlari);
            kayitDenetleyici.PrepareRecording();
            bool basladi = kayitDenetleyici.StartRecording();

            if (!basladi)
            {
                Debug.LogError("[FragmanKayit] Unity Recorder başlatılamadı.");
                KaynaklariTemizle();
                return false;
            }

            Debug.Log("[FragmanKayit] MP4 kayıt başladı (1920x1080 @ 60 fps): " + filmAyarlari.OutputFile + ".mp4");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("[FragmanKayit] MP4 kayıt başlatma hatası: " + ex.Message);
            KaynaklariTemizle();
            return false;
        }
    }

    private static bool KlipDurdurIc()
    {
        bool durduruldu = false;
        try
        {
            if (kayitDenetleyici != null && kayitDenetleyici.IsRecording())
            {
                kayitDenetleyici.StopRecording();
                durduruldu = true;
                Debug.Log("[FragmanKayit] MP4 kayıt durduruldu.");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError("[FragmanKayit] MP4 kayıt durdurma hatası: " + ex.Message);
        }
        finally
        {
            KaynaklariTemizle();
        }

        return durduruldu;
    }

    private static void KaynaklariTemizle()
    {
        kayitDenetleyici = null;

        if (filmAyarlari != null)
        {
            UnityEngine.Object.DestroyImmediate(filmAyarlari);
            filmAyarlari = null;
        }

        if (denetleyiciAyarlari != null)
        {
            UnityEngine.Object.DestroyImmediate(denetleyiciAyarlari);
            denetleyiciAyarlari = null;
        }
    }

    private static void PlayModuDegisti(PlayModeStateChange durum)
    {
        if (durum == PlayModeStateChange.ExitingPlayMode && KayitSuruyorIc())
        {
            KlipDurdurIc();
        }
    }
}
#endif
