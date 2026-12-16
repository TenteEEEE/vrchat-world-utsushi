#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Utsushi;
using VRC.SDK3.Components;
using VRC.SDKBase;
using VRC.Udon;
using P = Utsushi.UtsushiPrompter;

namespace UtsushiEditor
{
    // Builds the prompter hierarchy. Layout numbers are canvas pixels (UtsushiPrompter.Pixel metres each) with the
    // origin at the canvas centre; the shared ones live on UtsushiPrompter so runtime and installer cannot drift.
    // Colours are not decided here: every graphic is registered under a palette role and UtsushiPrompter paints it.
    public static partial class UtsushiInstaller
    {
        private enum Fill { None, Base, Raised, Rule, Accent, Primary }
        private enum Ink { None, Ink, Muted, OnPrimary }

        private sealed class Roles
        {
            public readonly List<Image> Base = new List<Image>(), Raised = new List<Image>(), Rule = new List<Image>(),
                Accent = new List<Image>(), Primary = new List<Image>();
            public readonly List<TMP_Text> Ink = new List<TMP_Text>(), Muted = new List<TMP_Text>(), OnPrimary = new List<TMP_Text>();
        }

        private sealed class Kit
        {
            public UtsushiPrompter Prompter;
            public UdonBehaviour Udon;
            public TMP_FontAsset Font;
            public Sprite Round;
            public readonly Roles Card = new Roles(), Station = new Roles();
            public Roles Current;
        }

        // ---------- menu ----------

        [MenuItem("Tools/TenteEEEE/Utsushi/プロンプターをシーンに置く")]
        public static void InstallPrompter()
        {
            if (Application.isPlaying || !EnsureTextResources() || !CheckProgramsCompiled()) return;
            var scene = SceneManager.GetActiveScene();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (!font) throw new System.InvalidOperationException("Missing font: " + FontPath);
            UtsushiSource source = null;
            foreach (var candidate in Object.FindObjectsByType<UtsushiSource>(FindObjectsSortMode.InstanceID))
            {
                if (!candidate.enabled || candidate.gameObject.scene != scene) continue;
                if (source) Debug.LogWarning("複数の Source があります。台本の参照先を確認してください。", source);
                else source = candidate;
            }
            if (!source) source = InstantiatePrefab(SourcePrefab, scene).GetComponent<UtsushiSource>();
            var root = new GameObject("Utsushi Prompter");
            Undo.RegisterCreatedObjectUndo(root, "Install Utsushi Prompter");
            root.transform.position = new Vector3(0, BoardHeight, 0);
            var p = BuildPrompter(root.transform, font);
            p.source = source;
            UdonSharpEditorUtility.CopyProxyToUdon(p);
            EditorUtility.SetDirty(p);
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = p.gameObject;
        }

