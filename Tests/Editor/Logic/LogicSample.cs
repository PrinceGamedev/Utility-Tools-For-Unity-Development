using System;
using System.Collections.Generic;
using System.Linq;

namespace UtilityTools.Tests
{
    /// <summary>
    /// Uses everything that a page's converter (Workflow~/workflow/preview/csharp.cs) says it can turn into JavaScript. Unity and a page must both answer
    /// with Tests~/logic/expected.txt, which Unity wrote.
    /// </summary>
    public static class LogicSample
    {
        private static readonly List<string> s_Out = new List<string>();
        private static void Say(string what, object _ = null) => s_Out.Add(what);

        public static List<string> Run()
        {
            s_Out.Clear();
            Numbers();
            Texts();
            Lists();
            Maps();
            Flow();
            Classes();
            Patterns();
            Mistakes();
            Board();
            return s_Out;
        }

        private static void Numbers()
        {
            int seven = 7, minus = -7, big = int.MaxValue;
            Say($"{seven / 2} {minus / 2} {seven % 3} {minus % 3} {-seven / 3}");
            Say($"{big + 1} {big * 2} {unchecked(big * big)} {-(big + 1)}");
            long wide = big;
            wide += 1;
            Say($"{wide} {wide * 1000} {wide / 7} {(int)wide}");
            float tenth = 0.1f, sum = 0;
            for (int i = 0; i < 10; i++) sum += tenth;
            Say($"{sum} {sum == 1f} {tenth * 3} {1f / 3} {(double)tenth} {0.1 + 0.2} {1e10f} {1.5e-7f} {100000000f}");
            Say($"{(int)2.9f} {(int)-2.9} {(int)(0.29 * 100)} {7 / 2f} {7 / 2 * 1.5f}");
            Say($"{Math.Round(2.5)} {Math.Round(3.5)} {Math.Round(-2.5)} {Math.Floor(-1.2)} {Math.Ceiling(1.2)} {Math.Max(3, 8)} {Math.Min(1.5f, 2)} {Math.Abs(minus)} {Math.Clamp(12, 0, 10)} {Math.Sign(-3)}");
            int n = 5;
            n += 3; n *= 2; n -= 1; n /= 4; n <<= 3; n |= 1; n ^= 6; n >>= 1; n %= 9;
            int before = n++, after = ++n;
            Say($"{n} {before} {after} {n-- - --n} {~n} {n & 3}");
            n = 10;
            n += (int)2.7f;
            float grow = 3;
            grow += 1; grow *= 1.1f; grow /= 3;
            Say($"{n} {grow} {(n > 5 ? 1 : 2)} {(n & 1) == 0} {true ^ false}");
            int score = 115;
            score += 5 / 2;
            Say($"{score} {score * 0.1f} {score * 10 / 3} {(float)score / 3}");
            int? none = null, some = 4;
            Say($"{none ?? 9} {some.Value} {some.HasValue} {none == null} [{none}]");
            const int Fixed = 3 * 4;
            Say($"{Fixed} {nameof(Fixed)} {int.Parse("42") + 1} {'a' + 1} {(char)('a' + 2)} {(int)'z'}");
        }

        private static void Texts()
        {
            string name = "Block", empty = "", nothing = null;
            Say(name + 1 + 2.5f + true + 'c' + nothing + "|" + (1 + 2) + "|");
            Say($"{1234567:N0} {1234567.891:N2} {1234.5f:F1} {7:D3} {-7:D3} {1234567:#,0} {5:00} {3.14159:0.00} {2.5f:0.0} {0.125:F2} {2.5:F0} {1.005:F2} {-0.4:F0} {1500:N1} {0.5f:0.##} {12.3400:0.##}");
            Say($"{name.Length} {name[1]} {name.Substring(1)} {name.Substring(1, 2)} {name.IndexOf("ck")} {name.Contains("lo")} {name.StartsWith("B")} {name.EndsWith("x")} {name.ToUpper()} {name.ToLowerInvariant()} {name.Replace("l", "LL")}");
            Say($"{string.IsNullOrEmpty(nothing)} {string.IsNullOrEmpty(empty)} {string.IsNullOrWhiteSpace("  ")} {" a ".Trim()}| {string.Join("-", new[] { 1, 2, 3 })} {string.Join(", ", new List<string> { "x", "y" })} {"a,b,c".Split(',').Length}");
            Say($"{Colour.Red} {(int)Colour.Blue} {(Colour)1} {Colour.Green == (Colour)1} {5.ToString()} {1.5f.ToString()} {1234.ToString("N0")} {Colour.Blue.ToString()}");
            Say("quote \" back \\ line \n tab \t ünï {braces}");
        }

        private enum Colour { Red, Green, Blue = 5 }

