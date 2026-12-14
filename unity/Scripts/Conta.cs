using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Conta Supabase (projeto carioca-rp-packs): login/criar conta/sem conta,
// salvar e carregar personagem (nome, posicao, dinheiro) nas tabelas
// cidade_profiles/cidade_personagens com RLS (so o proprio registro).
// Usa SO a publishable key publica. Sem internet ou erro: joga sem conta.
public class Conta : MonoBehaviour
{
    public const string UrlProjeto = "https://svvuxochrdfdpaeqpzcm.supabase.co";
    const string ChavePublica = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6InN2dnV4b2NocmRmZHBhZXFwemNtIiwicm9sZSI6ImFub24iLCJpYXQiOjE3OTcwNzQxMjcsImV4cCI6MjExMjY1MDEyN30.Hv02t0gMnxkJYtIOrmkpzen8s1TU-ulXJf2635DxSc8";

    public string status = "Conta: sem conta (toque em ENTRAR ou jogue assim)";
    public bool logado;
    public bool ocupado;
    public string nomePersonagem = "Cria RJ";
    public int dinheiro = 500;
    public Vector3? posicaoSalva;
    string token, userId, personagemId;
    public Func<Vector3> PegarPosicao;
    float proximoSave;

    [Serializable] class RespostaAuth
    {
        public string access_token;
        public Usuario user;
    }
    [Serializable] class Usuario { public string id; public string email; }
    [Serializable] class Personagem
    {
        public string id;
        public string profile_id;
        public string nome;
        public Posicao posicao;
        public int dinheiro;
    }
    [Serializable] class Posicao { public float x, y, z; }
    [Serializable] class ListaPersonagem { public Personagem[] itens; }

    UnityWebRequest Pedido(string metodo, string caminho, string json, bool auth)
    {
        var req = new UnityWebRequest(UrlProjeto + caminho, metodo);
        if (json != null)
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("apikey", ChavePublica);
        req.SetRequestHeader("Content-Type", "application/json");
        if (auth && !string.IsNullOrEmpty(token))
            req.SetRequestHeader("Authorization", "Bearer " + token);
        req.timeout = 20;
        return req;
    }

    static string Escapar(string s) =>
        s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    public void Entrar(string email, string senha, string nome) =>
        StartCoroutine(Autenticar(false, email, senha, nome));
    public void CriarConta(string email, string senha, string nome) =>
        StartCoroutine(Autenticar(true, email, senha, nome));

