using System;
using UnityEngine;

/// <summary>
/// Düşman ölümü veya Kırıntı Sandığı açılışında yere saçılan parlayan altın
/// Kader Kırıntısı kristali (Kirinti_Parca.fbx + altın parıltı parçacığı).
/// Kısa süre yerde zıplayıp döndükten sonra oyuncuya doğru çekilerek toplanır
/// ve havuza geri verilir.
/// </summary>
public class KirintiParcaEfekti : MonoBehaviour
{
    [Header("Hareket")]
    [SerializeField, Tooltip("Döndürülecek görsel model kökü.")]
    private Transform modelRoot;
    [SerializeField, Tooltip("Saçılma zıplama süresi (saniye).")]
    private float scatterDuration = 0.42f;
    [SerializeField, Tooltip("Yerde bekleme süresi (saniye).")]
    private float waitDuration = 0.28f;
    [SerializeField, Tooltip("Zıplama yüksekliği (birim).")]
    private float arcHeight = 0.75f;
    [SerializeField, Tooltip("Oyuncuya çekilme hızı (birim/saniye).")]
    private float magnetSpeed = 16f;
    [SerializeField, Tooltip("Dönme hızı (derece/saniye).")]
    private float spinSpeed = 240f;
    [SerializeField, Tooltip("Azami yaşam süresi (güvenlik, saniye).")]
    private float maxLifetime = 3.5f;

    private ParticleSystem[] pariltiSistemleri;
    private Action<KirintiParcaEfekti> tamamlandiCallback;
    private Transform target;
    private Vector3 startPos;
    private Vector3 landPos;
    private float elapsed;
    private float landY = 0.22f;
    private bool yerdeParladi;

    private void Awake()
    {
        pariltiSistemleri = GetComponentsInChildren<ParticleSystem>(true);
    }

    /// <summary>Saçılma hedef noktasını, çekileceği oyuncuyu ve isteğe bağlı havuz dönüşünü başlatır.</summary>
    public void Baslat(
        Vector3 dogumKonumu,
        Vector3 sacilmaYonu,
        float mesafe,
        Transform oyuncu,
        Action<KirintiParcaEfekti> tamamlandi = null)
    {
        startPos = dogumKonumu;
        Vector3 yatay = new Vector3(sacilmaYonu.x, 0f, sacilmaYonu.z);
        if (yatay.sqrMagnitude < 0.0001f) yatay = Vector3.forward;
        yatay.Normalize();

        landPos = new Vector3(
            dogumKonumu.x + yatay.x * mesafe,
            landY,
            dogumKonumu.z + yatay.z * mesafe);
        target = oyuncu;
        tamamlandiCallback = tamamlandi;
        elapsed = 0f;
        yerdeParladi = false;
        transform.position = startPos;

        if (pariltiSistemleri != null)
        {
            for (int i = 0; i < pariltiSistemleri.Length; i++)
            {
                if (pariltiSistemleri[i] == null) continue;
                pariltiSistemleri[i].Clear(true);
                pariltiSistemleri[i].Play(true);
            }
        }
    }

    private void Update()
    {
        if (GamePause.Paused) return;

        float dt = Time.deltaTime;
        elapsed += dt;

        if (elapsed >= maxLifetime)
        {
            Bitir();
            return;
        }

        Transform donen = modelRoot != null ? modelRoot : transform;
        donen.Rotate(Vector3.up, spinSpeed * dt, Space.World);

        // 1) Kısa parabolik saçılma zıplaması
        if (elapsed < scatterDuration)
        {
            float t = elapsed / Mathf.Max(0.01f, scatterDuration);
            Vector3 p = Vector3.Lerp(startPos, landPos, t);
            p.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
            transform.position = p;
            return;
        }

        // Yere değdiği anda hafif altın parıltı çıkar.
        if (!yerdeParladi)
        {
            yerdeParladi = true;
            if (VfxHavuzu.Instance != null)
            {
                VfxHavuzu.Instance.OynatKirintiParilti(landPos);
            }
        }

        // 2) Yerde hafif süzülerek bekleme
        float beklemeBit = scatterDuration + waitDuration;
        if (elapsed < beklemeBit)
        {
            float s = (elapsed - scatterDuration) * 8f;
            transform.position = landPos + Vector3.up * (Mathf.Sin(s) * 0.05f);
            return;
        }

        // 3) Oyuncuya doğru hızlanarak çekilme
        if (target == null)
        {
            Bitir();
            return;
        }

        Vector3 hedef = target.position + Vector3.up * 1.1f;
        Vector3 fark = hedef - transform.position;
        float dist = fark.magnitude;
        float step = magnetSpeed * dt;

        if (dist <= step + 0.35f)
        {
            if (VfxHavuzu.Instance != null)
            {
                VfxHavuzu.Instance.OynatKirintiHudUcus(hedef, 2);
            }
            AudioManager.Cal(SesId.KirintiToplama, hedef);
            Bitir();
            return;
        }

        transform.position += (fark / dist) * step;
    }

    private void Bitir()
    {
        if (pariltiSistemleri != null)
        {
            for (int i = 0; i < pariltiSistemleri.Length; i++)
            {
                if (pariltiSistemleri[i] != null)
                {
                    pariltiSistemleri[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        Action<KirintiParcaEfekti> geri = tamamlandiCallback;
        tamamlandiCallback = null;
        target = null;

        if (geri != null)
        {
            geri.Invoke(this);
            return;
        }

        Destroy(gameObject);
    }
}
