#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Fragman çekimleri için Elçi'yi doğal biçimde otomatik oynatan editör-özel bot.
/// Oyuncuyu ölümsüz yapar, en yakın canlı düşman çevresinde 3-5 birim yarıçapta
/// yumuşakça yörünge çizer, duvar ve NavMesh dışına çıkmaz, nişan alıp düzenli
/// zar atar, arada zar geri çağırır ve düşman yakınken kaçınma (dash) yapar.
/// </summary>
public class FragmanBot : MonoBehaviour
{
    private const float MinYorungeMesafe = 3.0f;
    private const float IdealYorungeMesafe = 4.0f;
    private const float MaxYorungeMesafe = 5.0f;
    private const float HareketYumusaklikHizi = 4.8f;
    private const float NisanDonusHizi = 380f;
    private const float DuvarKontrolMesafesi = 1.55f;

    private static readonly float[] AdayAcilar = { 0f, 30f, -30f, 60f, -60f, 95f, -95f, 135f, -135f, 180f };
    private readonly RaycastHit[] duvarHitTamponu = new RaycastHit[12];

    private PlayerController oyuncu;
    private DiceManager zarYonetici;
    private Camera anaKamera;

    private bool aktif;
    private bool oncekiOlumsuzluk;
    private bool olumsuzlukDegistirildi;

    private Vector3 mevcutHareketYonu = Vector3.zero;
    private Vector3 mevcutNisanYonu = Vector3.forward;
    private float yorungeIsareti = 1f;
    private float yorungeYonSayac;
    private float atisSayac;
    private float geriCagirSayac;
    private float dashSayac;
    private float bosElSayac;

    /// <summary>Fragman botu şu anda çalışıyor mu?</summary>
    public bool Aktif => aktif;

    /// <summary>Botu açar veya kapatır; kapatırken tüm geçici bayrakları eski hâline döndürür.</summary>
    public void Ayarla(bool acik)
    {
        if (aktif == acik) return;

        aktif = acik;
        if (aktif)
        {
            ReferanslariCoz();
            oncekiOlumsuzluk = PlayerHealth.DebugInvulnerable;
            PlayerHealth.DebugInvulnerable = true;
            olumsuzlukDegistirildi = true;
            FragmanModu.KritikKomboArtisiAktif = true;

            mevcutHareketYonu = Vector3.zero;
            mevcutNisanYonu = oyuncu != null ? oyuncu.transform.forward : Vector3.forward;
            mevcutNisanYonu.y = 0f;
            if (mevcutNisanYonu.sqrMagnitude < 0.001f) mevcutNisanYonu = Vector3.forward;
            mevcutNisanYonu.Normalize();

            yorungeIsareti = Random.value < 0.5f ? 1f : -1f;
            yorungeYonSayac = Random.Range(2.4f, 4.2f);
            atisSayac = 0.25f;
            geriCagirSayac = Random.Range(3.2f, 5.0f);
            dashSayac = Random.Range(1.8f, 2.8f);
            bosElSayac = 0f;
        }
        else
        {
            DurumuTemizle();
        }
    }

    private void OnDisable()
    {
        if (aktif)
        {
            aktif = false;
            DurumuTemizle();
        }
    }

    private void OnDestroy()
    {
        if (aktif || olumsuzlukDegistirildi)
        {
            aktif = false;
            DurumuTemizle();
        }
    }

    private void DurumuTemizle()
    {
        if (olumsuzlukDegistirildi)
        {
            PlayerHealth.DebugInvulnerable = oncekiOlumsuzluk;
            olumsuzlukDegistirildi = false;
        }

        FragmanModu.Sifirla();
        mevcutHareketYonu = Vector3.zero;
    }

