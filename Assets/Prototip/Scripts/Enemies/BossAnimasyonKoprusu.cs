using TMPro;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// BossEnemy evrelerini (yaklaşma, hücum hazırlığı, hücum, sersemleme, patlama / yelpaze / çağırma
/// hazırlıkları, kaçış) boss modelinin Animator durumlarına CrossFade ile çeviren köprü.
/// Tek seferlik klipler: Saldiri_Atis (saldırı çıkışı), Hit (hasar), Faz_Gecisi (ikinci faz).
/// Faz_Gecisi sırasında "Faz1_" önekli model parçaları gizlenip "Faz2_" önekliler açılır
/// (Sahte Peygamber'in kırık hale / yırtık cüppe görünümü). Hazırlıklarda göz / çekirdek
/// emisyonu MaterialPropertyBlock ile nabız atar. Davranışa dokunmaz; yalnızca okur.
/// </summary>
[RequireComponent(typeof(BossEnemy))]
public class BossAnimasyonKoprusu : MonoBehaviour
{
    [Header("Referanslar")]
    [SerializeField, Tooltip("Boss modelindeki Animator; boşsa Awake'te çocuklarda aranır.")]
    private Animator animator;

    [Header("Geçişler")]
    [SerializeField, Tooltip("Evre durumları arasındaki CrossFade süresi (saniye).")]
    private float gecisSuresi = 0.12f;
    [SerializeField, Tooltip("Walk durumunun açılması için gereken yatay hız eşiği (birim/sn).")]
    private float yurumeHizEsigi = 0.2f;

    [Header("Faz 2 Görseli")]
    [SerializeField, Tooltip("Faz_Gecisi başladıktan kaç saniye sonra Faz1_ parçaları Faz2_ ile değişir.")]
    private float fazDegisimAni = 0.67f;

    [Header("Göz / Çekirdek Emisyonu")]
    [SerializeField, Tooltip("Hazırlık evrelerinde taban _EmissionStrength çarpanı.")]
    private float hazirlikEmisyonCarpani = 2.6f;
    [SerializeField, Tooltip("Hazırlık emisyon nabız hızı (rad/sn).")]
    private float hazirlikNabizHizi = 12f;
    [SerializeField, Range(0f, 0.5f), Tooltip("Hazırlık emisyon nabız genliği.")]
    private float hazirlikNabizGenligi = 0.25f;
    [SerializeField, Tooltip("İkinci fazda kalıcı emisyon çarpanı (öfke parıltısı).")]
    private float faz2EmisyonCarpani = 1.35f;
    [SerializeField, Tooltip("Ölümde emisyonun sönme süresi (saniye).")]
    private float olumSonmeSuresi = 0.8f;

    // Durum adları (Blender klipler.json ile aynı)
    private const string DurumIdle = "Idle";
    private const string DurumWalk = "Walk";
    private const string DurumHazirlikHucum = "Hazirlik_Hucum";
    private const string DurumHucum = "Hucum";
    private const string DurumHazirlikPatlama = "Hazirlik_Patlama";
    private const string DurumHazirlikYayilim = "Hazirlik_Yayilim";
    private const string DurumHazirlikCagirma = "Hazirlik_Cagirma";
    private const string DurumSaldiriAtis = "Saldiri_Atis";
    private const string DurumSersemleme = "Sersemleme";
    private const string DurumFazGecisi = "Faz_Gecisi";
    private const string DurumKacis = "Kacis";
    private const string DurumHit = "Hit";
    private const string DurumDeath = "Death";

    private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");

    private BossEnemy boss;
    private EnemyHealth can;
    private NavMeshAgent ajan;

    // Eksik klipler için yedeklerle çözülmüş durum karmaları (Awake'te bir kez)
    private int hIdle, hWalk, hHazirlikHucum, hHucum, hHazirlikPatlama, hHazirlikYayilim, hHazirlikCagirma;
    private int hSaldiriAtis, hSersemleme, hFazGecisi, hKacis, hHit, hDeath;
    private bool saldiriAtisVar, fazGecisiVar, hitVar, deathVar;

    private GameObject[] faz1Parcalari;
    private GameObject[] faz2Parcalari;
    private bool faz2Gorunur;
    private float fazDegisimSayaci = -1f;

    private Renderer[] modelRendererlari;
    private float[] tabanEmisyonSiddetleri;
    private MaterialPropertyBlock emisyonBlogu;

    private int aktifDurum;
    private int tekSeferlikDurum;
    private float tekSeferlikKalan;
    private Vector3 oncekiKonum;
    private float hazirlikGecenSure;
    private float olumGecenSure;
    private float sonEmisyonCarpani = -1f;
    private bool oldu;
    private bool animasyonDuraklatildi;