        [MenuItem("Tools/TenteEEEE/Utsushi/プロンプターを作り直す")]
        public static void RebuildPrompters()
        {
            if (Application.isPlaying || !EnsureTextResources() || !CheckProgramsCompiled()) return;
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (!font) { Debug.LogError("フォントが見つかりません: " + FontPath); return; }
            var scene = SceneManager.GetActiveScene();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Rebuild Utsushi Prompter");
            foreach (var old in Object.FindObjectsByType<UtsushiPrompter>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (old.gameObject.scene != scene) continue;
                // Older versions kept the behaviour on the root; now the root is a plain holder.
                Transform root = old.transform.parent != null && (old.transform.name == "Card" || old.transform.name == "Handle")
                    ? old.transform.parent : old.transform;
                bool startInHud = old.startInHud;
                UtsushiSource source = old.source;
                string[] names = old.rangeNames;
                for (int i = root.childCount - 1; i >= 0; i--) Undo.DestroyObjectImmediate(root.GetChild(i).gameObject);
                foreach (var component in root.GetComponents<Component>())
                    if (!(component is Transform)) Undo.DestroyObjectImmediate(component);
                var p = BuildPrompter(root, font);
                p.source = source;
                p.rangeNames = names ?? new string[0];
                p.startInHud = startInHud;
                UdonSharpEditorUtility.CopyProxyToUdon(p);
                EditorUtility.SetDirty(p);
            }
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // ---------- hierarchy ----------

        private static UtsushiPrompter BuildPrompter(Transform root, TMP_FontAsset font)
        {
            EnsureDirectories();
            var handle = new GameObject("Handle");
            Undo.RegisterCreatedObjectUndo(handle, "Build Utsushi Prompter");
            handle.transform.SetParent(root, false);
            var p = handle.AddUdonSharpComponent<UtsushiPrompter>();
            var kit = new Kit { Prompter = p, Udon = UdonSharpEditorUtility.GetBackingUdonBehaviour(p), Font = font, Round = EnsureRoundSprite() };

            // Laid out beside the station so the scene view shows the card as it looks in use.
            var displayAt = new Vector3(0.85f, 0.25f, 0f);
            handle.transform.localPosition = displayAt - new Vector3(0f, P.GripToFace, 0f);
            BuildHandle(p, handle);

            var display = new GameObject("Display");
            Undo.RegisterCreatedObjectUndo(display, "Build Utsushi Prompter");
            display.transform.SetParent(root, false);
            display.transform.localPosition = displayAt;
            p.display = display.transform;

            kit.Current = kit.Card;
            BuildGripFace(kit, root, handle.transform);
            BuildFace(kit, display.transform);
            BuildControls(kit, display.transform);
            BuildPanel(kit, display.transform);
            kit.Current = kit.Station;
            BuildStation(kit, root);

            AssignRoles(p, kit);
            // Same materials as the boards: depth-tested, so the card never shows through walls.
            ApplyMaterials(root.gameObject, font, EnsureUiMaterial(), EnsureTmpMaterial(font));
            p.RefreshAppearance();
            return p;
        }

        private static void BuildHandle(UtsushiPrompter p, GameObject handle)
        {
            var body = handle.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var grab = handle.AddComponent<BoxCollider>();
            grab.isTrigger = true;
            grab.size = new Vector3(P.FaceWidth * P.Pixel, P.GripHeight * P.Pixel, 0.02f);
            p.grab = grab;
            var pickup = handle.AddComponent<VRCPickup>();
            pickup.orientation = VRC_Pickup.PickupOrientation.Any;
            pickup.AutoHold = VRC_Pickup.AutoHoldMode.Yes;
            pickup.InteractionText = "持つ";
            pickup.UseText = "次へ（長押しで戻る）";
            pickup.proximity = 0.3f;
            pickup.allowManipulationWhenEquipped = true;
            p.pickup = pickup;

            // VRChat outlines a pickup's renderers when a hand comes near; a pickup without one gets a grey box drawn
            // over its collider, which covered the grip. These meshes have the shape of the bar and the remote and a
            // material that draws nothing, so only the outline shows, whatever the theme or transparency.
            var material = EnsureOutlineMaterial();
            p.barOutline = Outline(handle.transform, "BarOutline", material,
                EnsureOutlineMesh("Utsushi Bar Outline.asset", P.FaceWidth - 4f, P.GripHeight - 4f, P.GripHeight / 2f - 2f));
            p.remoteOutline = Outline(handle.transform, "RemoteOutline", material,
                EnsureOutlineMesh("Utsushi Remote Outline.asset", P.RemoteWidth - 4f, P.RemoteHeight - 4f, P.RemoteWidth / 2f - 2f));
            p.remoteOutline.enabled = false;
        }

        private static MeshRenderer Outline(Transform handle, string name, Material material, Mesh mesh)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(handle, false);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return renderer;
        }