    IEnumerator Autenticar(bool criar, string email, string senha, string nome)
    {
        if (ocupado) yield break;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(senha) || senha.Length < 6)
        {
            status = "Conta: digite e-mail e senha (min. 6 caracteres)";
            yield break;
        }
        ocupado = true;
        status = criar ? "Criando conta..." : "Entrando...";
        string caminho = criar ? "/auth/v1/signup" : "/auth/v1/token?grant_type=password";
        string corpo = "{\"email\":\"" + Escapar(email.Trim()) +
                       "\",\"password\":\"" + Escapar(senha) + "\"}";
        using (var req = Pedido("POST", caminho, corpo, false))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                status = "Conta: falhou (" + req.responseCode +
                         ") — confira e-mail/senha ou jogue sem conta";
                ocupado = false;
                yield break;
            }
            var resp = JsonUtility.FromJson<RespostaAuth>(req.downloadHandler.text);
            if (resp == null || string.IsNullOrEmpty(resp.access_token) || resp.user == null)
            {
                // signup sem sessao (confirmacao ligada): tenta entrar direto
                ocupado = false;
                if (criar) { Entrar(email, senha, nome); yield break; }
                status = "Conta: resposta inesperada, jogando sem conta";
                yield break;
            }
            token = resp.access_token;
            userId = resp.user.id;
        }
        if (!string.IsNullOrWhiteSpace(nome)) nomePersonagem = nome.Trim();
        yield return GarantirPerfil();
        yield return CarregarOuCriarPersonagem();
        logado = true;
        ocupado = false;
        status = "Conta: " + nomePersonagem + " · R$ " + dinheiro + " · salvo na nuvem ✓";
    }

    IEnumerator GarantirPerfil()
    {
        string corpo = "{\"id\":\"" + userId + "\",\"apelido\":\"" +
                       Escapar(nomePersonagem) + "\"}";
        using (var req = Pedido("POST", "/rest/v1/cidade_profiles", corpo, true))
        {
            req.SetRequestHeader("Prefer", "resolution=merge-duplicates");
            yield return req.SendWebRequest();
        }
    }

    IEnumerator CarregarOuCriarPersonagem()
    {
        string caminho = "/rest/v1/cidade_personagens?profile_id=eq." + userId +
                         "&select=id,profile_id,nome,posicao,dinheiro&limit=1";
        using (var req = Pedido("GET", caminho, null, true))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                string txt = req.downloadHandler.text.Trim();
                var lista = JsonUtility.FromJson<ListaPersonagem>(
                    "{\"itens\":" + txt + "}");
                if (lista != null && lista.itens != null && lista.itens.Length > 0)
                {
                    var p = lista.itens[0];
                    personagemId = p.id;
                    if (!string.IsNullOrEmpty(p.nome)) nomePersonagem = p.nome;
                    dinheiro = p.dinheiro;
                    if (p.posicao != null &&
                        (Mathf.Abs(p.posicao.x) > 0.1f || Mathf.Abs(p.posicao.z) > 0.1f))
                        posicaoSalva = new Vector3(p.posicao.x,
                            Mathf.Max(p.posicao.y, 0.3f), p.posicao.z);
                    yield break;
                }
            }
        }
        // primeiro acesso: cria o personagem
        string corpo = "{\"profile_id\":\"" + userId + "\",\"nome\":\"" +
                       Escapar(nomePersonagem) +
                       "\",\"posicao\":{\"x\":-6,\"y\":0.3,\"z\":-64},\"dinheiro\":500}";
        using (var req = Pedido("POST", "/rest/v1/cidade_personagens", corpo, true))
        {
            req.SetRequestHeader("Prefer", "return=representation");
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                var lista = JsonUtility.FromJson<ListaPersonagem>(
                    "{\"itens\":" + req.downloadHandler.text.Trim() + "}");
                if (lista?.itens?.Length > 0) personagemId = lista.itens[0].id;
            }
        }
    }

    public void SalvarAgora()
    {
        if (!logado || string.IsNullOrEmpty(personagemId) || PegarPosicao == null)
            return;
        StartCoroutine(Salvar());
    }

    IEnumerator Salvar()
    {
        Vector3 p = PegarPosicao();
        string corpo = "{\"nome\":\"" + Escapar(nomePersonagem) +
            "\",\"posicao\":{\"x\":" + p.x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
            ",\"y\":" + p.y.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
            ",\"z\":" + p.z.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) +
            "},\"dinheiro\":" + dinheiro + "}";
        using (var req = Pedido("PATCH",
                   "/rest/v1/cidade_personagens?id=eq." + personagemId, corpo, true))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
                status = "Conta: " + nomePersonagem + " · R$ " + dinheiro +
                         " · progresso salvo ✓";
        }
    }

    void Update()
    {
        // autosave a cada 30s enquanto joga logado
        if (logado && Time.time > proximoSave)
        {
            proximoSave = Time.time + 30f;
            SalvarAgora();
        }
    }

    // ---- Entrar com Google (Supabase OAuth + deep link) ----
    // Se o provedor Google ainda nao estiver habilitado no painel do
    // Supabase, o navegador mostra o erro e o jogo segue normal.
    public void EntrarComGoogle()
    {
        status = "Conta: abrindo o Google no navegador...";
        string url = UrlProjeto + "/auth/v1/authorize?provider=google" +
                     "&redirect_to=" + UnityEngine.Networking.UnityWebRequest.EscapeURL(
                         "cariocarp://auth-callback");
        Application.OpenURL(url);
    }

    void OnEnable() { Application.deepLinkActivated += AoReceberDeepLink; }
    void OnDisable() { Application.deepLinkActivated -= AoReceberDeepLink; }

    void AoReceberDeepLink(string url)
    {
        if (string.IsNullOrEmpty(url) || !url.StartsWith("cariocarp://auth-callback"))
            return;
        // retorno implicito: #access_token=...&refresh_token=...
        string fragmento = url.Contains("#") ? url.Substring(url.IndexOf('#') + 1) : "";
        string accessToken = null;
        foreach (var par in fragmento.Split('&'))
        {
            var kv = par.Split(new[] { '=' }, 2);
            if (kv.Length == 2 && kv[0] == "access_token")
                accessToken = UnityEngine.Networking.UnityWebRequest.UnEscapeURL(kv[1]);
        }
        if (string.IsNullOrEmpty(accessToken))
        {
            status = "Conta: Google não retornou sessão (provedor pode estar " +
                     "desativado no Supabase) — use e-mail ou sem conta";
            return;
        }
        token = accessToken;
        StartCoroutine(CompletarLoginGoogle());
    }

    IEnumerator CompletarLoginGoogle()
    {
        ocupado = true;
        status = "Conta: confirmando login do Google...";
        using (var req = Pedido("GET", "/auth/v1/user", null, true))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                status = "Conta: Google falhou, jogando sem conta";
                ocupado = false;
                yield break;
            }
            var usuario = JsonUtility.FromJson<Usuario>(req.downloadHandler.text);
            if (usuario == null || string.IsNullOrEmpty(usuario.id))
            {
                status = "Conta: Google sem usuário, jogando sem conta";
                ocupado = false;
                yield break;
            }
            userId = usuario.id;
            if (!string.IsNullOrEmpty(usuario.email))
                nomePersonagem = usuario.email.Split('@')[0];
        }
        yield return GarantirPerfil();
        yield return CarregarOuCriarPersonagem();
        logado = true;
        ocupado = false;
        status = "Conta Google: " + nomePersonagem + " · R$ " + dinheiro + " ✓";
    }
}

