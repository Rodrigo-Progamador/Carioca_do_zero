using UnityEditor;
using UnityEngine;

// Diagnóstico headless: o que o glTFast importou do GLB do personagem cria.
public static class Inspecionar
{
    public static void Personagem()
    {
        var caminho = "Assets/Personagem/personagem-cria-rj.glb";
        AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceUpdate);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
        Debug.Log("PERSONAGEM_PREFAB: " + (prefab != null ? prefab.name : "NULL"));
        if (prefab != null)
        {
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
            {
                var comps = t.GetComponents<Component>();
                var nomes = "";
                foreach (var c in comps) nomes += (c != null ? c.GetType().Name : "NULL") + ",";
                Debug.Log("PERSONAGEM_NO: " + t.name + " comps=" + nomes);
            }
            var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null)
                Debug.Log("PERSONAGEM_MESH: tris=" + (smr.sharedMesh.triangles.Length / 3) +
                          " bounds=" + smr.bounds.size + " mats=" + smr.sharedMaterials.Length);
        }
        foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(caminho))
            if (sub != null)
                Debug.Log("PERSONAGEM_SUBASSET: " + sub.GetType().Name + " " + sub.name);
        EditorApplication.Exit(prefab != null ? 0 : 1);
    }

    // Reproduz o Start() do Jogo em edit mode e conta o que foi construído.
    // (Validação da v0.2 só compilou; nunca executou o Start — por isso o
    // bug do shader URP inexistente passou e o mundo veio vazio.)
    public static void TesteCena()
    {
        var cena = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);
        var camGo = new GameObject("Main Camera");
        camGo.AddComponent<Camera>().tag = "MainCamera";
        var go = new GameObject("Jogo");
        var jogo = go.AddComponent<Jogo>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Personagem/personagem-cria-rj.glb");
        if (prefab != null)
        {
            var ped = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            ped.name = "PersonagemCria";
            ped.transform.position = new Vector3(-8.5f, 0.14f, -52f);
            ped.AddComponent<Pedestre>();
        }
        string erro = null;
        try
        {
            typeof(Jogo).GetMethod("Start",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(jogo, null);
        }
        catch (System.Exception e) { erro = e.InnerException != null ? e.InnerException.ToString() : e.ToString(); }
        int predios = 0, janelas = 0, total = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            total++;
            if (t.name == "Predio") predios++;
            if (t.name == "Janela") janelas++;
        }
        var carro = GameObject.Find("Carro");
        var avenida = GameObject.Find("Avenida");
        var cria = GameObject.Find("PersonagemCria");
        var cam = Camera.main;
        Debug.Log("TESTE_CENA: erro=" + (erro ?? "nenhum") +
                  " totalObjetos=" + total + " predios=" + predios + " janelas=" + janelas +
                  " avenida=" + (avenida != null) + " carro=" + (carro != null) +
                  " cria=" + (cria != null) +
                  " camPos=" + (cam != null ? cam.transform.position.ToString() : "null") +
                  " carroPos=" + (carro != null ? carro.transform.position.ToString() : "null"));
        bool ok = erro == null && avenida != null && carro != null && cria != null;
        Debug.Log("TESTE_CENA_RESULTADO: " + (ok ? "PASS" : "FAIL"));
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // v0.5: prova que o carro NÃO some/cai no final (bug relatado pelo
    // Rodrigo na v0.4): dirige em física simulada contra as bordas norte
    // e leste, testa queda fora do mundo e desvirar.
    public static void TesteBorda()
    {
        var cena = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);
        var camGo = new GameObject("Main Camera");
        camGo.AddComponent<Camera>().tag = "MainCamera";
        var go = new GameObject("Jogo");
        var jogo = go.AddComponent<Jogo>();
        string erro = null;
        try
        {
            typeof(Jogo).GetMethod("Start",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(jogo, null);
        }
        catch (System.Exception e) { erro = e.InnerException != null ? e.InnerException.ToString() : e.ToString(); }

        var carro = GameObject.Find("Carro");
        var rb = carro != null ? carro.GetComponent<Rigidbody>() : null;
        int paredes = 0, placas = 0, estac = 0, barracas = 0, bandeiras = 0, casas = 0, degraus = 0, barreiras = 0, total = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            total++;
            if (t.name.StartsWith("Parede")) paredes++;
            if (t.name == "Placa") placas++;
            if (t.name == "CarroEstacionado") estac++;
            if (t.name == "BarracaFeira") barracas++;
            if (t.name == "Bandeirinha") bandeiras++;
            if (t.name == "CasaFavela") casas++;
            if (t.name == "Escadaria") degraus++;
            if (t.name == "BarreiraFim") barreiras++;
        }
