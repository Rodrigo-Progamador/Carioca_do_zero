using UnityEditor;
using UnityEngine;
using System.IO;

// v0.4: materiais REAIS em Resources (referência de verdade ao shader
// Standard — Shader.Find sozinho é removido do build e vira magenta,
// foi o bug da v0.3 no celular) + prova visual renderizada da cena.
public static class Validacao
{
    public static void PrepararMateriais()
    {
        var shader = Shader.Find("Standard");
        CriarMat("Assets/Resources/MatBase.mat", shader, null);
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/Resources/Asphalt033_1K-JPG_NormalGL.jpg");
        CriarMat("Assets/Resources/MatBaseNormal.mat", shader, normal);
        AssetDatabase.SaveAssets();
        Debug.Log("MATERIAIS_OK shader=" + (shader != null ? shader.name : "NULL"));
        EditorApplication.Exit(shader != null ? 0 : 1);
    }

    static void CriarMat(string caminho, Shader shader, Texture2D normal)
    {
        var existente = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        var mat = existente != null ? existente : new Material(shader);
        mat.shader = shader;
        mat.color = Color.white;
        if (normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (existente == null) AssetDatabase.CreateAsset(mat, caminho);
        EditorUtility.SetDirty(mat);
    }

    // Renderiza a cena de verdade (menu + gameplay) pra prova visual.
    // Rodar COM gráficos (xvfb/llvmpipe), sem -nographics.
    public static void ProvaVisual()
    {
        PrepararMateriaisSemSair();
        var cena = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);
        var camGo = new GameObject("Main Camera");
        var cam = camGo.AddComponent<Camera>();
        cam.tag = "MainCamera";
        var go = new GameObject("Jogo");
        var jogo = go.AddComponent<Jogo>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Personagem/personagem-cria-rj.glb");
        if (prefab != null)
        {
            var ped = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            ped.name = "PersonagemCria";
            ped.transform.position = new Vector3(-8.5f, 0.16f, -60f);
            ped.AddComponent<Pedestre>();
        }
        string erro = null;
        try
        {
            typeof(Jogo).GetMethod("Start",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(jogo, null);
        }
        catch (System.Exception e) { erro = e.ToString(); }

        var carro = GameObject.Find("Carro");
        // gameplay: atrás do carro olhando a avenida
        cam.transform.position = new Vector3(2.5f, 4.2f, -82f);
        cam.transform.LookAt(new Vector3(0f, 1.5f, -45f));
        Renderizar(cam, "/tmp/prova-gameplay.png");
        // menu: ângulo lateral do carro/cidade
        cam.transform.position = new Vector3(10f, 4f, -80f);
        cam.transform.LookAt(new Vector3(-2f, 1.5f, -62f));
        Renderizar(cam, "/tmp/prova-menu.png");

        // dump da cena p/ render de prova em software (editor headless
        // tem NullGfxDevice, não renderiza pixel de verdade)
        var sb = new System.Text.StringBuilder();
        sb.Append("[");
        bool primeiro = true;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var b = r.bounds;
            var c = r.sharedMaterial != null ? r.sharedMaterial.color : Color.magenta;
            if (!primeiro) sb.Append(",");
            primeiro = false;
            sb.Append("{\"n\":\"" + r.gameObject.name + "\",\"c\":[" +
                b.center.x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," +
                b.center.y.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," +
                b.center.z.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "],\"s\":[" +
                b.size.x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," +
                b.size.y.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," +
                b.size.z.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "],\"cor\":[" +
                c.r.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," +
                c.g.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," +
                c.b.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "]}");
        }
        sb.Append("]");
        File.WriteAllText("/tmp/cena.json", sb.ToString());

        int predios = 0, total = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        { total++; if (t.name == "Predio") predios++; }
        Debug.Log("PROVA_VISUAL erro=" + (erro ?? "nenhum") + " objetos=" + total +
                  " predios=" + predios + " carro=" + (carro != null));
        EditorApplication.Exit(erro == null && predios >= 20 ? 0 : 1);
    }

    static void PrepararMateriaisSemSair()
    {
        var shader = Shader.Find("Standard");
        CriarMat("Assets/Resources/MatBase.mat", shader, null);
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(
            "Assets/Resources/Asphalt033_1K-JPG_NormalGL.jpg");
        CriarMat("Assets/Resources/MatBaseNormal.mat", shader, normal);
        AssetDatabase.SaveAssets();
    }

    static void Renderizar(Camera cam, string caminho)
    {
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        File.WriteAllBytes(caminho, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        Debug.Log("PROVA_PNG " + caminho);
    }
}