    private void Awake()
    {
        boss = GetComponent<BossEnemy>();
        can = GetComponent<EnemyHealth>();
        ajan = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);

        DurumlariCoz();
        FazParcalariniTopla();
        RendererlariOnbellekle();
        Faz2GorselineGec(false);
        oncekiKonum = transform.position;
    }

    private void OnEnable()
    {
        if (boss != null)
        {
            boss.OnAttackFired += SaldiriCikti;
            boss.OnPhase2Started += Faz2Basladi;
        }

        if (can != null)
        {
            can.OnDamaged += HasarAlindi;
            can.OnDeath += OlumGerceklesti;
        }
    }

    private void OnDisable()
    {
        if (boss != null)
        {
            boss.OnAttackFired -= SaldiriCikti;
            boss.OnPhase2Started -= Faz2Basladi;
        }

        if (can != null)
        {
            can.OnDamaged -= HasarAlindi;
            can.OnDeath -= OlumGerceklesti;
        }
    }

    private void Update()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        // Oyun duraklatıldığında Animator donar.
        if (GamePause.Paused)
        {
            if (!animasyonDuraklatildi)
            {
                animator.speed = 0f;
                animasyonDuraklatildi = true;
            }
            return;
        }

        if (animasyonDuraklatildi)
        {
            animator.speed = 1f;
            animasyonDuraklatildi = false;
        }

        float dt = Time.deltaTime;

        // Faz görsel değişimi animasyondan bağımsız sayılır (hazırlık Faz_Gecisi'ni kesse de olur).
        if (fazDegisimSayaci >= 0f)
        {
            fazDegisimSayaci -= dt;
            if (fazDegisimSayaci < 0f) Faz2GorselineGec(true);
        }

        if (oldu)
        {
            OlumEmisyonunuSondur(dt);
            return;
        }

        if (can != null && !can.IsAlive)
        {
            OlumGerceklesti(can);
            return;
        }

        int evreDurumu = EvreDurumu(dt, out bool hazirlik, out bool kesinEvre);

        // Tek seferlik klip yalnızca Idle/Walk üstünde sürer; hazırlık, hücum, sersemleme ve kaçış
        // her zaman okunur kalsın diye tek seferlik klibi keser.
        if (tekSeferlikKalan > 0f)
        {
            tekSeferlikKalan -= dt;
            if (kesinEvre) tekSeferlikKalan = 0f;
        }

        int hedef = tekSeferlikKalan > 0f ? tekSeferlikDurum : evreDurumu;
        if (hedef != aktifDurum) DurumaGec(hedef, gecisSuresi);

        // Emisyon: hazırlıkta nabız, ikinci fazda hafif kalıcı parıltı.
        float taban = faz2Gorunur || (boss != null && boss.IsEnraged) ? faz2EmisyonCarpani : 1f;
        if (hazirlik)
        {
            hazirlikGecenSure += dt;
            float nabiz = 1f + Mathf.Sin(hazirlikGecenSure * hazirlikNabizHizi) * hazirlikNabizGenligi;
            EmisyonCarpaniUygula(hazirlikEmisyonCarpani * nabiz * taban);
        }
        else
        {
            hazirlikGecenSure = 0f;
            EmisyonCarpaniUygula(taban);
        }
    }

    /// <summary>Boss evresine karşılık gelen durum; hazırlık ve "kesin" (tek seferlik klibi kesen) evre bilgisi.</summary>
    private int EvreDurumu(float dt, out bool hazirlik, out bool kesinEvre)
    {
        hazirlik = false;
        kesinEvre = true;

        BossEnemy.Phase evre = boss != null ? boss.CurrentPhase : BossEnemy.Phase.Approach;
        switch (evre)
        {
            case BossEnemy.Phase.ChargeTelegraph:
                hazirlik = true;
                return hHazirlikHucum;
            case BossEnemy.Phase.Charging:
                return hHucum;
            case BossEnemy.Phase.Stunned:
            case BossEnemy.Phase.EscapeStunned:
                return hSersemleme;
            case BossEnemy.Phase.BurstTelegraph:
                hazirlik = true;
                return hHazirlikPatlama;
            case BossEnemy.Phase.SpreadTelegraph:
                hazirlik = true;
                return hHazirlikYayilim;
            case BossEnemy.Phase.SummonTelegraph:
                hazirlik = true;
                return hHazirlikCagirma;
            case BossEnemy.Phase.Fleeing:
                return hKacis;
        }

        // Yaklaşma / toparlanma: harekete göre Idle ya da Walk.
        kesinEvre = false;
        return YuruyorMu(dt) ? hWalk : hIdle;
    }

    private bool YuruyorMu(float dt)
    {
        float yatayHizKare;
        if (ajan != null && ajan.enabled && ajan.isOnNavMesh)
        {
            Vector3 v = ajan.velocity;
            yatayHizKare = v.x * v.x + v.z * v.z;
        }
        else if (dt > 0.0001f)
        {
            Vector3 fark = transform.position - oncekiKonum;
            fark.y = 0f;
            yatayHizKare = fark.sqrMagnitude / (dt * dt);
        }
        else
        {
            yatayHizKare = 0f;
        }

        oncekiKonum = transform.position;
        return yatayHizKare > yurumeHizEsigi * yurumeHizEsigi;
    }

    private void SaldiriCikti(BossEnemy _)
    {
        if (oldu || !saldiriAtisVar) return;
        TekSeferlikBaslat(hSaldiriAtis, DurumSaldiriAtis, 0.05f);
    }

    private void Faz2Basladi(BossEnemy _)
    {
        if (oldu) return;

        // Görsel değişim, klip olmasa da gerçekleşir.
        if (faz1Parcalari.Length > 0 || faz2Parcalari.Length > 0) fazDegisimSayaci = fazDegisimAni;
        if (fazGecisiVar) TekSeferlikBaslat(hFazGecisi, DurumFazGecisi, 0.08f);
    }

    private void HasarAlindi(int _)
    {
        if (oldu || !hitVar) return;

        // Hazırlık / hücum / sersemleme pozu bozulmaz; Faz_Gecisi de kesilmez.
        if (boss != null)
        {
            BossEnemy.Phase evre = boss.CurrentPhase;
            if (evre != BossEnemy.Phase.Approach && evre != BossEnemy.Phase.Recover) return;
        }

        if (tekSeferlikKalan > 0f && tekSeferlikDurum == hFazGecisi) return;
        TekSeferlikBaslat(hHit, DurumHit, 0.04f);
    }

    private void OlumGerceklesti(EnemyHealth _)
    {
        if (oldu) return;
        oldu = true;
        olumGecenSure = 0f;
        tekSeferlikKalan = 0f;

        // Ölüm animasyonunda parçalar zeminin altına inmesin (bir kez eklenir).
        Transform zeminModeli = transform.Find("Model");
        if (zeminModeli != null && modelRendererlari != null && GetComponent<OlumZeminKorumasi>() == null)
            gameObject.AddComponent<OlumZeminKorumasi>().Kur(zeminModeli, modelRendererlari);

        if (animator == null) return;
        animator.speed = 1f;
        animasyonDuraklatildi = false;
        if (deathVar) DurumaGec(hDeath, 0.06f);
    }

    private void TekSeferlikBaslat(int durum, string ad, float gecis)
    {
        tekSeferlikDurum = durum;
        tekSeferlikKalan = Mathf.Max(0.1f, KlipSuresi(ad) - gecis);
        // Aynı klip art arda gelse de baştan oynar (DurumaGec zaman ofseti 0 verir).
        DurumaGec(durum, gecis);
    }

    private void DurumaGec(int durum, float sure)
    {
        if (animator == null || durum == 0) return;
        aktifDurum = durum;
        animator.CrossFadeInFixedTime(durum, sure, 0, 0f);
    }

    private float KlipSuresi(string ad)
    {
        RuntimeAnimatorController rac = animator != null ? animator.runtimeAnimatorController : null;
        if (rac == null) return 0.5f;

        AnimationClip[] klipler = rac.animationClips;
        for (int i = 0; i < klipler.Length; i++)
        {
            if (klipler[i] != null && klipler[i].name == ad) return klipler[i].length;
        }

        return 0.5f;
    }

    /// <summary>Durum adlarını karmaya çevirir; modelde olmayan klip için en yakın yedeği seçer.</summary>
    private void DurumlariCoz()
    {
        hIdle = Durum(DurumIdle, 0);
        hWalk = Durum(DurumWalk, hIdle);
        hHazirlikPatlama = Durum(DurumHazirlikPatlama, hIdle);
        hHazirlikHucum = Durum(DurumHazirlikHucum, hHazirlikPatlama);
        hHucum = Durum(DurumHucum, hWalk);
        hHazirlikYayilim = Durum(DurumHazirlikYayilim, hHazirlikPatlama);
        hHazirlikCagirma = Durum(DurumHazirlikCagirma, hHazirlikPatlama);
        hSersemleme = Durum(DurumSersemleme, hIdle);
        hKacis = Durum(DurumKacis, hWalk);

        hSaldiriAtis = Durum(DurumSaldiriAtis, 0);
        hFazGecisi = Durum(DurumFazGecisi, 0);
        hHit = Durum(DurumHit, 0);
        hDeath = Durum(DurumDeath, 0);
        saldiriAtisVar = hSaldiriAtis != 0;
        fazGecisiVar = hFazGecisi != 0;
        hitVar = hHit != 0;
        deathVar = hDeath != 0;
    }

    private int Durum(string ad, int yedek)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return yedek;
        int h = Animator.StringToHash(ad);
        return animator.HasState(0, h) ? h : yedek;
    }

    private void FazParcalariniTopla()
    {
        Transform model = transform.Find("Model");
        Transform[] hepsi = (model != null ? model : transform).GetComponentsInChildren<Transform>(true);

        int f1 = 0, f2 = 0;
        for (int i = 0; i < hepsi.Length; i++)
        {
            string ad = hepsi[i].name;
            if (ad.StartsWith("Faz1_", System.StringComparison.Ordinal)) f1++;
            else if (ad.StartsWith("Faz2_", System.StringComparison.Ordinal)) f2++;
        }

        faz1Parcalari = new GameObject[f1];
        faz2Parcalari = new GameObject[f2];
        f1 = 0;
        f2 = 0;
        for (int i = 0; i < hepsi.Length; i++)
        {
            string ad = hepsi[i].name;
            if (ad.StartsWith("Faz1_", System.StringComparison.Ordinal)) faz1Parcalari[f1++] = hepsi[i].gameObject;
            else if (ad.StartsWith("Faz2_", System.StringComparison.Ordinal)) faz2Parcalari[f2++] = hepsi[i].gameObject;
        }
    }

    private void Faz2GorselineGec(bool faz2)
    {
        faz2Gorunur = faz2;
        for (int i = 0; i < faz1Parcalari.Length; i++)
        {
            if (faz1Parcalari[i] != null) faz1Parcalari[i].SetActive(!faz2);
        }

        for (int i = 0; i < faz2Parcalari.Length; i++)
        {
            if (faz2Parcalari[i] != null) faz2Parcalari[i].SetActive(faz2);
        }
    }

    private void OlumEmisyonunuSondur(float dt)
    {
        if (olumGecenSure >= olumSonmeSuresi) return;
        olumGecenSure += dt;
        float t = olumSonmeSuresi > 0.001f ? Mathf.Clamp01(olumGecenSure / olumSonmeSuresi) : 1f;
        EmisyonCarpaniUygula(Mathf.Lerp(1f, 0f, t));
    }

    private void RendererlariOnbellekle()
    {
        Transform model = transform.Find("Model");
        Renderer[] ham = model != null
            ? model.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);

        int adet = 0;
        for (int i = 0; i < ham.Length; i++)
        {
            if (ModelRendereriMi(ham[i])) adet++;
        }

        modelRendererlari = new Renderer[adet];
        tabanEmisyonSiddetleri = new float[adet];
        int indeks = 0;
        for (int i = 0; i < ham.Length; i++)
        {
            if (!ModelRendereriMi(ham[i])) continue;
            Renderer r = ham[i];
            modelRendererlari[indeks] = r;
            Material mat = r.sharedMaterial;
            tabanEmisyonSiddetleri[indeks] = (mat != null && mat.HasProperty(EmissionStrengthId))
                ? mat.GetFloat(EmissionStrengthId)
                : 2.4f;
            indeks++;
        }

        emisyonBlogu = new MaterialPropertyBlock();
    }

    private static bool ModelRendereriMi(Renderer r)
    {
        if (r == null) return false;
        if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return false;
        if (r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) return false;
        if (r.GetComponentInParent<TelegraphIndicator>() != null
            || r.GetComponentInParent<EnemyHealthBar>() != null
            || r.GetComponentInParent<AyakAltiGostergesi>() != null) return false;
        return true;
    }

    private void EmisyonCarpaniUygula(float carpan)
    {
        if (modelRendererlari == null || modelRendererlari.Length == 0) return;
        // Değişmeyen çarpan için her karede blok yazılmaz.
        if (Mathf.Abs(carpan - sonEmisyonCarpani) < 0.0005f) return;
        sonEmisyonCarpani = carpan;

        for (int i = 0; i < modelRendererlari.Length; i++)
        {
            Renderer r = modelRendererlari[i];
            if (r == null) continue;
            r.GetPropertyBlock(emisyonBlogu);
            emisyonBlogu.SetFloat(EmissionStrengthId, tabanEmisyonSiddetleri[i] * carpan);
            r.SetPropertyBlock(emisyonBlogu);
        }
    }
}
