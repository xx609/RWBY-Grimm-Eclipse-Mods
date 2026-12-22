using System.Collections.Generic;
using System.IO;
using InControl;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BetterController
{
    // Load the embedded keycaps only when a binding has no native artwork.
    internal sealed class PromptAtlas
    {
        private const int Size = 100;
        private readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        private Texture2D sheet;

        private void Load()
        {
            var assembly = typeof(PromptAtlas).Assembly;
            sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            sheet.hideFlags = HideFlags.HideAndDontSave;
            using (var reader = new BinaryReader(assembly.GetManifestResourceStream("Prompts.png")))
                if (!sheet.LoadImage(reader.ReadBytes((int)reader.BaseStream.Length)))
                    throw new InvalidDataException("Cannot load Better Controller prompt artwork.");
            sheet.wrapMode = TextureWrapMode.Clamp;
            using (var index = new StreamReader(assembly.GetManifestResourceStream("Prompts.txt")))
            {
                string id;
                int columns = sheet.width / Size;
                int i = 0;
                while ((id = index.ReadLine()) != null)
                {
                    int x = (i % columns) * Size, y = sheet.height - (i / columns + 1) * Size;
                    icons.Add(id, Create(id, sheet, new Rect(x, y, Size, Size)));
                    ++i;
                }
            }
        }

        private static Sprite Create(string id, Texture2D texture, Rect rect)
        {
            Sprite sprite = Sprite.Create(texture, rect, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = "BetterController." + id;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        internal Sprite Get(string id)
        {
            if (sheet == null) Load();
            Sprite sprite;
            return icons.TryGetValue(id, out sprite) ? sprite : icons["Unbound"];
        }

        // The game gives each prompt a single square Image. Fit every key of
        // the chord into it, with the last row centered for an odd key count.
        internal Sprite Chord(KeyCombo keys)
        {
            int columns = keys.Count > 4 ? 3 : 2;
            int rows = (keys.Count + columns - 1) / columns;
            int width = columns * Size;
            Texture2D texture = new Texture2D(width, width, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixels32(new Color32[width * width]);
            for (int i = 0; i < keys.Count; i++)
            {
                Rect rect = Get("Key." + keys.Get(i)).rect;
                int row = i / columns;
                int count = System.Math.Min(columns, keys.Count - row * columns);
                int x = (columns - count) * Size / 2 + i % columns * Size;
                int y = width - (columns - rows) * Size / 2 - (row + 1) * Size;
                texture.SetPixels(x, y, Size, Size, sheet.GetPixels((int)rect.x, (int)rect.y, Size, Size));
            }
            texture.Apply(false, true);
            return Create(keys.ToString(), texture, new Rect(0, 0, width, width));
        }

        internal void Dispose()
        {
            foreach (Sprite sprite in icons.Values) Object.Destroy(sprite);
            icons.Clear();
            if (sheet != null) Object.Destroy(sheet);
            sheet = null;
        }
    }
}
