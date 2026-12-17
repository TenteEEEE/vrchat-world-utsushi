#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;

namespace UtsushiEditor
{
    public static partial class UtsushiInstaller
    {
        private static Canvas CreateCanvas(Transform parent, string name, Vector2 size)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            obj.transform.SetParent(parent, false);
            obj.layer = 0;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one * 0.001f;
            obj.GetComponent<RectTransform>().sizeDelta = size;
            Canvas canvas = obj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 0;
            obj.AddComponent<VRCUiShape>();
            BoxCollider collider = obj.AddComponent<BoxCollider>();
            collider.size = new Vector3(size.x, size.y, 6f);
            collider.center = Vector3.zero;
            collider.isTrigger = true;
            return canvas;
        }
        private const string RoundSpriteFile = "Utsushi Round.png";
        private const int RoundSpriteSize = 64, RoundSpriteRadius = 24;
        private const string GearSpriteFile = "Utsushi Gear.png";
        private const int GearSpriteSize = 128;

        // Rounded corners from the shared 9-slice sprite; radius in canvas units (1 unit = 1 sprite pixel).
        private static void Round(Image image, Sprite round, float radius)
        {
            image.sprite = round;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = RoundSpriteRadius / radius;
        }

        private static Image CreateImage(Transform parent, string name, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
        private static TextMeshProUGUI CreateText(Transform parent, string name, float size, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            TextMeshProUGUI text = obj.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = new Color32(0xE8, 0xED, 0xF2, 0xFF);
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            return text;
        }
        private static Button CreateButton(Transform parent, TMP_FontAsset font, bool lightTheme)
        {
            GameObject obj = new GameObject("RefreshButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            Image image = obj.GetComponent<Image>();
            image.color = lightTheme ? new Color32(0x0F, 0x76, 0x6E, 0xFF) : new Color32(0x1F, 0x6F, 0x69, 0xFF);
            image.raycastTarget = true;
            Button button = obj.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.pressedColor = new Color(0.80f, 0.80f, 0.80f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = Color.white;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.1f;
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            TextMeshProUGUI label = CreateText(obj.transform, "Label", 28f, font, TextAlignmentOptions.Center);
            label.color = lightTheme ? new Color32(0xFF, 0xFF, 0xFF, 0xFF) : new Color32(0xF1, 0xF5, 0xF7, 0xFF);
            label.text = "更新";
            SetEdges(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return button;
        }
        private static void SetEdges(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
        }

        // A white rounded square for 9-slicing: corner radius RoundSpriteRadius px, border equal to the radius.
        // Image.pixelsPerUnitMultiplier scales the corner to the radius each graphic wants.
        private static Sprite EnsureRoundSprite()
        {
            const float size = RoundSpriteSize, r = RoundSpriteRadius;
            return GenerateSprite(RoundSpriteFile, RoundSpriteSize, r, (px, py) =>
            {
                float dx = Mathf.Max(r - px, px - (size - r), 0f), dy = Mathf.Max(r - py, py - (size - r), 0f);
                return dx * dx + dy * dy <= r * r;
            });
        }

        // A white eight-toothed gear with a hole, for the prompter's settings button.
        private static Sprite EnsureGearSprite()
        {
            const float centre = GearSpriteSize / 2f, tip = 58f, root = 45f, hole = 19f, teeth = 8f;
            return GenerateSprite(GearSpriteFile, GearSpriteSize, 0f, (px, py) =>
            {
                float dx = px - centre, dy = py - centre;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                if (distance < hole) return false;
                // Distance from the nearest tooth's centre line, in pitches (0 to 0.5); teeth taper towards the tip.
                float turn = (Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 1f) * teeth;
                float offset = Mathf.Abs(turn - Mathf.Round(turn));
                float edge = offset < 0.16f ? tip : offset < 0.26f ? Mathf.Lerp(tip, root, (offset - 0.16f) / 0.1f) : root;
                return distance <= edge;
            });
        }

        private static Sprite EnsureRingSprite()
        {
            return GenerateSprite("Utsushi Ring.png", 128, 0f, (px, py) =>
            {
                float dx = px - 64f, dy = py - 64f;
                float radius = dx * dx + dy * dy;
                return radius >= 50f * 50f && radius <= 60f * 60f;
            });
        }

        // Writes a white shape (4x4 supersampled coverage) as a sprite asset, unless an asset with that border exists.
        private static Sprite GenerateSprite(string file, int size, float border, System.Func<float, float, bool> inside)
        {
            string path = RootDir + "Generated/" + file;
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null && Mathf.Approximately(existing.border.x, border) && existing.texture.width == size) return existing;

            const int samples = 4;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int covered = 0;
                    for (int sy = 0; sy < samples; sy++)
                        for (int sx = 0; sx < samples; sx++)
                            if (inside(x + (sx + 0.5f) / samples, y + (sy + 0.5f) / samples)) covered++;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(covered * 255 / (samples * samples)));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new System.InvalidOperationException("Unable to load generated sprite: " + path);
            return sprite;
        }
    }
}
#endif