    private void Update()
    {
        if (!aktif || GamePause.Paused) return;

        ReferanslariCoz();
        if (oyuncu == null || !oyuncu.isActiveAndEnabled) return;

        // Bot açıkken ölümsüzlük ve yüksek kritik/kombo bayrağı sürekli güvence altında tutulur.
        PlayerHealth.DebugInvulnerable = true;
        FragmanModu.KritikKomboArtisiAktif = true;

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        EnemyHealth hedef = EnYakinCanliDusmaniBul(oyuncu.transform.position);
        if (hedef == null)
        {
            // Canlı düşman yoksa hareket yumuşakça sıfırlanır.
            mevcutHareketYonu = Vector3.Lerp(mevcutHareketYonu, Vector3.zero, 1f - Mathf.Exp(-7f * dt));
            FragmanModu.HareketGirdisi = mevcutHareketYonu.sqrMagnitude > 0.01f
                ? DunyaYonunuKameraGirdisineCevir(mevcutHareketYonu)
                : Vector2.zero;
            FragmanModu.NisanYonu = mevcutNisanYonu;
            return;
        }

        Vector3 oyuncuKonum = oyuncu.transform.position;
        Vector3 dusmanaVektor = hedef.transform.position - oyuncuKonum;
        dusmanaVektor.y = 0f;
        float mesafe = dusmanaVektor.magnitude;
        Vector3 dusmanYonu = mesafe > 0.001f ? dusmanaVektor / mesafe : mevcutNisanYonu;

        // 1) Nişan yönünü düşmana doğru yumuşakça çevir.
        mevcutNisanYonu = Vector3.RotateTowards(
            mevcutNisanYonu,
            dusmanYonu,
            NisanDonusHizi * Mathf.Deg2Rad * dt,
            0f);
        mevcutNisanYonu.y = 0f;
        if (mevcutNisanYonu.sqrMagnitude > 0.0001f) mevcutNisanYonu.Normalize();
        FragmanModu.NisanYonu = mevcutNisanYonu;

        // 2) Yörünge yönünü doğal aralıklarla değiştir.
        yorungeYonSayac -= dt;
        if (yorungeYonSayac <= 0f)
        {
            yorungeIsareti = -yorungeIsareti;
            yorungeYonSayac = Random.Range(2.5f, 4.6f);
        }

        // 3) 3-5 birim yarıçapta dolaşma + yaklaşma/uzaklaşma ağırlıkları.
        float radyalAgirlik;
        if (mesafe > MaxYorungeMesafe)
        {
            radyalAgirlik = Mathf.Clamp01((mesafe - IdealYorungeMesafe) / 3.5f);
        }
        else if (mesafe < MinYorungeMesafe)
        {
            radyalAgirlik = -Mathf.Clamp((MinYorungeMesafe - mesafe) / 1.8f + 0.35f, 0.35f, 1f);
        }
        else
        {
            radyalAgirlik = (mesafe - IdealYorungeMesafe) * 0.45f;
        }

        Vector3 teget = new Vector3(-dusmanYonu.z, 0f, dusmanYonu.x) * yorungeIsareti;
        float tegetAgirlik = mesafe > MaxYorungeMesafe + 3.5f ? 0.35f : 0.90f;

        Vector3 hedefYon = dusmanYonu * radyalAgirlik + teget * tegetAgirlik;
        hedefYon.y = 0f;
        if (hedefYon.sqrMagnitude < 0.001f) hedefYon = teget;
        hedefYon.Normalize();

        // Duvar veya NavMesh sınırı varsa önce teğet yönünü tersine çevirmeyi dene.
        if (!YonGuvenliMi(oyuncuKonum, hedefYon, DuvarKontrolMesafesi))
        {
            Vector3 tersTeget = -teget;
            Vector3 alternatif = (dusmanYonu * radyalAgirlik + tersTeget * tegetAgirlik).normalized;
            if (YonGuvenliMi(oyuncuKonum, alternatif, DuvarKontrolMesafesi))
            {
                yorungeIsareti = -yorungeIsareti;
                yorungeYonSayac = Random.Range(2.0f, 3.8f);
                hedefYon = alternatif;
            }
            else
            {
                hedefYon = EnYakinGuvenliYonuBul(oyuncuKonum, hedefYon, DuvarKontrolMesafesi);
            }
        }

        // Ani dönüş yerine üstel yumuşatma ile akıcı yön değişimi.
        float karisim = 1f - Mathf.Exp(-HareketYumusaklikHizi * dt);
        if (mevcutHareketYonu.sqrMagnitude < 0.01f)
        {
            mevcutHareketYonu = Vector3.Lerp(mevcutHareketYonu, hedefYon, karisim);
        }
        else
        {
            mevcutHareketYonu = Vector3.Slerp(mevcutHareketYonu.normalized, hedefYon, karisim);
        }

        FragmanModu.HareketGirdisi = DunyaYonunuKameraGirdisineCevir(mevcutHareketYonu);

        // 4) Zar atma ve arada zar geri çağırma.
        ZarAtisVeGeriCagirmaGuncelle(dt, mesafe, dusmanYonu);

        // 5) Düşman yakınken veya saldırı hazırlığındayken arada kaçınma (dash).
        DashGuncelle(dt, oyuncuKonum, mesafe, hedef);
    }

