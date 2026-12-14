using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// Cidade RJ v0.8 — MEGA MAPA: grade de ruas com bairros (centro comercial,
// residencial oeste, vila leste, praca/feirinha, praia, morro/favela,
// posto, quadra, igreja, escola, delegacia), modelos Sketchfab CC BY
// montados pelo ModelosCena e cenario procedural aqui.
// Correcoes v0.8: placa LOMBADA legivel dos dois lados com poste, NPC em
// escala humana, orelhao em escala certa, carros coloridos, HUD redondo
// e menor, FPS 60 por padrao, grama/calcada texturizadas, base nos
// predios, sombras suaves.
public class Jogo : MonoBehaviour
{
    public const string VersaoJogo = "0.8";
    public const float LimX = 140f, LimZMin = -205f, LimZMax = 205f;
    static readonly Vector3 Spawn = new Vector3(2.5f, 1.0f, -70f);
    public static readonly float[] RuasV = { -120f, -60f, 0f, 60f };
    public static readonly float[] RuasH = { -150f, -75f, 0f, 75f, 150f };

    Rigidbody rb;
    WheelCollider[] rodas = new WheelCollider[4];
    Transform[] rodasVisuais = new Transform[4];
    Transform carro;
    Camera cam;
    bool primeiraPessoa;
    float fps;
    bool jogando, mostrandoConfig;
    float tempoTela;
    int cfgSync = 1, cfgMaxJog = 8;
    bool cfgPublica = true, cfgMostrarNomes = true, cfgReconectar = true;
    string statusApi = "Conectando na API...";
    bool esq, dir, acel, freio, mao;
    int preset = 1;
    float distancia = 200f;
    int fpsAlvo = 60;
    Vector3 ultimoSeguro;
    Quaternion rotSegura = Quaternion.identity;
    float tempoSeguro, tempoVirado;
    string aviso = "";
    float avisoAte;
    Transform mar;
    Jogador jogador;
    Atualizador atualizador;
    Conta conta;
    Online online;
    Voz voz;
    Sistemas sistemas;
    Armas armas;
    FisicaRp fisicaRp;
    bool celularAberto;
    Chat chat;
    Permissoes permissoes;
    MonitorIA monitorIA;
    Sons sons;
    string campoCodigoSala = "";
    TextMesh placaNick;
    string campoEmail = "", campoSenha = "", campoNome = "";
    bool mostrarSenha;
    bool aceitouTermos;
    bool noCarro;
    float camYaw = 90f, camPitch = 18f;
    int joyId = -1, camId = -1;
    Vector2 joyBase, joyVec, camUltimo;
    bool correrToggle;
    readonly List<Renderer> cullRenderers = new List<Renderer>();
    readonly List<Vector3> cullCentros = new List<Vector3>();
    float tempoCull;
    Font fonte;
    Texture2D texCirculo, texAnel;
    System.Random rnd = new System.Random(42);

    static Material matBase, matBaseNormal;
    readonly Dictionary<string, Material> cacheMat = new Dictionary<string, Material>();
    Material Mat(Color c, float metal = 0f, float smooth = 0.2f)
    {
        string chave = c.r.ToString("F2") + "," + c.g.ToString("F2") + "," +
                       c.b.ToString("F2") + "," + metal + "," + smooth;
        if (cacheMat.TryGetValue(chave, out var pronto)) return pronto;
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
        cacheMat[chave] = m;
        return m;
    }

    Material MatTex(string nome, Vector2 escala)
    {
        string chave = "tex:" + nome + ":" + escala.x + "x" + escala.y;
        if (cacheMat.TryGetValue(chave, out var pronto)) return pronto;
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
        m.color = Color.white;
        cacheMat[chave] = m;
        return m;
    }

