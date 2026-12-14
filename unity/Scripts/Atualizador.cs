using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using GLTFast;

// v0.8: o jogo SEMPRE confere o repositorio GitHub ao abrir
// (unity-conteudo/manifest.json em Carioca_do_zero), compara o sha256 de
// cada item com o cache local e baixa SO o que mudou (.glb ou .glb.b64).
// Atualizacoes futuras de mapa/props/carros/NPCs entram so pelo repo,
// sem APK novo. Sem internet: joga com o cache, JOGAR nunca trava.
//
// Formato do manifest.json:
// { "versao": "2", "itens": [ {
//     "nome": "kombi-praia", "tipo": "carro", "arquivo": "kombi.glb.b64",
//     "sha256": "<hex>", "pos": [96, 0, 40], "rotY": 0,
//     "altura": 0, "escala": 1, "cor": "#FF8800",
//     "rotaMin": 0, "rotaMax": 0, "velocidade": 1.4, "moverEmX": false } ] }
// tipo: prop | carro | predio | npc (npc anda entre rotaMin/rotaMax)
// altura>0 normaliza pra essa altura; altura=0 usa escala direta.
public class Atualizador : MonoBehaviour
{
    public const string BaseUrl =
        "https://raw.githubusercontent.com/Rodrigo-Progamador/Carioca_do_zero/main/unity-conteudo/";
    public string status = "Conteúdo: conferindo repositório...";
    public string versaoConteudo = "";
    public float progresso = -1f;

    [Serializable] public class Item
    {
        public string nome, tipo, arquivo, sha256, cor;
        public float[] pos;
        public float rotY, altura, escala;
        public float rotaMin, rotaMax, velocidade;
        public bool moverEmX;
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
        string cacheManifesto = Path.Combine(PastaCache, "manifest.json");
        if (File.Exists(cacheManifesto))
        {
            var m = LerManifesto(File.ReadAllText(cacheManifesto));
            if (m != null)
            {
                versaoConteudo = m.versao;
                Aplicar(m);
                status = "Conteúdo v" + m.versao + " (cache) · conferindo atualização...";
            }
        }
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
        // cache-busting: sempre le a versao mais nova do repo ao abrir
        string url = BaseUrl + "manifest.json?t=" +
                     DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        using (var req = UnityWebRequest.Get(url))
        {
            req.timeout = 20;
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
                json = req.downloadHandler.text;
        }
        if (json == null)
        {
            status = colocados.Count > 0
                ? "Sem internet · conteúdo v" + versaoConteudo + " do cache (" +
                  colocados.Count + " itens)"
                : "Sem internet · jogando com o mapa do APK";
            yield break;
        }
        var m = LerManifesto(json);
        if (m == null || m.itens == null)
        {
            status = "Conteúdo: manifesto inválido no repositório";
            yield break;
        }
        int baixados = 0, totalBaixar = 0;
        foreach (var item in m.itens)
            if (PrecisaBaixar(item)) totalBaixar++;
        for (int i = 0; i < m.itens.Length; i++)
        {
            var item = m.itens[i];
            if (!PrecisaBaixar(item)) continue;
            progresso = totalBaixar > 0 ? baixados / (float)totalBaixar : -1f;
            status = "Atualizando conteúdo v" + m.versao + ": baixando " +
                     item.nome + " (" + (baixados + 1) + "/" + totalBaixar + ")...";
            byte[] dados = null;
            using (var req = UnityWebRequest.Get(BaseUrl + item.arquivo))
            {
                req.timeout = 90;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                    dados = req.downloadHandler.data;
            }
            if (dados == null || dados.Length == 0) continue;
            if (item.arquivo.EndsWith(".b64"))
            {
                try { dados = Convert.FromBase64String(
                    Encoding.UTF8.GetString(dados).Trim()); }
                catch (Exception) { continue; }
            }
            if (!string.IsNullOrEmpty(item.sha256) &&
                Sha256Hex(dados) != item.sha256.ToLowerInvariant())
                continue;
            File.WriteAllBytes(CaminhoItem(item), dados);
            baixados++;
        }
        progresso = -1f;
        File.WriteAllText(Path.Combine(PastaCache, "manifest.json"), json);
        versaoConteudo = m.versao;
        Aplicar(m);
        status = baixados > 0
            ? "Conteúdo v" + m.versao + " atualizado ✓ (" + baixados +
              " item(ns) novo(s), " + colocados.Count + " no mapa)"
            : "Conteúdo v" + m.versao + " atualizado ✓ (" +
              colocados.Count + " itens no mapa)";
    }

