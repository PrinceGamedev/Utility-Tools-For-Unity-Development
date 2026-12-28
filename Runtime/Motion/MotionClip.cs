using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace UtilityTools.Motion
{
    public enum MotionProperty { X, Y, Scale, ScaleX, ScaleY, Turn, Alpha, Fill, Flash, Lift, Count }

    /// <summary>One movement of one part, as the preview page describes it: y goes down, turning goes clockwise.</summary>
    [Serializable]
    public sealed class MotionMove
    {
        internal const float DefaultOvershoot = 1.70158f; // DOTween's own

        public string part;
        public MotionProperty property;
        [Tooltip("Off: it starts where the move before it left the part.")]
        public bool hasFrom;
        public float from, to, at, seconds;
        public Ease ease = Ease.OutQuad;
        public float overshoot = DefaultOvershoot;
        public bool loop;
    }

    /// <summary>At a moment a part shows another text or picture.</summary>
    [Serializable]
    public sealed class MotionChange
    {
        public string part;
        public float at;
        public bool hasText;
        public string text;
        public Sprite sprite;
    }

    [Serializable]
    public sealed class MotionBurstStart
    {
        public float at;
        [Tooltip("The part it comes from. Its place is offset from this part's middle.")]
        public string part;
        [Tooltip("Every particle starts where the part is at that moment, for trails.")]
        public bool follows;
        public Vector2 offset;
        [Tooltip("It is drawn above this part.")]
        public string above;
        public int seed;
    }

    /// <summary>One particle effect. Lengths are design pixels, angles are clockwise from straight up.</summary>
    [Serializable]
    public sealed class MotionBurst
    {
        public string name;
        public Texture2D picture;
        public string shape = "point";
        public int count = 12;
        public float over, radius, width, height, angle, spread = 360, gravity, drag, alpha = 1, fadeIn = .15f, fadeOut = .5f;
        public Vector2 life = new Vector2(.5f, .8f), speed = new Vector2(200, 400), size = new Vector2(20, 40), turn = new Vector2(0, 360), spin;
        public Vector3 grow = new Vector3(.6f, 1, 1);
        public Color[] colours = { Color.white };
        public bool light, along;
        public MotionBurstStart[] starts = Array.Empty<MotionBurstStart>();
    }

    /// <summary>A whole animation: what was picked on the preview page. Everything in it can be changed in the Inspector.</summary>
    [Serializable]
    public sealed class MotionClip
    {
        public string name;
        public float seconds;
        public List<MotionMove> moves = new List<MotionMove>();
        public List<MotionChange> changes = new List<MotionChange>();
        public List<MotionBurst> bursts = new List<MotionBurst>();

        public static float Neutral(MotionProperty property) =>
            property == MotionProperty.Scale || property == MotionProperty.ScaleX || property == MotionProperty.ScaleY || property == MotionProperty.Alpha || property == MotionProperty.Fill ? 1 : 0;

        /// <summary>The value the moves of one property (sorted by time) give at a time. Before the first move it is already that move's start.</summary>
        public static float Evaluate(List<MotionMove> moves, float neutral, float time)
        {
            if (time < moves[0].at && moves[0].hasFrom) return moves[0].from;
            float value = neutral;
            for (int i = 0; i < moves.Count; i++)
            {
                var move = moves[i];
                if (time < move.at) break;
                float end = i + 1 < moves.Count ? Mathf.Min(time, moves[i + 1].at) : time;
                float from = move.hasFrom ? move.from : value, u = move.seconds > 0 ? (end - move.at) / move.seconds : 1;
                if (move.property == MotionProperty.Lift) value = u >= 1 ? 0 : move.to * 4 * u * (1 - u);
                else if (move.loop) value = DOVirtual.EasedValue(from, move.to, Mathf.PingPong(u, 1), move.ease, move.overshoot);
                else value = DOVirtual.EasedValue(from, move.to, Mathf.Clamp01(u), move.ease, move.overshoot);
            }

            return value;
        }
    }
}