    GameObject Caixa(string nome, Vector3 pos, Vector3 esc, Material mat, Transform pai = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = nome; g.transform.position = pos; g.transform.localScale = esc;
        if (pai != null) { g.transform.SetParent(pai, false); g.transform.localPosition = pos; }
        var r = g.GetComponent<Renderer>();
        r.material = mat;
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

    GameObject Esfera(string nome, Vector3 pos, Vector3 esc, Material mat, Transform pai = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.name = nome; g.transform.position = pos; g.transform.localScale = esc;
        if (pai != null) { g.transform.SetParent(pai, false); g.transform.localPosition = pos; }
        var r = g.GetComponent<Renderer>();
        r.material = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        Destroy(g.GetComponent<Collider>());
        return g;
    }

    // Placa com texto DOS DOIS LADOS (correcao do bug espelhado "ADABMOJ":
    // antes era um TextMesh so, visto de costas).
    void Placa(string texto, Vector3 pos, float rotY, Color fundo, float larg = 6f,
               bool poste = false, Color? corTexto = null)
    {
        var raiz = new GameObject("Placa_" + texto);
        raiz.transform.position = pos;
        raiz.transform.rotation = Quaternion.Euler(0, rotY, 0);
        Caixa("PlacaFundo", Vector3.zero, new Vector3(larg, 1.1f, 0.14f),
              Mat(fundo, 0.1f, 0.4f), raiz.transform);
        if (poste)
            Cilindro("PlacaPoste", new Vector3(0, -pos.y / 2f - 0.2f, -0.12f),
                     new Vector3(0.14f, pos.y, 0.14f),
                     Mat(new Color(0.35f, 0.38f, 0.42f), 0.6f, 0.5f), raiz.transform);
        if (fonte == null) return;
        foreach (float lado in new[] { 1f, -1f })
        {
            var tg = new GameObject("PlacaTexto");
            tg.transform.SetParent(raiz.transform, false);
            tg.transform.localPosition = new Vector3(0, 0, 0.1f * lado);
            tg.transform.localRotation = Quaternion.Euler(0, lado > 0 ? 0f : 180f, 0);
            var tm = tg.AddComponent<TextMesh>();
            tm.text = texto; tm.font = fonte; tm.fontSize = 64;
            tm.characterSize = Mathf.Min(0.09f, larg / Mathf.Max(6f, texto.Length * 1.05f));
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = corTexto ?? Color.white;
            var mr = tg.GetComponent<MeshRenderer>();
            if (fonte.material != null) mr.material = fonte.material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    void ParedeInvisivel(string nome, Vector3 pos, Vector3 esc)
    {
        var g = new GameObject(nome);
        g.transform.position = pos;
        var c = g.AddComponent<BoxCollider>();
        c.size = esc;
    }

    static readonly Color[] Cores = {
        new Color(0.95f,0.6f,0.35f), new Color(0.4f,0.7f,0.9f), new Color(0.95f,0.85f,0.5f),
        new Color(0.6f,0.85f,0.55f), new Color(0.9f,0.45f,0.45f), new Color(0.75f,0.65f,0.9f),
        new Color(0.98f,0.95f,0.9f), new Color(0.35f,0.75f,0.7f) };

    void Start()
    {
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        Screen.autorotateToPortrait = false;
        // primeira abertura: sugere preset pelo aparelho (RAM)
        int presetSugerido = SystemInfo.systemMemorySize < 3500 ? 0 : 1;
        preset = PlayerPrefs.GetInt("cfg_preset", presetSugerido);
        distancia = PlayerPrefs.GetFloat("cfg_distancia", 200f);
        fpsAlvo = PlayerPrefs.GetInt("cfg_fps", 60);
        campoNome = PlayerPrefs.GetString("nick", "");
        cfgSync = PlayerPrefs.GetInt("cfg_sync", 1);
        cfgMaxJog = PlayerPrefs.GetInt("cfg_maxjog", 8);
        cfgPublica = PlayerPrefs.GetInt("cfg_publica", 1) == 1;
        cfgMostrarNomes = PlayerPrefs.GetInt("cfg_nomes", 1) == 1;
        cfgReconectar = PlayerPrefs.GetInt("cfg_reconectar", 1) == 1;
        try { fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
        catch (System.Exception) { fonte = null; }

        var sol = new GameObject("Sol").AddComponent<Light>();
        sol.type = LightType.Directional; sol.intensity = 1.55f;
        sol.color = new Color(1f, 0.87f, 0.68f);
        sol.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        sol.shadows = LightShadows.Soft;
        sol.shadowStrength = 0.85f;
        RenderSettings.ambientLight = new Color(0.5f, 0.58f, 0.72f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.92f);

        ConstruirMapa();
        CriarCarro();
        AdotarGol();
        ultimoSeguro = Spawn;
        atualizador = gameObject.AddComponent<Atualizador>();
        conta = gameObject.AddComponent<Conta>();
        conta.PegarPosicao = () => noCarro && carro != null
            ? carro.position
            : (jogador != null ? jogador.transform.position : Spawn);
        online = gameObject.AddComponent<Online>();
        online.PegarPosicao = conta.PegarPosicao;
        online.PegarRotY = () => noCarro && carro != null
            ? carro.rotation.eulerAngles.y
            : (jogador != null ? jogador.transform.rotation.eulerAngles.y : 0f);
        online.PegarEstado = () => noCarro ? "carro" : "pe";
        voz = gameObject.AddComponent<Voz>();
        voz.PegarPosicao = conta.PegarPosicao;
        voz.PegarTransform = () => jogador != null ? jogador.transform : transform;
        sistemas = gameObject.AddComponent<Sistemas>();
        sistemas.conta = conta;
        sistemas.PegarPosicao = conta.PegarPosicao;
        sistemas.Teleportar = pos =>
        {
            if (jogador != null) jogador.Teleportar(pos, 90f);
        };
        fisicaRp = gameObject.AddComponent<FisicaRp>();
        fisicaRp.sistemas = sistemas;
        armas = gameObject.AddComponent<Armas>();
        armas.sistemas = sistemas;
        armas.fisica = fisicaRp;
        chat = gameObject.AddComponent<Chat>();
        permissoes = gameObject.AddComponent<Permissoes>();
        monitorIA = gameObject.AddComponent<MonitorIA>();
        sons = gameObject.AddComponent<Sons>();
        gameObject.AddComponent<TremMetro>();
        gameObject.AddComponent<Helicoptero>();
        gameObject.AddComponent<ClimaTempo>();
        monitorIA.PegarPosicao = conta.PegarPosicao;
        monitorIA.EstaNoCarro = () => noCarro;
        monitorIA.AjustarPreset = novo =>
        {
            preset = Mathf.Clamp(novo, 0, 3);
            distancia = preset == 0 ? 110f : preset == 1 ? 200f : 280f;
            SalvarConfig();
        };
        sistemas.SpawnarCarroGaragem = nome =>
        {
            if (carro != null && jogador != null)
            {
                var rb = carro.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.position = jogador.transform.position +
                        jogador.transform.right * 4f + Vector3.up * 0.6f;
                    rb.linearVelocity = Vector3.zero;
                }
            }
        };
        var jogGo = GameObject.Find("Jogador");
        if (jogGo != null)
        {
            jogador = jogGo.GetComponent<Jogador>();
            if (jogador == null) jogador = jogGo.AddComponent<Jogador>();
            jogador.Teleportar(new Vector3(-6f, 0.3f, -64f), 90f);
            jogador.ativo = false;
            CriarPlacaNick(jogador.transform);
        }
        cam = Camera.main;
        if (cam == null) cam = new GameObject("Camera").AddComponent<Camera>();
        cam.nearClipPlane = 0.3f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.42f, 0.67f, 0.93f);
        RenderSettings.skybox = null;
        AplicarConfig();
        RegistrarCull();
        rb.isKinematic = true;
        cam.transform.position = new Vector3(-13f, 3.2f, -74f);
        cam.transform.LookAt(new Vector3(-2f, 1.2f, -66f));
        try { StartCoroutine(ChecarApi()); } catch (System.Exception) { }
    }

    public static string ValidarNick(string nick)
    {
        if (string.IsNullOrWhiteSpace(nick)) return null;
        nick = nick.Trim();
        if (nick.Length < 3 || nick.Length > 16) return null;
        foreach (char c in nick)
            if (!char.IsLetterOrDigit(c) && c != '_' && c != ' ')
                return null;
        return nick;
    }

    async System.Threading.Tasks.Task EntrarPlayerAccount()
    {
        if (await ContaUnity.Entrar())
        {
            conta.logado = true;
            conta.status = "Conta Unity conectada ✓ " + campoNome;
            PlayerPrefs.SetString("unity_player_id", ContaUnity.playerId);
            PlayerPrefs.Save();
        }
    }

    void AplicarNick()
    {
        string valido = ValidarNick(campoNome);
        if (valido != null)
        {
            campoNome = valido;
            PlayerPrefs.SetString("nick", valido);
            PlayerPrefs.Save();
            if (conta != null) conta.nomePersonagem = valido;
            if (online != null) online.meuNome = valido;
        }
        if (placaNick != null)
            placaNick.text = conta != null && conta.logado
                ? conta.nomePersonagem
                : (valido ?? "Cria RJ");
    }

    void CriarPlacaNick(Transform pai)
    {
        var go = new GameObject("PlacaNick");
        go.transform.SetParent(pai, false);
        go.transform.localPosition = new Vector3(0, 2.25f, 0);
        placaNick = go.AddComponent<TextMesh>();
        placaNick.text = ValidarNick(campoNome) ?? "Cria RJ";
        placaNick.fontSize = 48;
        placaNick.characterSize = 0.055f;
        placaNick.anchor = TextAnchor.MiddleCenter;
        placaNick.alignment = TextAlignment.Center;
        placaNick.color = new Color(1f, 0.9f, 0.4f);
        if (fonte != null)
        {
            placaNick.font = fonte;
            if (fonte.material != null)
                go.GetComponent<MeshRenderer>().material = fonte.material;
        }
        go.AddComponent<OlharCamera>();
    }

    void ConstruirMapa()
    {
        var asfaltoV = MatTex("Asfalto", new Vector2(3, 90));
        var asfaltoH = MatTex("Asfalto", new Vector2(60, 3));
        var calcada = MatTex("Calcada", new Vector2(10, 10));
        var grama = MatTex("Grama", new Vector2(90, 110));
        var areia = MatTex("Areia", new Vector2(8, 90));
        var concreto = MatTex("Concreto", new Vector2(6, 6));

        Caixa("Grama", new Vector3(0, -0.16f, 0), new Vector3(460, 0.1f, 560), grama);
        foreach (float x in RuasV)
        {
            float larg = x == 0f ? 15f : 12f;
            Caixa("RuaV", new Vector3(x, -0.05f, 0), new Vector3(larg, 0.1f, 412f), asfaltoV);
            foreach (int s in new[] { -1, 1 })
                Caixa("Calcada", new Vector3(x + s * (larg / 2f + 2.2f), 0.03f, 0),
                      new Vector3(4.4f, 0.26f, 412f), calcada);
            var faixa = Mat(new Color(1f, 0.85f, 0.2f));
            for (int i = -20; i <= 20; i++)
            {
                if (PertoDeRuaH(i * 10f)) continue;
                Caixa("Faixa", new Vector3(x, 0.01f, i * 10f),
                      new Vector3(0.25f, 0.02f, 4f), faixa);
            }
        }
        foreach (float z in RuasH)
        {
            Caixa("RuaH", new Vector3(-15f, -0.045f, z), new Vector3(330f, 0.1f, 12f), asfaltoH);
            foreach (int s in new[] { -1, 1 })
                Caixa("CalcadaH", new Vector3(-15f, 0.03f, z + s * 8.2f),
                      new Vector3(330f, 0.26f, 4.4f), calcada);
            var faixa = Mat(new Color(1f, 0.85f, 0.2f));
            for (int i = -16; i <= 13; i++)
            {
                float x = i * 10f;
                if (PertoDeRuaV(x)) continue;
                Caixa("FaixaH", new Vector3(x, 0.01f, z),
                      new Vector3(4f, 0.02f, 0.25f), faixa);
            }
        }
        var branca = Mat(Color.white);
        foreach (float z in RuasH)
            foreach (float dz in new[] { -9.5f, 9.5f })
                for (int i = 0; i < 7; i++)
                    Caixa("FaixaPedestre", new Vector3(-5.4f + i * 1.8f, 0.015f, z + dz),
                          new Vector3(1.1f, 0.02f, 3.2f), branca);
        float[] blocosX = { -90f, -30f, 30f, 82f };
        float[] blocosZ = { -187f, -112f, -37f, 37f, 112f, 180f };
        foreach (float bx in blocosX)
            foreach (float bz in blocosZ)
                Caixa("BaseQuarteirao", new Vector3(bx, 0.02f, bz),
                      new Vector3(bx == 82f ? 34f : 46f, 0.24f, bz == 180f ? 40f : 58f),
                      MatTex("Calcada", new Vector2(12, 14)));

        ConstruirPraia(areia, calcada);
        ConstruirPraca(calcada);
        ConstruirMorro();
        ConstruirQuadra();
        ConstruirDelegacia(concreto);
        ConstruirLojas();
        ConstruirProps();
        ConstruirArvores();
        ConstruirEntrada();

        ParedeInvisivel("ParedeNorte", new Vector3(0, 8f, LimZMax), new Vector3(300f, 18f, 2f));
        ParedeInvisivel("ParedeSul", new Vector3(0, 8f, LimZMin), new Vector3(300f, 18f, 2f));
        ParedeInvisivel("ParedeLeste", new Vector3(LimX, 8f, 0), new Vector3(2f, 18f, 430f));
        ParedeInvisivel("ParedeOeste", new Vector3(-LimX, 8f, 0), new Vector3(2f, 18f, 430f));
    }

    bool PertoDeRuaH(float z)
    {
        foreach (float zh in RuasH) if (Mathf.Abs(z - zh) < 9f) return true;
        return false;
    }
    bool PertoDeRuaV(float x)
    {
        foreach (float xv in RuasV) if (Mathf.Abs(x - xv) < 9f) return true;
        return false;
    }

    void ConstruirPraia(Material areia, Material calcada)
    {
        Caixa("Calcadao", new Vector3(102f, 0.05f, 0), new Vector3(7, 0.24f, 420f), calcada);
        Caixa("Areia", new Vector3(118f, 0.0f, 0), new Vector3(26, 0.18f, 420f), areia);
        mar = Caixa("Mar", new Vector3(160f, -0.05f, 0), new Vector3(60, 0.15f, 440f),
            Mat(new Color(0.1f, 0.48f, 0.78f), 0.25f, 0.95f)).transform;
        Caixa("Espuma", new Vector3(130.5f, 0.06f, 0), new Vector3(2.2f, 0.06f, 420f),
            Mat(new Color(0.95f, 0.98f, 1f), 0f, 0.6f));
        for (int i = 0; i < 14; i++)
        {
            float z = -195f + i * 30f;
            Esfera("Boia", new Vector3(134f, 0.35f, z), Vector3.one * 0.9f,
                Mat(i % 2 == 0 ? new Color(0.9f, 0.2f, 0.15f) : Color.white));
            Cilindro("GuardaSolMastro", new Vector3(112f + (i % 3) * 5f, 1.1f, z + 8f),
                new Vector3(0.08f, 1.1f, 0.08f), Mat(Color.white));
            var gs = Cilindro("GuardaSol", new Vector3(112f + (i % 3) * 5f, 2.25f, z + 8f),
                new Vector3(3.4f, 0.22f, 3.4f), Mat(Cores[i % Cores.Length]));
            Destroy(gs.GetComponent<Collider>());
            Palmeira(new Vector3(100f, 0.15f, z + 16f), 5.5f + (i % 3));
        }
        Placa("PRAIA", new Vector3(96f, 4.8f, -75f), -90f, new Color(0.1f, 0.55f, 0.8f), 7f, true);
        Placa("CALCADÃO", new Vector3(96f, 4.8f, 75f), -90f, new Color(0.1f, 0.55f, 0.8f), 8f, true);
    }

    void Palmeira(Vector3 pos, float altura)
    {
        var raiz = new GameObject("Palmeira");
        raiz.transform.position = pos;
        var tronco = Cilindro("Tronco", new Vector3(0, altura / 2f, 0),
            new Vector3(0.32f, altura / 2f, 0.32f),
            Mat(new Color(0.45f, 0.36f, 0.26f)), raiz.transform);
        tronco.transform.localRotation = Quaternion.Euler(4f, 0, 6f);
        for (int i = 0; i < 7; i++)
        {
            float ang = i * 51f;
            var folha = Caixa("Folha", new Vector3(0, altura, 0),
                new Vector3(0.5f, 0.06f, 2.6f),
                Mat(new Color(0.16f, 0.5f, 0.22f)), raiz.transform);
            folha.transform.localRotation = Quaternion.Euler(-28f, ang, 0);
            folha.transform.localPosition =
                Quaternion.Euler(0, ang, 0) * new Vector3(0, altura - 0.35f, 1.15f);
            Destroy(folha.GetComponent<Collider>());
        }
        Esfera("Coco", new Vector3(0.25f, altura - 0.25f, 0.15f), Vector3.one * 0.32f,
            Mat(new Color(0.35f, 0.5f, 0.2f)), raiz.transform);
    }

    void Arvore(Vector3 pos, float escala)
    {
        var raiz = new GameObject("Arvore");
        raiz.transform.position = pos;
        Cilindro("Tronco", new Vector3(0, 1.1f * escala, 0),
            new Vector3(0.3f * escala, 1.1f * escala, 0.3f * escala),
            Mat(new Color(0.4f, 0.3f, 0.2f)), raiz.transform);
        var verde = new Color(0.18f + (float)rnd.NextDouble() * 0.12f,
                              0.45f + (float)rnd.NextDouble() * 0.2f, 0.2f);
        Esfera("Copa", new Vector3(0, 2.9f * escala, 0),
            new Vector3(2.6f, 2.4f, 2.6f) * escala, Mat(verde), raiz.transform);
        Esfera("Copa2", new Vector3(0.8f * escala, 3.7f * escala, 0.3f * escala),
            new Vector3(1.8f, 1.7f, 1.8f) * escala, Mat(verde), raiz.transform);
    }

    void ConstruirArvores()
    {
        for (int i = 0; i < 16; i++)
        {
            float z = -190f + i * 25f;
            if (PertoDeRuaH(z)) continue;
            Arvore(new Vector3(-9.8f, 0.15f, z), 1f + (i % 3) * 0.18f);
            Arvore(new Vector3(9.8f, 0.15f, z + 12f), 1.05f + (i % 2) * 0.2f);
        }
        foreach (float x in new[] { -120f, -60f, 60f })
            for (int i = 0; i < 8; i++)
            {
                float z = -175f + i * 50f + (x == -60f ? 18f : 0f);
                if (PertoDeRuaH(z)) continue;
                Arvore(new Vector3(x - 8.4f, 0.15f, z), 0.95f + (i % 3) * 0.15f);
            }
    }

    void ConstruirPraca(Material calcada)
    {
        Caixa("Praca", new Vector3(-30f, 0.1f, -112f), new Vector3(44f, 0.22f, 52f), calcada);
        var chafariz = Cilindro("Chafariz", new Vector3(-30f, 0.55f, -112f),
            new Vector3(6f, 0.55f, 6f), Mat(new Color(0.3f, 0.6f, 0.9f), 0.1f, 0.9f));
        Destroy(chafariz.GetComponent<Collider>());
        Cilindro("ChafarizMeio", new Vector3(-30f, 1.3f, -112f),
            new Vector3(0.8f, 0.9f, 0.8f), Mat(new Color(0.75f, 0.78f, 0.82f), 0.2f, 0.5f));
        for (int i = 0; i < 10; i++)
        {
            float x = -44f + (i % 5) * 7f;
            float z = -128f + (i / 5) * 30f;
            Caixa("BarracaFeira", new Vector3(x, 0.75f, z), new Vector3(3.6f, 1.3f, 2.2f),
                Mat(new Color(0.55f, 0.4f, 0.28f)));
            for (int s = 0; s < 4; s++)
                Caixa("ToldoFeira", new Vector3(x - 1.65f + s * 1.1f, 2.3f, z),
                    new Vector3(1.1f, 0.12f, 3f),
                    Mat(s % 2 == 0 ? Cores[i % Cores.Length] : Color.white));
            Caixa("CaixaFruta", new Vector3(x, 1.55f, z), new Vector3(2.8f, 0.32f, 1.5f),
                Mat(Cores[(i + 2) % Cores.Length]));
        }
        Bandeirinhas(new Vector3(-50f, 6f, -132f), new Vector3(-10f, 6f, -132f));
        Bandeirinhas(new Vector3(-50f, 6f, -92f), new Vector3(-10f, 6f, -92f));
        Bandeirinhas(new Vector3(-12f, 7f, -75f), new Vector3(12f, 7f, -75f));
        Bandeirinhas(new Vector3(-12f, 7f, 0f), new Vector3(12f, 7f, 0f));
        Bandeirinhas(new Vector3(-12f, 7f, 150f), new Vector3(12f, 7f, 150f));
        Placa("FEIRINHA", new Vector3(-11f, 5f, -112f), 90f, new Color(0.85f, 0.3f, 0.15f), 8f, true);
        for (int i = 0; i < 6; i++)
            Arvore(new Vector3(-48f + i * 7.5f, 0.2f, -94f), 1.1f);
    }

    void Bandeirinhas(Vector3 a, Vector3 b)
    {
        int n = 16;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * 1.1f;
            var f = Caixa("Bandeirinha", p, new Vector3(0.55f, 0.7f, 0.04f),
                Mat(Cores[i % Cores.Length]));
            f.transform.rotation = Quaternion.Euler(0, i % 2 == 0 ? 8f : -8f, 0);
            Destroy(f.GetComponent<Collider>());
        }
    }

    void ConstruirMorro()
    {
        var verde = MatTex("Grama", new Vector2(40, 12));
        Caixa("MorroBase", new Vector3(0, 6f, 238f), new Vector3(320f, 26f, 80f), verde);
        Caixa("MorroTopo", new Vector3(-30f, 20f, 262f), new Vector3(220f, 22f, 60f), verde);
        for (int nivel = 0; nivel < 5; nivel++)
        {
            float y = 2.5f + nivel * 4.2f;
            float z = 202f + nivel * 7f;
            Caixa("Terraco", new Vector3(0, y - 1.2f, z), new Vector3(260f, 2.4f, 9f),
                Mat(new Color(0.42f, 0.4f, 0.36f)));
            for (int i = 0; i < 15; i++)
            {
                float x = -112f + i * 16f + (nivel % 2) * 7f;
                if (Mathf.Abs(x) < 7f) continue;
                var cor = Cores[(i + nivel * 3) % Cores.Length];
                float alt = 3.2f + ((i * 7 + nivel * 3) % 3) * 1.1f;
                Caixa("CasinhaFavela", new Vector3(x, y + alt / 2f, z),
                    new Vector3(7.5f, alt, 6.5f), Mat(cor));
                Caixa("LajeFavela", new Vector3(x, y + alt + 0.18f, z),
                    new Vector3(8.1f, 0.35f, 7.1f), Mat(new Color(0.62f, 0.6f, 0.58f)));
                if ((i + nivel) % 3 == 0) CaixaDagua(new Vector3(x + 2f, y + alt + 0.35f, z));
            }
        }
        for (int i = 0; i < 26; i++)
            Caixa("Degrau", new Vector3(0, 0.4f + i * 0.78f, 196f + i * 1.35f),
                new Vector3(6f, 0.8f, 1.5f), Mat(new Color(0.7f, 0.68f, 0.65f)));
        Placa("MORRO", new Vector3(-14f, 5.5f, 192f), 180f, new Color(0.2f, 0.6f, 0.3f), 8f, true);
        Placa("FAVELA", new Vector3(14f, 5.5f, 192f), 180f, new Color(0.85f, 0.45f, 0.1f), 8f, true);
    }

    void CaixaDagua(Vector3 pos)
    {
        Cilindro("CaixaDagua", pos + Vector3.up * 0.65f, new Vector3(1.5f, 1.3f, 1.5f),
            Mat(new Color(0.15f, 0.35f, 0.75f), 0f, 0.45f));
        Cilindro("CaixaDaguaTampa", pos + Vector3.up * 1.35f, new Vector3(1.6f, 0.14f, 1.6f),
            Mat(new Color(0.1f, 0.25f, 0.6f), 0f, 0.45f));
    }

    void ConstruirQuadra()
    {
        var centro = new Vector3(-90f, 0f, 112f);
        Caixa("Quadra", centro + new Vector3(0, 0.12f, 0), new Vector3(38f, 0.24f, 24f),
            Mat(new Color(0.2f, 0.55f, 0.35f), 0f, 0.35f));
        var linha = Mat(Color.white);
        Caixa("LinhaQuadra", centro + new Vector3(0, 0.26f, 0), new Vector3(0.3f, 0.03f, 22f), linha);
        Caixa("LinhaQuadra", centro + new Vector3(0, 0.26f, -11f), new Vector3(36f, 0.03f, 0.3f), linha);
        Caixa("LinhaQuadra", centro + new Vector3(0, 0.26f, 11f), new Vector3(36f, 0.03f, 0.3f), linha);
        foreach (int s in new[] { -1, 1 })
        {
            Cilindro("Trave", centro + new Vector3(s * 17f, 1.1f, -2.2f),
                new Vector3(0.12f, 2.2f, 0.12f), linha);
            Cilindro("Trave", centro + new Vector3(s * 17f, 1.1f, 2.2f),
                new Vector3(0.12f, 2.2f, 0.12f), linha);
            var trav = Cilindro("TraveTopo", centro + new Vector3(s * 17f, 2.2f, 0),
                new Vector3(0.12f, 4.4f, 0.12f), linha);
            trav.transform.rotation = Quaternion.Euler(90f, 0, 0);
        }
        Esfera("Bola", centro + new Vector3(3f, 0.45f, 2f), Vector3.one * 0.45f,
            Mat(Color.white));
        for (int i = 0; i < 10; i++)
        {
            Cilindro("AlambradoPoste", centro + new Vector3(-19f + i * 4.2f, 1.8f, -12.5f),
                new Vector3(0.1f, 3.6f, 0.1f), Mat(new Color(0.5f, 0.53f, 0.57f), 0.6f, 0.5f));
            Cilindro("AlambradoPoste", centro + new Vector3(-19f + i * 4.2f, 1.8f, 12.5f),
                new Vector3(0.1f, 3.6f, 0.1f), Mat(new Color(0.5f, 0.53f, 0.57f), 0.6f, 0.5f));
        }
        Placa("QUADRA", centro + new Vector3(0, 5f, -14f), 0f,
            new Color(0.15f, 0.6f, 0.3f), 7f, true);
    }

    void ConstruirDelegacia(Material concreto)
    {
        var c = new Vector3(30f, 0f, 118f);
        Caixa("Delegacia", c + new Vector3(0, 4f, 0), new Vector3(30f, 8f, 16f), concreto);
        Caixa("DelegaciaFaixa", c + new Vector3(0, 6.6f, -8.2f), new Vector3(30.4f, 1.6f, 0.4f),
            Mat(new Color(0.1f, 0.2f, 0.55f)));
        for (int i = 0; i < 6; i++)
            Caixa("JanelaDelegacia", c + new Vector3(-12f + i * 4.8f, 3.6f, -8.15f),
                new Vector3(2.6f, 2.2f, 0.2f), Mat(new Color(0.12f, 0.2f, 0.32f), 0.5f, 0.85f));
        Placa("DELEGACIA", c + new Vector3(0, 9.2f, -6f), 180f,
            new Color(0.1f, 0.2f, 0.55f), 11f);
        Placa("POLICIA", c + new Vector3(-16f, 4.5f, -14f), 180f,
            new Color(0.9f, 0.75f, 0.1f), 7f, true, new Color(0.1f, 0.15f, 0.4f));
    }

    void ConstruirLojas()
    {
        var lojas = new[] {
            ("PADARIA", -37f, 0.85f,0.5f,0.15f), ("MERCADINHO", 37f, 0.15f,0.6f,0.3f),
            ("FARMACIA", -112f, 0.2f,0.75f,0.35f), ("BAR DO ZE", 112f, 0.8f,0.25f,0.2f),
            ("OFICINA", -187f, 0.25f,0.35f,0.7f), ("PIZZARIA", 37f, 0.85f,0.3f,0.15f),
            ("LANCHONETE", -37f, 0.9f,0.65f,0.1f), ("SALAO", 187f, 0.75f,0.35f,0.65f) };
        int i = 0;
        foreach (var (nome, z, r, g, b) in lojas)
        {
            float lado = i % 2 == 0 ? -1f : 1f;
            Placa(nome, new Vector3(lado * 13.5f, 5.2f, z), lado < 0 ? 90f : -90f,
                new Color(r, g, b), 8.5f);
            i++;
        }
        Placa("CENTRO", new Vector3(-14f, 6f, -75f), 90f, new Color(0.15f, 0.45f, 0.75f), 8f, true);
        Placa("BAIRRO OESTE", new Vector3(-60f, 6f, -142f), 0f, new Color(0.75f, 0.35f, 0.1f), 11f, true);
        Placa("VILA NOVA", new Vector3(60f, 6f, 68f), 180f, new Color(0.15f, 0.6f, 0.45f), 9f, true);
        Placa("ESCOLA", new Vector3(82f, 6.5f, -88f), 180f, new Color(0.2f, 0.5f, 0.85f), 8f, true);
        Placa("IGREJA", new Vector3(-30f, 6.5f, 62f), 180f, new Color(0.95f, 0.9f, 0.8f), 8f, true,
              new Color(0.35f, 0.25f, 0.1f));
        Placa("POSTO", new Vector3(82f, 7f, 28f), 180f, new Color(0.9f, 0.55f, 0.1f), 8f, true);
    }

    void ConstruirEntrada()
    {
        Placa("CIDADE RJ", new Vector3(0, 8f, -196f), 0f, new Color(0.1f, 0.45f, 0.75f), 13f);
        foreach (int s in new[] { -1, 1 })
            Cilindro("PilarArco", new Vector3(s * 9f, 4f, -196f),
                new Vector3(0.6f, 4f, 0.6f), Mat(new Color(0.1f, 0.45f, 0.75f)));
        foreach (float zb in new[] { -200f, 200f })
            for (int i = 0; i < 7; i++)
                Caixa("BarreiraFim", new Vector3(-12f + i * 4f, 0.55f, zb),
                    new Vector3(3.6f, 1.1f, 0.8f),
                    Mat(i % 2 == 0 ? new Color(0.95f, 0.5f, 0.1f) : Color.white));
    }

    void Poste(Vector3 pos, float rotY)
    {
        var raiz = new GameObject("Poste");
        raiz.transform.position = pos;
        raiz.transform.rotation = Quaternion.Euler(0, rotY, 0);
        Cilindro("PosteMastro", new Vector3(0, 3.75f, 0), new Vector3(0.28f, 3.75f, 0.28f),
            Mat(new Color(0.45f, 0.43f, 0.4f)), raiz.transform);
        Caixa("PosteBraco", new Vector3(0, 7.1f, 0.9f), new Vector3(0.14f, 0.14f, 2f),
            Mat(new Color(0.4f, 0.4f, 0.42f), 0.5f, 0.5f), raiz.transform);
        Caixa("Luminaria", new Vector3(0, 7f, 1.8f), new Vector3(0.45f, 0.18f, 0.8f),
            Mat(new Color(1f, 0.95f, 0.75f), 0f, 0.7f), raiz.transform);
        Caixa("PosteCruzeta", new Vector3(0, 6.6f, 0), new Vector3(1.8f, 0.12f, 0.12f),
            Mat(new Color(0.4f, 0.32f, 0.24f)), raiz.transform);
    }

    void Fio(Vector3 a, Vector3 b)
    {
        var go = new GameObject("Fio");
        var lr = go.AddComponent<LineRenderer>();
        lr.material = Mat(new Color(0.08f, 0.08f, 0.09f));
        lr.widthMultiplier = 0.045f;
        lr.positionCount = 9;
        for (int i = 0; i < 9; i++)
        {
            float t = i / 8f;
            Vector3 p = Vector3.Lerp(a, b, t);
            p.y -= Mathf.Sin(t * Mathf.PI) * 0.9f;
            lr.SetPosition(i, p);
        }
        lr.shadowCastingMode = ShadowCastingMode.Off;
    }

    void Orelhao(Vector3 pos, float rotY)
    {
        var raiz = new GameObject("Orelhao");
        raiz.transform.position = pos;
        raiz.transform.rotation = Quaternion.Euler(0, rotY, 0);
        Cilindro("OrelhaoPoste", new Vector3(0, 0.75f, 0), new Vector3(0.16f, 0.75f, 0.16f),
            Mat(new Color(0.3f, 0.32f, 0.36f), 0.6f, 0.5f), raiz.transform);
        var capuz = Esfera("OrelhaoCapuz", new Vector3(0, 1.85f, 0.1f),
            new Vector3(0.95f, 1.15f, 0.95f),
            Mat(new Color(0.08f, 0.35f, 0.85f), 0.1f, 0.65f), raiz.transform);
        capuz.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        Caixa("OrelhaoTelefone", new Vector3(0, 1.45f, 0.32f), new Vector3(0.42f, 0.62f, 0.2f),
            Mat(new Color(0.12f, 0.12f, 0.14f), 0.3f, 0.5f), raiz.transform);
        Caixa("OrelhaoBase", new Vector3(0, 0.06f, 0), new Vector3(0.9f, 0.12f, 0.9f),
            Mat(new Color(0.6f, 0.6f, 0.62f)), raiz.transform);
    }

    void Semaforo(Vector3 pos, float rotY)
    {
        var raiz = new GameObject("Semaforo");
        raiz.transform.position = pos;
        raiz.transform.rotation = Quaternion.Euler(0, rotY, 0);
        Cilindro("SemaforoPoste", new Vector3(0, 2.1f, 0), new Vector3(0.16f, 2.1f, 0.16f),
            Mat(new Color(0.25f, 0.27f, 0.3f), 0.6f, 0.5f), raiz.transform);
        Caixa("SemaforoCaixa", new Vector3(0, 4.1f, 0.25f), new Vector3(0.5f, 1.35f, 0.4f),
            Mat(new Color(0.1f, 0.1f, 0.11f)), raiz.transform);
        var coresLuz = new[] { new Color(0.9f, 0.12f, 0.1f),
                               new Color(0.95f, 0.75f, 0.1f),
                               new Color(0.15f, 0.85f, 0.3f) };
        for (int i = 0; i < 3; i++)
        {
            var luz = Esfera("SemaforoLuz", new Vector3(0, 4.55f - i * 0.45f, 0.48f),
                Vector3.one * 0.3f, Mat(coresLuz[i], 0f, 0.8f), raiz.transform);
            luz.transform.localScale = new Vector3(0.3f, 0.3f, 0.14f);
        }
    }

    void Lombada(float x, float z)
    {
        var raiz = new GameObject("Lombada");
        raiz.transform.position = new Vector3(x, 0f, z);
        for (int i = 0; i < 7; i++)
        {
            var faixa = Caixa("LombadaFaixa", new Vector3(-6f + i * 2f, 0.14f, 0),
                new Vector3(2f, 0.28f, 1.1f),
                Mat(i % 2 == 0 ? new Color(0.95f, 0.75f, 0.1f) : Color.black),
                raiz.transform);
            Destroy(faixa.GetComponent<Collider>());
        }
        var col = raiz.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.14f, 0);
        col.size = new Vector3(14f, 0.28f, 1.1f);
        Placa("LOMBADA", new Vector3(x + 8.6f, 2.7f, z - 9f), 180f,
              new Color(0.95f, 0.75f, 0.1f), 3.6f, true, Color.black);
        Placa("LOMBADA", new Vector3(x - 8.6f, 2.7f, z + 9f), 0f,
              new Color(0.95f, 0.75f, 0.1f), 3.6f, true, Color.black);
    }

