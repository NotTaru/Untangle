using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.Game
{
    /// One diamond pack card in the Get diamonds sheet.
    public class DiamondPackRow : MonoBehaviour
    {
        public TMP_Text amount, price;
        public GameObject bestTag;
        public Image priceBg;
        public Button buy;
        public RectTransform rt => (RectTransform)transform;
    }
}