    private void ZarAtisVeGeriCagirmaGuncelle(float dt, float mesafe, Vector3 dusmanYonu)
    {
        if (zarYonetici == null) return;

        atisSayac -= dt;
        float menzil = zarYonetici.Range;
        float nisanAcisi = Vector3.Angle(mevcutNisanYonu, dusmanYonu);

        if (atisSayac <= 0f && zarYonetici.CanThrow && mesafe <= menzil * 0.96f && nisanAcisi < 24f)
        {
            if (zarYonetici.ThrowOne())
            {
                atisSayac = Random.Range(0.36f, 0.56f);
            }
        }

        // Elde hiç zar kalmadığında uzun süre beklememek için sayacı izle.
        if (!zarYonetici.CanThrow) bosElSayac += dt;
        else bosElSayac = 0f;

        geriCagirSayac -= dt;
        if (geriCagirSayac <= 0f || bosElSayac >= 2.1f)
        {
            bool cagrildi = UcanZariGeriCagir();
            if (cagrildi)
            {
                geriCagirSayac = Random.Range(3.2f, 5.2f);
                bosElSayac = 0f;
            }
            else if (geriCagirSayac <= 0f)
            {
                geriCagirSayac = 1.2f;
            }
        }
    }

    private bool UcanZariGeriCagir()
    {
        if (zarYonetici == null) return false;
        IReadOnlyList<Dice> zarlar = zarYonetici.ActiveDice;
        if (zarlar == null) return false;

        for (int i = 0; i < zarlar.Count; i++)
        {
            Dice z = zarlar[i];
            if (z != null && z.FragmanGeriCagir())
            {
                return true;
            }
        }

        return false;
    }

    private void DashGuncelle(float dt, Vector3 oyuncuKonum, float mesafe, EnemyHealth hedef)
    {
        dashSayac -= dt;
        if (dashSayac > 0f) return;
        if (!oyuncu.DashReady) return;

        bool tehlikeYakin = mesafe <= 6.2f || (hedef.IsTelegraphing && mesafe <= 8.5f);
        if (!tehlikeYakin) return;

        Vector3 dashYonu = mevcutHareketYonu.sqrMagnitude > 0.04f ? mevcutHareketYonu.normalized : mevcutNisanYonu;
        if (!YonGuvenliMi(oyuncuKonum, dashYonu, 2.6f))
        {
            dashSayac = 0.6f;
            return;
        }

        FragmanModu.DashIste();
        dashSayac = Random.Range(2.2f, 3.4f);
    }

    private Vector2 DunyaYonunuKameraGirdisineCevir(Vector3 dunyaYonu)
    {
        Vector3 ileri = Vector3.forward;
        Vector3 sag = Vector3.right;

        Camera cam = KameraCoz();
        if (cam != null)
        {
            ileri = cam.transform.forward;
            ileri.y = 0f;
            sag = cam.transform.right;
            sag.y = 0f;
            if (ileri.sqrMagnitude > 0.0001f) ileri.Normalize();
            else ileri = Vector3.forward;
            if (sag.sqrMagnitude > 0.0001f) sag.Normalize();
            else sag = Vector3.right;
        }

        // PlayerController.ToCameraSpace(input) = ileri * input.y + sag * input.x
        Vector2 girdi = new Vector2(Vector3.Dot(dunyaYonu, sag), Vector3.Dot(dunyaYonu, ileri));
        if (girdi.sqrMagnitude > 1f) girdi.Normalize();
        return girdi;
    }

