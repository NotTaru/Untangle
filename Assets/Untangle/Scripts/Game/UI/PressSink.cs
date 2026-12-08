using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Untangle.Game
{
    /// Chunky 3D button press (Figma Button): the face sinks 4px into its 5px shadow, then springs back.
    public class PressSink : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public RectTransform[] faces = new RectTransform[0];
        public float depth = 4f, downTime = 0.08f, upTime = 0.25f;
        Vector2[] rest;

        void Awake() { rest = new Vector2[faces.Length]; for (int i = 0; i < faces.Length; i++) rest[i] = faces[i].anchoredPosition; }

        public void OnPointerDown(PointerEventData e)
        {
            for (int i = 0; i < faces.Length; i++) { faces[i].DOKill(); Tw.Anchor(faces[i], rest[i] + new Vector2(0, -depth), downTime).SetUpdate(true); }
        }

        public void OnPointerUp(PointerEventData e)
        {
            for (int i = 0; i < faces.Length; i++) { faces[i].DOKill(); Tw.Anchor(faces[i], rest[i], upTime).SetEase(Ease.OutBack).SetUpdate(true); }
        }
    }
}