    void ConstruirProps()
    {
        foreach (float x in RuasV)
        {
            Vector3? anterior = null;
            for (int i = 0; i < 11; i++)
            {
                float z = -190f + i * 38f;
                if (PertoDeRuaH(z)) { anterior = null; continue; }
                float px = x - (x == 0f ? 9.8f : 8.2f);
                Poste(new Vector3(px, 0.15f, z), 90f);
                Vector3 topo = new Vector3(px, 6.6f, z);
                if (anterior.HasValue)
                {
                    Fio(anterior.Value + Vector3.right * 0.8f, topo + Vector3.right * 0.8f);
                    Fio(anterior.Value - Vector3.right * 0.8f, topo - Vector3.right * 0.8f);
                }
                anterior = topo;
            }
        }
        foreach (var (x, z, rot) in new[] {
            (-9.6f, -96f, 90f), (9.6f, -30f, -90f), (-9.6f, 44f, 90f),
            (9.6f, 118f, -90f), (-68.4f, -40f, 90f), (68.4f, 96f, -90f),
            (-128.4f, 30f, 90f), (99.5f, -110f, -90f) })
            Orelhao(new Vector3(x, 0.16f, z), rot);
        foreach (float z in RuasH)
        {
            Semaforo(new Vector3(9.6f, 0.16f, z - 8.6f), 180f);
            Semaforo(new Vector3(-9.6f, 0.16f, z + 8.6f), 0f);
        }
        Lombada(0f, -104f); Lombada(0f, -38f); Lombada(0f, 38f);
        Lombada(0f, 112f); Lombada(-60f, -20f); Lombada(60f, 96f);
    }

