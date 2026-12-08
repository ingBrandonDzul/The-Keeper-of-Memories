using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KeeperOfMemories.EditorTools
{
    /// <summary>
    /// Hace que el botón Play del editor arranque desde MainMenu (el flujo completo del juego),
    /// sea cual sea la escena abierta. Se desactiva en Tools › Keeper of Memories › Play desde el Menú
    /// para probar un nivel suelto. Si el editor abre con una escena vacía, abre MainMenu.
    /// </summary>
    [InitializeOnLoad]
    internal static class KeeperPlayFromMenu
    {
        const string MenuPath = "Tools/Keeper of Memories/Play desde el Menú";
        const string PrefKey = "KeeperOfMemories.PlayFromMenu";
        const string MainMenuPath = "Assets/_Project/Scenes/MainMenu.unity";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        static KeeperPlayFromMenu()
        {
            EditorApplication.delayCall += Apply;
        }

        static void Apply()
        {
            if (Application.isBatchMode) return;

            EditorSceneManager.playModeStartScene = Enabled
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath)
                : null;

            if (!EditorApplication.isPlayingOrWillChangePlaymode && string.IsNullOrEmpty(EditorSceneManager.GetActiveScene().path)
                && !EditorSceneManager.GetActiveScene().isDirty && System.IO.File.Exists(MainMenuPath))
            {
                EditorSceneManager.OpenScene(MainMenuPath);
            }
        }

        [MenuItem(MenuPath, priority = 20)]
        static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
            Debug.Log(Enabled
                ? "[Keeper] Play arranca desde MainMenu."
                : "[Keeper] Play arranca desde la escena abierta.");
        }

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }
    }
}