        // A flat rounded rectangle in metres (sizes in canvas pixels), facing the reader (clockwise seen from -z).
        private static Mesh EnsureOutlineMesh(string file, float width, float height, float radius)
        {
            string path = RootDir + "Generated/" + file;
            const int segments = 8;
            float r = radius * P.Pixel, cx = width / 2f * P.Pixel - r, cy = height / 2f * P.Pixel - r;
            var vertices = new List<Vector3> { Vector3.zero };
            for (int corner = 0; corner < 4; corner++)
            {
                // Bottom-right, top-right, top-left, bottom-left: counter-clockwise seen from -z.
                float sx = corner == 0 || corner == 1 ? cx : -cx, sy = corner == 1 || corner == 2 ? cy : -cy;
                for (int i = 0; i <= segments; i++)
                {
                    float a = Mathf.PI / 2f * (corner - 1 + (float)i / segments);
                    vertices.Add(new Vector3(sx + Mathf.Cos(a) * r, sy + Mathf.Sin(a) * r, 0f));
                }
            }
            var triangles = new List<int>();
            int ring = vertices.Count - 1;
            for (int i = 0; i < ring; i++) triangles.AddRange(new[] { 0, 1 + (i + 1) % ring, 1 + i });

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created) mesh = new Mesh { name = System.IO.Path.GetFileNameWithoutExtension(file) };
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Material EnsureOutlineMaterial()
        {
            string path = RootDir + "Generated/Utsushi Outline Only.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(RootDir + "Shaders/Utsushi Outline Only.shader");
            if (shader == null) throw new System.InvalidOperationException("Missing shader: Utsushi/Outline Only");
            material = new Material(shader) { name = "Utsushi Outline Only" };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // The handle's face. A sibling of the handle (not a child) so the pickup highlight never hides it.
        // Hand-held it is the bar under the card; in HUD mode a presenter remote held in one hand.
        private static void BuildGripFace(Kit kit, Transform root, Transform handle)
        {
            var p = kit.Prompter;
            var canvas = DisplayCanvas(root, "GripFace", new Vector2(P.FaceWidth, P.RemoteHeight));
            canvas.SetPositionAndRotation(handle.position, handle.rotation);
            p.gripFace = canvas;

            var bar = Group(canvas, "Bar", P.FaceWidth, P.GripHeight);
            p.bar = bar.gameObject;
            Rounded(kit, bar, "Grip", 0, 0, P.FaceWidth, P.GripHeight, P.GripHeight / 2f, Fill.Raised);
            for (int side = -1; side <= 1; side += 2)
                for (int ridge = 0; ridge < 3; ridge++)
                    Rounded(kit, bar, "Ridge", side * (420f - ridge * 14f), 0, 4, 40, 2, Fill.Rule);
            Text(kit, bar, "Hint", 24, 0, 0, 760, 48, TextAlignmentOptions.Center, Ink.Muted, "トリガーで次へ　・　長押しで戻る");

            // Like a presentation clicker: the big button is next (the trigger), the small one back (a long press).
            var remote = Group(canvas, "Remote", P.RemoteWidth, P.RemoteHeight);
            p.remote = remote.gameObject;
            Rounded(kit, remote, "Body", 0, 0, P.RemoteWidth, P.RemoteHeight, P.RemoteWidth / 2f, Fill.Raised);
            p.remotePosition = Text(kit, remote, "Position", 22, 0, 166, 140, 32, TextAlignmentOptions.Center, Ink.Muted);
            Rounded(kit, remote, "Next", 0, 70, 124, 124, 62, Fill.Primary);
            Text(kit, remote, "NextMark", 46, 5, 70, 100, 100, TextAlignmentOptions.Center, Ink.OnPrimary, "▶");
            Text(kit, remote, "NextCaption", 22, 0, -10, 150, 32, TextAlignmentOptions.Center, Ink.Muted, "次へ");
            Rounded(kit, remote, "Back", 0, -86, 84, 84, 42, Fill.Base);
            Text(kit, remote, "BackMark", 30, -3, -86, 70, 70, TextAlignmentOptions.Center, Ink.Ink, "◀");
            Text(kit, remote, "BackCaption", 20, 0, -150, 156, 30, TextAlignmentOptions.Center, Ink.Muted, "長押しで戻る");
            for (int ridge = 0; ridge < 3; ridge++)
                Rounded(kit, remote, "Ridge", 0, -186 - ridge * 10f, 44, 4, 2, Fill.Rule);
            remote.gameObject.SetActive(false);
        }

        private static Transform Group(Transform parent, string name, float width, float height)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            Place((RectTransform)obj.transform, 0, 0, width, height);
            return obj.transform;
        }

