using UnityEngine;
using UnityEditor;
using Peek.LoreMind.Editor.Scanner;

namespace Peek.LoreMind.Editor
{
    /// <summary>
    /// Welcome window that appears on first import of LoreMind.
    /// Guides users through API-first setup with optional voice support.
    /// </summary>
    public class LoreMindWelcomeWindow : EditorWindow
    {
        private static readonly string SHOWN_KEY = "LoreMind_WelcomeShown_v3";
        private static readonly Vector2 WINDOW_SIZE = new Vector2(550, 680);

        private Vector2 _scrollPosition;
        private GUIStyle _headerStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _stepStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _smallButtonStyle;
        private GUIStyle _boxStyle;
        private GUIStyle _centeredStyle;
        private GUIStyle _linkStyle;
        private Texture2D _bannerTexture;
        private GUIStyle _scannerCtaStyle;
        private GUIStyle _scannerSubtitleStyle;
        private Texture2D _scannerCtaTexture;
        private Texture2D _scannerCtaHoverTexture;
        private bool _stylesInitialized;

        [InitializeOnLoadMethod]
        private static void CheckFirstRun()
        {
            // No windows in batch mode (command-line exports, CI test runs)
            // https://docs.unity3d.com/ScriptReference/Application-isBatchMode.html
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool(SHOWN_KEY, false) && !EditorPrefs.GetBool(SHOWN_KEY, false))
                {
                    ShowWindow();
                }
            };
        }

        [MenuItem("Window/LoreMind/Welcome", false, 100)]
        public static void ShowWindow()
        {
            var window = GetWindow<LoreMindWelcomeWindow>(true, "Welcome to LoreMind", true);
            window.minSize = WINDOW_SIZE;
            window.maxSize = WINDOW_SIZE;
            window.position = new Rect(
                Screen.width / 2 - WINDOW_SIZE.x / 2,
                Screen.height / 2 - WINDOW_SIZE.y / 2,
                WINDOW_SIZE.x,
                WINDOW_SIZE.y);
            window.Show();

            SessionState.SetBool(SHOWN_KEY, true);
        }

        private void InitStyles()
        {
            if (_stylesInitialized) return;

            _headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            _subHeaderStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                margin = new RectOffset(0, 0, 10, 5)
            };

            _stepStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                margin = new RectOffset(0, 0, 5, 2)
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                padding = new RectOffset(15, 15, 8, 8),
                margin = new RectOffset(5, 5, 3, 3)
            };

            _smallButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 11,
                padding = new RectOffset(10, 10, 5, 5)
            };

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(12, 12, 10, 10),
                margin = new RectOffset(5, 5, 5, 5)
            };

            _centeredStyle = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            _linkStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                normal = { textColor = new Color(0.690f, 0.471f, 0.804f) },  // purple-400 (#b078cd)
                hover = { textColor = new Color(0.886f, 0.451f, 0.376f) }    // coral-400 (#e27360)
            };

            // Create gradient banner
            _bannerTexture = new Texture2D(1, 100);
            Color[] colors = new Color[100];
            for (int i = 0; i < 100; i++)
            {
                float t = i / 100f;
                colors[i] = Color.Lerp(
                    new Color(0.761f, 0.314f, 0.271f),  // coral-500 (#C25045)
                    new Color(0.549f, 0.294f, 0.482f),  // purple-500 (#8C4B7B)
                    t);
            }
            _bannerTexture.SetPixels(colors);
            _bannerTexture.Apply();

            // Primary CTA — matches .lm-btn--primary (accent bg, white text, bold)
            _scannerCtaTexture = MakeSolidTexture(new Color(50/255f, 100/255f, 170/255f));       // --lm-accent
            _scannerCtaHoverTexture = MakeSolidTexture(new Color(65/255f, 115/255f, 190/255f));  // --lm-accent-hover

            _scannerCtaStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(20, 20, 8, 8),
                margin = new RectOffset(5, 5, 3, 3),
                normal = { background = _scannerCtaTexture, textColor = Color.white },
                hover = { background = _scannerCtaHoverTexture, textColor = Color.white },
                active = { background = _scannerCtaHoverTexture, textColor = Color.white }
            };

            _scannerSubtitleStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                fontStyle = FontStyle.Italic,
                wordWrap = true,
                normal = { textColor = EditorGUIUtility.isProSkin
                    ? new Color(0.55f, 0.65f, 0.80f)  // desaturated accent for dark
                    : new Color(0.25f, 0.40f, 0.60f)  // darker accent for light
                }
            };

            _stylesInitialized = true;
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            InitStyles();

            // Banner
            GUI.DrawTexture(new Rect(0, 0, position.width, 90), _bannerTexture);

            var titleRect = new Rect(0, 20, position.width, 30);
            GUI.Label(titleRect, "Welcome to LoreMind", _headerStyle);

            var subtitleRect = new Rect(0, 50, position.width, 20);
            GUI.Label(subtitleRect, "AI-Powered NPCs for Your Game", _centeredStyle);

            GUILayout.Space(95);

            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);

            // Getting Started Section
            using (new EditorGUILayout.VerticalScope(_boxStyle))
            {
                EditorGUILayout.LabelField("Get Started", _subHeaderStyle);
                GUILayout.Space(5);

                // Step 1
                EditorGUILayout.LabelField("1. Get your API Keys", _stepStyle);
                EditorGUILayout.LabelField(
                    "Create a project at loremind.peekgames.dev:\n" +
                    "- Editor Key (sk_editor_*) - for Unity Editor tools\n" +
                    "- Server Key (sk_server_*) - for testing NPC conversations",
                    EditorStyles.wordWrappedLabel);
                GUILayout.Space(3);
                if (GUILayout.Button("Open Dashboard", _smallButtonStyle, GUILayout.Width(120)))
                {
                    Application.OpenURL("https://loremind.peekgames.dev");
                }

                GUILayout.Space(10);

                // Step 2
                EditorGUILayout.LabelField("2. Configure LoreMind", _stepStyle);
                EditorGUILayout.LabelField(
                    "Enter your API keys in the Control Panel and validate your configuration.",
                    EditorStyles.wordWrappedLabel);
                GUILayout.Space(3);
                if (GUILayout.Button("Open Control Panel", _smallButtonStyle, GUILayout.Width(140)))
                {
                    Close();
                    EditorApplication.ExecuteMenuItem("Window/LoreMind/Control Panel");
                }
            }

            GUILayout.Space(8);

            // Lore Scanner Callout
            using (new EditorGUILayout.VerticalScope(_boxStyle))
            {
                EditorGUILayout.LabelField("3. Import Your Lore", _subHeaderStyle);
                GUILayout.Space(3);
                EditorGUILayout.LabelField(
                    "Already have game lore? The Lore Scanner finds and analyzes " +
                    "lore across your project, then uses AI to extract and structure " +
                    "it into your knowledge base automatically.",
                    EditorStyles.wordWrappedLabel);
                GUILayout.Space(8);

                if (GUILayout.Button("Open Lore Scanner", _scannerCtaStyle, GUILayout.Height(32)))
                {
                    Close();
                    LoreMindScannerWindow.ShowWindow();
                }

                GUILayout.Space(2);
                GUILayout.Label(
                    "Recommended for existing games with lore. " +
                    "You can also add lore manually from the dashboard.",
                    _scannerSubtitleStyle);
            }

            GUILayout.Space(8);

            // Step 4: Add NPCs
            using (new EditorGUILayout.VerticalScope(_boxStyle))
            {
                EditorGUILayout.LabelField("4. Add NPCs to Your Scene", _subHeaderStyle);
                GUILayout.Space(5);
                EditorGUILayout.LabelField(
                    "Create Entity Minds on the dashboard to define your NPC personalities " +
                    "and knowledge, sync them in the Control Panel, then add LoreMindNPC " +
                    "components to your characters.",
                    EditorStyles.wordWrappedLabel);
                GUILayout.Space(3);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add NPC to Scene", _smallButtonStyle, GUILayout.Width(130)))
                    {
                        Close();
                        LoreMindSetupWizard.CreateNPC();
                    }
                    GUILayout.Space(5);
                    if (GUILayout.Button("View Documentation", _smallButtonStyle, GUILayout.Width(130)))
                    {
                        Application.OpenURL("https://peekgames.dev/docs/loremind-unity-sdk");
                    }
                }
            }

            GUILayout.Space(8);

            // Before You Ship note
            using (new EditorGUILayout.VerticalScope(_boxStyle))
            {
                EditorGUILayout.LabelField("Before You Ship", _subHeaderStyle);
                GUILayout.Space(3);
                EditorGUILayout.LabelField(
                    "The Server API Key is for Editor testing only. In production, " +
                    "your game server calls LoreMind - the key never ships with your game.",
                    EditorStyles.wordWrappedLabel);
            }

            GUILayout.Space(8);

            // Code Example
            using (new EditorGUILayout.VerticalScope(_boxStyle))
            {
                EditorGUILayout.LabelField("Quick Code Example", _subHeaderStyle);
                GUILayout.Space(3);

                string codeExample =
                    "// Get response from an NPC\n" +
                    "var npc = GetComponent<LoreMindNPC>();\n" +
                    "var response = await npc.RespondAsync(\"Hello tavern keeper!\");\n" +
                    "dialogueUI.ShowText(response.Text);";

                EditorGUILayout.SelectableLabel(codeExample, EditorStyles.textArea, GUILayout.Height(70));
            }

            GUILayout.Space(8);

            // Voice Input (Optional)
            using (new EditorGUILayout.VerticalScope(_boxStyle))
            {
                EditorGUILayout.LabelField("Voice Input (Optional)", _subHeaderStyle);
                GUILayout.Space(3);

                EditorGUILayout.LabelField(
                    "Let players talk to NPCs using their microphone. " +
                    "Requires the whisper.unity package for local speech-to-text.",
                    EditorStyles.wordWrappedLabel);

                GUILayout.Space(5);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Learn More", _smallButtonStyle, GUILayout.Width(100)))
                    {
                        Application.OpenURL("https://peekgames.dev/docs/loremind-unity-sdk/voice-input");
                    }
                    GUILayout.Space(5);
                    if (GUILayout.Button("Add Voice Input", _smallButtonStyle, GUILayout.Width(110)))
                    {
                        Close();
                        LoreMindSetupWizard.CreatePlayerVoiceInput();
                    }
                }
            }

            GUILayout.Space(8);

            // Resources
            using (new EditorGUILayout.VerticalScope(_boxStyle))
            {
                EditorGUILayout.LabelField("Resources", _subHeaderStyle);
                GUILayout.Space(5);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Documentation", _buttonStyle))
                    {
                        Application.OpenURL("https://peekgames.dev/docs/loremind-unity-sdk");
                    }

                    if (GUILayout.Button("API Reference", _buttonStyle))
                    {
                        Application.OpenURL("https://peekgames.dev/docs/loremind-unity-sdk/api-reference");
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Examples", _buttonStyle))
                    {
                        Application.OpenURL("https://peekgames.dev/docs/loremind-unity-sdk");
                    }

                    if (GUILayout.Button("Support", _buttonStyle))
                    {
                        Application.OpenURL("https://peekgames.dev/support");
                    }
                }
            }

            EditorGUILayout.EndScrollView();

            GUILayout.FlexibleSpace();

            // Footer
            GUILayout.Space(5);
            using (new EditorGUILayout.HorizontalScope())
            {
                var doNotShowAgain = EditorPrefs.GetBool(SHOWN_KEY, false);
                var newValue = EditorGUILayout.Toggle("Don't show again", doNotShowAgain);
                if (newValue != doNotShowAgain)
                {
                    EditorPrefs.SetBool(SHOWN_KEY, newValue);
                }

                GUILayout.FlexibleSpace();

                if (GUILayout.Button("Get Started", GUILayout.Width(100)))
                {
                    Close();
                    EditorApplication.ExecuteMenuItem("Window/LoreMind/Control Panel");
                }
            }
            GUILayout.Space(8);
        }

        private void OnDestroy()
        {
            if (_bannerTexture != null) DestroyImmediate(_bannerTexture);
            if (_scannerCtaTexture != null) DestroyImmediate(_scannerCtaTexture);
            if (_scannerCtaHoverTexture != null) DestroyImmediate(_scannerCtaHoverTexture);
        }
    }
}
