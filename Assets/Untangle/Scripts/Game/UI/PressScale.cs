using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Untangle.Game
{
    /// Press feedback: scale to 0.92 and spring back.
    public class PressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public float pressed = 0.92f;
        Vector3 baseScale = Vector3.one;
        void Awake() { baseScale = transform.localScale; }
        public void OnPointerDown(PointerEventData e) { transform.DOKill(); transform.DOScale(baseScale * pressed, 0.08f).SetUpdate(true); }
        public void OnPointerUp(PointerEventData e) { transform.DOKill(); transform.DOScale(baseScale, 0.25f).SetEase(Ease.OutBack).SetUpdate(true); }
    }
}