        // Read-only canvas: no raycaster or collider, so it never takes the laser from the buttons.
        private static void BuildFace(Kit kit, Transform display)
        {
            var p = kit.Prompter;
            var t = DisplayCanvas(display, "Face", new Vector2(P.FaceWidth, P.FaceHeight));
            float left = -P.FaceWidth / 2f + P.Padding, width = P.FaceWidth - P.Padding * 2f;
            Rounded(kit, t, "Card", 0, 0, P.FaceWidth, P.FaceHeight, 28, Fill.Base);

            p.sceneTitle = Text(kit, t, "Scene", 34, left + 320, P.HeaderY, 640, 56, TextAlignmentOptions.MidlineLeft, Ink.Ink, "", true, true);
            p.sceneTitle.overflowMode = TextOverflowModes.Ellipsis;
            p.position = Text(kit, t, "Position", 24, -left - 140, P.HeaderY, 280, 56, TextAlignmentOptions.MidlineRight, Ink.Muted, "", true);
            Rounded(kit, t, "Track", 0, P.TrackY, width, 4, 2, Fill.Rule);
            p.progressFill = LeftAnchored(Rounded(kit, t, "ProgressFill", 0, P.TrackY, width, 4, 2, Fill.Accent), left);

            var highlight = Rounded(kit, t, "Highlight", 0, 0, width + 16, P.IndexRowHeight, 12, Fill.None);
            p.highlightImage = highlight;
            p.highlight = highlight.rectTransform;
            highlight.gameObject.SetActive(false);

            p.lineTexts = new TMP_Text[P.LineSlots];
            p.lineRects = new RectTransform[P.LineSlots];
            p.indexTimes = new TMP_Text[P.LineSlots];
            for (int i = 0; i < P.LineSlots; i++)
            {
                // Colours of script lines depend on the line, so they are not registered under a role.
                var line = Text(kit, t, "Line " + i, 32, 0, 0, width, 48, TextAlignmentOptions.TopLeft, Ink.None, "", true);
                line.enableWordWrapping = true;
                p.lineTexts[i] = line;
                p.lineRects[i] = line.rectTransform;
                // Index rows are 120 px narrower and centred 60 px left; the time is placed at the body's right edge.
                p.indexTimes[i] = Text(kit, line.transform, "Time", 28, width / 2f + 60f - 55f, 0, 110, P.IndexRowHeight,
                    TextAlignmentOptions.MidlineRight, Ink.None);
                p.indexTimes[i].gameObject.SetActive(false);
            }

            Rounded(kit, t, "Divider", 0, P.DividerY, width, 2, 0, Fill.Rule);
            p.holdFill = LeftAnchored(Rounded(kit, t, "HoldFill", 0, P.DividerY, width, 4, 2, Fill.Accent), left);
            p.holdFill.gameObject.SetActive(false);
            p.footer = Text(kit, t, "Footer", 24, left + 320, P.FooterY, 640, 48, TextAlignmentOptions.MidlineLeft, Ink.None, "", true);
            p.footer.overflowMode = TextOverflowModes.Ellipsis;
            p.clock = Text(kit, t, "Clock", 24, -left - 140, P.FooterY, 280, 48, TextAlignmentOptions.MidlineRight, Ink.Muted, "", true);
        }

        // Pointer buttons under the face. Settings is used rarely, so it is a small "more" button at the end.
        private static void BuildControls(Kit kit, Transform display)
        {
            var p = kit.Prompter;
            var t = InteractiveCanvas(display, "Controls", new Vector2(P.FaceWidth, P.ButtonHeight));
            t.localPosition = new Vector3(0, -(P.FaceHeight / 2f + P.Gap + P.ButtonHeight / 2f) * P.Pixel, 0);
            const float back = 220f, index = 170f, more = P.ButtonHeight;
            const float next = P.FaceWidth - back - index - more - P.Gap * 3f;
            float x = -P.FaceWidth / 2f;
            p.backLabel = Button(kit, t, nameof(P.Previous), "戻る", x + back / 2f, 0, back, P.ButtonHeight, 20, Fill.Raised).label;
            x += back + P.Gap;
            p.indexLabel = Button(kit, t, nameof(P.ToggleIndex), "目次", x + index / 2f, 0, index, P.ButtonHeight, 20, Fill.Raised).label;
            x += index + P.Gap;
            var nextButton = Button(kit, t, nameof(P.Next), "次へ", x + next / 2f, 0, next, P.ButtonHeight, 20, Fill.None, Ink.None);
            p.nextImage = nextButton.image;
            p.nextLabel = nextButton.label;
            p.nextLabel.fontSize = 30;
            x += next + P.Gap;
            var settings = Button(kit, t, nameof(P.ToggleSettings), "", x + more / 2f, 0, more, P.ButtonHeight, 20, Fill.None, Ink.None);
            p.settingsImage = settings.image;
            Object.DestroyImmediate(settings.label.gameObject);
            // A gear, the sign readers already know for settings; the font has no glyph for it.
            p.settingsIcon = CreateImage(settings.image.transform, "Gear", Color.white);
            p.settingsIcon.sprite = EnsureGearSprite();
            p.settingsIcon.raycastTarget = false;
            Place(p.settingsIcon.rectTransform, 0, 0, 44, 44);
        }

