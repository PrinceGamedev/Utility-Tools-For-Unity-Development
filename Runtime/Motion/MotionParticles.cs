using System;
using System.Collections.Generic;
using UnityEngine;

namespace UtilityTools.Motion
{
    /// <summary>
    /// The particles of one burst, each worked out from the time alone, with the same random numbers as the preview page. So Unity shows
    /// exactly the picked effect, in any canvas, and it can be looked at for any moment.
    /// </summary>
    internal sealed class MotionParticles
    {
        private struct Bit
        {
            public float Born, Life, Size, Turn, Spin;
            public Vector2 From, Speed; // y goes down, as on the page
            public Color Colour;
        }

        private readonly MotionBurst m_Burst;
        private readonly Bit[] m_Bits;
        private readonly Vector2 m_Shape; // width and height of the picture, the longer one is 1

        public float End { get; }

        /// <param name="origin">Where a particle born at this time starts, in design pixels with y going down.</param>
        public MotionParticles(MotionBurst burst, MotionBurstStart start, Func<float, Vector2> origin)
        {
            m_Burst = burst;
            m_Bits = new Bit[burst.count];
            float longest = burst.picture != null ? Mathf.Max(burst.picture.width, burst.picture.height) : 1;
            m_Shape = burst.picture != null ? new Vector2(burst.picture.width, burst.picture.height) / longest : Vector2.one;
            End = start.at;
            var random = new PageRandom(start.seed);
            for (int i = 0; i < m_Bits.Length; i++)
            {
                float born = start.at + (burst.over > 0 ? burst.over * i / burst.count : 0);
                float angle = (burst.angle + (float)(random.Next() - .5) * burst.spread) * Mathf.Deg2Rad;
                var place = Vector2.zero; // y goes up here
                switch (burst.shape)
                {
                    case "circle":
                    case "ring":
                        float around = (float)random.Next() * 2 * Mathf.PI, far = (burst.shape == "ring" ? 1 : Mathf.Sqrt((float)random.Next())) * burst.radius;
                        place = new Vector2(Mathf.Cos(around), Mathf.Sin(around)) * far;
                        angle = Mathf.PI / 2 - around;
                        break;
                    case "box":
                        angle = burst.angle * Mathf.Deg2Rad;
                        float across = (float)(random.Next() - .5) * burst.width, along = (float)(random.Next() - .5) * burst.height;
                        place = new Vector2(Mathf.Cos(angle) * across + Mathf.Sin(angle) * along, Mathf.Cos(angle) * along - Mathf.Sin(angle) * across);
                        break;
                }

                float speed = random.Between(burst.speed);
                m_Bits[i] = new Bit
                {
                    Born = born,
                    From = origin(born) + new Vector2(place.x, -place.y),
                    Speed = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * speed,
                    Life = random.Between(burst.life),
                    Size = random.Between(burst.size),
                    Turn = random.Between(burst.turn),
                    Spin = random.Between(burst.spin),
                    Colour = burst.colours[Mathf.Min(burst.colours.Length - 1, (int)(random.Next() * burst.colours.Length))]
                };
                End = Mathf.Max(End, born + m_Bits[i].Life);
            }
        }

        /// <summary>Adds four corners for every living particle, y going up.</summary>
        public void Draw(float time, List<Vector3> corners, List<Color> colours, List<Vector2> uvs)
        {
            foreach (var bit in m_Bits)
            {
                float age = time - bit.Born, u = age / bit.Life;
                if (age < 0 || u >= 1) continue;
                float k = m_Burst.drag, slow = k > 0 ? (1 - Mathf.Exp(-k * age)) / k : age, fall = k > 0 ? (age - slow) / k : age * age / 2;
                var place = bit.From + bit.Speed * slow + new Vector2(0, m_Burst.gravity * fall);
                float size = bit.Size * (u < .25f ? Mathf.LerpUnclamped(m_Burst.grow.x, m_Burst.grow.y, u / .25f) : Mathf.LerpUnclamped(m_Burst.grow.y, m_Burst.grow.z, (u - .25f) / .75f));
                float alpha = m_Burst.alpha * Mathf.Min(m_Burst.fadeIn > 0 ? Mathf.Clamp01(u / m_Burst.fadeIn) : 1, m_Burst.fadeOut > 0 ? Mathf.Clamp01((1 - u) / m_Burst.fadeOut) : 1);
                if (alpha <= 0 || size <= 0) continue;

                float turn = (bit.Turn + bit.Spin * age) * Mathf.Deg2Rad;
                if (m_Burst.along)
                {
                    var now = bit.Speed * Mathf.Exp(-k * age) + new Vector2(0, m_Burst.gravity * slow);
                    turn = Mathf.Atan2(now.y, now.x);
                }

                Vector2 half = m_Shape * size / 2, x = new Vector2(Mathf.Cos(turn), -Mathf.Sin(turn)), y = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));
                var middle = new Vector2(place.x, -place.y) - (m_Burst.along ? x * half.x : Vector2.zero);
                corners.Add(middle - x * half.x - y * half.y);
                corners.Add(middle - x * half.x + y * half.y);
                corners.Add(middle + x * half.x + y * half.y);
                corners.Add(middle + x * half.x - y * half.y);
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(0, 1));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(1, 0));
                var colour = bit.Colour;
                colour.a *= alpha;
                for (int c = 0; c < 4; c++) colours.Add(colour);
            }
        }

        /// <summary>The page's random numbers, in the page's order.</summary>
        private sealed class PageRandom
        {
            private int m_Seed;
            public PageRandom(int seed) => m_Seed = seed;

            public double Next()
            {
                unchecked
                {
                    m_Seed += 0x6D2B79F5;
                    int t = (m_Seed ^ (int)((uint)m_Seed >> 15)) * (1 | m_Seed);
                    t = (t + (t ^ (int)((uint)t >> 7)) * (61 | t)) ^ t;
                    return (uint)(t ^ (int)((uint)t >> 14)) / 4294967296.0;
                }
            }

            public float Between(Vector2 range) => Mathf.LerpUnclamped(range.x, range.y, (float)Next());
        }
    }
}
