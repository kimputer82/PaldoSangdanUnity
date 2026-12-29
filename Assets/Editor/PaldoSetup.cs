using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 프로젝트를 처음 열 때 빈 장면을 만들고 빌드 설정을 맞춥니다. 게임 화면은 PaldoGame 이 실행 중에 스스로 만듭니다.
[InitializeOnLoad]
public static class PaldoSetup
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    static PaldoSetup()
    {
        EditorApplication.delayCall += Ensure;
    }

    static void Ensure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!System.IO.File.Exists(ScenePath))
        {
            System.IO.Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }
        var scenes = EditorBuildSettings.scenes;
        if (scenes.Length != 1 || scenes[0].path != ScenePath)
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "팔도상단";
        PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.decompressionFallback = true;   // 어떤 웹 호스팅에 올려도 열리게
    }

    [MenuItem("팔도상단/프로젝트 설정 다시 적용")]
    static void Menu()
    {
        Ensure();
        Debug.Log("팔도상단: 장면과 빌드 설정을 확인했습니다.");
    }
}