#if CONTA_UNITY_SERVICES
// Login Unity Player Account (player-account.unity.com) via Unity
// Authentication. Requer Player Account habilitado no Unity Dashboard
// do projeto; sem isso mostra aviso e os outros logins funcionam.
public static class ContaUnity
{
    public static string status = "";
    public static string playerId = "";

    public static async System.Threading.Tasks.Task<bool> Entrar()
    {
        try
        {
            await Unity.Services.Core.UnityServices.InitializeAsync();
            var tipoPa = System.Type.GetType(
                "Unity.Services.Authentication.PlayerAccounts.PlayerAccountService, Unity.Services.Authentication");
            if (tipoPa == null)
            {
                status = "Player Account: pacote sem o provedor — " +
                         "habilite no Unity Dashboard";
                return false;
            }
            object servico = tipoPa.GetProperty("Instance",
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.Static)?.GetValue(null);
            var iniciar = tipoPa.GetMethod("StartSignInAsync");
            if (servico == null || iniciar == null)
                throw new System.Exception("sem servico");
            if (iniciar.Invoke(servico, null) is
                System.Threading.Tasks.Task tarefa)
                await tarefa;
            string token = tipoPa.GetProperty("AccessToken")
                ?.GetValue(servico) as string;
            if (string.IsNullOrEmpty(token))
            {
                status = "Player Account: login cancelado ou não habilitado " +
                         "no dashboard";
                return false;
            }
            await Unity.Services.Authentication.AuthenticationService.Instance
                .SignInWithUnityAsync(token);
            playerId = Unity.Services.Authentication
                .AuthenticationService.Instance.PlayerId;
            status = "Player Account conectado ✓";
            return true;
        }
        catch (System.Exception e)
        {
            status = "Player Account não ativou (" + e.GetType().Name +
                     ") — habilite em Unity Dashboard > Authentication > " +
                     "Player Account";
            return false;
        }
    }
}
#endif
