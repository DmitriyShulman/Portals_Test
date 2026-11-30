using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// При импорте (в т.ч. .unitypackage) полностью очищает Build Settings
/// и прописывает туда только "Tech test 1" и "Tech test 2" — именно в этом порядке.
/// Положить в любую папку "Editor" внутри проекта.
/// </summary>
public class AutoAddScenesToBuildSettings : AssetPostprocessor
{
    // Имена сцен без .unity, в нужном порядке (индекс 0 = первая сцена в билде)
    private static readonly string[] TargetSceneNames = { "Tech test 1", "Tech test 2" };

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        bool sceneWasImported = importedAssets.Any(path => path.EndsWith(".unity"));
        if (!sceneWasImported)
            return;

        RebuildSceneList();
    }

    [MenuItem("Tools/Build Settings/Reset To Tech Test Scenes")]
    private static void RebuildSceneList()
    {
        var newScenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();

        foreach (var sceneName in TargetSceneNames)
        {
            string path = FindScenePath(sceneName);

            if (string.IsNullOrEmpty(path))
            {
                Debug.LogWarning($"[AutoAddScenesToBuildSettings] Сцена \"{sceneName}\" не найдена в проекте — пропущена.");
                continue;
            }

            newScenes.Add(new EditorBuildSettingsScene(path, true));
        }

        EditorBuildSettings.scenes = newScenes.ToArray();
        Debug.Log("[AutoAddScenesToBuildSettings] Build Settings сброшены. Текущий список: " +
                  string.Join(", ", newScenes.Select(s => s.path)));
    }

    private static string FindScenePath(string sceneName)
    {
        // Ищем ассеты типа Scene с именем sceneName
        var guids = AssetDatabase.FindAssets($"{sceneName} t:Scene");

        foreach (var guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string fileName = System.IO.Path.GetFileNameWithoutExtension(path);

            // FindAssets делает нечёткий поиск, поэтому сверяем имя точно
            if (fileName == sceneName)
                return path;
        }

        return null;
    }
}
