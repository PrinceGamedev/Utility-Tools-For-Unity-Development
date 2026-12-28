using System.Collections.Generic;
using UnityEngine;

namespace UtilityTools.Motion
{
    /// <summary>Draws a burst in the world, for things outside a canvas. Made by <see cref="MotionPlayer"/>.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class MotionParticleMesh : MonoBehaviour
    {
        private static readonly List<Vector3> s_Corners = new List<Vector3>();
        private static readonly List<Color> s_Colours = new List<Color>();
        private static readonly List<Vector2> s_Uvs = new List<Vector2>();
        private static readonly List<int> s_Triangles = new List<int>();

        private MotionParticles m_Particles;
        private Mesh m_Mesh;
        private Material m_Material;

        internal void Set(MotionParticles particles, MotionBurst burst, Material light, SpriteRenderer beside)
        {
            m_Particles = particles;
            m_Mesh = new Mesh { hideFlags = HideFlags.DontSave };
            m_Mesh.MarkDynamic();
            m_Material = new Material(light != null ? light.shader : Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave, mainTexture = burst.picture };
            GetComponent<MeshFilter>().sharedMesh = m_Mesh;
            var renderer = GetComponent<MeshRenderer>();
            renderer.sharedMaterial = m_Material;
            if (beside == null) return;
            renderer.sortingLayerID = beside.sortingLayerID;
            renderer.sortingOrder = beside.sortingOrder + 10;
        }

        internal void Show(float time)
        {
            s_Corners.Clear();
            s_Colours.Clear();
            s_Uvs.Clear();
            s_Triangles.Clear();
            m_Particles.Draw(time, s_Corners, s_Colours, s_Uvs);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            for (int i = 0; linear && i < s_Colours.Count; i++) s_Colours[i] = s_Colours[i].linear;
            for (int i = 0; i < s_Corners.Count; i += 4)
            {
                s_Triangles.Add(i);
                s_Triangles.Add(i + 1);
                s_Triangles.Add(i + 2);
                s_Triangles.Add(i + 2);
                s_Triangles.Add(i + 3);
                s_Triangles.Add(i);
            }

            m_Mesh.Clear();
            m_Mesh.SetVertices(s_Corners);
            m_Mesh.SetColors(s_Colours);
            m_Mesh.SetUVs(0, s_Uvs);
            m_Mesh.SetTriangles(s_Triangles, 0);
        }

        private void OnDestroy()
        {
            if (Application.isPlaying)
            {
                Destroy(m_Mesh);
                Destroy(m_Material);
            }
            else
            {
                DestroyImmediate(m_Mesh);
                DestroyImmediate(m_Material);
            }
        }
    }
}
