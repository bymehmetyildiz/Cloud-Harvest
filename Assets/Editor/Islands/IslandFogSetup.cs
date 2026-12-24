using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class IslandFogSetup
{
    [MenuItem("Cloud Harvest/Islands/Add Island Fog")]
    static void Setup()
    {
        if (EditorApplication.isPlaying) return;
        var shader = Shader.Find("Cloud Harvest/Island Height Fog");
        if (!shader || ShaderUtil.ShaderHasError(shader))
        {
            Debug.LogError("Island Height Fog shader could not compile.");
            return;
        }
        const string path = "Assets/Settings/IslandHeightFog.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader);
            material.SetColor("_FogColor", new Color(0.75f,0.85f,0.93f));
            AssetDatabase.CreateAsset(material,path);
        }
        foreach (string name in new[] { "PC_Renderer", "Mobile_Renderer" })
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/"+name+".asset");
            var feature = renderer.rendererFeatures.Find(f => f && f.name == "Island Height Fog") as FullScreenPassRendererFeature;
            if (!feature)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
            }
            feature.name = "Island Height Fog";
            feature.passMaterial = material;
            feature.fetchColorBuffer = false;
            feature.requirements = ScriptableRenderPassInput.Depth;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
            EditorUtility.SetDirty(feature);
            feature.Create();
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
        }
        if (!Object.FindFirstObjectByType<IslandFogSettings>())
        {
            var go = new GameObject("Island_Fog");
            go.AddComponent<IslandFogSettings>();
            Undo.RegisterCreatedObjectUndo(go, "Add Island Fog");
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        SceneView.RepaintAll();
        Debug.Log("[Islands] Yükseklik sisi eklendi. Üst sınır -0.6, yoğunluk 1.8.");
    }
}