        private static void Lists()
        {
            var list = new List<int> { 5, 3, 8 };
            list.Add(1); list.Insert(1, 9); list.Remove(8); list.RemoveAt(0); list.AddRange(new[] { 4, 4 });
            Say($"{string.Join(" ", list)} | {list.Count} {list[2]} {list.Contains(9)} {list.IndexOf(4)} {list.Remove(77)}");
            list[0]++; list[1] += 10; list[2] = list[0] * 2;
            Say(string.Join(" ", list) + " " + list.RemoveAll(x => x == 4) + " " + string.Join(" ", list));
            Say($"{list.Sum()} {list.Max()} {list.Min()} {list.Average()} {list.Any(x => x > 15)} {list.All(x => x > 0)} {list.Count(x => x > 10)} {list.Where(x => x > 10).Select(x => x * 2).Sum()} {list.FirstOrDefault(x => x > 99)} {list.Find(x => x > 12)} {list.FindIndex(x => x == 20)}");
            var words = new[] { "pear", "fig", "apple", "kiwi" };
            Say(string.Join(" ", words.OrderBy(w => w.Length).ThenByDescending(w => (int)w[0])) + " " + string.Join(" ", words.OrderByDescending(w => w.Length).Take(2)) + " " + string.Join(" ", words.Skip(1).Reverse()));
            Say(string.Join(" ", Enumerable.Range(3, 4)) + " " + string.Join(" ", new[] { 1, 2, 2, 3, 1 }.Distinct()) + " " + words.First() + " " + words.Last() + " " + new[] { 1, 2 }.SequenceEqual(new List<int> { 1, 2 }));
            var numbers = new int[4];
            var flags = new bool[2];
            numbers[3] = 2;
            Say($"{string.Join("", numbers)} {numbers.Length} {flags[1]} {words[words.Length - 1]}");
            var queue = new Queue<string>(); queue.Enqueue("a"); queue.Enqueue("b");
            var stack = new Stack<int>(); stack.Push(1); stack.Push(2);
            Say($"{queue.Dequeue()} {queue.Peek()} {queue.Count} {stack.Pop()} {stack.Peek()} {stack.Count}");
            float total = 0;
            foreach (float f in new[] { 0.1f, 0.2f, 0.3f }) total += f;
            Say($"{total} {new[] { 0.1f, 0.2f, 0.7f }.Max()} {new List<float> { 1.5f, 2.5f }.Sum()}");
            var copy = list.ToList(); copy.Clear();
            Say($"{list.Count} {copy.Count}");
        }

        private static void Maps()
        {
            var prices = new Dictionary<string, int> { ["bomb"] = 100, ["rocket"] = 250 };
            prices["bomb"] += 50; prices.Add("star", 5); prices["star"]++;
            bool has = prices.TryGetValue("rocket", out int price), hasNot = prices.TryGetValue("wand", out int nothing);
            Say($"{prices["bomb"]} {prices.Count} {has} {price} {hasNot} {nothing} {prices.ContainsKey("star")} {prices.Remove("star")} {prices.Remove("star")} {prices.Values.Sum()}");
            foreach (var pair in prices) Say(pair.Key + "=" + pair.Value);
            foreach (var (key, value) in new[] { ("a", 1), ("b", 2) }) Say(key + value);
            var seen = new HashSet<int> { 1, 2 };
            Say($"{seen.Add(2)} {seen.Add(3)} {seen.Count} {seen.Contains(1)}");
            var byColour = new Dictionary<Colour, List<int>>();
            foreach (int i in new[] { 0, 1, 5, 1 })
            {
                if (!byColour.TryGetValue((Colour)i, out var those)) byColour[(Colour)i] = those = new List<int>();
                those.Add(i * 2);
            }

            Say(string.Join(" ", byColour.Keys.Select(k => $"{k}:{byColour[k].Count}")));
        }

        private static void Flow()
        {
            int found = 0;
            for (int i = 0, j = 10; i < j; i++, j--)
            {
                if (i == 1) continue;
                if (i == 4) break;
                found += i * j;
            }

            int k = 0;
            while (true) { if (++k > 5) break; }
            do k--; while (k > 2);
            Say($"{found} {k}");
            for (int i = 0; i < 6; i++)
            {
                switch (i)
                {
                    case 0: Say("zero"); break;
                    case 1:
                    case 2: Say("one or two " + i); continue;
                    case 5: return5(); break;
                    default: Say("many"); break;
                }

                Say("after " + i);
            }

            void return5() => Say("local five");
            (int low, int high) = Bounds(new[] { 4, 9, 2 });
            var both = Bounds(new[] { 1, 1 });
            Say($"{low} {high} {both.low} {both.Item2}");
            string text = null;
            text ??= "filled";
            Say($"{text} {text?.Length} {((string)null)?.Length == null}");
            Func<int, int> twice = x => x * 2;
            Action<string> tell = s => Say("told " + s);
            tell += s => Say("and " + s);
            tell("you");
            Say($"{twice(4)} {Apply(twice, 3)} {Apply(Thrice, 3)}");
            try { Say("" + 1 / Zero()); }
            catch (Exception e) { Say("caught " + e.Message); }
            finally { Say("finally"); }
        }

