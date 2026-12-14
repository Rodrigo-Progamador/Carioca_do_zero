using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// Cidade brasileira (espírito do jogo antigo Godot) + carro dirigível,
// tudo montado em código. v0.5: cidade maior, feirinha/bandeirinhas,
// morro/favela com escadarias, praia/mar, carros estacionados com placa
// Mercosul, placas PT, CONFIG salva e — correção do bug "carro some no
// final" — paredes invisíveis nas bordas + respawn no último ponto seguro.
// Texturas: ambientCG Asphalt033 e PavingStones128 (CC0).
public class Jogo : MonoBehaviour
{
    public const string VersaoJogo = "0.7";
    // limites jogáveis (paredes invisíveis um pouco além do visual)
    public const float LimX = 104f, LimZMin = -152f, LimZMax = 152f;
    static readonly Vector3 Spawn = new Vector3(2.5f, 1.0f, -70f);

    Rigidbody rb;
    WheelCollider[] rodas = new WheelCollider[4];
    Transform[] rodasVisuais = new Transform[4];
    Transform carro;
    Camera cam;
    bool primeiraPessoa;
    float fps;
    bool jogando, mostrandoConfig;
    string statusApi = "Conectando na API...";
    bool esq, dir, acel, freio, mao;
    // config salva (PlayerPrefs)
    int preset = 1;            // 0 Baixo 1 Médio 2 Alto 3 Ultra
    float distancia = 150f;    // distância de render (m)
    int fpsAlvo = 30;
    // segurança do carro
    Vector3 ultimoSeguro;
    Quaternion rotSegura = Quaternion.identity;
    float tempoSeguro, tempoVirado;
    string aviso = "";
    float avisoAte;
    Transform mar;
    // v0.7: personagem a pé + entrar/sair + atualizador do repositório
    Jogador jogador;
    Atualizador atualizador;
    bool noCarro;
    float camYaw = 90f, camPitch = 18f;
    int joyId = -1, camId = -1;
    Vector2 joyBase, joyVec, camUltimo;
    bool correrToggle;
    // culling por distância (segura os 30 FPS com cidade maior)
    readonly List<Renderer> cullRenderers = new List<Renderer>();
    readonly List<Vector3> cullCentros = new List<Vector3>();
    float tempoCull;
    Font fonte;