bool ok = erro == null && rb != null && paredes == 4 && barreiras >= 14;
        string detalhe = "paredes=" + paredes + " placas=" + placas + " estacionados=" + estac +
            " barracas=" + barracas + " bandeirinhas=" + bandeiras + " casasFavela=" + casas +
            " degraus=" + degraus + " barreiras=" + barreiras + " objetos=" + total;

        if (rb != null)
        {
            typeof(Jogo).GetField("jogando",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(jogo, true);
            rb.isKinematic = false;
            var modoAntigo = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            // A) acelera pro fim norte (morro): parede segura, sem sumir
            carro.transform.position = new Vector3(2.5f, 1f, 132f);
            carro.transform.rotation = Quaternion.identity;
            rb.linearVelocity = new Vector3(0, 0, 28f);
            rb.angularVelocity = Vector3.zero;
            for (int i = 0; i < 400; i++) { Physics.Simulate(0.02f); jogo.VerificarLimites(); }
            var pA = carro.transform.position;
            bool okA = pA.z <= Jogo.LimZMax + 0.5f && pA.z > 120f && pA.y > -1f;
            detalhe += " | norte z=" + pA.z.ToString("F1") + " y=" + pA.y.ToString("F1") + " ok=" + okA;
            ok = ok && okA;
            // B) acelera pra leste (mar): parede segura
            carro.transform.position = new Vector3(84f, 1f, -40f);
            carro.transform.rotation = Quaternion.Euler(0, 90f, 0);
            rb.linearVelocity = new Vector3(28f, 0, 0);
            rb.angularVelocity = Vector3.zero;
            for (int i = 0; i < 400; i++) { Physics.Simulate(0.02f); jogo.VerificarLimites(); }
            var pB = carro.transform.position;
            bool okB = pB.x <= Jogo.LimX + 0.5f && pB.x > 70f && pB.y > -1f;
            detalhe += " | leste x=" + pB.x.ToString("F1") + " y=" + pB.y.ToString("F1") + " ok=" + okB;
            ok = ok && okB;
            // C) caiu do mundo: respawn no último ponto seguro, NÃO no spawn
            typeof(Jogo).GetField("ultimoSeguro",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(jogo, new Vector3(2.5f, 1f, 100f));
            carro.transform.position = new Vector3(0, -10f, 0);
            jogo.VerificarLimites();
            var pC = carro.transform.position;
            bool okC = pC.y > -2f && pC.z > 90f;
            detalhe += " | queda respawn z=" + pC.z.ToString("F1") + " y=" + pC.y.ToString("F1") + " ok=" + okC;
            ok = ok && okC;
            // D) desvirar
            carro.transform.rotation = Quaternion.Euler(0, 0, 180f);
            jogo.Desvirar();
            bool okD = carro.transform.up.y > 0.9f;
            detalhe += " | desvirar upY=" + carro.transform.up.y.ToString("F2") + " ok=" + okD;
            ok = ok && okD;
            Physics.simulationMode = modoAntigo;
        }
        Debug.Log("TESTE_BORDA erro=" + (erro ?? "nenhum") + " " + detalhe);
        Debug.Log("TESTE_BORDA_RESULTADO: " + (ok ? "PASS" : "FAIL"));
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // v0.6: executa Start, espera os modelos Sketchfab carregarem (async)
    // bombeando o player loop, conta holders e dumpa bounds p/ prova visual.
    public static void TesteModelos()
    {
        var cena = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);
        var camGo = new GameObject("Main Camera");
        camGo.AddComponent<Camera>().tag = "MainCamera";
        var go = new GameObject("Jogo");
        var jogo = go.AddComponent<Jogo>();
        string erro = null;
        try
        {
            typeof(Jogo).GetMethod("Start",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(jogo, null);
        }
        catch (System.Exception e) { erro = e.InnerException != null ? e.InnerException.ToString() : e.ToString(); }
        int montados = ModelosCena.Montar();
        int holders = 0, rends = 0, magenta = 0;
        var dump = new System.Text.StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("Sketchfab_") || t.name == "GolJogador")
            {
                holders++;
                var col = t.GetComponent<BoxCollider>();
                Debug.Log("HOLDER " + t.name + " pos=" + t.position +
                    " col=" + (col != null ? col.size.ToString() : "sem"));
            }
            var r = t.GetComponent<Renderer>();
            if (r != null && r.enabled)
            {
                rends++;
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.shader != null && m.shader.name.Contains("Error")) magenta++;
                var b = r.bounds;
                if (b.size.magnitude > 0.01f && b.size.magnitude < 60f)
                    dump.AppendLine(t.name + "|" + b.center.x.ToString("F1") + "," +
                        b.center.y.ToString("F1") + "," + b.center.z.ToString("F1") + "|" +
                        b.size.x.ToString("F1") + "," + b.size.y.ToString("F1") + "," +
                        b.size.z.ToString("F1"));
            }
        }
        System.IO.File.WriteAllText("/tmp/dump-v06.txt", dump.ToString());
        var carro = GameObject.Find("Carro");
        bool ok = erro == null && montados >= 55 && holders >= 55 && magenta == 0 && carro != null;
        Debug.Log("TESTE_MODELOS erro=" + (erro ?? "nenhum") + " montados=" + montados + " holders=" + holders + " renderers=" + rends +
                  " magenta=" + magenta + " carro=" + (carro != null));
        Debug.Log("TESTE_MODELOS_RESULTADO: " + (ok ? "PASS" : "FAIL"));
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // v0.7: personagem a pé + entrar/sair + carro colorido + cidade
    // maior + manifesto do atualizador (parse/sha).
    public static void TesteV07()
    {
        var cena = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);
        var camGo = new GameObject("Main Camera");
        camGo.AddComponent<Camera>().tag = "MainCamera";
        var go = new GameObject("Jogo");
        var jogo = go.AddComponent<Jogo>();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Personagem/personagem-cria-rj.glb");
        GameObject jogGo = null;
        if (prefab != null)
        {
            jogGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            jogGo.name = "Jogador";
            jogGo.transform.position = new Vector3(-6f, 0.3f, -64f);
            var cc = jogGo.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
            jogGo.AddComponent<Jogador>();
            typeof(Jogador).GetMethod("Awake",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance)
                .Invoke(jogGo.GetComponent<Jogador>(), null);
        }
        string erro = null;
        try
        {
            typeof(Jogo).GetMethod("Start",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(jogo, null);
        }
        catch (System.Exception e) { erro = e.InnerException != null ? e.InnerException.ToString() : e.ToString(); }
        int montados = ModelosCena.Montar();
        // Start adotou o Gol? (Montar depois do Start neste teste: adota manual)
        var gol = GameObject.Find("GolJogador");
        var carro = GameObject.Find("Carro");
        if (gol != null && carro != null && gol.transform.parent != carro.transform)
        {
            gol.transform.SetParent(carro.transform, true);
            gol.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            gol.transform.localRotation = Quaternion.identity;
        }
        var jogador = jogGo != null ? jogGo.GetComponent<Jogador>() : null;
        var flags = System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance;
        typeof(Jogo).GetField("jogando", flags).SetValue(jogo, true);
        if (jogador != null) jogador.ativo = true;

        // A) andar a pé: entrada pra frente move o personagem
        Vector3 antes = jogGo.transform.position;
        if (jogador != null)
        {
            jogador.camYaw = 90f;
            jogador.entrada = new Vector2(0, 1);
            jogador.dtTeste = 0.05f;
            for (int i = 0; i < 60; i++)
                typeof(Jogador).GetMethod("Update", flags).Invoke(jogador, null);
        }
        float andou = Vector3.Distance(antes, jogGo.transform.position);
        bool okAndar = andou > 0.5f;
        // B) animações walk/run existem (sem T-pose)
        var anim = jogGo.GetComponentInChildren<Animation>();
        bool okAnim = anim != null && anim.GetClip("walk") != null &&
                      anim.GetClip("run") != null;
        // C) entrar no carro perto dele e sair de volta a pé
        jogador.Teleportar(carro.transform.position + new Vector3(-2f, 0.3f, 0), 90f);
        bool perto = jogo.PertoDoCarro();
        jogo.EntrarCarro();
        bool okEntrar = perto && !jogGo.activeSelf;
        jogo.SairCarro();
        bool okSair = jogGo.activeSelf && jogador.ativo;
        // D) Gol do jogador colorido (vermelho), não branco
        bool okCor = false; string corInfo = "sem gol";
        if (gol != null)
            foreach (var r in gol.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.color.r > 0.6f && m.color.g < 0.25f)
                    { okCor = true; corInfo = m.name + " " + m.color; }
        // E) manifesto do atualizador: parse + sha256
        var man = Atualizador.LerManifesto(
            "{\"versao\":\"9\",\"itens\":[{\"nome\":\"x\",\"arquivo\":\"x.glb\"," +
            "\"sha256\":\"abc\",\"pos\":[1,2,3],\"rotY\":90,\"altura\":2.3}]}");
        bool okMan = man != null && man.versao == "9" && man.itens.Length == 1 &&
                     man.itens[0].pos[1] == 2f &&
                     Atualizador.Sha256Hex(System.Text.Encoding.UTF8.GetBytes("abc")) ==
                     "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        // F) cidade maior: muitos holders + ruas novas
        int holders = 0, magenta = 0;
        var dump = new System.Text.StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("Sketchfab_") || t.name == "GolJogador") holders++;
            var r = t.GetComponent<Renderer>();
            if (r != null && r.enabled)
            {
                foreach (var m in r.sharedMaterials)
                    if (m != null && m.shader != null && m.shader.name.Contains("Error")) magenta++;
                var b = r.bounds;
                if (b.size.magnitude > 0.01f && b.size.magnitude < 80f)
                {
                    var c = r.sharedMaterial != null ? r.sharedMaterial.color : Color.gray;
                    dump.AppendLine(t.name + "|" + b.center.x.ToString("F1") + "," +
                        b.center.y.ToString("F1") + "," + b.center.z.ToString("F1") + "|" +
                        b.size.x.ToString("F1") + "," + b.size.y.ToString("F1") + "," +
                        b.size.z.ToString("F1") + "|" + c.r.ToString("F2") + "," +
                        c.g.ToString("F2") + "," + c.b.ToString("F2"));
                }
            }
        }
        System.IO.File.WriteAllText("/tmp/dump-v07.txt", dump.ToString());
        bool okCidade = holders >= 110 && GameObject.Find("RuaOeste") != null &&
                        GameObject.Find("RuaLeste") != null;
        bool ok = erro == null && okAndar && okAnim && okEntrar && okSair &&
                  okCor && okMan && okCidade && magenta == 0;
        Debug.Log("TESTE_V07 erro=" + (erro ?? "nenhum") + " montados=" + montados +
            " holders=" + holders + " andou=" + andou.ToString("F2") +
            " anim=" + okAnim + " entrar=" + okEntrar + " sair=" + okSair +
            " cor=" + corInfo + " manifesto=" + okMan + " cidade=" + okCidade +
            " magenta=" + magenta);
        Debug.Log("TESTE_V07_RESULTADO: " + (ok ? "PASS" : "FAIL"));
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