    void RegistrarCull()
    {
        cullRenderers.Clear(); cullCentros.Clear();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r == null) continue;
            bool doCarro = false;
            for (var p = r.transform; p != null; p = p.parent)
                if (p.name == "Carro" || p.name == "PersonagemCria" || p.name == "Jogador")
                { doCarro = true; break; }
            if (doCarro) continue;
            var b = r.bounds;
            if (Mathf.Max(b.size.x, b.size.z) > 80f) continue;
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
        QualitySettings.antiAliasing = preset >= 2 ? 2 : 0;
        QualitySettings.pixelLightCount = 1;
        QualitySettings.shadows = preset == 0 ? ShadowQuality.Disable : ShadowQuality.All;
        QualitySettings.shadowDistance = preset == 1 ? 80f : preset == 2 ? 120f : 170f;
        QualitySettings.shadowResolution = preset >= 2
            ? ShadowResolution.High : ShadowResolution.Medium;
        RenderSettings.fogDensity = 1.5f / (distancia + 140f);
        if (cam != null) cam.farClipPlane = distancia + 260f;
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
                    statusApi = "API online · servidor v" + versao +
                                " · jogo v" + VersaoJogo + " (mega mapa)";
                    yield break;
                }
                else if (Time.realtimeSinceStartup >= limite)
                {
                    statusApi = "API offline · jogando sem internet mesmo";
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
        var pos = new[] {
            new Vector3(-0.82f, 0.05f, 1.45f), new Vector3(0.82f, 0.05f, 1.45f),
            new Vector3(-0.82f, 0.05f, -1.45f), new Vector3(0.82f, 0.05f, -1.45f) };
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
            var pneu = Cilindro("PneuVis", Vector3.zero,
                new Vector3(0.72f, 0.24f, 0.72f),
                Mat(new Color(0.05f, 0.05f, 0.06f), 0f, 0.25f), visual.transform);
            pneu.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            var aro = Cilindro("AroVis", Vector3.zero,
                new Vector3(0.42f, 0.26f, 0.42f),
                Mat(new Color(0.78f, 0.8f, 0.85f), 0.85f, 0.85f), visual.transform);
            aro.transform.localRotation = Quaternion.Euler(0, 0, 90f);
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
            bool zonaBotao = p.x > w * 0.7f && p.y < h * 0.62f;
            if (t.phase == TouchPhase.Began)
            {
                if (zonaJoy && joyId < 0) { joyId = t.fingerId; joyBase = p; joyVec = Vector2.zero; }
                else if (!zonaBotao && camId < 0) { camId = t.fingerId; camUltimo = p; }
            }
            else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
            {
                if (t.fingerId == joyId)
                {
                    joyVec = (p - joyBase) / (h * 0.13f);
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
            if (p.x < w * 0.11f && p.y < h * 0.34f) esq = true;
            else if (p.x < w * 0.22f && p.y < h * 0.34f) dir = true;
            else if (p.x > w * 0.88f && p.y < h * 0.4f) acel = true;
            else if (p.x > w * 0.77f && p.x <= w * 0.88f && p.y < h * 0.4f) freio = true;
            else if (p.x > w * 0.77f && p.x <= w * 0.88f && p.y >= h * 0.4f && p.y < h * 0.6f) mao = true;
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
            var lat = rodas[i].sidewaysFriction;
            lat.stiffness = (mao && i >= 2) ? 0.7f : 1.8f;
            rodas[i].sidewaysFriction = lat;
        }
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
            float t = Time.time * 0.1f;
            Vector3 foco = new Vector3(-2f, 1.2f, -66f);
            cam.transform.position = foco + new Vector3(Mathf.Sin(t) * 11f, 3.4f, Mathf.Cos(t) * 11f);
            cam.transform.LookAt(foco);
            return;
        }
        if (!noCarro && jogador != null)
        {
            LerEntradaPe();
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

    void CantinhoRedes(float w, float h, GUIStyle status)
    {
        var st = new GUIStyle(status);
        st.fontSize = (int)(h * 0.028f);
        st.alignment = TextAnchor.MiddleRight;
        st.normal.textColor = new Color(1f, 0.9f, 0.5f);
        GUI.Label(new Rect(w * 0.62f, h * 0.9f, w * 0.36f, h * 0.04f),
            "Siga nós ▶ YouTube @CariocaRPofc", st);
        if (GUI.Button(new Rect(w * 0.62f, h * 0.9f, w * 0.36f, h * 0.04f),
                GUIContent.none, GUIStyle.none))
            Application.OpenURL("https://www.youtube.com/@CariocaRPofc");
        st.normal.textColor = new Color(0.85f, 0.9f, 1f);
        GUI.Label(new Rect(w * 0.62f, h * 0.94f, w * 0.36f, h * 0.04f),
            "Instagram @carioca.rp.gg · TikTok @carioca_rp_gg", st);
        if (GUI.Button(new Rect(w * 0.62f, h * 0.94f, w * 0.18f, h * 0.04f),
                GUIContent.none, GUIStyle.none))
            Application.OpenURL("https://www.instagram.com/carioca.rp.gg");
        if (GUI.Button(new Rect(w * 0.8f, h * 0.94f, w * 0.18f, h * 0.04f),
                GUIContent.none, GUIStyle.none))
            Application.OpenURL("https://www.tiktok.com/@carioca_rp_gg");
    }

    void DesenharHudRp(float w, float h, GUIStyle estilo, GUIStyle status)
    {
        if (sistemas == null) return;
        // barras fome/sede sob o minimapa
        BarraHud(new Rect(w * 0.02f, h * 0.245f, w * 0.16f, h * 0.022f),
            sistemas.fome / 100f, new Color(1f, 0.55f, 0.15f));
        BarraHud(new Rect(w * 0.02f, h * 0.275f, w * 0.16f, h * 0.022f),
            sistemas.sede / 100f, new Color(0.2f, 0.6f, 1f));
        var st = new GUIStyle(status);
        st.fontSize = (int)(h * 0.026f);
        st.alignment = TextAnchor.MiddleLeft;
        GUI.Label(new Rect(w * 0.02f, h * 0.3f, w * 0.4f, h * 0.04f),
            sistemas.emprego + (sistemas.policialEmServico ? " · em serviço" : ""),
            st);
        if (!string.IsNullOrEmpty(sistemas.mensagem))
        {
            var ms = new GUIStyle(status);
            ms.fontSize = (int)(h * 0.03f);
            ms.normal.textColor = new Color(1f, 0.92f, 0.55f);
            GUI.Label(new Rect(0, h * 0.16f, w, h * 0.06f), sistemas.mensagem, ms);
        }
        // voz: texto alcance + mic push-to-talk (so online logado)
        if (voz != null && online != null && online.emSala && conta.logado)
        {
            var vt = new GUIStyle(status);
            vt.fontSize = (int)(h * 0.028f);
            vt.alignment = TextAnchor.MiddleLeft;
            vt.normal.textColor = voz.alcance == 0
                ? new Color(0.55f, 0.8f, 1f)
                : voz.alcance == 2 ? new Color(1f, 0.75f, 0.3f)
                : new Color(0.5f, 1f, 0.65f);
            GUI.Label(new Rect(w * 0.02f, h * 0.335f, w * 0.3f, h * 0.04f),
                voz.TextoAlcance + " [Z]", vt);
            float d = h * 0.13f;
            var rectMic = new Rect(w * 0.02f, h * 0.78f, d, d);
            var texMic = SpriteHud(voz.falando
                ? "btn_microfone_falando" : "btn_microfone");
            float pulso = voz.falando
                ? 1f + Mathf.PingPong(Time.time * 2.4f, 0.14f) : 1f;
            var rectPulso = new Rect(rectMic.center.x - d * pulso / 2f,
                rectMic.center.y - d * pulso / 2f, d * pulso, d * pulso);
            Color antes = GUI.color;
            GUI.color = voz.falando ? Color.white : new Color(1, 1, 1, 0.75f);
            if (texMic != null) GUI.DrawTexture(rectPulso, texMic);
            GUI.color = antes;
            voz.segurandoMic = TocandoEm(rectMic);
            if (BotaoRedondo(new Rect(w * 0.02f + d + 10, h * 0.8f, d * 0.85f, d * 0.85f),
                    "VOZ", new Color(0.1f, 0.45f, 0.5f), (int)(h * 0.026f)))
                voz.AlternarAlcance();
            if (!string.IsNullOrEmpty(voz.frequenciaRadio))
            {
                var rectRadio = new Rect(w * 0.02f, h * 0.64f, d * 0.9f, d * 0.9f);
                var texRadio = SpriteHud("btn_radio");
                if (texRadio != null) GUI.DrawTexture(rectRadio, texRadio);
                voz.segurandoRadio = TocandoEm(rectRadio);
                GUI.Label(new Rect(rectRadio.x, rectRadio.yMax, d, h * 0.035f),
                    "Rádio " + voz.frequenciaRadio, vt);
            }
        }
        // interagir contextual (so perto do ponto) + tecla E
        if (!noCarro && jogador != null)
        {
            var ponto = sistemas.PontoPerto(jogador.transform.position);
            if (ponto.HasValue)
            {
                if (BotaoRedondo(new Rect(w * 0.42f, h * 0.78f, w * 0.16f, h * 0.11f),
                        "INTERAGIR", new Color(0.12f, 0.6f, 0.3f),
                        (int)(h * 0.028f)) || Input.GetKeyDown(KeyCode.E))
                    sistemas.Interagir(ponto.Value);
                var pt = new GUIStyle(status);
                pt.fontSize = (int)(h * 0.028f);
                GUI.Label(new Rect(0, h * 0.72f, w, h * 0.05f),
                    ponto.Value.rotulo, pt);
            }
        }
        if (armas != null)
        {
            armas.cam = cam;
            if (fisicaRp != null && jogador != null)
                fisicaRp.jogador = jogador.transform;
            if (armas.armaAtual > 0)
            {
                Color antesMira = GUI.color;
                GUI.color = armas.miraEmJogador
                    ? new Color(1f, 0.25f, 0.2f) : new Color(1, 1, 1, 0.9f);
                float m = h * 0.012f;
                GUI.DrawTexture(new Rect(w / 2f - m * 2.2f, h / 2f - 1.5f, m * 4.4f, 3f),
                    Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(w / 2f - 1.5f, h / 2f - m * 2.2f, 3f, m * 4.4f),
                    Texture2D.whiteTexture);
                GUI.color = antesMira;
                var mt = new GUIStyle(status);
                mt.fontSize = (int)(h * 0.032f);
                mt.alignment = TextAnchor.MiddleRight;
                GUI.Label(new Rect(w * 0.7f, h * 0.86f, w * 0.28f, h * 0.05f),
                    armas.TextoMunicao, mt);
                if (BotaoRedondo(new Rect(w * 0.86f, h * 0.62f, h * 0.14f, h * 0.14f),
                        "ATIRAR", new Color(0.85f, 0.25f, 0.15f), (int)(h * 0.026f)))
                    armas.Atirar();
                if (BotaoRedondo(new Rect(w * 0.74f, h * 0.62f, h * 0.11f, h * 0.11f),
                        "RECARREGAR", new Color(0.4f, 0.4f, 0.45f), (int)(h * 0.02f)))
                    armas.Recarregar();
            }
            if (BotaoRedondo(new Rect(w * 0.02f, h * 0.42f, h * 0.1f, h * 0.1f),
                    "ARMA", new Color(0.35f, 0.3f, 0.5f), (int)(h * 0.024f)))
            {
                armas.armaAtual = (armas.armaAtual + 1) % 3;
                if (armas.armaAtual == 2 && !sistemas.policialEmServico)
                    armas.armaAtual = 0;
            }
        }
        if (BotaoRedondo(new Rect(w * 0.9f, h * 0.06f, h * 0.11f, h * 0.11f),
                "CELULAR", new Color(0.1f, 0.5f, 0.55f), (int)(h * 0.022f)))
            celularAberto = !celularAberto;
        if (celularAberto)
        {
            Color antesCel = GUI.color;
            GUI.color = new Color(0.03f, 0.08f, 0.12f, 0.94f);
            GUI.DrawTexture(new Rect(w * 0.62f, h * 0.2f, w * 0.3f, h * 0.62f),
                Texture2D.whiteTexture);
            GUI.color = antesCel;
            var ct = new GUIStyle(status);
            ct.fontSize = (int)(h * 0.03f);
            ct.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(w * 0.65f, h * 0.23f, w * 0.25f, h * 0.05f),
                "📱 Celular — " + conta.nomePersonagem, ct);
            GUI.Label(new Rect(w * 0.65f, h * 0.29f, w * 0.25f, h * 0.05f),
                "Banco: R$ " + conta.dinheiro, ct);
            GUI.Label(new Rect(w * 0.65f, h * 0.35f, w * 0.25f, h * 0.05f),
                "Emprego: " + sistemas.emprego, ct);
            if (GUI.Button(new Rect(w * 0.65f, h * 0.43f, w * 0.24f, h * 0.07f),
                    "GPS: Delegacia"))
                sistemas.mensagem = "GPS marcado: Delegacia (leste, avenida sul).";
            if (GUI.Button(new Rect(w * 0.65f, h * 0.52f, w * 0.24f, h * 0.07f),
                    "Chamar Polícia (190)"))
                sistemas.mensagem = "Chamado enviado para policiais em serviço.";
            if (GUI.Button(new Rect(w * 0.65f, h * 0.61f, w * 0.24f, h * 0.07f),
                    "Chamar SAMU"))
                sistemas.mensagem = "Chamado enviado para o SAMU.";
            if (GUI.Button(new Rect(w * 0.65f, h * 0.7f, w * 0.24f, h * 0.07f),
                    "Garagem: pegar carro"))
            {
                if (!string.IsNullOrEmpty(sistemas.carroProprio))
                    sistemas.SpawnarCarroGaragem?.Invoke(sistemas.carroProprio);
                else sistemas.mensagem = "Sem carro próprio ainda.";
            }
        }
        if (chat != null)
        {
            chat.meuNick = conta.nomePersonagem;
            var cht = new GUIStyle(status);
            cht.fontSize = (int)(h * 0.027f);
            cht.alignment = TextAnchor.MiddleLeft;
            float yChat = h * 0.36f;
            foreach (var m in chat.historico)
            {
                cht.normal.textColor = m.cor;
                GUI.Label(new Rect(w * 0.02f, yChat, w * 0.55f, h * 0.04f),
                    m.texto, cht);
                yChat += h * 0.038f;
            }
            if (BotaoRedondo(new Rect(w * 0.02f, h * 0.54f, h * 0.1f, h * 0.1f),
                    "CHAT", new Color(0.15f, 0.45f, 0.7f), (int)(h * 0.024f)))
                chat.aberto = !chat.aberto;
            if (chat.aberto)
            {
                chat.digitando = GUI.TextField(
                    new Rect(w * 0.14f, h * 0.56f, w * 0.5f, h * 0.07f),
                    chat.digitando, 120);
                if (GUI.Button(new Rect(w * 0.65f, h * 0.56f, w * 0.12f, h * 0.07f),
                        "ENVIAR") ||
                    (Event.current.type == EventType.KeyDown &&
                     Event.current.keyCode == KeyCode.Return))
                    chat.Enviar();
            }
        }
        if (permissoes != null && !string.IsNullOrEmpty(permissoes.pendente))
        {
            Color antesP = GUI.color;
            GUI.color = new Color(0.03f, 0.08f, 0.12f, 0.96f);
            GUI.DrawTexture(new Rect(w * 0.2f, h * 0.3f, w * 0.6f, h * 0.4f),
                Texture2D.whiteTexture);
            GUI.color = antesP;
            var pt2 = new GUIStyle(status);
            pt2.fontSize = (int)(h * 0.032f);
            pt2.wordWrap = true;
            GUI.Label(new Rect(w * 0.24f, h * 0.34f, w * 0.52f, h * 0.2f),
                "Permissão do Android\n\n" + permissoes.TextoExplicacao, pt2);
            if (GUI.Button(new Rect(w * 0.26f, h * 0.58f, w * 0.2f, h * 0.09f),
                    "PERMITIR"))
                permissoes.ConfirmarPedido();
            if (GUI.Button(new Rect(w * 0.54f, h * 0.58f, w * 0.2f, h * 0.09f),
                    "AGORA NÃO"))
                permissoes.RecusarPedido();
        }
        if (monitorIA != null && !string.IsNullOrEmpty(monitorIA.aviso))
        {
            var ia = new GUIStyle(status);
            ia.fontSize = (int)(h * 0.027f);
            ia.normal.textColor = new Color(0.65f, 0.95f, 1f);
            GUI.Label(new Rect(0, h * 0.11f, w, h * 0.05f), monitorIA.aviso, ia);
        }
        if (sistemas.tempoPreso > 0f)
        {
            var pr = new GUIStyle(status);
            pr.fontSize = (int)(h * 0.04f);
            pr.normal.textColor = new Color(1f, 0.45f, 0.4f);
            GUI.Label(new Rect(0, h * 0.2f, w, h * 0.07f),
                "Preso — soltura em " + Mathf.CeilToInt(sistemas.tempoPreso) + "s", pr);
        }
    }

    bool TocandoEm(Rect r)
    {
        foreach (var toque in Input.touches)
        {
            var pos = new Vector2(toque.position.x, Screen.height - toque.position.y);
            if (r.Contains(pos)) return true;
        }
        return Input.GetMouseButton(0) &&
               r.Contains(new Vector2(Input.mousePosition.x,
                   Screen.height - Input.mousePosition.y));
    }

    void BarraHud(Rect r, float fracao, Color cor)
    {
        Color antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = cor;
        GUI.DrawTexture(new Rect(r.x + 2, r.y + 2,
            (r.width - 4) * Mathf.Clamp01(fracao), r.height - 4),
            Texture2D.whiteTexture);
        GUI.color = antes;
    }

    void DesenharHudRj(float w, float h, GUIStyle estilo)
    {
        GarantirTexturasHud();
        Color antes = GUI.color;
        // minimapa circular (vidro escuro, borda verde/amarela RJ)
        float dMapa = h * 0.24f;
        var rectMapa = new Rect(16, h * 0.2f, dMapa, dMapa);
        GUI.color = new Color(0.04f, 0.1f, 0.14f, 0.72f);
        GUI.DrawTexture(rectMapa, texCirculo);
        GUI.color = new Color(0.1f, 0.75f, 0.35f, 0.9f);
        GUI.DrawTexture(rectMapa, texAnel);
        Vector3 posJog = noCarro && carro != null ? carro.position
            : (jogador != null ? jogador.transform.position : Vector3.zero);
        // avenida no minimapa
        GUI.color = new Color(1f, 0.85f, 0.2f, 0.8f);
        float xAv = rectMapa.center.x + (0f - posJog.x) * 0.35f;
        if (xAv > rectMapa.x + 6 && xAv < rectMapa.xMax - 6)
            GUI.DrawTexture(new Rect(xAv - 1.5f, rectMapa.y + 8, 3, dMapa - 16), texCirculo);
        // jogador (ponto amarelo no centro)
        GUI.color = new Color(1f, 0.85f, 0.15f, 1f);
        GUI.DrawTexture(new Rect(rectMapa.center.x - 5, rectMapa.center.y - 5, 10, 10), texCirculo);
        // praia (faixa azul a leste)
        float xPraia = rectMapa.center.x + (118f - posJog.x) * 0.35f;
        if (xPraia > rectMapa.x && xPraia < rectMapa.xMax)
        {
            GUI.color = new Color(0.15f, 0.55f, 0.95f, 0.55f);
            GUI.DrawTexture(new Rect(xPraia, rectMapa.y + 10, 12, dMapa - 20), texCirculo);
        }
        // barra de vida
        float largBarra = w * 0.16f;
        GUI.color = new Color(0.05f, 0.08f, 0.1f, 0.7f);
        GUI.DrawTexture(new Rect(16, h * 0.2f + dMapa + 10, largBarra, h * 0.028f), texCirculo);
        GUI.color = new Color(0.2f, 0.85f, 0.35f, 0.95f);
        GUI.DrawTexture(new Rect(18, h * 0.2f + dMapa + 12, largBarra * 0.92f, h * 0.028f - 4), texCirculo);
        // dinheiro
        if (conta != null)
        {
            GUI.color = new Color(0.04f, 0.1f, 0.14f, 0.72f);
            GUI.DrawTexture(new Rect(w * 0.4f, 10, w * 0.2f, h * 0.065f), texCirculo);
            GUI.color = Color.white;
            var stDin = new GUIStyle(estilo) { alignment = TextAnchor.MiddleCenter };
            stDin.normal.textColor = new Color(0.55f, 1f, 0.6f);
            GUI.Label(new Rect(w * 0.4f, 10, w * 0.2f, h * 0.065f),
                "R$ " + conta.dinheiro, stDin);
        }
        GUI.color = antes;
    }

    void GarantirTexturasHud()
    {
        if (texCirculo != null) return;
        int n = 128;
        texCirculo = new Texture2D(n, n, TextureFormat.RGBA32, false);
        texAnel = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01((1f - d) * 14f);
                texCirculo.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                float anel = Mathf.Clamp01(1f - Mathf.Abs(d - 0.92f) * 16f);
                float fundo = d < 0.92f ? 0.35f : 0f;
                texAnel.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Max(anel, fundo * a)));
            }
        texCirculo.Apply(); texAnel.Apply();
    }

    Texture2D SpriteHud(string nome)
    {
        if (cacheSprites.TryGetValue(nome, out var t)) return t;
        t = Resources.Load<Texture2D>("Hud/" + nome);
        cacheSprites[nome] = t;
        return t;
    }
    readonly Dictionary<string, Texture2D> cacheSprites =
        new Dictionary<string, Texture2D>();

    bool BotaoRedondo(Rect r, string texto, Color cor, int fontePx)
    {
        GarantirTexturasHud();
        // sprite PNG do kit Canva quando existir p/ esse botao
        string chave = texto.ToLowerInvariant()
            .Replace(" ✓", "").Replace("\n", "_").Replace(" ", "_")
            .Replace("ç", "c").Replace("é", "e").Replace("ã", "a");
        var sprite = SpriteHud("btn_" + chave);
        if (sprite != null)
        {
            Color antesSprite = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.92f);
            GUI.DrawTexture(r, sprite, ScaleMode.ScaleToFit, true);
            GUI.color = antesSprite;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
        Color antes = GUI.color;
        GUI.color = new Color(cor.r, cor.g, cor.b, 0.55f);
        GUI.DrawTexture(r, texCirculo);
        GUI.color = new Color(1f, 1f, 1f, 0.95f);
        var estilo = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontePx, fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        estilo.normal.textColor = Color.white;
        GUI.Label(r, texto, estilo);
        GUI.color = antes;
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;
        GarantirTexturasHud();
        var titulo = new GUIStyle(GUI.skin.label)
            { fontSize = (int)(h * 0.09f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titulo.normal.textColor = Color.white;
        var status = new GUIStyle(GUI.skin.label)
            { fontSize = (int)(h * 0.04f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        status.normal.textColor = new Color(0.85f, 1f, 0.85f);
        var botao = new GUIStyle(GUI.skin.button) { fontSize = (int)(h * 0.05f), fontStyle = FontStyle.Bold };

        tempoTela += Time.deltaTime;
        if (!jogando && tempoTela < 6f)
        {
            // splash logo -> carregando com status reais
            GUI.color = new Color(0.03f, 0.08f, 0.12f, 1f);
            GUI.DrawTexture(new Rect(0, 0, w, h), texCirculo);
            GUI.color = Color.white;
            var logoSplash = SpriteHud("logo");
            if (logoSplash != null)
                GUI.DrawTexture(new Rect(w * 0.3f, h * 0.12f, w * 0.4f, h * 0.34f),
                    logoSplash, ScaleMode.ScaleToFit, true);
            else
                GUI.Label(new Rect(0, h * 0.2f, w, h * 0.16f), "CARIOCA RP", titulo);
            if (tempoTela > 2.2f)
            {
                float prog = Mathf.Clamp01((tempoTela - 2.2f) / 3.4f);
                GUI.color = new Color(0.1f, 0.16f, 0.2f, 0.9f);
                GUI.DrawTexture(new Rect(w * 0.25f, h * 0.62f, w * 0.5f, h * 0.045f), texCirculo);
                GUI.color = new Color(0.15f, 0.8f, 0.35f, 1f);
                GUI.DrawTexture(new Rect(w * 0.25f, h * 0.62f, w * 0.5f * prog, h * 0.045f), texCirculo);
                GUI.color = Color.white;
                string etapa = prog < 0.35f ? "Verificando atualização no GitHub..."
                    : prog < 0.65f ? "Conectando API e Supabase..."
                    : "Carregando mega mapa...";
                GUI.Label(new Rect(0, h * 0.69f, w, h * 0.07f), etapa, status);
                if (atualizador != null)
                    GUI.Label(new Rect(0, h * 0.76f, w, h * 0.06f), atualizador.status, status);
                GUI.Label(new Rect(0, h * 0.84f, w, h * 0.06f),
                    "Dica: crie uma conta para jogar online e salvar seu personagem", status);
                CantinhoRedes(w, h, status);
            }
            return;
        }
        if (!jogando && mostrandoConfig)
        {
            GUI.Box(new Rect(w * 0.22f, h * 0.06f, w * 0.56f, h * 0.88f), "");
            GUI.Label(new Rect(w * 0.22f, h * 0.08f, w * 0.56f, h * 0.1f), "CONFIG", titulo);
            string[] nomesPreset = { "Baixo", "Médio", "Alto", "Ultra" };
            for (int i = 0; i < 4; i++)
            {
                var st = new GUIStyle(botao);
                if (preset == i) st.normal.textColor = new Color(0.4f, 1f, 0.4f);
                if (GUI.Button(new Rect(w * (0.25f + i * 0.135f), h * 0.22f, w * 0.125f, h * 0.11f),
                        nomesPreset[i], st))
                {
                    preset = i;
                    distancia = i == 0 ? 110f : i == 1 ? 200f : i == 2 ? 280f : 380f;
                    SalvarConfig();
                }
            }
            GUI.Label(new Rect(w * 0.25f, h * 0.38f, w * 0.5f, h * 0.07f),
                "Distância de render: " + distancia.ToString("0") + " m", status);
            float novaDist = GUI.HorizontalSlider(
                new Rect(w * 0.27f, h * 0.48f, w * 0.46f, h * 0.05f), distancia, 70f, 380f);
            if (Mathf.Abs(novaDist - distancia) > 1f) { distancia = novaDist; SalvarConfig(); }
            if (GUI.Button(new Rect(w * 0.3f, h * 0.58f, w * 0.18f, h * 0.11f),
                    "FPS 30" + (fpsAlvo == 30 ? " ✓" : ""), botao))
            { fpsAlvo = 30; SalvarConfig(); }
            if (GUI.Button(new Rect(w * 0.52f, h * 0.58f, w * 0.18f, h * 0.11f),
                    "FPS 60" + (fpsAlvo == 60 ? " ✓" : ""), botao))
            { fpsAlvo = 60; SalvarConfig(); }
            // CONFIG ONLINE (salva no aparelho; online so logado)
            var stCfgOn = new GUIStyle(status);
            stCfgOn.fontSize = (int)(h * 0.03f);
            stCfgOn.alignment = TextAnchor.MiddleLeft;
            string[] syncNomes = { "Economia", "Normal", "Alta" };
            if (GUI.Button(new Rect(w * 0.25f, h * 0.63f, w * 0.24f, h * 0.06f),
                    "Sync: " + syncNomes[cfgSync], botao))
            { cfgSync = (cfgSync + 1) % 3; PlayerPrefs.SetInt("cfg_sync", cfgSync); PlayerPrefs.Save(); }
            if (GUI.Button(new Rect(w * 0.51f, h * 0.63f, w * 0.24f, h * 0.06f),
                    cfgPublica ? "Sala: Pública" : "Sala: Privada", botao))
            { cfgPublica = !cfgPublica; PlayerPrefs.SetInt("cfg_publica", cfgPublica ? 1 : 0); PlayerPrefs.Save(); }
            GUI.Label(new Rect(w * 0.25f, h * 0.7f, w * 0.5f, h * 0.06f),
                "Nick (3-16 letras/números):", status);
            var campoNickCfg = new GUIStyle(GUI.skin.textField)
                { fontSize = (int)(h * 0.04f), alignment = TextAnchor.MiddleCenter };
            string nickEditado = GUI.TextField(
                new Rect(w * 0.35f, h * 0.76f, w * 0.3f, h * 0.07f), campoNome, campoNickCfg);
            if (nickEditado != campoNome) { campoNome = nickEditado; AplicarNick(); }
            if (GUI.Button(new Rect(w * 0.38f, h * 0.85f, w * 0.24f, h * 0.09f), "VOLTAR", botao))
                mostrandoConfig = false;
            return;
        }
        if (!jogando)
        {
            var logoTex = SpriteHud("logo");
            if (logoTex != null)
                GUI.DrawTexture(new Rect(w * 0.36f, h * 0.01f, w * 0.28f, h * 0.17f),
                    logoTex, ScaleMode.ScaleToFit, true);
            var tituloRj = new GUIStyle(titulo);
            tituloRj.normal.textColor = new Color(1f, 0.85f, 0.15f);
            GUI.Label(new Rect(0, h * 0.05f, w, h * 0.14f), "CARIOCA RP", tituloRj);
            var sub = new GUIStyle(status);
            sub.normal.textColor = new Color(1f, 0.9f, 0.5f);
            GUI.Label(new Rect(0, h * 0.19f, w, h * 0.07f),
                "MEGA MAPA · bairros, praia, favela, feirinha — v" + VersaoJogo, sub);
            GUI.Label(new Rect(0, h * 0.27f, w, h * 0.08f), statusApi, status);
            if (atualizador != null)
            {
                var stc = new GUIStyle(status);
                stc.fontSize = (int)(h * 0.032f);
                stc.normal.textColor = new Color(0.75f, 0.9f, 1f);
                GUI.Label(new Rect(0, h * 0.35f, w, h * 0.06f), atualizador.status, stc);
            }
            var stConta = new GUIStyle(status);
            stConta.fontSize = (int)(h * 0.032f);
            stConta.normal.textColor = new Color(0.85f, 1f, 0.85f);
            GUI.Label(new Rect(0, h * 0.42f, w, h * 0.055f), conta.status, stConta);
            var campo = new GUIStyle(GUI.skin.textField)
                { fontSize = (int)(h * 0.036f), alignment = TextAnchor.MiddleLeft };
            GUI.Label(new Rect(w * 0.24f, h * 0.48f, w * 0.1f, h * 0.06f), "E-mail", stConta);
            campoEmail = GUI.TextField(new Rect(w * 0.34f, h * 0.48f, w * 0.24f, h * 0.06f), campoEmail, campo);
            GUI.Label(new Rect(w * 0.24f, h * 0.55f, w * 0.1f, h * 0.06f), "Senha", stConta);
            campoSenha = mostrarSenha
                ? GUI.TextField(new Rect(w * 0.34f, h * 0.55f, w * 0.24f, h * 0.06f), campoSenha, campo)
                : GUI.PasswordField(new Rect(w * 0.34f, h * 0.55f, w * 0.24f, h * 0.06f), campoSenha, '*', campo);
            mostrarSenha = GUI.Toggle(new Rect(w * 0.34f, h * 0.615f, w * 0.12f, h * 0.04f),
                mostrarSenha, " mostrar senha");
            int forca = campoSenha.Length >= 10 ? 3 : campoSenha.Length >= 6 ? 2
                : campoSenha.Length > 0 ? 1 : 0;
            var stForca = new GUIStyle(status);
            stForca.fontSize = (int)(h * 0.026f);
            stForca.alignment = TextAnchor.MiddleLeft;
            stForca.normal.textColor = forca >= 3 ? new Color(0.4f, 1f, 0.55f)
                : forca == 2 ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.5f, 0.45f);
            if (campoSenha.Length > 0)
                GUI.Label(new Rect(w * 0.47f, h * 0.615f, w * 0.12f, h * 0.04f),
                    forca >= 3 ? "Senha forte ✓" : forca == 2 ? "Senha média"
                    : "Senha fraca (6+)", stForca);
            aceitouTermos = GUI.Toggle(new Rect(w * 0.24f, h * 0.76f, w * 0.34f, h * 0.05f),
                aceitouTermos, " Aceito as regras do RP (sem xingar, sem trapaça)");
            GUI.Label(new Rect(w * 0.24f, h * 0.62f, w * 0.1f, h * 0.06f), "Nick", stConta);
            campoNome = GUI.TextField(new Rect(w * 0.34f, h * 0.62f, w * 0.24f, h * 0.06f), campoNome, campo);
            if (GUI.Button(new Rect(w * 0.6f, h * 0.48f, w * 0.16f, h * 0.09f), "ENTRAR", botao))
            { AplicarNick(); conta.Entrar(campoEmail, campoSenha, campoNome); }
            if (GUI.Button(new Rect(w * 0.6f, h * 0.59f, w * 0.16f, h * 0.09f), "CRIAR CONTA", botao))
            {
                if (!aceitouTermos)
                    conta.status = "Aceite as regras do RP para criar a conta.";
                else if (!campoEmail.Contains("@") || !campoEmail.Contains("."))
                    conta.status = "E-mail inválido — confira e tente de novo.";
                else if (campoSenha.Length < 6)
                    conta.status = "Senha curta — use pelo menos 6 caracteres.";
                else { AplicarNick(); conta.CriarConta(campoEmail, campoSenha, campoNome); }
            }
            if (GUI.Button(new Rect(w * 0.6f, h * 0.7f, w * 0.16f, h * 0.09f), "GOOGLE", botao))
                conta.EntrarComGoogle();
            if (GUI.Button(new Rect(w * 0.6f, h * 0.8f, w * 0.16f, h * 0.09f),
                    "PLAYER ACCOUNT", botao))
            {
                AplicarNick();
                _ = EntrarPlayerAccount();
            }
            if (!string.IsNullOrEmpty(ContaUnity.status))
                GUI.Label(new Rect(w * 0.34f, h * 0.7f, w * 0.24f, h * 0.1f),
                    ContaUnity.status, stConta);
            var stOnline = new GUIStyle(status);
            stOnline.fontSize = (int)(h * 0.03f);
            stOnline.normal.textColor = new Color(0.75f, 0.9f, 1f);
            GUI.Label(new Rect(w * 0.02f, h * 0.42f, w * 0.2f, h * 0.12f), online.status, stOnline);
            campoCodigoSala = GUI.TextField(new Rect(w * 0.04f, h * 0.55f, w * 0.14f, h * 0.06f),
                campoCodigoSala, campo);
            if (!conta.logado)
            {
                var stBloq = new GUIStyle(status);
                stBloq.fontSize = (int)(h * 0.032f);
                stBloq.normal.textColor = new Color(1f, 0.8f, 0.4f);
                GUI.Label(new Rect(w * 0.02f, h * 0.62f, w * 0.18f, h * 0.12f),
                    "🔒 Crie uma conta para jogar online", stBloq);
            }
            else
            {
                if (GUI.Button(new Rect(w * 0.04f, h * 0.62f, w * 0.14f, h * 0.08f), "CRIAR SALA", botao))
                    online.CriarSala(conta.nomePersonagem);
                if (GUI.Button(new Rect(w * 0.04f, h * 0.71f, w * 0.14f, h * 0.08f), "ENTRAR SALA", botao))
                    online.EntrarSala(campoCodigoSala, conta.nomePersonagem);
            }
            if (GUI.Button(new Rect(w * 0.35f, h * 0.72f, w * 0.3f, h * 0.15f),
                    conta.logado ? "JOGAR" : "JOGAR SEM CONTA", botao))
            {
                AplicarNick();
                jogando = true;
                noCarro = false;
                rb.isKinematic = true;
                if (jogador != null) jogador.ativo = true;
                camYaw = 90f; camPitch = 18f;
                if (conta.logado && conta.posicaoSalva.HasValue && jogador != null)
                    jogador.Teleportar(conta.posicaoSalva.Value, 90f);
                aviso = conta.logado
                    ? "Bem-vindo, " + conta.nomePersonagem + " · R$ " + conta.dinheiro
                    : "Joystick pra andar · arrasta pra girar a câmera";
                avisoAte = Time.time + 4f;
            }
            if (GUI.Button(new Rect(w * 0.4f, h * 0.89f, w * 0.2f, h * 0.09f), "CONFIG", botao))
                mostrandoConfig = true;
            return;
        }
        var estilo = new GUIStyle(GUI.skin.label) { fontSize = (int)(h * 0.038f), fontStyle = FontStyle.Bold };
        estilo.normal.textColor = Color.white;
        GUI.Label(new Rect(14, 8, w * 0.3f, h * 0.07f), $"FPS {fps:0}", estilo);
        if (online != null && online.emSala)
            GUI.Label(new Rect(14, h * 0.14f, w * 0.35f, h * 0.07f), online.status, estilo);
        if (conta != null && conta.logado)
            GUI.Label(new Rect(14, h * 0.075f, w * 0.3f, h * 0.07f),
                conta.nomePersonagem + " · R$ " + conta.dinheiro, estilo);
        if (atualizador != null && atualizador.progresso >= 0f)
        {
            var stp = new GUIStyle(status); stp.fontSize = (int)(h * 0.03f);
            GUI.Label(new Rect(0, h * 0.02f, w, h * 0.06f), atualizador.status, stp);
        }
        if (Time.time < avisoAte)
        {
            var av = new GUIStyle(status); av.normal.textColor = new Color(1f, 0.85f, 0.4f);
            GUI.Label(new Rect(0, h * 0.1f, w, h * 0.08f), aviso, av);
        }
        DesenharHudRj(w, h, estilo);
        DesenharHudRp(w, h, estilo, status);
        int fonteBotao = (int)(h * 0.03f);
        float dBotao = h * 0.19f;
        if (!noCarro && jogador != null)
        {
            Vector2 baseJoy = joyId >= 0 ? joyBase : new Vector2(w * 0.11f, h * 0.22f);
            float raio = h * 0.13f;
            Color antes = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            var joyBaseTex = SpriteHud("joystick_base");
            GUI.DrawTexture(new Rect(baseJoy.x - raio, h - baseJoy.y - raio, raio * 2, raio * 2),
                joyBaseTex != null ? joyBaseTex : texAnel);
            Vector2 knob = baseJoy + joyVec * raio * 0.72f;
            GUI.color = new Color(1f, 1f, 1f, 0.95f);
            var joyKnobTex = SpriteHud("joystick_knob");
            GUI.DrawTexture(new Rect(knob.x - raio * 0.4f, h - knob.y - raio * 0.4f,
                raio * 0.8f, raio * 0.8f),
                joyKnobTex != null ? joyKnobTex : texCirculo);
            GUI.color = antes;
            if (BotaoRedondo(new Rect(w - dBotao - 18, h - dBotao - 18, dBotao, dBotao),
                    "PULAR", new Color(0.15f, 0.55f, 0.9f), fonteBotao))
                jogador.Pular();
            if (BotaoRedondo(new Rect(w - dBotao - 18, h - dBotao * 2.15f - 18, dBotao, dBotao),
                    correrToggle ? "CORRER ✓" : "CORRER", new Color(0.15f, 0.7f, 0.35f), fonteBotao))
                correrToggle = !correrToggle;
            if (BotaoRedondo(new Rect(w - dBotao * 2.15f - 18, h - dBotao - 18, dBotao, dBotao),
                    "SOCO", new Color(0.85f, 0.3f, 0.2f), fonteBotao))
                jogador.Soco();
            if (BotaoRedondo(new Rect(w - dBotao * 2.15f - 18, h - dBotao * 2.15f - 18, dBotao, dBotao),
                    "DANÇA", new Color(0.6f, 0.3f, 0.85f), fonteBotao))
                jogador.Dancar();
            if (PertoDoCarro() &&
                BotaoRedondo(new Rect(w * 0.5f - dBotao * 0.65f, h - dBotao * 1.5f, dBotao * 1.3f, dBotao * 1.3f),
                    "ENTRAR\nCARRO", new Color(0.9f, 0.6f, 0.1f), fonteBotao))
                EntrarCarro();
        }
        else
        {
            float kmh = rb != null ? rb.linearVelocity.magnitude * 3.6f : 0f;
            GUI.Label(new Rect(w * 0.44f, 8, w * 0.2f, h * 0.07f), $"{kmh:0} km/h", estilo);
            BotaoRedondo(new Rect(18, h - dBotao * 1.25f - 18, dBotao * 1.25f, dBotao * 1.25f),
                "◀", new Color(0.15f, 0.2f, 0.3f), (int)(h * 0.06f));
            BotaoRedondo(new Rect(28 + dBotao * 1.25f, h - dBotao * 1.25f - 18, dBotao * 1.25f, dBotao * 1.25f),
                "▶", new Color(0.15f, 0.2f, 0.3f), (int)(h * 0.06f));
            BotaoRedondo(new Rect(w - dBotao * 1.45f - 18, h - dBotao * 1.45f - 18, dBotao * 1.45f, dBotao * 1.45f),
                "ACELERAR", new Color(0.15f, 0.7f, 0.35f), fonteBotao);
            BotaoRedondo(new Rect(w - dBotao * 2.75f - 28, h - dBotao * 1.3f - 18, dBotao * 1.3f, dBotao * 1.3f),
                "FREIO/RÉ", new Color(0.85f, 0.3f, 0.2f), fonteBotao);
            BotaoRedondo(new Rect(w - dBotao * 2.75f - 28, h - dBotao * 2.6f - 28, dBotao * 1.1f, dBotao * 1.1f),
                "FREIO\nMÃO", new Color(0.5f, 0.35f, 0.15f), fonteBotao);
            if (BotaoRedondo(new Rect(w - dBotao - 14, 14, dBotao, dBotao * 0.72f),
                    "CAMERA", new Color(0.2f, 0.35f, 0.6f), fonteBotao))
                primeiraPessoa = !primeiraPessoa;
            if (BotaoRedondo(new Rect(w - dBotao * 2.15f - 24, 14, dBotao, dBotao * 0.72f),
                    "DESVIRAR", new Color(0.4f, 0.4f, 0.45f), fonteBotao))
                Desvirar();
            if (BotaoRedondo(new Rect(w * 0.5f - dBotao * 0.6f, h - dBotao * 1.25f, dBotao * 1.2f, dBotao * 1.2f),
                    "SAIR", new Color(0.9f, 0.6f, 0.1f), fonteBotao))
                SairCarro();
        }
    }
}
