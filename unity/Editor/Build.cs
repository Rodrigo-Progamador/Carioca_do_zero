using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEditor.SceneManagement;
using System.IO;

public static class Build
{
    public static void Android()
    {
        Validacao.PrepararMateriaisSemSair();
        var cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Jogo");
        go.AddComponent<Jogo>();
        var camGo = new GameObject("Main Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.tag = "MainCamera";
        camGo.AddComponent<AudioListener>();

        ModelosCena.Montar();
        ModelosCena.CriarJogador();

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(cena, "Assets/Scenes/Main.unity");

        PlayerSettings.productName = "Cidade Unity Teste";
        PlayerSettings.companyName = "Rodrigo";
        PlayerSettings.bundleVersion = "0.8";
        PlayerSettings.Android.bundleVersionCode = 8;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.rodrigo.cidadeunity");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
            new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        EditorUserBuildSettings.androidBuildSubtarget =
            MobileTextureSubtarget.ASTC;
        // Mono: build muito mais rapido que IL2CPP neste ambiente
        // (IL2CPP passava de 20min e era interrompido). Trocar de
        // volta para IL2CPP na build de lancamento.
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android,
            ScriptingImplementation.IL2CPP);
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.Android,
            ManagedStrippingLevel.Medium);
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName =
            System.Environment.GetEnvironmentVariable("KEYSTORE_CIDADE")
            ?? "/home/hatch/workspace/cidade-unity-v08/cidade-debug.keystore";
        PlayerSettings.Android.keystorePass = "android";
        PlayerSettings.Android.keyaliasName = "androiddebugkey";
        PlayerSettings.Android.keyaliasPass = "android";

        EditorUserBuildSettings.exportAsGoogleAndroidProject =
            System.Environment.GetEnvironmentVariable("EXPORTAR_ANDROID") == "1";
        var opcoes = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = System.Environment.GetEnvironmentVariable("APK_SAIDA")
                ?? "/home/hatch/workspace/cidade-unity-v08.apk",
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var relatorio = BuildPipeline.BuildPlayer(opcoes);
        Debug.Log("BUILD_RESULTADO: " + relatorio.summary.result +
                  " tamanho=" + relatorio.summary.totalSize +
                  " erros=" + relatorio.summary.totalErrors);
        EditorApplication.Exit(relatorio.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
