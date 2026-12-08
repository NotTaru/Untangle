using System;
using UnityEngine;

namespace Untangle.Game
{
    /// Calls back when the RectTransform is resized (used to fit the board on short screens).
    public class SizeWatcher : MonoBehaviour
    {
        public Action changed;
        void OnRectTransformDimensionsChange() => changed?.Invoke();
    }
}
