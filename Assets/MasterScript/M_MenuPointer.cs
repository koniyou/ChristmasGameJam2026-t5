using UnityEngine;
using UnityEngine.EventSystems;

public sealed class M_MenuPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public M_SceneChanger flow;
    public int index;
    public void OnPointerEnter(PointerEventData e) => flow.Point(index);
    public void OnPointerExit(PointerEventData e) => flow.MouseHold(false);
    public void OnPointerDown(PointerEventData e)
    {
        if(e.button==PointerEventData.InputButton.Left && !flow.IsTitle) flow.MouseHold(true);
    }
    public void OnPointerUp(PointerEventData e) => flow.MouseHold(false);
    public void OnPointerClick(PointerEventData e)
    {
        if(e.button==PointerEventData.InputButton.Left && flow.IsTitle) flow.Click(index);
    }
}
