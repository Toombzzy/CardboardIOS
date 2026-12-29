using CardboardXR.Interaction;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardboardXR.Demos.Crunchyroll
{
    // The part of the window the site lies on. A screen tap presses there; pinches come through CrunchyrollDemo.
    [RequireComponent(typeof(Image))]
    public class PageArea : MonoBehaviour, IPointerClickHandler
    {
        public System.Action Clicked;

        public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
    }
}
