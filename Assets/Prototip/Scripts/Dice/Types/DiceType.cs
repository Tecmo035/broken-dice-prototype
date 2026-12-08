using UnityEngine;

/// <summary>
/// Bir zarın atışlar arasında taşıdığı değişken durum.
///
/// ScriptableObject paylaşılan bir varlıktır: aynı türden iki zar aynı asset'i
/// gösterir. Bu yüzden çatlak sayısı, önceki sonuç gibi değişen bilgi asset'te
/// DEĞİL, her Dice örneğinin kendi DiceTypeState nesnesinde tutulur.
/// </summary>
public class DiceTypeState
{
    /// <summary>Bu zarın şu anki yüz sayısı (türün izin verdiği kadar).</summary>
    public int CurrentFaces;

    /// <summary>Çatlak Zar: bu odada kaybedilen yüz sayısı.</summary>
    public int Cracks;

    /// <summary>Yankı Zarı: bir önceki atışın HAM sonucu (yankısız).</summary>
    public int PreviousResult;

    /// <summary>Bu odada en az bir atış çözüldü mü?</summary>
    public bool HasPrevious;
}

/// <summary>
/// Atış çözülürken türün yan etkileri için ihtiyaç duyduğu bağlam.
/// </summary>
public struct DiceResolveContext
{
    public Vector3 Anchor;
    public EnemyHealth Enemy;
    public PlayerHealth Player;
}

/// <summary>
/// Zar türlerinin ortak tabanı. Her tür yalnızca değiştirmek istediği kancayı
/// ezer; geri kalanı varsayılan (etkisiz) davranışta kalır.
///
/// ÇAĞRI SIRASI (Dice.Resolve ve CombatModifiers.Resolve içinde):
///   1. GetFaceCount      → zar kaç yüzle atılacak
///   2. ModifyResult      → ham sonuca ek/değişiklik (hasar etkeni bunu kullanır)
///   3. GetDamageMultiplier → hasar zincirinin 4. adımına (buff'larla aynı yere) eklenir
///   4. GetCritMultiplier → kritik çarpanını ezebilir
///   5. OnResolved        → yan etkiler ve durum güncellemesi
///   OnRoomReset          → oda/koşu geçişinde durumu sıfırlar
///
/// Kritik kontrolü HAM sonuçla yapılır; ModifyResult kritiği tetiklemez.
/// </summary>
public abstract class DiceType : ScriptableObject
{
    [Header("Kimlik")]
    [SerializeField, Tooltip("Oyunda görünen ad.")]
    private string displayName = "Zar";
    [SerializeField, TextArea(2, 3), Tooltip("Mekaniği anlatan kısa açıklama (≤ 90 karakter).")]
    private string description;
    [SerializeField, TextArea(2, 3), Tooltip("İtalik atmosfer satırı.")]
    private string lore;
    [SerializeField, Tooltip("Envanter / HUD simgesi.")]
    private Sprite icon;
    [SerializeField, Tooltip("Zar gövdesi ve iz rengi.")]
    private Color tint = Color.white;

    [Header("Yüz")]
    [SerializeField, Range(0, 20), Tooltip("0 = genel yüz sayısını (CombatModifiers) kullan. Aksi halde bu türün başlangıç yüz sayısı.")]
    private int startFacesOverride = 0;

    public string DisplayName => displayName;
    public string Description => description;
    public string Lore => lore;
    public Sprite Icon => icon;
    public Color Tint => tint;

    /// <summary>Yeni bir zar örneği için taze durum üretir.</summary>
    public virtual DiceTypeState CreateState(int globalFaces)
    {
        DiceTypeState state = new DiceTypeState();
        OnRoomReset(state, globalFaces);
        return state;
    }

    /// <summary>Başlangıç yüz sayısı: tür ezmişse o, yoksa genel değer.</summary>
    protected int StartFaces(int globalFaces)
    {
        int faces = startFacesOverride > 0 ? startFacesOverride : globalFaces;
        return Mathf.Clamp(faces, 4, 20);
    }

    /// <summary>1. Bu atışın yüz sayısı.</summary>
    public virtual int GetFaceCount(int globalFaces, DiceTypeState state)
    {
        return state.CurrentFaces > 0 ? state.CurrentFaces : StartFaces(globalFaces);
    }

    /// <summary>2. Hasar etkenine giden sonuç. Varsayılan: ham sonuç.</summary>
    public virtual int ModifyResult(int rawResult, int faces, DiceTypeState state)
    {
        return rawResult;
    }

    /// <summary>
    /// 3. Ek hasar çarpanı. label boş değilse HUD dökümüne
    /// "× 1.3 (Çatlak)" biçiminde yazılır.
    /// </summary>
    public virtual float GetDamageMultiplier(int rawResult, int faces, DiceTypeState state, out string label)
    {
        label = null;
        return 1f;
    }

    /// <summary>4. Kritik çarpanı. Varsayılan: genel değer.</summary>
    public virtual int GetCritMultiplier(int baseCritMultiplier, int rawResult, int faces, DiceTypeState state)
    {
        return baseCritMultiplier;
    }

    /// <summary>5. Atış çözüldükten SONRA: yan etkiler ve durum güncellemesi.</summary>
    public virtual void OnResolved(int rawResult, int faces, DiceTypeState state, DiceResolveContext context)
    {
        state.PreviousResult = rawResult;
        state.HasPrevious = true;
    }

    /// <summary>Oda / koşu geçişinde durumu ilk haline döndürür.</summary>
    public virtual void OnRoomReset(DiceTypeState state, int globalFaces)
    {
        state.CurrentFaces = StartFaces(globalFaces);
        state.Cracks = 0;
        state.PreviousResult = 0;
        state.HasPrevious = false;
    }
}