        private static int Zero() => 0;
        private static int Thrice(int x) => x * 3;
        private static int Apply(Func<int, int> f, int x) => f(x) + 1;
        private static (int low, int high) Bounds(int[] all) => (all.Min(), all.Max());

        private abstract class Animal
        {
            protected readonly string m_Name;
            public int Legs { get; private set; } = 4;
            public static int Made;
            protected Animal(string name) { m_Name = name; Made++; }
            public abstract string Sound();
            public virtual string Tell() => $"{m_Name} says {Sound()} on {Legs}";
            public void Lose(int legs = 1) => Legs -= legs;
        }

        private sealed class Dog : Animal
        {
            public event Action<string, int> Barked;
            private int m_Barks;
            public Dog(string name) : base(name) { }
            public int Barks { get => m_Barks; set { m_Barks = value; Barked?.Invoke(m_Name, m_Barks); } }
            public override string Sound() => "wuff";
            public override string Tell() => base.Tell() + "!";
        }

        private sealed class Cat : Animal
        {
            public Cat() : base("Cat") { }
            public override string Sound() => "miau";
        }

        private sealed class Box { public int Width, Height = 2; public string Label { get; set; } }

        private static void Heard(string who, int times) => Say($"{who} barked {times}");

        private static void Classes()
        {
            Animal.Made = 0;
            var dog = new Dog("Rex");
            dog.Barked += Heard;
            dog.Barks++; dog.Barks += 2;
            dog.Barked -= Heard;
            dog.Barks = 9;
            dog.Lose(); dog.Lose(legs: 2);
            Say(dog.Tell() + " " + dog.Barks);
            var all = new List<Animal> { dog, new Cat() };
            foreach (var a in all) Say(a is Dog d ? "dog " + d.Barks : "other " + a.Sound());
            Say($"{Animal.Made} {all[0] == dog} {(all[1] as Dog) == null} {all.Count(a => a is Cat)}");
            var box = new Box { Width = 3, Label = "x" };
            Say($"{box.Width * box.Height} {box.Label} {new Box().Label == null}");
        }

        private static string Rank(int score) => score switch { < 0 => "wrong", 0 => "nothing", <= 10 => "low", > 10 and < 100 => "good", _ => "great" };

        private static void Patterns()
        {
            Say(string.Join(" ", new[] { -1, 0, 7, 50, 200 }.Select(Rank)));
            object thing = "text";
            Say($"{thing is string} {(thing is null)} {thing is not null}");
            Colour c = Colour.Green;
            Say(c switch { Colour.Red => "r", Colour.Green when c == Colour.Blue => "never", Colour.Green => "g", _ => "?" });
        }

        private static void Mistakes()
        {
            void Try(Action what) { try { what(); Say("fine"); } catch (Exception e) { Say(e.Message.Split('.')[0]); } }
            var list = new List<int> { 1 };
            var map = new Dictionary<string, int>();
            Try(() => Say("" + list[1]));
            Try(() => Say("" + (new int[2, 2])[2, 0]));
            Try(() => Say("" + map["x"]));
            Try(() => new List<int>().First());
            Try(() => throw new InvalidOperationException("own words"));
            Try(() => int.Parse("x1"));
            Try(() => list[0] = 5);
        }

        // The kind of thing a puzzle game does: whole lines of a grid go.
        private static void Board()
        {
            const int Width = 6, Height = 5;
            var grid = new int[Width, Height];
            int seed = 12345, cleared = 0, points = 0;
            int Next(int below) { seed = seed * 1103515245 + 12345; return ((seed >> 16) & 0x7fff) % below; }
            for (int turn = 0; turn < 60; turn++)
            {
                grid[Next(Width), Next(Height)] = 1 + Next(4);
                for (int y = 0; y < grid.GetLength(1); y++)
                {
                    bool full = true;
                    for (int x = 0; x < Width && full; x++) full = grid[x, y] != 0;
                    if (!full) continue;
                    cleared++;
                    points += 100 * cleared + cleared * 25 / 2;
                    for (int x = 0; x < Width; x++) grid[x, y] = 0;
                }
            }

            var rows = new List<string>();
            for (int y = 0; y < Height; y++)
            {
                string row = "";
                for (int x = 0; x < Width; x++) row += grid[x, y];
                rows.Add(row);
            }

            Say($"{cleared} {points} {string.Join("/", rows)}");
        }
    }
}
