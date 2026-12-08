using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// <see cref="UiKit"/> üzerinden üretilen tüm düğme ve kaydırıcılara (hile menüsü dâhil)
/// üzerine gelme (hover), odaklanma (seçim) ve tıklama sesleri ekleyen hafif yardımcı bileşen.
/// </summary>
public class UiDugmeSesi : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    private Selectable secilebilir;
    private Button dugme;
    private bool tiklamaBagli;

    private void Awake()
    {
        Bagla();
    }

    private void OnDestroy()
    {
        if (dugme != null && tiklamaBagli)
        {
            dugme.onClick.RemoveListener(TiklamaSesiCal);
            tiklamaBagli = false;
        }
    }

    /// <summary>Düğme referanslarını önbelleğe alır ve tıklama dinleyicisini tek kez bağlar.</summary>
    public void Bagla()
    {
        if (secilebilir == null) secilebilir = GetComponent<Selectable>();
        if (dugme == null) dugme = GetComponent<Button>();

        if (dugme != null && !tiklamaBagli)
        {
            dugme.onClick.AddListener(TiklamaSesiCal);
            tiklamaBagli = true;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (secilebilir != null && !secilebilir.IsInteractable()) return;
        AudioManager.Cal(SesId.UiHover);
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (UiKit.SecimSesiBastirildi) return;
        if (secilebilir != null && !secilebilir.IsInteractable()) return;
        AudioManager.Cal(SesId.UiHover);
    }

    private void TiklamaSesiCal()
    {
        AudioManager.Cal(SesId.UiTiklama);
    }
}
