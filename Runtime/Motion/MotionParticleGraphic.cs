using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UtilityTools.Motion
{
    /// <summary>Draws a burst inside a canvas of any mode. Made by <see cref="MotionPlayer"/>.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MotionParticleGraphic : MaskableGraphic
    {
        private static readonly List<Vector3> s_Corners = new List<Vector3>();
        private static readonly List<Color> s_Colours = new List<Color>();
        private static readonly List<Vector2> s_Uvs = new List<Vector2>();

        private MotionParticles m_Particles;
        private Texture m_Picture;
        private float m_Time;

        public override Texture mainTexture => m_Picture != null ? m_Picture : s_WhiteTexture;

        internal void Set(MotionParticles particles, Texture picture)
        {
            m_Particles = particles;
            m_Picture = picture;
            raycastTarget = false;
            SetMaterialDirty();
        }

        internal void Show(float time)
        {
            m_Time = time;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (m_Particles == null) return;
            s_Corners.Clear();
            s_Colours.Clear();
            s_Uvs.Clear();
            m_Particles.Draw(m_Time, s_Corners, s_Colours, s_Uvs);
            for (int i = 0; i < s_Corners.Count; i++) mesh.AddVert(s_Corners[i], s_Colours[i], s_Uvs[i]);
            for (int i = 0; i < s_Corners.Count; i += 4)
            {
                mesh.AddTriangle(i, i + 1, i + 2);
                mesh.AddTriangle(i + 2, i + 3, i);
            }
        }
    }
}
