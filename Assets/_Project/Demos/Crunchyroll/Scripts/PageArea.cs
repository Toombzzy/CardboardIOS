using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CardboardXR.Demos.Crunchyroll
{
    // The part of the window the site lies on. A screen tap presses there; pinches come through CrunchyrollDemo. MapsDemo has one too.
    [RequireComponent(typeof(CanvasRenderer))]
    public class PageArea : MonoBehaviour, IPointerClickHandler
    {
        public System.Action Clicked;

        public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
    }
}
