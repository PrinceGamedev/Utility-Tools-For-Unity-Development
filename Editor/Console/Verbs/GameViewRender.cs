#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Draws what the Game view shows, UI included, without Play Mode and without touching the scene. Unity has no public
    /// API for this, so it uses the internal call the Game view itself draws with; when a Unity version doesn't have it,
    /// <see cref="TryRender"/> says why and the caller falls back to a camera render.
    /// </summary>
    internal static class GameViewRender
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        /// <summary>A temporary texture at the Game view's resolution (release it), or <c>null</c> and what to do instead.</summary>
        internal static RenderTexture TryRender(out string problem)
        {
            problem = "this Unity version can't draw the UI in Edit Mode: use `play`, then `screenshot game`";
            RenderTexture target = null;
            try
            {
                var viewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.PlayModeView");
                var getView = viewType?.GetMethod("GetMainPlayModeView", Any, null, Type.EmptyTypes, null);
                var size = viewType?.GetProperty("targetSize", Any);
                var display = viewType?.GetProperty("targetDisplay", Any);
                var render = typeof(EditorGUIUtility).GetMethod("RenderPlayModeViewCamerasInternal", Any, null,
                    new[] { typeof(RenderTexture), typeof(int), typeof(Vector2), typeof(bool), typeof(bool) }, null);
                if (getView == null || size == null || display == null || render == null) return null;

                var view = getView.Invoke(null, null) as EditorWindow;
                if (view == null)
                {
                    problem = "no Game view is open: open one to include the UI";
                    return null;
                }

                var pixels = (Vector2)size.GetValue(view);
                target = RenderTexture.GetTemporary(Mathf.Max(1, (int)pixels.x), Mathf.Max(1, (int)pixels.y), 24, RenderTextureFormat.ARGB32);
                PrepareCanvases();
                Clear(target);
                render.Invoke(null, new object[] { target, (int)display.GetValue(view), Vector2.zero, false, false });
                return target;
            }
            catch (Exception)
            {
                if (target != null) RenderTexture.ReleaseTemporary(target);
                return null;
            }
        }

        /// <summary>
        /// Overlay UI is only drawn once Unity has batched its canvases. The player loop does that, but in Edit Mode it
        /// doesn't run while the Editor is in the background, so UI an agent just built would be missing. Rendering any
        /// camera batches them too: a hidden one that sees nothing.
        /// </summary>
        private static void PrepareCanvases()
        {
            Canvas.ForceUpdateCanvases();
            var holder = EditorUtility.CreateGameObjectWithHideFlags("AI Console canvas update", HideFlags.HideAndDontSave, typeof(Camera));
            var small = RenderTexture.GetTemporary(16, 16, 0);
            try
            {
                var camera = holder.GetComponent<Camera>();
                camera.enabled = false;
                camera.cullingMask = 0;
                camera.targetTexture = small;
                camera.Render();
                camera.targetTexture = null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                RenderTexture.ReleaseTemporary(small);
            }
        }

        private static void Clear(RenderTexture target)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = previous;
        }
    }
}
#endif
