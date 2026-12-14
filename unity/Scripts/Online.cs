using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Online v2: salas na API do Render (polling HTTP curto).
// Criar/entrar por codigo, posicao/rotacao/estado sincronizados,
// outros jogadores aparecem no mapa com nome em cima.
// Sem internet/servidor dormindo: avisa e segue offline, nunca trava.
public class Online : MonoBehaviour
{
    public const string Api = "https://carioca-do-zero.onrender.com";
    public string status = "Online: fora de sala";
    public string codigoSala = "";
    public bool emSala;
    public Func<Vector3> PegarPosicao;
    public Func<float> PegarRotY;
    public Func<string> PegarEstado;
    public string meuNome = "Cria RJ";
    string jogadorId;
    float proximoEnvio;
    bool enviando;
    readonly Dictionary<string, GameObject> remotos = new Dictionary<string, GameObject>();
    readonly Dictionary<string, Vector3> alvos = new Dictionary<string, Vector3>();
    Font fonte;

    [Serializable] class JogadorRede
    {
        public string id, nome, estado;
        public float x, y, z, rotY;
    }
    [Serializable] class RespostaSala
    {
        public string jogadorId, codigo;
    }
    [Serializable] class RespostaEstado
    {
        public JogadorRede[] jogadores;
    }

    UnityWebRequest Post(string caminho, string json)
    {
        var req = new UnityWebRequest(Api + caminho, "POST");
        req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        req.timeout = 25;
        return req;
    }
    static string Escapar(string s) =>
        (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");

    public void CriarSala(string nomeJogador)
    {
        meuNome = string.IsNullOrWhiteSpace(nomeJogador) ? "Cria RJ" : nomeJogador.Trim();
        StartCoroutine(Entrar("/salas",
            "{\"nome\":\"Sala de " + Escapar(meuNome) + "\",\"dono\":\"" +
            Escapar(meuNome) + "\"}"));
    }
    public void EntrarSala(string codigo, string nomeJogador)
    {
        meuNome = string.IsNullOrWhiteSpace(nomeJogador) ? "Cria RJ" : nomeJogador.Trim();
        string cod = (codigo ?? "").Trim().ToUpperInvariant();
        if (cod.Length < 4) { status = "Online: digite o código da sala"; return; }
        StartCoroutine(Entrar("/salas/" + cod + "/entrar",
            "{\"nome\":\"" + Escapar(meuNome) + "\"}"));
    }

    IEnumerator Entrar(string caminho, string corpo)
    {
        status = "Online: conectando (servidor pode estar acordando)...";
        using (var req = Post(caminho, corpo))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                status = "Online: não deu (" + req.responseCode +
                         ") — confira o código/internet e tente de novo";
                yield break;
            }
            var resp = JsonUtility.FromJson<RespostaSala>(req.downloadHandler.text);
            if (resp == null || string.IsNullOrEmpty(resp.jogadorId))
            {
                status = "Online: resposta inesperada do servidor";
                yield break;
            }
            jogadorId = resp.jogadorId;
            codigoSala = resp.codigo;
            emSala = true;
            status = "Online: sala " + codigoSala + " ✓ compartilhe o código";
        }
    }

    public void SairSala()
    {
        if (!emSala) return;
        StartCoroutine(Sair());
        emSala = false;
        foreach (var go in remotos.Values) if (go != null) Destroy(go);
        remotos.Clear(); alvos.Clear();
        status = "Online: saiu da sala " + codigoSala;
        codigoSala = ""; jogadorId = null;
    }
    IEnumerator Sair()
    {
        using (var req = Post("/salas/" + codigoSala + "/sair",
                   "{\"jogadorId\":\"" + jogadorId + "\"}"))
            yield return req.SendWebRequest();
    }

    void Update()
    {
        // interpola jogadores remotos
        foreach (var par in remotos)
        {
            if (par.Value == null) continue;
            if (alvos.TryGetValue(par.Key, out var alvo))
                par.Value.transform.position = Vector3.Lerp(
                    par.Value.transform.position, alvo, Time.deltaTime * 8f);
        }
        if (!emSala || enviando || Time.time < proximoEnvio) return;
        proximoEnvio = Time.time + (PlayerPrefs.GetInt("cfg_sync", 1) == 0 ? 0.6f : PlayerPrefs.GetInt("cfg_sync", 1) == 2 ? 0.15f : 0.3f);
        StartCoroutine(EnviarEstado());
    }

    IEnumerator EnviarEstado()
    {
        enviando = true;
        Vector3 p = PegarPosicao != null ? PegarPosicao() : Vector3.zero;
        float rot = PegarRotY != null ? PegarRotY() : 0f;
        string estado = PegarEstado != null ? PegarEstado() : "pe";
        string corpo = "{\"jogadorId\":\"" + jogadorId + "\",\"nome\":\"" +
            Escapar(meuNome) + "\",\"x\":" + F(p.x) + ",\"y\":" + F(p.y) +
            ",\"z\":" + F(p.z) + ",\"rotY\":" + F(rot) +
            ",\"estado\":\"" + estado + "\"}";
        using (var req = Post("/salas/" + codigoSala + "/estado", corpo))
        {
            yield return req.SendWebRequest();
            enviando = false;
            if (req.result != UnityWebRequest.Result.Success)
            {
                status = "Online: conexão instável na sala " + codigoSala + "...";
                yield break;
            }
            var resp = JsonUtility.FromJson<RespostaEstado>(req.downloadHandler.text);
            if (resp?.jogadores == null) yield break;
            var vistos = new HashSet<string>();
            foreach (var j in resp.jogadores)
            {
                if (j.id == jogadorId) continue;
                vistos.Add(j.id);
                alvos[j.id] = new Vector3(j.x, Mathf.Max(j.y, 0.15f), j.z);
                if (!remotos.TryGetValue(j.id, out var go) || go == null)
                {
                    go = CriarAvatar(j);
                    remotos[j.id] = go;
                    go.transform.position = alvos[j.id];
                }
                go.transform.rotation = Quaternion.Euler(0, j.rotY, 0);
            }
            var remover = new List<string>();
            foreach (var id in remotos.Keys)
                if (!vistos.Contains(id)) remover.Add(id);
            foreach (var id in remover)
            {
                if (remotos[id] != null) Destroy(remotos[id]);
                remotos.Remove(id); alvos.Remove(id);
            }
            status = "Online: sala " + codigoSala + " · " +
                     (remotos.Count + 1) + " jogador(es) ✓";
        }
    }
    static string F(float v) =>
        v.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

    GameObject CriarAvatar(JogadorRede j)
    {
        if (fonte == null)
            try { fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
            catch (Exception) { }
        var raiz = new GameObject("JogadorOnline_" + j.nome);
        int hash = Mathf.Abs(j.nome.GetHashCode());
        var cores = new[] {
            new Color(0.9f,0.25f,0.2f), new Color(0.15f,0.45f,0.9f),
            new Color(0.95f,0.8f,0.15f), new Color(0.2f,0.75f,0.35f),
            new Color(0.6f,0.3f,0.85f), new Color(0.95f,0.55f,0.15f) };
        var matBase = Resources.Load<Material>("MatBase");
        Material Mat(Color c)
        {
            var m = matBase != null ? new Material(matBase)
                : new Material(Shader.Find("Standard"));
            m.color = c;
            return m;
        }
        var corpo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        corpo.name = "Corpo";
        corpo.transform.SetParent(raiz.transform, false);
        corpo.transform.localPosition = new Vector3(0, 0.95f, 0);
        corpo.transform.localScale = new Vector3(0.62f, 0.85f, 0.62f);
        corpo.GetComponent<Renderer>().material = Mat(cores[hash % cores.Length]);
        Destroy(corpo.GetComponent<Collider>());
        var cabeca = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cabeca.name = "Cabeca";
        cabeca.transform.SetParent(raiz.transform, false);
        cabeca.transform.localPosition = new Vector3(0, 1.78f, 0);
        cabeca.transform.localScale = Vector3.one * 0.42f;
        cabeca.GetComponent<Renderer>().material =
            Mat(new Color(0.72f, 0.52f, 0.38f));
        Destroy(cabeca.GetComponent<Collider>());
        var nomeGo = new GameObject("Nome");
        nomeGo.transform.SetParent(raiz.transform, false);
        nomeGo.transform.localPosition = new Vector3(0, 2.25f, 0);
        var tm = nomeGo.AddComponent<TextMesh>();
        tm.text = j.nome;
        tm.fontSize = 48;
        tm.characterSize = 0.055f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        if (fonte != null)
        {
            tm.font = fonte;
            if (fonte.material != null)
                nomeGo.GetComponent<MeshRenderer>().material = fonte.material;
        }
        nomeGo.AddComponent<OlharCamera>();
        return raiz;
    }
}

// nome do jogador online sempre de frente pra camera
public class OlharCamera : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null)
            transform.rotation = Quaternion.LookRotation(
                transform.position - cam.transform.position);
    }
}
