using System;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UtilityTools.Motion
{
    /// <summary>Takes pictures of a built screen at given times, without Play Mode, to put beside the page's own.</summary>
    internal static class PreviewShot
    {
        private const string Usage = "ui.shot <Assets/….prefab> <state> <moment> <times, 0,0.1,end> <folder for the pictures> [<width>x<height>]: pictures of a screen made by ui.build. " +
                                     "Then film.py compare puts them beside the page";

        [AgentCommand("ui.shot", Usage)]
        private static string Shoot(string arguments)
        {
            var parts = PreviewBuilder.Split(arguments, 5, Usage);
            var size = parts.Length > 5 ? parts[5].Split('x').Select(int.Parse).ToArray() : new[] { 1080, 1920 };
            return Shoot(parts[0], parts[1], parts[2], parts[3].Split(','), parts[4], size[0], size[1]);
        }

        internal static string Shoot(string prefabPath, string state, string moment, string[] times, string folder, int width, int height)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) ?? throw new FileNotFoundException("no prefab at " + prefabPath);
            Directory.CreateDirectory(folder);
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                var eye = new GameObject("camera", typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(eye, scene);
                var camera = eye.GetComponent<Camera>();
                (camera.scene, camera.targetTexture, camera.clearFlags, camera.backgroundColor, camera.orthographic) = (scene, target, CameraClearFlags.SolidColor, Color.black, true);
                var board = new GameObject("canvas", typeof(Canvas), typeof(CanvasScaler));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(board, scene);
                var canvas = board.GetComponent<Canvas>();
                (canvas.renderMode, canvas.worldCamera, canvas.planeDistance) = (RenderMode.ScreenSpaceCamera, camera, 10);
                Canvas.ForceUpdateCanvases();

                var player = UnityEngine.Object.Instantiate(prefab, board.transform, false).GetComponent<MotionPlayer>() ?? throw new InvalidOperationException(prefabPath + " was not made by ui.build");
                player.Show(state, moment);
                float end = player.Seconds;
                foreach (string time in times)
                {
                    player.SetTime(time == "end" ? end : float.Parse(time, CultureInfo.InvariantCulture));
                    Canvas.ForceUpdateCanvases();
                    camera.Render();
                    var before = RenderTexture.active;
                    RenderTexture.active = target;
                    picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    RenderTexture.active = before;
                    File.WriteAllBytes(Path.Combine(folder, time + ".png"), picture.EncodeToPNG());
                }

                player.Stop();
                return $"{times.Length} pictures in {folder}, {width} x {height}";
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(picture);
            }
        }
    }
}
