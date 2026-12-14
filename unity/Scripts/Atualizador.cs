using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using GLTFast;

// v0.7: atualizador de conteúdo pelo REPOSITÓRIO (igual ao Godot):
// o jogo confere unity-conteudo/manifest.json no GitHub Carioca_do_zero,
// baixa só GLBs novos/alterados (sha256), guarda em cache no celular e
// coloca na cidade via glTFast em runtime — sem APK novo. Sem internet,
// joga com o cache (ou sem o conteúdo extra). APK novo só p/ sistema.
//
// Formato do manifest.json:
// { "versao": "2", "itens": [ { "nome": "orelhao2",
//   "arquivo": "orelhao.glb", "sha256": "<hex>",
//   "pos": [-8.6, 0.14, -60], "rotY": 90, "altura": 2.3 } ] }
public class Atualizador : MonoBehaviour
{
    public const string BaseUrl =
        "https://raw.githubusercontent.com/Rodrigo-Progamador/Carioca_do_zero/main/unity-conteudo/";
    public string status = "Conteúdo: conferindo repositório...";
    public float progresso = -1f; // 0..1 baixando, -1 parado

    [Serializable] public class Item
    {
        public string nome, arquivo, sha256;
        public float[] pos;
        public float rotY, altura;
    }
    [Serializable] public class Manifesto
    {
        public string versao;
        public Item[] itens;
    }

    string PastaCache => Path.Combine(Application.persistentDataPath, "conteudo");
    readonly Dictionary<string, GameObject> colocados = new Dictionary<string, GameObject>();

    void Start()
    {
        Directory.CreateDirectory(PastaCache);
        // 1) aplica o cache já (offline joga com o que tem)
        string cacheManifesto = Path.Combine(PastaCache, "manifest.json");
        if (File.Exists(cacheManifesto))
        {
            var m = LerManifesto(File.ReadAllText(cacheManifesto));
            if (m != null) Aplicar(m, somenteCache: true);
        }
        // 2) confere o repositório em segundo plano
        StartCoroutine(Conferir());
    }

    public static Manifesto LerManifesto(string json)
    {
        try { return JsonUtility.FromJson<Manifesto>(json); }
        catch (Exception) { return null; }
    }

    public static string Sha256Hex(byte[] dados)
    {
        using (var sha = SHA256.Create())
        {
            var h = sha.ComputeHash(dados);
            var sb = new StringBuilder();
            foreach (var b in h) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    IEnumerator Conferir()
    {
        string json = null;
        using (var req = UnityWebRequest.Get(BaseUrl + "manifest.json"))
        {
            req.timeout = 20;
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
                json = req.downloadHandler.text;
        }
        if (json == null)
        {
            status = colocados.Count > 0
                ? "Conteúdo: offline, usando cache (" + colocados.Count + " itens)"
                : "Conteúdo: offline, sem itens extras";
            yield break;
        }
        var m = LerManifesto(json);
        if (m == null || m.itens == null)
        {
            status = "Conteúdo: manifesto inválido no repositório";
            yield break;
        }
        int baixados = 0;
        for (int i = 0; i < m.itens.Length; i++)
        {
            var item = m.itens[i];
            string caminho = Path.Combine(PastaCache, item.nome + ".glb");
            bool precisa = !File.Exists(caminho);
            if (!precisa && !string.IsNullOrEmpty(item.sha256))
                precisa = Sha256Hex(File.ReadAllBytes(caminho)) != item.sha256.ToLowerInvariant();
            if (!precisa) continue;
            progresso = i / (float)Mathf.Max(1, m.itens.Length);
            status = "Baixando conteúdo " + (i + 1) + "/" + m.itens.Length +
                     " (" + item.nome + ")...";
            byte[] dados = null;
            using (var req = UnityWebRequest.Get(BaseUrl + item.arquivo))
            {
                req.timeout = 60;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    dados = req.downloadHandler.data;
            }
            if (dados == null || dados.Length == 0) continue;
            // .b64: GLB em base64 texto (upload pelo conector é UTF-8)
            if (item.arquivo.EndsWith(".b64"))
            {
                try { dados = Convert.FromBase64String(
                    Encoding.UTF8.GetString(dados).Trim()); }
                catch (Exception) { continue; }
            }
            if (!string.IsNullOrEmpty(item.sha256) &&
                Sha256Hex(dados) != item.sha256.ToLowerInvariant())
                continue; // arquivo corrompido/adulterado: ignora
            File.WriteAllBytes(caminho, dados);
            baixados++;
        }
        progresso = -1f;
        File.WriteAllText(Path.Combine(PastaCache, "manifest.json"), json);
        Aplicar(m, somenteCache: true);
        status = "Conteúdo v" + m.versao + " ativo (" + colocados.Count +
                 " itens" + (baixados > 0 ? ", " + baixados + " baixado(s) agora" : "") + ")";
    }

    async void Aplicar(Manifesto m, bool somenteCache)
    {
        if (m.itens == null) return;
        foreach (var item in m.itens)
        {
            string caminho = Path.Combine(PastaCache, item.nome + ".glb");
            if (!File.Exists(caminho)) continue;
            if (colocados.TryGetValue(item.nome, out var antigo) && antigo != null)
                Destroy(antigo);
            try
            {
                var gltf = new GltfImport();
                byte[] dados = File.ReadAllBytes(caminho);
                bool ok = await gltf.LoadGltfBinary(dados,
                    new Uri("file://" + caminho));
                if (!ok) continue;
                var holder = new GameObject("Conteudo_" + item.nome);
                holder.transform.position = item.pos != null && item.pos.Length == 3
                    ? new Vector3(item.pos[0], item.pos[1], item.pos[2]) : Vector3.zero;
                holder.transform.rotation = Quaternion.Euler(0, item.rotY, 0);
                ok = await gltf.InstantiateMainSceneAsync(holder.transform);
                if (!ok) { Destroy(holder); continue; }
                Normalizar(holder, item.altura);
                colocados[item.nome] = holder;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Atualizador item " + item.nome + ": " + e.Message);
            }
        }
    }

    // escala pra altura alvo e base no chão (mesma ideia do ModelosCena)
    static void Normalizar(GameObject holder, float alturaAlvo)
    {
        var rends = holder.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return;
        Bounds b = rends[0].bounds;
        foreach (var r in rends) b.Encapsulate(r.bounds);
        if (alturaAlvo > 0f && b.size.y > 0.01f)
        {
            float esc = alturaAlvo / b.size.y;
            holder.transform.localScale = Vector3.one * esc;
            b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
        }
        var p = holder.transform.position;
        holder.transform.position = new Vector3(
            p.x - (b.center.x - p.x), p.y - (b.min.y - p.y), p.z - (b.center.z - p.z));
        var col = holder.AddComponent<BoxCollider>();
        b = rends[0].bounds;
        foreach (var r in rends) b.Encapsulate(r.bounds);
        col.center = holder.transform.InverseTransformPoint(b.center);
        col.size = b.size;
    }
}