    private bool YonGuvenliMi(Vector3 baslangic, Vector3 yon, float mesafe)
    {
        if (yon.sqrMagnitude < 0.001f) return false;
        Vector3 norm = yon.normalized;
        Vector3 hedef = baslangic + norm * mesafe;

        // 1) NavMesh üzerinde düz geçiş ve hedef noktası kontrolü.
        if (NavMesh.SamplePosition(baslangic, out NavMeshHit basHit, 1.5f, NavMesh.AllAreas))
        {
            Vector3 navHedef = basHit.position + norm * mesafe;
            if (NavMesh.Raycast(basHit.position, navHedef, out _, NavMesh.AllAreas))
            {
                return false;
            }
            if (!NavMesh.SamplePosition(navHedef, out NavMeshHit sonHit, 0.75f, NavMesh.AllAreas))
            {
                return false;
            }
            if ((new Vector2(sonHit.position.x - navHedef.x, sonHit.position.z - navHedef.z)).sqrMagnitude > 0.64f)
            {
                return false;
            }
        }

        // 2) Gövde hizasında duvar/sütun fizik ışın kontrolü (oyuncu ve düşman çarpıştırıcıları atlanır).
        Vector3 isinBas = baslangic + Vector3.up * 0.75f;
        int carpisma = Physics.RaycastNonAlloc(
            isinBas, norm, duvarHitTamponu, mesafe, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < carpisma; i++)
        {
            Collider c = duvarHitTamponu[i].collider;
            if (c == null) continue;
            if (oyuncu != null && c.transform.IsChildOf(oyuncu.transform)) continue;
            if (c.GetComponentInParent<EnemyHealth>() != null) continue;
            return false;
        }

        return true;
    }

    private Vector3 EnYakinGuvenliYonuBul(Vector3 baslangic, Vector3 istenenYon, float mesafe)
    {
        for (int i = 0; i < AdayAcilar.Length; i++)
        {
            Vector3 aday = Quaternion.Euler(0f, AdayAcilar[i], 0f) * istenenYon;
            aday.y = 0f;
            if (aday.sqrMagnitude < 0.001f) continue;
            aday.Normalize();
            if (YonGuvenliMi(baslangic, aday, mesafe)) return aday;
        }

        // Hiçbir yön tam açık değilse NavMesh üzerindeki en yakın güvenli noktaya dön.
        if (NavMesh.SamplePosition(baslangic, out NavMeshHit navHit, 3f, NavMesh.AllAreas))
        {
            Vector3 geri = navHit.position - baslangic;
            geri.y = 0f;
            if (geri.sqrMagnitude > 0.01f) return geri.normalized;
        }

        return Vector3.zero;
    }

    private static EnemyHealth EnYakinCanliDusmaniBul(Vector3 konum)
    {
        EnemyHealth enYakin = null;
        float enIyiKare = float.MaxValue;

        for (int i = 0; i < EnemyHealth.All.Count; i++)
        {
            EnemyHealth e = EnemyHealth.All[i];
            if (e == null || !e.IsAlive) continue;

            Vector3 fark = e.transform.position - konum;
            fark.y = 0f;
            float kare = fark.sqrMagnitude;
            if (kare < enIyiKare)
            {
                enIyiKare = kare;
                enYakin = e;
            }
        }

        return enYakin;
    }

    private void ReferanslariCoz()
    {
        if (oyuncu == null) oyuncu = FindFirstObjectByType<PlayerController>();
        if (zarYonetici == null) zarYonetici = DiceManager.Instance != null ? DiceManager.Instance : FindFirstObjectByType<DiceManager>();
    }

    private Camera KameraCoz()
    {
        if (anaKamera == null || !anaKamera.isActiveAndEnabled)
        {
            IsometricCamera iso = FindFirstObjectByType<IsometricCamera>();
            anaKamera = iso != null && iso.Cam != null ? iso.Cam : Camera.main;
        }
        return anaKamera;
    }
}
#endif