    static Material matBase, matBaseNormal;
    Material Mat(Color c, float metal = 0f, float smooth = 0.2f)
    {
        // Material REAL de Resources: Shader.Find sozinho é removido do
        // build (stripping) e vira magenta no celular (bug da v0.3).
        if (matBase == null) matBase = Resources.Load<Material>("MatBase");
        Material m;
        if (matBase != null) m = new Material(matBase);
        else
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
            Destroy(tmp);
        }
        m.color = c;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        return m;
    }

    Material MatTex(string nome, Vector2 escala)
    {
        if (matBaseNormal == null) matBaseNormal = Resources.Load<Material>("MatBaseNormal");
        var m = matBaseNormal != null ? new Material(matBaseNormal) : Mat(Color.white);
        var cor = Resources.Load<Texture2D>(nome + "_Color");
        var nor = Resources.Load<Texture2D>(nome + "_NormalGL");
        if (cor != null)
        {
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", cor); m.SetTextureScale("_BaseMap", escala); }
            m.mainTexture = cor; m.mainTextureScale = escala;
        }
        if (nor != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", nor); m.SetTextureScale("_BumpMap", escala);
            m.EnableKeyword("_NORMALMAP");
        }
        return m;
    }

    GameObject Caixa(string nome, Vector3 pos, Vector3 esc, Material mat, Transform pai = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = nome; g.transform.position = pos; g.transform.localScale = esc;
        if (pai != null) { g.transform.SetParent(pai, false); g.transform.localPosition = pos; }
        var r = g.GetComponent<Renderer>();
        r.material = mat;
        // peça pequena não projeta sombra (performance no celular)
        if (Mathf.Max(esc.x, Mathf.Max(esc.y, esc.z)) < 2.2f)
            r.shadowCastingMode = ShadowCastingMode.Off;
        if (pai != null) Destroy(g.GetComponent<Collider>());
        return g;
    }

    GameObject Cilindro(string nome, Vector3 pos, Vector3 esc, Material mat, Transform pai = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.name = nome; g.transform.position = pos; g.transform.localScale = esc;
        if (pai != null) { g.transform.SetParent(pai, false); g.transform.localPosition = pos; }
        var r = g.GetComponent<Renderer>();
        r.material = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        if (pai != null) Destroy(g.GetComponent<Collider>());
        return g;
    }

    // placa de comércio PT (quadro colorido + texto)
    void Placa(string texto, Vector3 pos, float rotY, Color fundo, float larg = 6f)
    {
        var raiz = new GameObject("Placa");
        raiz.transform.position = pos;
        raiz.transform.rotation = Quaternion.Euler(0, rotY, 0);
        Caixa("PlacaFundo", Vector3.zero, new Vector3(larg, 1.1f, 0.15f), Mat(fundo, 0.1f, 0.4f), raiz.transform);
        if (fonte == null) return;
        var tg = new GameObject("PlacaTexto");
        tg.transform.SetParent(raiz.transform, false);
        tg.transform.localPosition = new Vector3(0, 0, 0.12f);
        var tm = tg.AddComponent<TextMesh>();
        tm.text = texto; tm.font = fonte; tm.fontSize = 64;
        tm.characterSize = 0.09f; tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center; tm.color = Color.white;
        var mr = tg.GetComponent<MeshRenderer>();
        if (fonte.material != null) mr.material = fonte.material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
    }

    void ParedeInvisivel(string nome, Vector3 pos, Vector3 esc)
    {
        var g = new GameObject(nome);
        g.transform.position = pos;
        var c = g.AddComponent<BoxCollider>();
        c.size = esc;
    }

    void Start()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        Screen.autorotateToPortrait = false;
        preset = PlayerPrefs.GetInt("cfg_preset", 1);
        distancia = PlayerPrefs.GetFloat("cfg_distancia", 150f);
        fpsAlvo = PlayerPrefs.GetInt("cfg_fps", 30);
        try { fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch (System.Exception) { fonte = null; }

        var sol = new GameObject("Sol").AddComponent<Light>();
        sol.type = LightType.Directional; sol.intensity = 1.6f;
        sol.color = new Color(1f, 0.85f, 0.65f);
        sol.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        sol.shadows = LightShadows.Hard;
        RenderSettings.ambientLight = new Color(0.45f, 0.55f, 0.7f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.75f, 0.8f, 0.9f);

        var rnd = new System.Random(42);
        var cores = new[] {
            new Color(0.95f,0.6f,0.35f), new Color(0.4f,0.7f,0.9f), new Color(0.95f,0.85f,0.5f),
            new Color(0.6f,0.85f,0.55f), new Color(0.9f,0.45f,0.45f), new Color(0.75f,0.65f,0.9f),
            new Color(0.98f,0.95f,0.9f), new Color(0.35f,0.75f,0.7f) };
        var asfalto = MatTex("Asphalt033_1K-JPG", new Vector2(4, 75));
        var calcada = MatTex("PavingStones128_1K-JPG", new Vector2(3, 100));

        // chão base bem maior que a área jogável (nunca aparece o vazio)
        Caixa("Grama", new Vector3(10, -0.14f, 0), new Vector3(300, 0.1f, 380),
            Mat(new Color(0.25f, 0.5f, 0.22f)));
        // avenida principal (300m) + rua transversal pra praça/praia
        Caixa("Avenida", new Vector3(0, -0.05f, 0), new Vector3(14, 0.1f, 304), asfalto);
        Caixa("RuaTransversal", new Vector3(5, -0.04f, -40f), new Vector3(170, 0.1f, 12),
            MatTex("Asphalt033_1K-JPG", new Vector2(45, 3)));
        // v0.7 CIDADE MAIOR: ruas paralelas (bairro oeste e leste) +
        // transversais cruzando — quarteirões de verdade
        var asfaltoV = MatTex("Asphalt033_1K-JPG", new Vector2(3, 75));
        var asfaltoH = MatTex("Asphalt033_1K-JPG", new Vector2(45, 3));
        Caixa("RuaOeste", new Vector3(-60f, -0.05f, 0), new Vector3(11, 0.1f, 304), asfaltoV);
        Caixa("RuaLeste", new Vector3(40f, -0.05f, 0), new Vector3(11, 0.1f, 304), asfaltoV);
        foreach (float zt in new[] { -110f, 20f, 100f })
            Caixa("RuaTransversal2", new Vector3(-17f, -0.045f, zt), new Vector3(166, 0.1f, 11), asfaltoH);
        foreach (float xr in new[] { -60f, 40f })
            for (int i = -14; i <= 14; i++)
                Caixa("Faixa", new Vector3(xr, 0.01f, i * 10f), new Vector3(0.25f, 0.02f, 4f), Mat(new Color(1f, 0.85f, 0.2f)));
        Placa("BAIRRO OESTE", new Vector3(-60f, 5.5f, -104f), 0f, new Color(0.75f, 0.35f, 0.1f), 9f);
        Placa("VILA NOVA", new Vector3(40f, 5.5f, 26f), 0f, new Color(0.15f, 0.6f, 0.45f), 8f);
        Caixa("CalcadaE", new Vector3(-9.5f, 0.02f, 0), new Vector3(5, 0.24f, 304), calcada);
        Caixa("CalcadaD", new Vector3(9.5f, 0.02f, 0), new Vector3(5, 0.24f, 304), calcada);
        var faixa = Mat(new Color(1f, 0.85f, 0.2f));
        for (int i = -14; i <= 14; i++)
            Caixa("Faixa", new Vector3(0, 0.01f, i * 10f), new Vector3(0.25f, 0.02f, 4f), faixa);
        // linhas de borda da avenida + faixa de pedestres no cruzamento
        var branca = Mat(Color.white);
        foreach (int s in new[] { -1, 1 })
            Caixa("LinhaBorda", new Vector3(s * 6.6f, 0.01f, 0), new Vector3(0.22f, 0.02f, 304f), branca);
        for (int i = 0; i < 7; i++)
        {
            Caixa("FaixaPedestre", new Vector3(-5.4f + i * 1.8f, 0.015f, -31f),
                new Vector3(1.1f, 0.02f, 3.4f), branca);
            Caixa("FaixaPedestre", new Vector3(-5.4f + i * 1.8f, 0.015f, -49f),
                new Vector3(1.1f, 0.02f, 3.4f), branca);
        }
        // placas de lombada
        Placa("LOMBADA", new Vector3(8.2f, 2.6f, -90f), -90f, new Color(0.95f, 0.75f, 0.1f), 3.4f);
        Placa("LOMBADA", new Vector3(-8.2f, 2.6f, 66f), 90f, new Color(0.95f, 0.75f, 0.1f), 3.4f);

        // praia/mar do lado leste (areia + mar que balança + boias no limite)
        Caixa("Areia", new Vector3(81, 0.0f, 0), new Vector3(24, 0.18f, 340),
            Mat(new Color(0.93f, 0.85f, 0.62f)));
        Caixa("Calcadao", new Vector3(66, 0.05f, 0), new Vector3(6, 0.22f, 340), calcada);
        mar = Caixa("Mar", new Vector3(122, -0.05f, 0), new Vector3(58, 0.15f, 340),
            Mat(new Color(0.12f, 0.5f, 0.75f), 0.2f, 0.95f)).transform;
        for (int i = 0; i < 10; i++)
        {
            float z = -135f + i * 30f;
            var boia = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            boia.name = "Boia"; boia.transform.position = new Vector3(97f, 0.35f, z);
            boia.transform.localScale = Vector3.one * 0.9f;
            boia.GetComponent<Renderer>().material =
                Mat(i % 2 == 0 ? new Color(0.9f, 0.2f, 0.15f) : Color.white);
            boia.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Destroy(boia.GetComponent<Collider>());
            // guarda-sol na areia
            Cilindro("GuardaSolMastro", new Vector3(76f + (i % 3) * 4f, 1.1f, z + 8f),
                new Vector3(0.08f, 1.1f, 0.08f), Mat(Color.white));
            var gs = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            gs.name = "GuardaSol"; gs.transform.position = new Vector3(76f + (i % 3) * 4f, 2.2f, z + 8f);
            gs.transform.localScale = new Vector3(3.2f, 0.25f, 3.2f);
            gs.GetComponent<Renderer>().material = Mat(cores[i % cores.Length]);
            Destroy(gs.GetComponent<Collider>());
        }

        // v0.6: prédios/casas/postes agora são modelos Sketchfab (CarregarModelos)
        // praça com feirinha + bandeirinhas (oeste, na rua transversal)
        Caixa("Praca", new Vector3(-36f, 0.05f, -40f), new Vector3(34f, 0.2f, 30f), calcada);
        var chafariz = Cilindro("Chafariz", new Vector3(-36f, 0.5f, -40f),
            new Vector3(5f, 0.5f, 5f), Mat(new Color(0.3f, 0.6f, 0.9f), 0.1f, 0.9f));
        Destroy(chafariz.GetComponent<Collider>());
        for (int i = 0; i < 8; i++)
        {
            float x = -48f + (i % 4) * 8f;
            float z = -52f + (i / 4) * 24f;
            Caixa("BarracaFeira", new Vector3(x, 0.6f, z), new Vector3(3.4f, 1.2f, 2f),
                Mat(new Color(0.55f, 0.4f, 0.28f)));
            // toldo listrado da barraca
            for (int s = 0; s < 4; s++)
                Caixa("ToldoFeira", new Vector3(x - 1.5f + s, 2.1f, z), new Vector3(1f, 0.12f, 2.8f),
                    Mat(s % 2 == 0 ? cores[i % cores.Length] : Color.white));
            Caixa("CaixaFruta", new Vector3(x, 1.35f, z), new Vector3(2.6f, 0.3f, 1.4f),
                Mat(cores[(i + 2) % cores.Length]));
        }
        Bandeirinhas(new Vector3(-52f, 5.5f, -54f), new Vector3(-20f, 5.5f, -54f), cores);
        Bandeirinhas(new Vector3(-52f, 5.5f, -26f), new Vector3(-20f, 5.5f, -26f), cores);
        Bandeirinhas(new Vector3(-12f, 6.5f, -40f), new Vector3(12f, 6.5f, -40f), cores);
        Bandeirinhas(new Vector3(-12f, 6.5f, 20f), new Vector3(12f, 6.5f, 20f), cores);
        Bandeirinhas(new Vector3(-12f, 6.5f, 90f), new Vector3(12f, 6.5f, 90f), cores);
        Placa("FEIRINHA", new Vector3(-20f, 4.6f, -40f), 90f, new Color(0.85f, 0.3f, 0.15f), 7f);
        Placa("PRAIA ->", new Vector3(14f, 4.6f, -34f), -90f, new Color(0.1f, 0.55f, 0.8f), 6f);

        // morro/favela no fundo (norte) com escadarias
        Caixa("Morro", new Vector3(0, 7f, 188f), new Vector3(200f, 26f, 62f),
            Mat(new Color(0.3f, 0.45f, 0.28f)));
        Placa("MORRO", new Vector3(0, 6.5f, 148f), 180f, new Color(0.2f, 0.6f, 0.3f), 7f);

        // v0.6: carros estacionados = Sketchfab (Gol/Kombi/Saveiro/Blindado)
        // barreiras VISÍVEIS nos fins da avenida (o jogador vê onde acaba)
        foreach (float zb in new[] { -149f, 149f })
            for (int i = 0; i < 7; i++)
                Caixa("BarreiraFim", new Vector3(-12f + i * 4f, 0.55f, zb),
                    new Vector3(3.6f, 1.1f, 0.8f),
                    Mat(i % 2 == 0 ? new Color(0.95f, 0.5f, 0.1f) : Color.white));
        Placa("CIDADE RJ", new Vector3(0, 7f, -148f), 0f, new Color(0.1f, 0.45f, 0.75f), 10f);
        foreach (int s in new[] { -1, 1 })
            Cilindro("PilarArco", new Vector3(s * 8f, 3.5f, -148f),
                new Vector3(0.5f, 3.5f, 0.5f), Mat(new Color(0.1f, 0.45f, 0.75f)));

        // PAREDES INVISÍVEIS nas bordas — correção do "carro some no final":
        // antes não havia limite físico e o respawn teleportava pro spawn.
        ParedeInvisivel("ParedeNorte", new Vector3(0, 6f, LimZMax), new Vector3(220f, 14f, 2f));
        ParedeInvisivel("ParedeSul", new Vector3(0, 6f, LimZMin), new Vector3(220f, 14f, 2f));
        ParedeInvisivel("ParedeLeste", new Vector3(LimX, 6f, 0), new Vector3(2f, 14f, 320f));
        ParedeInvisivel("ParedeOeste", new Vector3(-LimX, 6f, 0), new Vector3(2f, 14f, 320f));

        CriarCarro();
        AdotarGol();
        ultimoSeguro = Spawn;
        atualizador = gameObject.AddComponent<Atualizador>();
        var jogGo = GameObject.Find("Jogador");
        if (jogGo != null)
        {
            jogador = jogGo.GetComponent<Jogador>();
            if (jogador == null) jogador = jogGo.AddComponent<Jogador>();
            jogador.Teleportar(new Vector3(-6f, 0.3f, -64f), 90f);
            jogador.ativo = false;
        }

        cam = Camera.main;
        if (cam == null) cam = new GameObject("Camera").AddComponent<Camera>();
        cam.nearClipPlane = 0.3f;
        // sem skybox (shader removido no build -> céu magenta): cor sólida
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.45f, 0.68f, 0.92f);
        RenderSettings.skybox = null;
        AplicarConfig();
        RegistrarCull();
        rb.isKinematic = true;
        cam.transform.position = new Vector3(-13f, 3.2f, -74f);
        cam.transform.LookAt(new Vector3(-2f, 1.2f, -66f));
        try { StartCoroutine(ChecarApi()); } catch (System.Exception) { }
    }


    void Bandeirinhas(Vector3 a, Vector3 b, Color[] cores)
    {
        int n = 18;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * 1.1f; // barriga da cordinha
            var f = Caixa("Bandeirinha", p, new Vector3(0.55f, 0.7f, 0.04f),
                Mat(cores[i % cores.Length]));
            f.transform.rotation = Quaternion.Euler(0, i % 2 == 0 ? 8f : -8f, 0);
            Destroy(f.GetComponent<Collider>());
        }
    }

    void RegistrarCull()
    {
        cullRenderers.Clear(); cullCentros.Clear();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null) continue;
            var t = r.transform;
            bool doCarro = false;
            for (var p = t; p != null; p = p.parent)
                if (p.name == "Carro" || p.name == "PersonagemCria" || p.name == "Jogador") { doCarro = true; break; }
            if (doCarro) continue;
            var b = r.bounds;
            if (Mathf.Max(b.size.x, b.size.z) > 70f) continue; // chão/mar/avenida
            cullRenderers.Add(r); cullCentros.Add(b.center);
        }
    }

    void AplicarCull()
    {
        if (cam == null) return;
        float d2 = distancia * distancia;
        Vector3 cp = cam.transform.position;
        for (int i = 0; i < cullRenderers.Count; i++)
        {
            var r = cullRenderers[i];
            if (r == null) continue;
            bool vis = (cullCentros[i] - cp).sqrMagnitude < d2;
            if (r.enabled != vis) r.enabled = vis;
        }
    }

    void AplicarConfig()
    {
        Application.targetFrameRate = fpsAlvo;
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 0;
        QualitySettings.pixelLightCount = 1;
        QualitySettings.shadows = preset == 0 ? ShadowQuality.Disable : ShadowQuality.HardOnly;
        QualitySettings.shadowDistance = preset == 1 ? 70f : preset == 2 ? 100f : 140f;
        RenderSettings.fogDensity = 1.6f / (distancia + 120f);
        if (cam != null) cam.farClipPlane = distancia + 180f;
        AplicarCull();
    }

    void SalvarConfig()
    {
        PlayerPrefs.SetInt("cfg_preset", preset);
        PlayerPrefs.SetFloat("cfg_distancia", distancia);
        PlayerPrefs.SetInt("cfg_fps", fpsAlvo);
        PlayerPrefs.Save();
        AplicarConfig();
    }

    // GET /versao (checagem de atualização) + /status na API do Render.
    // Render free dorme: tenta por até 75s sem travar o menu.
    IEnumerator ChecarApi()
    {
        float limite = Time.realtimeSinceStartup + 75f;
        while (true)
        {
            using (var req = UnityWebRequest.Get("https://carioca-do-zero.onrender.com/versao"))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    string corpo = req.downloadHandler.text;
                    string versao = "?";
                    int i = corpo.IndexOf("\"versao\"");
                    if (i >= 0)
                    {
                        int a = corpo.IndexOf('"', corpo.IndexOf(':', i) + 1);
                        int b = a >= 0 ? corpo.IndexOf('"', a + 1) : -1;
                        if (a >= 0 && b > a) versao = corpo.Substring(a + 1, b - a - 1);
                    }
                    statusApi = "API online \u00b7 servidor v" + versao +
                                " \u00b7 jogo v" + VersaoJogo + " (atualiza\u00e7\u00e3o checada)";
                    yield break;
                }
                else if (Time.realtimeSinceStartup >= limite)
                {
                    statusApi = "API offline \u00b7 jogando sem internet mesmo";
                    yield break;
                }
                else statusApi = "Acordando o servidor... pode apertar JOGAR";
            }
            yield return new WaitForSecondsRealtime(2f);
        }
    }

    void CriarCarro()
    {
        var raiz = new GameObject("Carro");
        raiz.transform.position = Spawn;
        carro = raiz.transform;
        rb = raiz.AddComponent<Rigidbody>();
        rb.mass = 1100f; rb.centerOfMass = new Vector3(0, -0.45f, 0); rb.angularDamping = 0.6f;
        var colCarro = raiz.AddComponent<BoxCollider>();
        colCarro.center = new Vector3(0, 0.45f, 0);
        colCarro.size = new Vector3(1.8f, 0.9f, 4.3f);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // visual do carro = Gol Quadrado Sketchfab (CarregarModelos)
        var pos = new[] {
            new Vector3(-0.82f, 0.05f, 1.45f), new Vector3(0.82f, 0.05f, 1.45f),
            new Vector3(-0.82f, 0.05f, -1.45f), new Vector3(0.82f, 0.05f, -1.45f) };
        var borracha = Mat(new Color(0.05f, 0.05f, 0.06f), 0f, 0.15f);
        for (int i = 0; i < 4; i++)
        {
            var wgo = new GameObject("RodaCol" + i);
            wgo.transform.SetParent(carro, false);
            wgo.transform.localPosition = pos[i];
            var wc = wgo.AddComponent<WheelCollider>();
            wc.radius = 0.36f; wc.suspensionDistance = 0.25f;
            var susp = wc.suspensionSpring; susp.spring = 35000f; susp.damper = 4500f;
            wc.suspensionSpring = susp;
            var fric = wc.forwardFriction; fric.stiffness = 1.6f; wc.forwardFriction = fric;
            var lat = wc.sidewaysFriction; lat.stiffness = 1.8f; wc.sidewaysFriction = lat;
            rodas[i] = wc;
            var visual = new GameObject("RodaVis" + i);
            visual.transform.SetParent(carro, false);
            visual.transform.localPosition = pos[i];
            var pneu = Cilindro("Pneu", Vector3.zero, new Vector3(0.72f, 0.16f, 0.72f),
                borracha, visual.transform);
            pneu.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            var aro = Cilindro("Aro", Vector3.zero, new Vector3(0.44f, 0.17f, 0.44f),
                borracha, visual.transform);
            aro.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            visual.SetActive(false);
            rodasVisuais[i] = visual.transform;
        }
    }

    void AdotarGol()
    {
        var gol = GameObject.Find("GolJogador");
        if (gol != null)
        {
            gol.transform.SetParent(carro, true);
            gol.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            gol.transform.localRotation = Quaternion.identity;
        }
    }

    // recoloca no ÚLTIMO ponto seguro (não some pro spawn do outro lado)
    public void RespawnSeguro(string motivo)
    {
        carro.position = ultimoSeguro + Vector3.up * 0.6f;
        carro.rotation = Quaternion.Euler(0, rotSegura.eulerAngles.y, 0);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        tempoVirado = 0f;
        aviso = motivo;
        avisoAte = Time.time + 2.5f;
        if (cam != null && !primeiraPessoa)
        {
            cam.transform.position = carro.position - carro.forward * 8.5f + Vector3.up * 3.4f;
            cam.transform.LookAt(carro.position + Vector3.up * 1.2f);
        }
    }

    public void Desvirar()
    {
        carro.position += Vector3.up * 0.8f;
        carro.rotation = Quaternion.Euler(0, carro.rotation.eulerAngles.y, 0);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        tempoVirado = 0f;
        aviso = "Carro desvirado";
        avisoAte = Time.time + 2f;
    }

    // rede de segurança: só age se algo atravessar a parede/cair do mundo
    public void VerificarLimites()
    {
        var p = carro.position;
        if (p.y < -5f || Mathf.Abs(p.x) > LimX + 25f || Mathf.Abs(p.z) > LimZMax + 25f)
            RespawnSeguro("Recolocado na rua");
    }

    public bool PertoDoCarro()
    {
        return jogador != null && carro != null &&
            Vector3.Distance(jogador.transform.position, carro.position) < 4.5f;
    }

    public void EntrarCarro()
    {
        if (noCarro || jogador == null) return;
        noCarro = true;
        jogador.ativo = false;
        jogador.gameObject.SetActive(false);
        rb.isKinematic = false;
        aviso = "Dirigindo o Gol GT — SAIR pra descer";
        avisoAte = Time.time + 2.5f;
        cam.transform.position = carro.position - carro.forward * 8.5f + Vector3.up * 3.4f;
        cam.transform.LookAt(carro.position + Vector3.up * 1.2f);
    }

    public void SairCarro()
    {
        if (!noCarro || jogador == null) return;
        noCarro = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        jogador.gameObject.SetActive(true);
        Vector3 lado = carro.position - carro.right * 2.2f;
        lado.y = Mathf.Max(carro.position.y, 0.3f);
        jogador.Teleportar(lado, carro.rotation.eulerAngles.y);
        jogador.ativo = true;
        camYaw = carro.rotation.eulerAngles.y;
        aviso = "A pé — joystick pra andar";
        avisoAte = Time.time + 2.5f;
    }

    void LerEntradaPe()
    {
        float w = Screen.width, h = Screen.height;
        Vector2 teclado = Vector2.zero;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) teclado.y += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) teclado.y -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) teclado.x += 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) teclado.x -= 1f;
        jogador.entrada = teclado;
        jogador.correr = correrToggle || Input.GetKey(KeyCode.LeftShift);
        if (Input.GetKeyDown(KeyCode.Space)) jogador.Pular();
        if (Input.GetKeyDown(KeyCode.J)) jogador.Soco();
        if (Input.GetKeyDown(KeyCode.G)) jogador.Dancar();
        if (Input.GetKeyDown(KeyCode.F) && PertoDoCarro()) EntrarCarro();

        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            Vector2 p = t.position;
            bool zonaJoy = p.x < w * 0.42f && p.y < h * 0.62f;
            bool zonaBotao = p.x > w * 0.72f && p.y < h * 0.62f;
            if (t.phase == TouchPhase.Began)
            {
                if (zonaJoy && joyId < 0) { joyId = t.fingerId; joyBase = p; joyVec = Vector2.zero; }
                else if (!zonaBotao && camId < 0) { camId = t.fingerId; camUltimo = p; }
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (t.fingerId == joyId)
                {
                    joyVec = (p - joyBase) / (h * 0.16f);
                    if (joyVec.magnitude > 1f) joyVec = joyVec.normalized;
                    jogador.entrada = joyVec;
                }
                else if (t.fingerId == camId)
                {
                    Vector2 d = p - camUltimo;
                    camUltimo = p;
                    camYaw += d.x * 0.25f;
                    camPitch = Mathf.Clamp(camPitch - d.y * 0.18f, -5f, 55f);
                }
            }
            else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            {
                if (t.fingerId == joyId) { joyId = -1; joyVec = Vector2.zero; jogador.entrada = Vector2.zero; }
                if (t.fingerId == camId) camId = -1;
            }
        }
        jogador.camYaw = camYaw;
    }

    void LerEntrada()
    {
        esq = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        dir = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        acel = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        freio = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        mao = Input.GetKey(KeyCode.Space);
        float w = Screen.width, h = Screen.height;
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i);
            Vector2 p = t.position;
            if (p.x < w * 0.125f && p.y < h * 0.36f) esq = true;
            else if (p.x < w * 0.24f && p.y < h * 0.36f) dir = true;
            else if (p.x > w * 0.87f && p.y < h * 0.42f) acel = true;
            else if (p.x > w * 0.755f && p.x <= w * 0.87f && p.y < h * 0.42f) freio = true;
            else if (p.x > w * 0.755f && p.x <= w * 0.87f && p.y >= h * 0.42f && p.y < h * 0.64f) mao = true;
        }
        if (Input.GetKeyDown(KeyCode.C)) primeiraPessoa = !primeiraPessoa;
        if (Input.GetKeyDown(KeyCode.R)) Desvirar();
    }

    void FixedUpdate()
    {
        if (rb == null || !jogando || !noCarro) return;
        float direcao = (dir ? 1f : 0f) - (esq ? 1f : 0f);
        float vel = rb.linearVelocity.magnitude * 3.6f;
        float angulo = direcao * Mathf.Lerp(32f, 12f, Mathf.Clamp01(vel / 90f));
        rodas[0].steerAngle = angulo; rodas[1].steerAngle = angulo;
        float motor = acel ? 2600f : 0f;
        float freioTorque = 0f;
        float frente = Vector3.Dot(rb.linearVelocity, carro.forward);
        if (freio)
        {
            if (frente > 1f) freioTorque = 4200f;
            else motor = -1600f;
        }
        for (int i = 0; i < 4; i++)
        {
            rodas[i].motorTorque = (i >= 2) ? motor : motor * 0.4f;
            rodas[i].brakeTorque = mao ? (i >= 2 ? 6000f : 800f) : freioTorque;
            // drift leve: freio de mão solta a traseira
            var lat = rodas[i].sidewaysFriction;
            lat.stiffness = (mao && i >= 2) ? 0.7f : 1.8f;
            rodas[i].sidewaysFriction = lat;
        }
        // downforce + anti-capote (física caprichada, sem custo)
        float v = rb.linearVelocity.magnitude;
        rb.AddForce(-carro.up * v * v * 2.2f);
        rb.AddTorque(Vector3.Cross(carro.up, Vector3.up) * 9000f);
    }

    void Update()
    {
        fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.deltaTime, 0.0001f), 0.05f);
        if (mar != null)
        {
            var mp = mar.position;
            mp.y = -0.05f + Mathf.Sin(Time.time * 0.8f) * 0.06f;
            mar.position = mp;
        }
        tempoCull += Time.deltaTime;
        if (tempoCull > 0.4f) { tempoCull = 0f; AplicarCull(); }
        if (!jogando)
        {
            float t = Time.time * 0.12f;
            Vector3 foco = new Vector3(-2f, 1.2f, -66f);
            cam.transform.position = foco + new Vector3(Mathf.Sin(t) * 10f, 3.2f, Mathf.Cos(t) * 10f);
            cam.transform.LookAt(foco);
            return;
        }
        if (!noCarro && jogador != null)
        {
            LerEntradaPe();
            // câmera 3ª pessoa orbitando o personagem
            Quaternion rotCam = Quaternion.Euler(camPitch, camYaw, 0f);
            Vector3 alvo = jogador.transform.position + Vector3.up * 1.7f;
            Vector3 posCam = alvo - rotCam * Vector3.forward * 6.5f;
            posCam.y = Mathf.Max(posCam.y, 0.6f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, posCam,
                Time.deltaTime * 10f);
            cam.transform.LookAt(alvo);
            return;
        }
        LerEntrada();
        if (Input.GetKeyDown(KeyCode.F)) SairCarro();
        for (int i = 0; i < 4; i++)
        {
            rodas[i].GetWorldPose(out Vector3 p, out Quaternion q);
            rodasVisuais[i].position = p;
            rodasVisuais[i].rotation = q;
        }
        // registra ponto seguro (no chão, em pé, dentro dos limites)
        tempoSeguro += Time.deltaTime;
        if (tempoSeguro > 0.8f)
        {
            tempoSeguro = 0f;
            var p = carro.position;
            if (p.y > -1f && p.y < 4f && carro.up.y > 0.7f &&
                Mathf.Abs(p.x) < LimX - 3f && p.z > LimZMin + 3f && p.z < LimZMax - 3f)
            {
                ultimoSeguro = new Vector3(p.x, Mathf.Max(p.y, 0.8f), p.z);
                rotSegura = carro.rotation;
            }
        }
        // desvirar automático se ficar de cabeça pra baixo parado
        if (carro.up.y < 0.25f && rb.linearVelocity.magnitude < 1.2f)
        {
            tempoVirado += Time.deltaTime;
            if (tempoVirado > 2f) Desvirar();
        }
        else tempoVirado = 0f;
        VerificarLimites();

        if (primeiraPessoa)
        {
            cam.transform.position = carro.TransformPoint(new Vector3(-0.4f, 1.12f, 0.05f));
            cam.transform.rotation = carro.rotation;
        }
        else
        {
            Vector3 atras = carro.position - carro.forward * 8.5f + Vector3.up * 3.4f;
            atras.x = Mathf.Clamp(atras.x, -LimX - 6f, LimX + 6f);
            atras.z = Mathf.Clamp(atras.z, LimZMin - 6f, LimZMax + 6f);
            atras.y = Mathf.Max(atras.y, 1.2f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, atras, Time.deltaTime * 4f);
            cam.transform.LookAt(carro.position + Vector3.up * 1.2f);
        }
    }

    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;
        var titulo = new GUIStyle(GUI.skin.label)
            { fontSize = (int)(h * 0.09f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titulo.normal.textColor = Color.white;
        var status = new GUIStyle(GUI.skin.label)
            { fontSize = (int)(h * 0.042f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        status.normal.textColor = new Color(0.85f, 1f, 0.85f);
        var botao = new GUIStyle(GUI.skin.button) { fontSize = (int)(h * 0.055f), fontStyle = FontStyle.Bold };

        if (!jogando && mostrandoConfig)
        {
            GUI.Box(new Rect(w * 0.22f, h * 0.08f, w * 0.56f, h * 0.84f), "");
            GUI.Label(new Rect(w * 0.22f, h * 0.1f, w * 0.56f, h * 0.1f), "CONFIG", titulo);
            string[] nomesPreset = { "Baixo", "Médio", "Alto", "Ultra" };
            for (int i = 0; i < 4; i++)
            {
                var st = new GUIStyle(botao);
                if (preset == i) st.normal.textColor = new Color(0.4f, 1f, 0.4f);
                if (GUI.Button(new Rect(w * (0.25f + i * 0.135f), h * 0.24f, w * 0.125f, h * 0.11f),
                        nomesPreset[i], st))
                {
                    preset = i;
                    distancia = i == 0 ? 90f : i == 1 ? 150f : i == 2 ? 210f : 300f;
                    SalvarConfig();
                }
            }
            GUI.Label(new Rect(w * 0.25f, h * 0.4f, w * 0.5f, h * 0.07f),
                "Distância de render: " + distancia.ToString("0") + " m", status);
            float novaDist = GUI.HorizontalSlider(
                new Rect(w * 0.27f, h * 0.5f, w * 0.46f, h * 0.05f), distancia, 60f, 300f);
            if (Mathf.Abs(novaDist - distancia) > 1f) { distancia = novaDist; SalvarConfig(); }
            if (GUI.Button(new Rect(w * 0.3f, h * 0.6f, w * 0.18f, h * 0.11f),
                    "FPS 30" + (fpsAlvo == 30 ? " ✓" : ""), botao))
            { fpsAlvo = 30; SalvarConfig(); }
            if (GUI.Button(new Rect(w * 0.52f, h * 0.6f, w * 0.18f, h * 0.11f),
                    "FPS 60" + (fpsAlvo == 60 ? " ✓" : ""), botao))
            { fpsAlvo = 60; SalvarConfig(); }
            if (GUI.Button(new Rect(w * 0.38f, h * 0.76f, w * 0.24f, h * 0.12f), "VOLTAR", botao))
                mostrandoConfig = false;
            return;
        }
        if (!jogando)
        {
            GUI.Label(new Rect(0, h * 0.06f, w, h * 0.14f), "CIDADE RJ", titulo);
            var sub = new GUIStyle(status);
            sub.normal.textColor = new Color(1f, 0.9f, 0.5f);
            GUI.Label(new Rect(0, h * 0.2f, w, h * 0.07f),
                "Personagem a pé · Gol GT · Cidade maior — v" + VersaoJogo, sub);
            GUI.Label(new Rect(0, h * 0.28f, w, h * 0.08f), statusApi, status);
            if (atualizador != null)
            {
                var stc = new GUIStyle(status);
                stc.fontSize = (int)(h * 0.034f);
                stc.normal.textColor = new Color(0.75f, 0.9f, 1f);
                GUI.Label(new Rect(0, h * 0.36f, w, h * 0.06f), atualizador.status, stc);
            }
            if (GUI.Button(new Rect(w * 0.35f, h * 0.58f, w * 0.3f, h * 0.17f), "JOGAR", botao))
            {
                // v0.7: começa A PÉ (personagem é o foco); carro é opção
                jogando = true;
                noCarro = false;
                rb.isKinematic = true;
                if (jogador != null) jogador.ativo = true;
                camYaw = 90f; camPitch = 18f;
                aviso = "Joystick pra andar · arrasta pra girar a câmera";
                avisoAte = Time.time + 4f;
            }
            if (GUI.Button(new Rect(w * 0.4f, h * 0.79f, w * 0.2f, h * 0.12f), "CONFIG", botao))
                mostrandoConfig = true;
            return;
        }
        var estilo = new GUIStyle(GUI.skin.label) { fontSize = (int)(h * 0.04f), fontStyle = FontStyle.Bold };
        estilo.normal.textColor = Color.white;
        GUI.Label(new Rect(14, 8, w * 0.3f, h * 0.07f), $"FPS {fps:0}", estilo);
        if (atualizador != null && atualizador.progresso >= 0f)
        {
            var stp = new GUIStyle(status); stp.fontSize = (int)(h * 0.032f);
            GUI.Label(new Rect(0, h * 0.02f, w, h * 0.06f), atualizador.status, stp);
        }
        if (Time.time < avisoAte)
        {
            var av = new GUIStyle(status); av.normal.textColor = new Color(1f, 0.85f, 0.4f);
            GUI.Label(new Rect(0, h * 0.12f, w, h * 0.08f), aviso, av);
        }
        var botaoJogo = new GUIStyle(GUI.skin.button) { fontSize = (int)(h * 0.036f), fontStyle = FontStyle.Bold };
        Color corAntes = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0.72f); // botões menores/translúcidos
        if (!noCarro && jogador != null)
        {
            // joystick visual (base fixa quando solto, segue o dedo quando ativo)
            Vector2 baseJoy = joyId >= 0 ? joyBase : new Vector2(w * 0.13f, h * 0.24f);
            float raio = h * 0.16f;
            GUI.Box(new Rect(baseJoy.x - raio, h - baseJoy.y - raio, raio * 2, raio * 2), "");
            Vector2 knob = baseJoy + joyVec * raio * 0.75f;
            GUI.Box(new Rect(knob.x - raio * 0.42f, h - knob.y - raio * 0.42f,
                raio * 0.84f, raio * 0.84f), "●");
            if (GUI.Button(new Rect(w * 0.86f, h * 0.66f, w * 0.115f, h * 0.2f), "PULAR", botaoJogo))
                jogador.Pular();
            if (GUI.Button(new Rect(w * 0.86f, h * 0.42f, w * 0.115f, h * 0.2f),
                    correrToggle ? "CORRER ✓" : "CORRER", botaoJogo))
                correrToggle = !correrToggle;
            if (GUI.Button(new Rect(w * 0.735f, h * 0.66f, w * 0.115f, h * 0.2f), "SOCO", botaoJogo))
                jogador.Soco();
            if (GUI.Button(new Rect(w * 0.735f, h * 0.42f, w * 0.115f, h * 0.2f), "DANÇA", botaoJogo))
                jogador.Dancar();
            if (PertoDoCarro() &&
                GUI.Button(new Rect(w * 0.42f, h * 0.78f, w * 0.16f, h * 0.15f), "ENTRAR 🚗", botaoJogo))
                EntrarCarro();
        }
        else
        {
            float kmh = rb != null ? rb.linearVelocity.magnitude * 3.6f : 0f;
            GUI.Label(new Rect(w * 0.44f, 8, w * 0.2f, h * 0.07f), $"{kmh:0} km/h", estilo);
            GUI.Button(new Rect(w * 0.02f, h * 0.68f, w * 0.1f, h * 0.26f), "◀ ESQ", botaoJogo);
            GUI.Button(new Rect(w * 0.135f, h * 0.68f, w * 0.1f, h * 0.26f), "DIR ▶", botaoJogo);
            GUI.Button(new Rect(w * 0.875f, h * 0.62f, w * 0.105f, h * 0.32f), "ACELERAR", botaoJogo);
            GUI.Button(new Rect(w * 0.76f, h * 0.62f, w * 0.105f, h * 0.32f), "FREIO/RÉ", botaoJogo);
            GUI.Button(new Rect(w * 0.76f, h * 0.4f, w * 0.105f, h * 0.18f), "FREIO MÃO", botaoJogo);
            if (GUI.Button(new Rect(w * 0.875f, h * 0.03f, w * 0.105f, h * 0.11f), "CAMERA", botaoJogo))
                primeiraPessoa = !primeiraPessoa;
            if (GUI.Button(new Rect(w * 0.76f, h * 0.03f, w * 0.105f, h * 0.11f), "DESVIRAR", botaoJogo))
                Desvirar();
            if (GUI.Button(new Rect(w * 0.42f, h * 0.84f, w * 0.16f, h * 0.12f), "SAIR 🚶", botaoJogo))
                SairCarro();
        }
        GUI.color = corAntes;
    }
}
