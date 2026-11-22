using UnityEditor;
using UnityEngine.UIElements;

namespace Peek.LoreMind.Editor.UI
{
    /// <summary>
    /// Static stylesheet loader for LoreMind editor UI.
    /// Prevents repeated AssetDatabase lookups by caching loaded stylesheets.
    /// </summary>
    public static class LoreMindEditorResources
    {
        /// <summary>The package's stylesheet folder. Package assets load by their Packages/ path.</summary>
        internal const string StylesFolder = "Packages/dev.peekgames.loremind/Editor/UI/Styles";

        private static StyleSheet _commonStyleSheet;
        private static StyleSheet _inspectorStyleSheet;
        private static StyleSheet _windowStyleSheet;
        private static StyleSheet _scannerStyleSheet;

        public static StyleSheet CommonStyleSheet => _commonStyleSheet ??=
            AssetDatabase.LoadAssetAtPath<StyleSheet>(
                StylesFolder + "/LoreMindCommon.uss");

        public static StyleSheet InspectorStyleSheet => _inspectorStyleSheet ??=
            AssetDatabase.LoadAssetAtPath<StyleSheet>(
                StylesFolder + "/LoreMindInspector.uss");

        public static StyleSheet WindowStyleSheet => _windowStyleSheet ??=
            AssetDatabase.LoadAssetAtPath<StyleSheet>(
                StylesFolder + "/LoreMindWindow.uss");

        public static StyleSheet ScannerStyleSheet => _scannerStyleSheet ??=
            AssetDatabase.LoadAssetAtPath<StyleSheet>(
                StylesFolder + "/LoreMindScanner.uss");

        /// <summary>
        /// Apply common styles to a VisualElement root.
        /// </summary>
        public static void ApplyCommonStyles(VisualElement root)
        {
            if (CommonStyleSheet != null) root.styleSheets.Add(CommonStyleSheet);
        }

        /// <summary>
        /// Apply common + inspector styles to a VisualElement root.
        /// </summary>
        public static void ApplyInspectorStyles(VisualElement root)
        {
            ApplyCommonStyles(root);
            if (InspectorStyleSheet != null) root.styleSheets.Add(InspectorStyleSheet);
        }

        /// <summary>
        /// Apply common + window styles to a VisualElement root.
        /// </summary>
        public static void ApplyWindowStyles(VisualElement root)
        {
            ApplyCommonStyles(root);
            if (WindowStyleSheet != null) root.styleSheets.Add(WindowStyleSheet);
        }

        /// <summary>
        /// Apply common + window + scanner styles to a VisualElement root.
        /// </summary>
        public static void ApplyScannerStyles(VisualElement root)
        {
            ApplyWindowStyles(root);
            if (ScannerStyleSheet != null) root.styleSheets.Add(ScannerStyleSheet);
        }
    }
}
