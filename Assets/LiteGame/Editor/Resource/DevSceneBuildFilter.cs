using LiteGame.Dev.Cheats;
using LiteGame.Dev.LocalTest;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LiteGame.Editor.Resource
{
    public sealed class DevSceneBuildFilter : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || (report.summary.options & BuildOptions.Development) != 0) return;

            var devAssembly = typeof(DevStartupConfig).Assembly;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (component != null && component.GetType().Assembly == devAssembly)
                    Object.DestroyImmediate(component);
        }
    }
}
