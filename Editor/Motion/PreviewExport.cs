using System;
using System.Globalization;
using System.IO;
using System.Linq;
using DG.Tweening;
using UnityEngine;

namespace UtilityTools.Motion
{
    /// <summary>A <c>picked_….json</c> file of the preview page. Fields that are missing in it keep the values given here.</summary>
    [Serializable]
    internal sealed class PreviewExport
    {
        public string code, prefix, version, state, moment, font;
        public float seconds;
        public Size screen;
        public Part[] parts = Array.Empty<Part>();
        public Move[] moves = Array.Empty<Move>();
        public Change[] changes = Array.Empty<Change>();
        public Effect[] effects = Array.Empty<Effect>();

        [Serializable]
        internal sealed class Size
        {
            public float w, h;
        }

        [Serializable]
        internal sealed class Edge
        {
            public float units;
            public string colour;
        }

        [Serializable]
        internal sealed class Go
        {
            public string does, state, moment;
            public bool Exists => !string.IsNullOrEmpty(does) || !string.IsNullOrEmpty(state) || !string.IsNullOrEmpty(moment);
        }

        [Serializable]
        internal sealed class Part
        {
            public string name, kind, @in, picture, file, text, colour, align, before, after;
            public float x, y, w, h, size, round, border = 1, scale = 1, turn, alpha = 1, fill = 1, count;
            public bool whole_screen, slice = true, wrap;
            public float[] pivot = { .5f, .5f };
            public Edge outline, drop;
            public Go button;
        }

        [Serializable]
        internal sealed class Move
        {
            public string part, property, ease = "OutQuad";
            public float from = float.NaN, to, at, seconds, overshoot = MotionMove.DefaultOvershoot;
            public bool loop;
        }

        [Serializable]
        internal sealed class Change
        {
            public string part, text, file;
            public float at;
        }

        [Serializable]
        internal sealed class Start
        {
            public float at, x, y, dx, dy;
            public string part, near, above;
            public int seed;
        }

        [Serializable]
        internal sealed class Effect
        {
            public string name, file, shape = "point";
            public int count = 12;
            public float over, radius, width, height, angle, spread = 360, gravity, drag, alpha = 1, fadeIn = .15f, fadeOut = .5f;
            public float[] life = { .5f, .8f }, speed = { 200, 400 }, size = { 20, 40 }, turn = { 0, 360 }, spin = { 0, 0 }, grow = { .6f, 1, 1 };
            public string[] colours = { "#ffffff" };
            public bool light, along;
            public Start[] starts = Array.Empty<Start>();
        }

        public static PreviewExport Read(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("no such file: " + path);
            var export = JsonUtility.FromJson<PreviewExport>(File.ReadAllText(path));
            if (export?.screen == null || export.screen.w <= 0) throw new InvalidOperationException(path + " is not an export of a preview (film.py numbers … --all)");
            return export;
        }

        /// <summary>The export's moves and effects as a clip. <paramref name="picture"/> finds a file of the export in the project.</summary>
        public MotionClip ToClip(string name, Func<string, Texture2D> picture, Func<string, Sprite> sprite)
        {
            var clip = new MotionClip { name = name, seconds = seconds };
            foreach (var m in moves)
                clip.moves.Add(new MotionMove
                {
                    part = m.part, property = Parse<MotionProperty>(m.property), hasFrom = !float.IsNaN(m.from), from = float.IsNaN(m.from) ? 0 : m.from, to = m.to, at = m.at, seconds = m.seconds,
                    ease = Parse<Ease>(m.ease), overshoot = m.overshoot, loop = m.loop
                });
            foreach (var c in changes)
                clip.changes.Add(new MotionChange { part = c.part, at = c.at, hasText = c.text != null && string.IsNullOrEmpty(c.file), text = c.text, sprite = string.IsNullOrEmpty(c.file) ? null : sprite(c.file) });
            foreach (var e in effects)
                clip.bursts.Add(new MotionBurst
                {
                    name = e.name, picture = picture(e.file), shape = e.shape, count = e.count, over = e.over, radius = e.radius, width = e.width, height = e.height, angle = e.angle, spread = e.spread,
                    gravity = e.gravity, drag = e.drag, alpha = e.alpha, fadeIn = e.fadeIn, fadeOut = e.fadeOut, life = Two(e.life), speed = Two(e.speed), size = Two(e.size), turn = Two(e.turn), spin = Two(e.spin),
                    grow = new Vector3(e.grow[0], e.grow[1], e.grow[2]), colours = e.colours.Select(Colour).ToArray(), light = e.light, along = e.along,
                    starts = e.starts.Select(s => new MotionBurstStart { at = s.at, part = string.IsNullOrEmpty(s.part) ? s.near : s.part, follows = !string.IsNullOrEmpty(s.part), offset = new Vector2(s.dx, s.dy), above = s.above, seed = s.seed }).ToArray()
                });
            return clip;
        }

        public static Color Colour(string text) => string.IsNullOrEmpty(text) ? Color.white : ColorUtility.TryParseHtmlString(text, out var colour) ? colour : throw new ArgumentException("not a colour: " + text);
        private static Vector2 Two(float[] range) => new Vector2(range[0], range[1]);
        private static T Parse<T>(string text) where T : struct => Enum.TryParse<T>(text, true, out var value) ? value : throw new ArgumentException($"unknown {typeof(T).Name}: {text}");
        internal static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
    }
}
