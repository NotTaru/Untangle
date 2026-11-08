using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace Untangle.EditorTools
{
    /// Migration helper: renders the game canvas offscreen at the Figma frame size (390 x 844 points) so screens can be
    /// compared with their Figma frames, even when the Game view isn't focused. Play mode only.
    public static class UICapture
    {
        public static string Capture(string path, int scale = 2)
        {
            var canvas = Object.FindAnyObjectByType<Untangle.Game.App>()?.GetComponentInChildren<Canvas>();
            if (canvas == null) return "no canvas";
            var scaler = canvas.GetComponent<CanvasScaler>();
            int w = 390 * scale, h = 844 * scale;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var camGo = new GameObject("UICapture Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Untangle.Game.Palette.Cream;
            cam.targetTexture = rt; cam.cullingMask = 1 << 5;
            var mode = scaler.uiScaleMode; float sf = scaler.scaleFactor;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 10;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = scale;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            Canvas.ForceUpdateCanvases();
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null;
            scaler.uiScaleMode = mode; scaler.scaleFactor = sf;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            Canvas.ForceUpdateCanvases();
            return path;
        }
    }
}