        // Reader settings, beside the face so the script stays visible while it is adjusted. Three tabs keep each page
        // short: 文字 (text), カード (card) and 表示 (hand-held or HUD, and where the HUD sits).
        private static void BuildPanel(Kit kit, Transform display)
        {
            var p = kit.Prompter;
            var t = InteractiveCanvas(display, "Panel", new Vector2(P.PanelWidth, P.PanelHeight));
            t.localPosition = new Vector3(P.FaceWidth / 2f + P.PanelGap + P.PanelWidth / 2f, P.FaceHeight / 2f - P.PanelHeight / 2f, 0) * P.Pixel;
            p.panel = t.gameObject;
            const float inner = P.PanelWidth - 64f, top = P.PanelHeight / 2f, tabY = top - 120f;
            Rounded(kit, t, "Card", 0, 0, P.PanelWidth, P.PanelHeight, 28, Fill.Base);
            Text(kit, t, "Title", 30, 0, top - 52, inner, 48, TextAlignmentOptions.MidlineLeft, Ink.Ink, "設定", false, true);

            string[] tabs = { "文字", "カード", "表示" };
            string[] tabEvents = { nameof(P.ShowTextTab), nameof(P.ShowCardTab), nameof(P.ShowViewTab) };
            p.tabButtons = new Image[3];
            p.tabLabels = new TMP_Text[3];
            p.tabMarks = new Image[3];
            p.tabPages = new GameObject[3];
            const float tabGap = 8f, tabWidth = (inner - tabGap * 2f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                float x = -inner / 2f + tabWidth / 2f + i * (tabWidth + tabGap);
                var b = Button(kit, t, tabEvents[i], tabs[i], x, tabY, tabWidth, 60, 14, Fill.None, Ink.None);
                b.label.fontSize = 26;
                p.tabButtons[i] = b.image;
                p.tabLabels[i] = b.label;
                p.tabMarks[i] = Rounded(kit, b.image.transform, "Mark", 0, -26, tabWidth - 48f, 4, 2, Fill.Accent);
                p.tabPages[i] = Group(t, "Page " + tabs[i], P.PanelWidth, P.PanelHeight).gameObject;
            }
            Rounded(kit, t, "TabRule", 0, tabY - 44, inner, 2, 0, Fill.Rule);

            p.stepLabels = new TMP_Text[12];
            float y = top - 214f;

            var page = p.tabPages[0].transform;
            Caption(kit, page, y, inner, "文字の大きさ");
            p.textValue = Stepper(kit, page, y - 62, nameof(P.TextSmaller), nameof(P.TextLarger), p.stepLabels, 0, "−", "＋");
            p.textTicks = Ticks(kit, page, y - 115, 9);
            Caption(kit, page, y - 162, inner, "行間");
            Segmented(kit, page, y - 220, inner, new[] { "狭い", "標準", "広い" },
                new[] { nameof(P.SpacingTight), nameof(P.SpacingNormal), nameof(P.SpacingLoose) }, out p.spacingSegments, out p.spacingLabels);

            page = p.tabPages[1].transform;
            Caption(kit, page, y, inner, "カードの大きさ");
            p.cardValue = Stepper(kit, page, y - 62, nameof(P.CardSmaller), nameof(P.CardLarger), p.stepLabels, 2, "−", "＋");
            p.cardTicks = Ticks(kit, page, y - 115, 9);
            Caption(kit, page, y - 162, inner, "透明度");
            p.transparencyValue = Stepper(kit, page, y - 224, nameof(P.LessTransparent), nameof(P.MoreTransparent), p.stepLabels, 4, "−", "＋");
            p.transparencyTicks = Ticks(kit, page, y - 277, 6);
            Caption(kit, page, y - 324, inner, "配色");
            Segmented(kit, page, y - 382, inner, new[] { "ダーク", "ライト" },
                new[] { nameof(P.SetDark), nameof(P.SetLight) }, out p.themeSegments, out p.themeLabels);

            page = p.tabPages[2].transform;
            Caption(kit, page, y, inner, "表示");
            Segmented(kit, page, y - 58, inner, new[] { "手持ち", "HUD" },
                new[] { nameof(P.SetHand), nameof(P.SetHud) }, out p.modeSegments, out p.modeLabels);
            p.hudCaptions = new TMP_Text[3];
            p.hudCaptions[0] = Caption(kit, page, y - 134, inner, "HUD の高さ");
            p.heightValue = Stepper(kit, page, y - 196, nameof(P.HudLower), nameof(P.HudHigher), p.stepLabels, 6, "▼", "▲");
            p.heightTicks = Ticks(kit, page, y - 249, 7);
            p.hudCaptions[1] = Caption(kit, page, y - 296, inner, "HUD の左右");
            p.sideValue = Stepper(kit, page, y - 358, nameof(P.HudLeft), nameof(P.HudRight), p.stepLabels, 8, "◀", "▶");
            p.sideTicks = Ticks(kit, page, y - 411, 9);
            p.hudCaptions[2] = Caption(kit, page, y - 458, inner, "HUD の距離");
            p.distanceValue = Stepper(kit, page, y - 520, nameof(P.HudNearer), nameof(P.HudFarther), p.stepLabels, 10, "−", "＋");
            p.distanceTicks = Ticks(kit, page, y - 573, 7);
            p.heightValue.fontSize = p.sideValue.fontSize = p.distanceValue.fontSize = 32;

            const float half = (inner - P.Gap) / 2f;
            Button(kit, t, nameof(P.EndSession), "台本を閉じる", -(half + P.Gap) / 2f, -top + 64, half, 64, 16, Fill.Raised).label.fontSize = 26;
            Button(kit, t, nameof(P.ToggleSettings), "完了", (half + P.Gap) / 2f, -top + 64, half, 64, 16, Fill.Primary);
            t.gameObject.SetActive(false);
        }

