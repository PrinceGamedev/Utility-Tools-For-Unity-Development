using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.Motion
{
    /// <summary>Finds the pictures of an export. The game's own are used where they are; stand-ins are copied into one folder.</summary>
    internal sealed class Art
    {
        internal const int RoundRadius = 64;
        private readonly string m_Beside, m_Folder;
        private readonly Dictionary<string, Sprite> m_Sprites = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Texture2D> m_Textures = new Dictionary<string, Texture2D>();
        private Material m_Light, m_White;
        private Sprite m_Round;

        public readonly SortedSet<string> StandIns = new SortedSet<string>(StringComparer.Ordinal);

        public Art(string beside, string folder)
        {
            m_Beside = beside ?? "";
            m_Folder = folder;
        }

        public Material Light => m_Light != null ? m_Light : m_Light = MaterialFor("light", "Mobile/Particles/Additive");
        public Material White => m_White != null ? m_White : m_White = MaterialFor("white", "GUI/Text Shader");

        public Font Font(string file)
        {
            if (!string.IsNullOrEmpty(file) && AssetDatabase.LoadAssetAtPath<Font>(file) is Font font && font != null) return font;
#if UNITY_2022_2_OR_NEWER
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
        }

        public Sprite Sprite(string file)
        {
            if (string.IsNullOrEmpty(file)) throw new InvalidOperationException("a picture has no file. Export again with film.py numbers … --all");
            if (m_Sprites.TryGetValue(file, out var known)) return known;
            var (path, name) = BringIn(file, true);
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToList();
            var sprite = name == null ? sprites.FirstOrDefault() : sprites.Find(s => s.name == name);
            if (sprite == null) throw new InvalidOperationException($"{file} is no sprite in this project. Set its Texture Type to Sprite{(name == null ? "" : ", with a sprite called " + name)}.");
            return m_Sprites[file] = sprite;
        }

        public Texture2D Texture(string file)
        {
            if (string.IsNullOrEmpty(file)) throw new InvalidOperationException("an effect has no picture. Export again with film.py numbers … --all");
            if (m_Textures.TryGetValue(file, out var known)) return known;
            var (path, _) = BringIn(file, false);
            return m_Textures[file] = AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? throw new FileNotFoundException(path + " is not a picture in this project");
        }

        /// <summary>A white rounded square for the page's plain boxes.</summary>
        public Sprite Round
        {
            get
            {
                if (m_Round != null) return m_Round;
                string path = m_Folder + "/round.png";
                if (!File.Exists(path))
                {
                    const int size = RoundRadius * 2 + 4;
                    var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                    for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(0, Mathf.Abs(x + .5f - size / 2f) - 2), dy = Mathf.Max(0, Mathf.Abs(y + .5f - size / 2f) - 2);
                        texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(RoundRadius - Mathf.Sqrt(dx * dx + dy * dy) + .5f)));
                    }

                    Directory.CreateDirectory(m_Folder);
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(texture);
                    Import(path, true, new Vector4(RoundRadius, RoundRadius, RoundRadius, RoundRadius));
                }

                return m_Round = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
        }

        private (string path, string sprite) BringIn(string file, bool asSprite)
        {
            string path = file.Replace('\\', '/'), name = null;
            int mark = path.IndexOf('#');
            if (mark >= 0) (path, name) = (path.Substring(0, mark), path.Substring(mark + 1));
            if (path.StartsWith("Assets/"))
            {
                if (!File.Exists(path)) throw new FileNotFoundException($"{path} is not in this project");
                return (path, name);
            }

            // art/ lies beside page.js, the exports in that folder or in one below it.
            string source = new[] { Path.Combine(m_Beside, path), Path.Combine(m_Beside, "..", path) }.FirstOrDefault(File.Exists) ?? throw new FileNotFoundException($"no picture {path} in {m_Beside} or beside it");
            if (asSprite) StandIns.Add(Path.GetFileNameWithoutExtension(path));
            string target = m_Folder + "/" + Path.GetFileName(path);
            bool isNew = !File.Exists(target);
            Directory.CreateDirectory(m_Folder);
            File.Copy(source, target, true);
            if (isNew) Import(target, asSprite, Vector4.zero);
            else AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
            return (target, null);
        }

        private static void Import(string path, bool asSprite, Vector4 border)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = asSprite ? TextureImporterType.Sprite : TextureImporterType.Default;
            if (asSprite)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = border;
            }

            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = !asSprite;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        private Material MaterialFor(string name, string shader)
        {
            string path = $"{m_Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            Directory.CreateDirectory(m_Folder);
            AssetDatabase.ImportAsset(m_Folder);
            material = new Material(Shader.Find(shader) ?? throw new InvalidOperationException("no shader " + shader));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
