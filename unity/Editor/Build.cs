using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEditor.SceneManagement;
using System.IO;

public static class Build
{
    public static void Android()
    {
        // cena mínima com o bootstrap do jogo
        var cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Jogo");
        go.AddComponent<Jogo>();
        var camGo = new GameObject("Main Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.tag = "MainCamera";
        camGo.AddComponent<AudioListener>();

        // personagem cria RJ (GLB via glTFast) como pedestre na calçada
        // esquerda, perto do spawn do carro (2.5, -60). Se o import falhar,
        // o build segue sem ele (carro/cidade não dependem disso).
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Personagem/personagem-cria-rj.glb");
        if (prefab != null)
        {
            // v0.5: 5 NPCs cria andando (calçadas, feirinha, calçadão)
            var npcs = new[] {
                // x, z, zMin, zMax, velocidade, escala
                new float[]{-8.5f,-60f,-84f,-36f,1.5f,1f},
                new float[]{ 8.5f,-10f,-30f, 30f,1.3f,0.95f},
                new float[]{-8.5f, 60f, 36f, 96f,1.6f,1.05f},
                new float[]{66f,  -20f,-60f, 40f,1.4f,1f},
            };
            foreach (var n in npcs)
            {
                var pedestre = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                pedestre.name = "PersonagemCria";
                pedestre.transform.position = new Vector3(n[0], 0.16f, n[1]);
                pedestre.transform.localScale = Vector3.one * n[5];
                var ped = pedestre.AddComponent<Pedestre>();
                ped.zMin = n[2]; ped.zMax = n[3]; ped.velocidade = n[4];
            }
            // v0.7: JOGADOR a pé (cria RJ) — spawn na calçada perto do Gol
            var jogadorGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            jogadorGo.name = "Jogador";
            jogadorGo.transform.position = new Vector3(-6f, 0.3f, -64f);
            jogadorGo.transform.rotation = Quaternion.Euler(0, 90f, 0);
            var cc = jogadorGo.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            jogadorGo.AddComponent<Jogador>();
            Debug.Log("JOGADOR_NO_BUILD: ok");
            var feira = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            feira.name = "PersonagemCria";
            feira.transform.position = new Vector3(-36f, 0.16f, -40f);
            var pedF = feira.AddComponent<Pedestre>();
            pedF.moverEmX = true; pedF.min = -50f; pedF.max = -22f; pedF.velocidade = 1.2f;
            Debug.Log("PERSONAGEM_NO_BUILD: ok 5 NPCs");
        }
        else
        {
            Debug.LogWarning("PERSONAGEM_NO_BUILD: prefab null, build sem personagem");
        }

        ModelosCena.Montar();
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(cena, "Assets/Scenes/Main.unity");

        PlayerSettings.productName = "Cidade Unity Teste";
        PlayerSettings.companyName = "Rodrigo";
        PlayerSettings.bundleVersion = "0.7";
        PlayerSettings.Android.bundleVersionCode = 7;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.rodrigo.cidadeunity");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        // keystore de debug própria do projeto (senha padrão "android",
        // só pra teste — trocar por keystore de release antes de publicar)
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName =
            "/home/hatch/workspace/novo-jogo-cidade-unity/debug.keystore";
        PlayerSettings.Android.keystorePass = "android";
        PlayerSettings.Android.keyaliasName = "androiddebugkey";
        PlayerSettings.Android.keyaliasPass = "android";

        var opcoes = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main.unity" },
            locationPathName = System.Environment.GetEnvironmentVariable("APK_SAIDA")
                ?? "/home/hatch/workspace/your_files/cidade-unity-teste.apk",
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