        private static void BuildStation(Kit kit, Transform root)
        {
            var p = kit.Prompter;
            var t = InteractiveCanvas(root, "Station", new Vector2(P.StationWidth, P.StationHeight));
            t.localScale = Vector3.one * 0.001f;
            float inner = P.StationWidth - P.Padding * 2f, left = -inner / 2f, top = P.StationHeight / 2f;
            Rounded(kit, t, "Card", 0, 0, P.StationWidth, P.StationHeight, 28, Fill.Base);
            Text(kit, t, "Caption", 24, 0, top - 44, inner, 40, TextAlignmentOptions.MidlineLeft, Ink.Muted, "プロンプター");

            p.selectorPrevious = Button(kit, t, nameof(P.SelectPrevious), "◀", left + 36, top - 116, 72, 72, 36, Fill.Raised).image.gameObject;
            p.selectorNext = Button(kit, t, nameof(P.SelectNext), "▶", -left - 36, top - 116, 72, 72, 36, Fill.Raised).image.gameObject;
            p.selectionLabel = Text(kit, t, "Script", 40, 0, top - 116, inner - 200, 64, TextAlignmentOptions.Center, Ink.Ink, "", false, true);
            p.selectionLabel.overflowMode = TextOverflowModes.Ellipsis;
            p.countLabel = Text(kit, t, "Count", 22, 0, top - 168, inner, 32, TextAlignmentOptions.Center, Ink.Muted);

            var start = Button(kit, t, nameof(P.Begin), "台本を開く", 0, top - 246, inner, 88, 20, Fill.Primary);
            p.startButton = start.image.gameObject;
            p.startRect = start.image.rectTransform;
            p.startLabel = start.label;
            p.startLabel.fontSize = 32;
            p.closeButton = Button(kit, t, nameof(P.EndSession), "閉じる", -left - P.StationCloseWidth / 2f, top - 246,
                P.StationCloseWidth, 88, 20, Fill.Raised).image.gameObject;
            p.closeButton.SetActive(false);
            p.status = Text(kit, t, "Status", 24, 0, top - 320, inner, 36, TextAlignmentOptions.Center, Ink.Muted);
            p.status.overflowMode = TextOverflowModes.Ellipsis;

            Rounded(kit, t, "Divider", 0, top - 362, inner, 2, 0, Fill.Rule);
            Text(kit, t, "ModeCaption", 24, left + 100, top - 414, 200, 64, TextAlignmentOptions.MidlineLeft, Ink.Muted, "表示");
            Segmented(kit, t, top - 414, 492, new[] { "手持ち", "HUD" }, new[] { nameof(P.SetHand), nameof(P.SetHud) },
                out p.stationModeSegments, out p.stationModeLabels, -left - 246);
            Text(kit, t, "HelpVr", 20, 0, top - 476, inner, 30, TextAlignmentOptions.MidlineLeft, Ink.Muted,
                "VR　持ち手をつかみ、トリガーで次へ・長押しで戻る");
            Text(kit, t, "HelpDesktop", 20, 0, top - 510, inner, 30, TextAlignmentOptions.MidlineLeft, Ink.Muted,
                "PC　持ち手をクリックで持ち、クリックで次へ・長押しで戻る");
        }