    string CaminhoItem(Item item) => Path.Combine(PastaCache, item.nome + ".glb");

    bool PrecisaBaixar(Item item)
    {
        string caminho = CaminhoItem(item);
        if (!File.Exists(caminho)) return true;
        if (string.IsNullOrEmpty(item.sha256)) return false;
        return Sha256Hex(File.ReadAllBytes(caminho)) != item.sha256.ToLowerInvariant();
    }

    async void Aplicar(Manifesto m)
    {
        if (m.itens == null) return;
        foreach (var item in m.itens)
        {
            string caminho = CaminhoItem(item);
            if (!File.Exists(caminho)) continue;
            if (colocados.TryGetValue(item.nome, out var antigo) && antigo != null)
                Destroy(antigo);
            try
            {
                var gltf = new GltfImport();
                byte[] dados = File.ReadAllBytes(caminho);
                bool ok = await gltf.LoadGltfBinary(dados, new Uri("file://" + caminho));
                if (!ok) continue;
                var holder = new GameObject("Conteudo_" + item.nome);
                holder.transform.position = item.pos != null && item.pos.Length == 3
                    ? new Vector3(item.pos[0], item.pos[1], item.pos[2]) : Vector3.zero;
                holder.transform.rotation = Quaternion.Euler(0, item.rotY, 0);
                ok = await gltf.InstantiateMainSceneAsync(holder.transform);
                if (!ok) { Destroy(holder); continue; }
                Normalizar(holder, item);
                if (!string.IsNullOrEmpty(item.cor) &&
                    ColorUtility.TryParseHtmlString(item.cor, out var cor))
                    Tingir(holder, cor);
                if (item.tipo == "npc")
                {
                    holder.name = "PersonagemCria";
                    var ped = holder.AddComponent<Pedestre>();
                    ped.moverEmX = item.moverEmX;
                    ped.velocidade = item.velocidade > 0f ? item.velocidade : 1.4f;
                    if (item.moverEmX) { ped.min = item.rotaMin; ped.max = item.rotaMax; }
                    else { ped.zMin = item.rotaMin; ped.zMax = item.rotaMax; }
                }
                colocados[item.nome] = holder;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Atualizador item " + item.nome + ": " + e.Message);
            }
        }
    }

    static void Tingir(GameObject holder, Color cor)
    {
        foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                var m = new Material(mats[i]);
                Color c = Color.Lerp(Color.white, cor, 0.62f);
                c.a = m.color.a;
                m.color = c;
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    // altura alvo (com teto de seguranca) ou escala direta; base no chao.
    // Item do repositorio NUNCA vira gigante (bug do orelhao v0.7).
    static void Normalizar(GameObject holder, Item item)
    {
        var rends = holder.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return;
        Vector3 posOriginal = holder.transform.position;
        Bounds b = rends[0].bounds;
        foreach (var r in rends) b.Encapsulate(r.bounds);
        if (item.altura > 0f && b.size.y > 0.01f)
        {
            float alvo = Mathf.Clamp(item.altura, 0.3f, 40f);
            float esc = Mathf.Clamp(alvo / b.size.y, 0.001f, 50f);
            holder.transform.localScale = Vector3.one * esc;
        }
        else if (item.escala > 0f)
        {
            holder.transform.localScale =
                Vector3.one * Mathf.Clamp(item.escala, 0.001f, 50f);
        }
        b = rends[0].bounds;
        foreach (var r in rends) b.Encapsulate(r.bounds);
        holder.transform.position += new Vector3(
            posOriginal.x - b.center.x,
            posOriginal.y - b.min.y,
            posOriginal.z - b.center.z);
        if (item.tipo != "npc")
        {
            b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            var col = holder.AddComponent<BoxCollider>();
            col.center = holder.transform.InverseTransformPoint(b.center);
            col.size = b.size;
        }
    }
}
