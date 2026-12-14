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
    public const string VersaoJogo = "0.5";
    // limites jogáveis (paredes invisíveis um pouco além do visual)
    public const float LimX = 100f, LimZMin = -152f, LimZMax = 152f;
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
        Caixa("CalcadaE", new Vector3(-9.5f, 0.02f, 0), new Vector3(5, 0.24f, 304), calcada);
        Caixa("CalcadaD", new Vector3(9.5f, 0.02f, 0), new Vector3(5, 0.24f, 304), calcada);
        var faixa = Mat(new Color(1f, 0.85f, 0.2f));
        for (int i = -14; i <= 14; i++)
            Caixa("Faixa", new Vector3(0, 0.01f, i * 10f), new Vector3(0.25f, 0.02f, 4f), faixa);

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

        // prédios/comércios dos dois lados, com placas PT
        var vidro = Mat(new Color(0.15f, 0.3f, 0.45f), 0.6f, 0.9f);
        var nomes = new[] { "PADARIA", "MERCADO", "FARMACIA", "BAR DO ZE", "OFICINA",
            "LANCHONETE", "ACOUGUE", "PAPELARIA", "PIZZARIA", "SALAO", "BORRACHARIA",
            "LOJA DE ROUPA", "SORVETERIA", "PET SHOP", "ACADEMIA", "HORTIFRUTI" };
        int idxNome = 0;
        for (int lado = -1; lado <= 1; lado += 2)
            for (int i = 0; i < 19; i++)
            {
                float z = -144f + i * 16f;
                if (z > -52f && z < -28f) continue; // cruzamento da transversal
                float alt = 8f + rnd.Next(0, 22);
                float larg = 11f + rnd.Next(0, 5);
                var predio = Caixa("Predio", new Vector3(lado * (12f + larg / 2f), alt / 2f, z),
                    new Vector3(larg, alt, 13f), Mat(cores[rnd.Next(cores.Length)]));
                for (int andar = 0; andar < (int)(alt / 3f); andar++)
                    for (int j = 0; j < 3; j++)
                    {
                        var jan = Caixa("Janela", Vector3.zero, Vector3.one, vidro, predio.transform);
                        jan.transform.localPosition = new Vector3(-lado * 0.51f,
                            -0.5f + (andar + 1) * 3f / alt, -0.3f + j * 0.3f);
                        jan.transform.localScale = new Vector3(0.02f, 1.4f / alt, 0.16f);
                    }
                var toldo = Caixa("Toldo", Vector3.zero, Vector3.one,
                    Mat(cores[rnd.Next(cores.Length)]), predio.transform);
                toldo.transform.localPosition = new Vector3(-lado * 0.56f, -0.5f + 3.2f / alt, 0);
                toldo.transform.localScale = new Vector3(0.12f, 0.15f / alt, 0.8f);
                // placa do comércio virada pra avenida
                Placa(nomes[idxNome % nomes.Length],
                    new Vector3(lado * 11.8f, 4.3f, z), lado < 0 ? 90f : -90f,
                    cores[(idxNome + 3) % cores.Length], 7f);
                idxNome++;
            }

        // postes e árvores
        var poste = Mat(new Color(0.25f, 0.25f, 0.28f), 0.5f, 0.4f);
        var folha = Mat(new Color(0.2f, 0.55f, 0.25f));
        var tronco = Mat(new Color(0.4f, 0.28f, 0.18f));
        for (int i = 0; i < 16; i++)
        {
            float z = -140f + i * 19f;
            foreach (int lado in new[] { -1, 1 })
            {
                Cilindro("Poste", new Vector3(lado * 7.6f, 3.5f, z),
                    new Vector3(0.18f, 3.5f, 0.18f), poste);
                Caixa("BracoPoste", new Vector3(lado * 6.8f, 7f, z),
                    new Vector3(1.8f, 0.12f, 0.12f), poste);
                Cilindro("Tronco", new Vector3(lado * 10.5f, 1.2f, z + 6f),
                    new Vector3(0.35f, 1.2f, 0.35f), tronco);
                var copa = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                copa.name = "Copa"; copa.transform.position = new Vector3(lado * 10.5f, 3.6f, z + 6f);
                copa.transform.localScale = new Vector3(2.6f, 2.4f, 2.6f);
                copa.GetComponent<Renderer>().material = folha;
                Destroy(copa.GetComponent<Collider>());
            }
        }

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
        for (int i = 0; i < 130; i++)
        {
            float x = -70f + rnd.Next(0, 140);
            float y = 2f + rnd.Next(0, 18);
            float z = 160f + y * 1.05f + rnd.Next(0, 6);
            var casa = Caixa("CasaFavela", new Vector3(x, y, z),
                new Vector3(4f + rnd.Next(0, 3), 3f, 4f), Mat(cores[rnd.Next(cores.Length)]));
            Destroy(casa.GetComponent<Collider>());
            Caixa("TelhadoFavela", new Vector3(x, y + 1.7f, z),
                new Vector3(4.4f, 0.25f, 4.4f), Mat(new Color(0.6f, 0.3f, 0.2f)));
        }
        foreach (float ex in new[] { -22f, 24f })
            for (int s = 0; s < 22; s++)
            {
                var degrau = Caixa("Escadaria", new Vector3(ex, 0.4f + s * 0.75f, 150f + s * 0.9f),
                    new Vector3(3.2f, 0.35f, 1f), calcada);
                Destroy(degrau.GetComponent<Collider>());
            }
        Placa("MORRO", new Vector3(0, 6.5f, 148f), 180f, new Color(0.2f, 0.6f, 0.3f), 7f);

        // carros estacionados bonitos (procedural caprichado, placa Mercosul)
        var coresCarro = new[] {
            new Color(0.9f,0.9f,0.92f), new Color(0.15f,0.15f,0.18f), new Color(0.75f,0.75f,0.78f),
            new Color(0.1f,0.35f,0.8f), new Color(0.85f,0.12f,0.12f), new Color(0.95f,0.75f,0.1f),
            new Color(0.2f,0.6f,0.35f), new Color(0.95f,0.5f,0.1f) };
        string[] placas = { "RIO2A26", "KXA1B34", "LTP9C87", "RJA3D45", "KWN7E12",
            "LQR5F66", "RIO8G90", "KPV2H18", "LSM4J73", "RJT6K29", "KXQ1L54",
            "LTO9M36", "RIO3N81", "KWA7P62" };
        float[] zsCarro = { -120f, -96f, -84f, -20f, 4f, 28f, 52f, 76f, 104f, 128f,
            -108f, -8f, 40f, 92f };
        for (int i = 0; i < zsCarro.Length; i++)
        {
            int lado = i < 10 ? 1 : -1;
            CarroEstacionado(new Vector3(lado * 5.4f, 0f, zsCarro[i]),
                lado > 0 ? 0f : 180f, coresCarro[i % coresCarro.Length],
                i % 4, placas[i % placas.Length]);
        }
        // dois na praia/praça
        CarroEstacionado(new Vector3(62f, 0f, -28f), 90f, coresCarro[3], 2, "RIO5Q17");
        CarroEstacionado(new Vector3(-24f, 0f, -34f), 90f, coresCarro[5], 1, "KXB8R43");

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
        ultimoSeguro = Spawn;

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
        cam.transform.position = carro.position + new Vector3(6f, 3f, -9f);
        cam.transform.LookAt(carro.position + Vector3.up * 1f);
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

    // carro estacionado: tipo 0 hatch 1 sedan 2 SUV 3 picape
    void CarroEstacionado(Vector3 pos, float rotY, Color cor, int tipo, string placa)
    {
        var raiz = new GameObject("CarroEstacionado");
        raiz.transform.position = pos;
        raiz.transform.rotation = Quaternion.Euler(0, rotY, 0);
        var col = raiz.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.6f, 0); col.size = new Vector3(1.85f, 1.3f, 4.4f);
        var pintura = Mat(cor, 0.7f, 0.85f);
        var preto = Mat(new Color(0.08f, 0.08f, 0.1f), 0.2f, 0.5f);
        var vidro = Mat(new Color(0.1f, 0.2f, 0.3f), 0.8f, 0.95f);
        var cromado = Mat(new Color(0.85f, 0.88f, 0.92f), 0.9f, 0.9f);
        float altCab = tipo == 2 ? 0.85f : 0.6f;
        Caixa("CarroceriaEst", new Vector3(0, 0.42f, 0), new Vector3(1.8f, 0.6f, 4.35f), pintura, raiz.transform);
        if (tipo == 3) // picape: cabine na frente + caçamba atrás
        {
            Caixa("CabineEst", new Vector3(0, 0.95f, 0.9f), new Vector3(1.65f, 0.65f, 1.6f), vidro, raiz.transform);
            Caixa("TetoEst", new Vector3(0, 1.3f, 0.9f), new Vector3(1.6f, 0.08f, 1.5f), pintura, raiz.transform);
            Caixa("Cacamba", new Vector3(0, 0.78f, -1.25f), new Vector3(1.7f, 0.35f, 1.9f), preto, raiz.transform);
        }
        else
        {
            float zCab = tipo == 0 ? -0.45f : -0.15f;
            float compCab = tipo == 0 ? 1.9f : 2.2f;
            Caixa("CabineEst", new Vector3(0, 0.72f + altCab / 2f, zCab),
                new Vector3(1.62f, altCab, compCab), vidro, raiz.transform);
            Caixa("TetoEst", new Vector3(0, 0.76f + altCab, zCab),
                new Vector3(1.56f, 0.08f, compCab - 0.25f), pintura, raiz.transform);
        }
        Caixa("ParachoqueEst", new Vector3(0, 0.22f, 2.2f), new Vector3(1.85f, 0.35f, 0.22f), preto, raiz.transform);
        Caixa("ParachoqueEst", new Vector3(0, 0.22f, -2.2f), new Vector3(1.85f, 0.35f, 0.22f), preto, raiz.transform);
        var farol = Mat(new Color(1f, 0.95f, 0.75f), 0.3f, 0.9f);
        var lanterna = Mat(new Color(0.9f, 0.1f, 0.1f), 0.3f, 0.9f);
        foreach (int s in new[] { -1, 1 })
        {
            Caixa("FarolEst", new Vector3(s * 0.62f, 0.52f, 2.18f), new Vector3(0.45f, 0.18f, 0.06f), farol, raiz.transform);
            Caixa("LanternaEst", new Vector3(s * 0.62f, 0.55f, -2.18f), new Vector3(0.45f, 0.16f, 0.06f), lanterna, raiz.transform);
            Caixa("RetrovisorEst", new Vector3(s * 0.97f, 1.02f, 0.6f), new Vector3(0.2f, 0.13f, 0.08f), pintura, raiz.transform);
        }
        // placa Mercosul atrás (branca, faixa azul em cima, texto)
        Caixa("PlacaCarro", new Vector3(0, 0.42f, -2.32f), new Vector3(0.85f, 0.28f, 0.03f),
            Mat(Color.white, 0.1f, 0.6f), raiz.transform);
        Caixa("PlacaFaixaAzul", new Vector3(0, 0.53f, -2.34f), new Vector3(0.85f, 0.07f, 0.03f),
            Mat(new Color(0.05f, 0.25f, 0.7f)), raiz.transform);
        if (fonte != null)
        {
            var tg = new GameObject("PlacaTextoCarro");
            tg.transform.SetParent(raiz.transform, false);
            tg.transform.localPosition = new Vector3(0, 0.38f, -2.35f);
            tg.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            var tm = tg.AddComponent<TextMesh>();
            tm.text = placa; tm.font = fonte; tm.fontSize = 48;
            tm.characterSize = 0.045f; tm.anchor = TextAnchor.MiddleCenter;
            tm.color = Color.black;
            var mr = tg.GetComponent<MeshRenderer>();
            if (fonte.material != null) mr.material = fonte.material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
        var borracha = Mat(new Color(0.05f, 0.05f, 0.06f), 0f, 0.15f);
        foreach (var p in new[] { new Vector3(-0.82f, 0.36f, 1.45f), new Vector3(0.82f, 0.36f, 1.45f),
                                  new Vector3(-0.82f, 0.36f, -1.45f), new Vector3(0.82f, 0.36f, -1.45f) })
        {
            var pneu = Cilindro("RodaEst", p, new Vector3(0.72f, 0.16f, 0.72f), borracha, raiz.transform);
            pneu.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            var aro = Cilindro("AroEst", p, new Vector3(0.44f, 0.17f, 0.44f), cromado, raiz.transform);
            aro.transform.localRotation = Quaternion.Euler(0, 0, 90f);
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
                if (p.name == "Carro" || p.name == "PersonagemCria") { doCarro = true; break; }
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
        rb.mass = 1200f; rb.centerOfMass = new Vector3(0, -0.3f, 0);
        var colCarro = raiz.AddComponent<BoxCollider>();
        colCarro.center = new Vector3(0, 0.45f, 0);
        colCarro.size = new Vector3(1.8f, 0.9f, 4.3f);
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var pintura = Mat(new Color(0.85f, 0.12f, 0.12f), 0.7f, 0.85f);
        var preto = Mat(new Color(0.08f, 0.08f, 0.1f), 0.2f, 0.5f);
        var vidro = Mat(new Color(0.1f, 0.2f, 0.3f), 0.8f, 0.95f);
        var cromado = Mat(new Color(0.85f, 0.88f, 0.92f), 0.9f, 0.9f);
        Caixa("Carroceria", new Vector3(0, 0.35f, 0), new Vector3(1.8f, 0.55f, 4.3f), pintura, carro);
        Caixa("Capo", new Vector3(0, 0.55f, 1.55f), new Vector3(1.7f, 0.25f, 1.1f), pintura, carro);
        Caixa("Cabine", new Vector3(0, 0.95f, -0.25f), new Vector3(1.6f, 0.6f, 2.0f), vidro, carro);
        Caixa("Teto", new Vector3(0, 1.28f, -0.3f), new Vector3(1.55f, 0.08f, 1.7f), pintura, carro);
        Caixa("ParachoqueF", new Vector3(0, 0.15f, 2.2f), new Vector3(1.85f, 0.35f, 0.25f), preto, carro);
        Caixa("ParachoqueT", new Vector3(0, 0.15f, -2.2f), new Vector3(1.85f, 0.35f, 0.25f), preto, carro);
        Caixa("Grade", new Vector3(0, 0.42f, 2.16f), new Vector3(1.2f, 0.25f, 0.06f), preto, carro);
        var farol = Mat(new Color(1f, 0.95f, 0.75f), 0.3f, 0.9f);
        var lanterna = Mat(new Color(0.9f, 0.1f, 0.1f), 0.3f, 0.9f);
        foreach (int s in new[] { -1, 1 })
        {
            Caixa("Farol", new Vector3(s * 0.62f, 0.48f, 2.16f), new Vector3(0.45f, 0.18f, 0.06f), farol, carro);
            Caixa("Lanterna", new Vector3(s * 0.62f, 0.5f, -2.16f), new Vector3(0.45f, 0.16f, 0.06f), lanterna, carro);
            Caixa("Retrovisor", new Vector3(s * 0.95f, 1.0f, 0.55f), new Vector3(0.22f, 0.14f, 0.08f), pintura, carro);
        }
        Caixa("Painel", new Vector3(0, 0.82f, 0.62f), new Vector3(1.55f, 0.28f, 0.35f), preto, carro);
        var volante = Cilindro("Volante", new Vector3(-0.4f, 0.92f, 0.38f),
            new Vector3(0.42f, 0.03f, 0.42f), preto, carro);
        volante.transform.localRotation = Quaternion.Euler(70f, 0, 0);
        foreach (int s in new[] { -1, 1 })
            Caixa("Banco", new Vector3(s * 0.4f, 0.55f, -0.35f), new Vector3(0.6f, 0.7f, 0.6f),
                Mat(new Color(0.15f, 0.15f, 0.2f)), carro);
        Caixa("PlacaCarroJogador", new Vector3(0, 0.3f, -2.34f), new Vector3(0.85f, 0.28f, 0.03f),
            Mat(Color.white, 0.1f, 0.6f), carro);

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
                cromado, visual.transform);
            aro.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            rodasVisuais[i] = visual.transform;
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
            if (p.x < w * 0.16f && p.y < h * 0.42f) esq = true;
            else if (p.x < w * 0.32f && p.y < h * 0.42f) dir = true;
            else if (p.x > w * 0.84f && p.y < h * 0.45f) acel = true;
            else if (p.x > w * 0.68f && p.x <= w * 0.84f && p.y < h * 0.45f) freio = true;
            else if (p.x > w * 0.68f && p.y >= h * 0.45f && p.y < h * 0.72f) mao = true;
            if (t.phase == TouchPhase.Began && p.x > w * 0.82f && p.y > h * 0.82f)
                primeiraPessoa = !primeiraPessoa;
        }
        if (Input.GetKeyDown(KeyCode.C)) primeiraPessoa = !primeiraPessoa;
        if (Input.GetKeyDown(KeyCode.R)) Desvirar();
    }

    void FixedUpdate()
    {
        if (rb == null || !jogando) return;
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
        }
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
            float t = Time.time * 0.15f;
            cam.transform.position = carro.position + new Vector3(Mathf.Sin(t) * 9f, 3f, Mathf.Cos(t) * -9f);
            cam.transform.LookAt(carro.position + Vector3.up * 1f);
            return;
        }
        LerEntrada();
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
                "Avenida · Feirinha · Morro · Praia — v" + VersaoJogo, sub);
            GUI.Label(new Rect(0, h * 0.28f, w, h * 0.08f), statusApi, status);
            if (GUI.Button(new Rect(w * 0.35f, h * 0.58f, w * 0.3f, h * 0.17f), "JOGAR", botao))
            {
                jogando = true;
                rb.isKinematic = false;
                cam.transform.position = carro.position - carro.forward * 8.5f + Vector3.up * 3.4f;
                cam.transform.LookAt(carro.position + Vector3.up * 1.2f);
            }
            if (GUI.Button(new Rect(w * 0.4f, h * 0.79f, w * 0.2f, h * 0.12f), "CONFIG", botao))
                mostrandoConfig = true;
            return;
        }
        var estilo = new GUIStyle(GUI.skin.label) { fontSize = (int)(h * 0.045f), fontStyle = FontStyle.Bold };
        estilo.normal.textColor = Color.white;
        float kmh = rb != null ? rb.linearVelocity.magnitude * 3.6f : 0f;
        GUI.Label(new Rect(16, 10, w * 0.4f, h * 0.08f), $"FPS {fps:0}", estilo);
        GUI.Label(new Rect(w * 0.38f, 10, w * 0.3f, h * 0.08f), $"{kmh:0} km/h", estilo);
        if (Time.time < avisoAte)
        {
            var av = new GUIStyle(status); av.normal.textColor = new Color(1f, 0.85f, 0.4f);
            GUI.Label(new Rect(0, h * 0.14f, w, h * 0.08f), aviso, av);
        }
        var botaoJogo = new GUIStyle(GUI.skin.button) { fontSize = (int)(h * 0.04f), fontStyle = FontStyle.Bold };
        GUI.Button(new Rect(w * 0.02f, h * 0.62f, w * 0.13f, h * 0.32f), "◀ ESQ", botaoJogo);
        GUI.Button(new Rect(w * 0.17f, h * 0.62f, w * 0.13f, h * 0.32f), "DIR ▶", botaoJogo);
        GUI.Button(new Rect(w * 0.85f, h * 0.58f, w * 0.13f, h * 0.36f), "ACELERAR", botaoJogo);
        GUI.Button(new Rect(w * 0.70f, h * 0.58f, w * 0.13f, h * 0.36f), "FREIO/RÉ", botaoJogo);
        GUI.Button(new Rect(w * 0.70f, h * 0.32f, w * 0.13f, h * 0.22f), "FREIO MÃO", botaoJogo);
        if (GUI.Button(new Rect(w * 0.84f, h * 0.03f, w * 0.14f, h * 0.13f), "CAMERA", botaoJogo))
            primeiraPessoa = !primeiraPessoa;
        if (GUI.Button(new Rect(w * 0.68f, h * 0.03f, w * 0.14f, h * 0.13f), "DESVIRAR", botaoJogo))
            Desvirar();
    }
}
