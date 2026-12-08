using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// Figma "Button" component: pill with a darker 4px base. Styles are prefab variants (Prefabs/Widgets/Button *).
    public class PillButton : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] RectTransform face;
        [SerializeField] TMP_Text label;

        public Button Button => button;
        public RectTransform Face => face;
        public TMP_Text Label => label;
        public string Text { get => label.text; set => label.text = value; }
        public PillButton Bind(Action onClick) { UI.Bind(button, onClick); return this; }
    }
}