        // ---------- composite controls ----------

        private static TMP_Text Caption(Kit kit, Transform parent, float y, float width, string text)
        {
            return Text(kit, parent, "Caption", 22, 0, y, width, 32, TextAlignmentOptions.MidlineLeft, Ink.Muted, text);
        }

        // [ less ]  value  [ more ]; their labels go to labels[first] and labels[first + 1]. Arrows are drawn smaller.
        private static TMP_Text Stepper(Kit kit, Transform parent, float y, string smaller, string larger, TMP_Text[] labels, int first,
            string less, string more)
        {
            const float button = 72f, span = P.PanelWidth - 64f;
            labels[first] = Button(kit, parent, smaller, less, -span / 2f + button / 2f, y, button, button, 18, Fill.Raised, Ink.None).label;
            labels[first + 1] = Button(kit, parent, larger, more, span / 2f - button / 2f, y, button, button, 18, Fill.Raised, Ink.None).label;
            labels[first].fontSize = labels[first + 1].fontSize = less == "−" ? 34 : 24;
            return Text(kit, parent, "Value", 40, 0, y, span - button * 2f - 32f, button, TextAlignmentOptions.Center, Ink.Ink, "", false, true);
        }

        // One tick per step; the runtime fills them up to the current step.
        private static Image[] Ticks(Kit kit, Transform parent, float y, int count)
        {
            const float gap = 8f, span = P.PanelWidth - 64f;
            float width = (span - gap * (count - 1)) / count;
            var ticks = new Image[count];
            for (int i = 0; i < count; i++)
                ticks[i] = Rounded(kit, parent, "Tick", -span / 2f + width / 2f + i * (width + gap), y, width, 6, 3, Fill.None);
            return ticks;
        }

        // Equal buttons side by side; the runtime highlights the active one.
        private static void Segmented(Kit kit, Transform parent, float y, float span, string[] captions, string[] events,
            out Image[] segments, out TMP_Text[] labels, float centre = 0f)
        {
            int n = captions.Length;
            const float gap = 8f;
            float width = (span - gap * (n - 1)) / n;
            segments = new Image[n];
            labels = new TMP_Text[n];
            for (int i = 0; i < n; i++)
            {
                var b = Button(kit, parent, events[i], captions[i], centre - span / 2f + width / 2f + i * (width + gap), y, width, 64, 16, Fill.None, Ink.None);
                b.label.fontSize = 26;
                segments[i] = b.image;
                labels[i] = b.label;
            }
        }

        // ---------- primitives ----------

