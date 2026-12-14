using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;

// Validacao headless v0.8: monta a cena, roda o Start do Jogo e confere
// mega mapa, escala dos NPCs, carros coloridos e placa LOMBADA.
public static class Inspecionar
{
    public static void Validar()
    {
        Validacao.PrepararMateriaisSemSair();
        var cena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera");
        camGo.AddComponent<Camera>().tag = "MainCamera";
        camGo.AddComponent<AudioListener>();
        var go = new GameObject("Jogo");
        var jogo = go.AddComponent<Jogo>();
        int modelos = ModelosCena.Montar();
        var jogador = ModelosCena.CriarJogador();
        string erro = null;
        try
        {
            typeof(Jogo).GetMethod("Start",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).Invoke(jogo, null);
        }
        catch (System.Exception e) { erro = e.ToString(); }

        int total = 0, renderers = 0, placas = 0, lombadas = 0, npcs = 0;
        float npcAltMin = 99f, npcAltMax = 0f;
        int carrosColoridos = 0, carrosTotal = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            total++;
            if (t.name.StartsWith("Placa_LOMBADA")) placas++;
            if (t.name == "Lombada") lombadas++;
            if (t.name == "PersonagemCria")
            {
                npcs++;
                var rends = t.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    foreach (var r in rends) b.Encapsulate(r.bounds);
                    npcAltMin = Mathf.Min(npcAltMin, b.size.y);
                    npcAltMax = Mathf.Max(npcAltMax, b.size.y);
                }
            }
            if (t.name.StartsWith("Sketchfab_") && t.name != "Sketchfab_gol-gt")
            {
                string n = t.name.Substring("Sketchfab_".Length);
                if (n == "uno" || n == "celta" || n == "chevette" ||
                    n == "gol-quadrado" || n == "kombi" || n == "viatura")
                {
                    carrosTotal++;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        var m = r.sharedMaterial;
                        if (m == null) continue;
                        Color c = m.color;
                        float sat = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) -
                                    Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                        if (sat > 0.25f) { carrosColoridos++; break; }
                    }
                }
            }
        }
        renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length;
        float jogadorAlt = 0f;
        if (jogador != null)
        {
            var rends = System.Array.FindAll(
                jogador.GetComponentsInChildren<Renderer>(true),
                r => !(r is MeshRenderer) || r.GetComponent<TextMesh>() == null);
            rends = System.Array.FindAll(rends,
                r => r.GetComponent<TextMesh>() == null);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                jogadorAlt = b.size.y;
            }
        }
        bool ok = erro == null && modelos >= 120 && npcs >= 10 &&
                  npcAltMax < 2.1f && npcAltMin > 1.2f &&
                  jogadorAlt > 1.3f && jogadorAlt < 2.2f &&
                  placas >= 12 && lombadas >= 6 &&
                  carrosTotal >= 20 && carrosColoridos >= carrosTotal * 0.7f;
        Debug.Log("VALIDACAO_V08 ok=" + ok + " erro=" + (erro ?? "nenhum") +
                  " modelos=" + modelos + " objetos=" + total +
                  " renderers=" + renderers + " npcs=" + npcs +
                  " npcAlt=" + npcAltMin.ToString("F2") + "-" + npcAltMax.ToString("F2") +
                  " jogadorAlt=" + jogadorAlt.ToString("F2") +
                  " placasLombada=" + placas + " lombadas=" + lombadas +
                  " carros=" + carrosColoridos + "/" + carrosTotal);
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