        private static Transform DisplayCanvas(Transform parent, string name, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            obj.transform.SetParent(parent, false);
            obj.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)obj.transform).sizeDelta = size;
            obj.transform.localScale = Vector3.one * P.Pixel;
            return obj.transform;
        }

        private static Transform InteractiveCanvas(Transform parent, string name, Vector2 size)
        {
            var canvas = CreateCanvas(parent, name, size);
            canvas.transform.localScale = Vector3.one * P.Pixel;
            return canvas.transform;
        }

        private static Image Rounded(Kit kit, Transform parent, string name, float x, float y, float width, float height, float radius, Fill fill)
        {
            var image = CreateImage(parent, name, Color.white);
            Place(image.rectTransform, x, y, width, height);
            if (radius > 0f) Round(image, kit.Round, radius);
            Register(kit.Current, image, fill);
            return image;
        }

        private static TMP_Text Text(Kit kit, Transform parent, string name, float size, float x, float y, float width, float height,
            TextAlignmentOptions align, Ink ink, string text = "", bool rich = false, bool bold = false)
        {
            var t = CreateText(parent, name, size, kit.Font, align);
            Place(t.rectTransform, x, y, width, height);
            t.richText = rich;
            t.parseCtrlCharacters = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.text = text;
            Register(kit.Current, t, ink);
            return t;
        }

        private struct ButtonParts { public Image image; public TMP_Text label; }

        private static ButtonParts Button(Kit kit, Transform parent, string action, string caption, float x, float y,
            float width, float height, float radius, Fill fill, Ink ink = Ink.Ink)
        {
            var button = CreateButton(parent, kit.Font, false);
            button.name = action;
            var image = button.image;
            Place(image.rectTransform, x, y, width, height);
            Round(image, kit.Round, radius);
            Register(kit.Current, image, fill);
            var label = button.GetComponentInChildren<TMP_Text>();
            label.text = caption;
            label.fontSize = 28;
            label.richText = true;
            label.parseCtrlCharacters = false;
            Register(kit.Current, label, fill == Fill.Primary && ink == Ink.Ink ? Ink.OnPrimary : ink);
            UnityEventTools.AddStringPersistentListener(button.onClick, kit.Udon.SendCustomEvent, action);
            return new ButtonParts { image = image, label = label };
        }

        private static RectTransform LeftAnchored(Image image, float left)
        {
            var rect = image.rectTransform;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(left, rect.anchoredPosition.y);
            return rect;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static void Register(Roles roles, Image image, Fill fill)
        {
            switch (fill)
            {
                case Fill.Base: roles.Base.Add(image); break;
                case Fill.Raised: roles.Raised.Add(image); break;
                case Fill.Rule: roles.Rule.Add(image); break;
                case Fill.Accent: roles.Accent.Add(image); break;
                case Fill.Primary: roles.Primary.Add(image); break;
            }
        }

        private static void Register(Roles roles, TMP_Text text, Ink ink)
        {
            switch (ink)
            {
                case Ink.Ink: roles.Ink.Add(text); break;
                case Ink.Muted: roles.Muted.Add(text); break;
                case Ink.OnPrimary: roles.OnPrimary.Add(text); break;
            }
        }

        private static void AssignRoles(UtsushiPrompter p, Kit kit)
        {
            p.cardBase = kit.Card.Base.ToArray();
            p.cardRaised = kit.Card.Raised.ToArray();
            p.cardRule = kit.Card.Rule.ToArray();
            p.cardAccent = kit.Card.Accent.ToArray();
            p.cardPrimary = kit.Card.Primary.ToArray();
            p.cardInk = kit.Card.Ink.ToArray();
            p.cardMuted = kit.Card.Muted.ToArray();
            p.cardOnPrimary = kit.Card.OnPrimary.ToArray();
            p.stationBase = kit.Station.Base.ToArray();
            p.stationRaised = kit.Station.Raised.ToArray();
            p.stationRule = kit.Station.Rule.ToArray();
            p.stationPrimary = kit.Station.Primary.ToArray();
            p.stationInk = kit.Station.Ink.ToArray();
            p.stationMuted = kit.Station.Muted.ToArray();
            p.stationOnPrimary = kit.Station.OnPrimary.ToArray();
        }
    }
}
#endif
