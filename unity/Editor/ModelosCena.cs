using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using UnityEditor.Animations;

// v0.6: monta a cidade com modelos Sketchfab (CC BY) direto na cena,
// normalizando cada modelo (altura/comprimento alvo, base no chão).
public static class ModelosCena
{
    public static int Montar()
    {
        int ok = 0;
        string[] casas = { "casa-br", "sobrado", "casa-comum", "favela1" };
        float[] alturas = { 8f, 9f, 7f, 10f };
        int ci = 0;
        for (int lado = -1; lado <= 1; lado += 2)
            for (int i = 0; i < 13; i++)
            {
                float z = -138f + i * 23f;
                if (z > -56f && z < -24f) continue;
                int k = ci++ % casas.Length;
                if (Colocar(casas[k], new Vector3(lado * 26f, 0f, z),
                        lado < 0 ? 90f : -90f, alturas[k], 0f, true) != null) ok++;
            }
        // v0.7 CIDADE MAIOR: bairros nas ruas paralelas/transversais
        foreach (float xr in new[] { -60f, 40f })
            for (int lado = -1; lado <= 1; lado += 2)
                for (int i = 0; i < 12; i++)
                {
                    float z = -132f + i * 24f + (lado > 0 ? 12f : 0f);
                    if (Mathf.Abs(z + 110f) < 14f || Mathf.Abs(z - 20f) < 14f ||
                        Mathf.Abs(z - 100f) < 14f || Mathf.Abs(z + 40f) < 14f) continue;
                    int k = ci++ % casas.Length;
                    if (Colocar(casas[k], new Vector3(xr + lado * 17f, 0f, z),
                            lado < 0 ? 90f : -90f, alturas[k], 0f, true) != null) ok++;
                }
        foreach (float zt in new[] { -110f, 20f, 100f })
            for (int i = 0; i < 7; i++)
            {
                float x = -88f + i * 24f;
                if (Mathf.Abs(x) < 16f || Mathf.Abs(x + 60f) < 15f ||
                    Mathf.Abs(x - 40f) < 15f) continue;
                int k = ci++ % casas.Length;
                if (Colocar(casas[k], new Vector3(x, 0f, zt + 15f),
                        180f, alturas[k], 0f, true) != null) ok++;
            }
        // mais props espalhados pelos bairros
        foreach (float xr in new[] { -60f, 40f })
            for (int i = 0; i < 6; i++)
            {
                float z = -120f + i * 48f;
                if (Colocar("poste", new Vector3(xr - 7f, 0f, z), 0f, 7.5f, 0f, true) != null) ok++;
                if (Colocar("orelhao", new Vector3(xr + 7.5f, 0.14f, z + 20f), -90f, 2.3f, 0f, true) != null) ok++;
            }
        foreach (var e2 in new[] {
            ("gol-gt", -54.6f, -80f, 0f), ("saveiro", -65.4f, 44f, 180f),
            ("gol-gt", 45.4f, -70f, 0f), ("saveiro", 34.6f, 66f, 180f),
            ("gol-gt", -30f, -104.6f, 90f), ("saveiro", 18f, 25.4f, -90f) })
            if (Colocar(e2.Item1, new Vector3(e2.Item2, 0f, e2.Item3), e2.Item4, 0f,
                    4.3f, true) != null) ok++;
        if (Colocar("favela2", new Vector3(-38f, 6f, 172f), 15f, 26f, 0f, false) != null) ok++;
        if (Colocar("favela1", new Vector3(36f, 8f, 176f), -20f, 22f, 0f, false) != null) ok++;
        if (Colocar("favela2", new Vector3(2f, 14f, 190f), 0f, 24f, 0f, false) != null) ok++;
        if (Colocar("casa-br", new Vector3(-16f, 2f, 158f), 30f, 7f, 0f, false) != null) ok++;
        if (Colocar("casa-comum", new Vector3(18f, 3f, 160f), -30f, 7f, 0f, false) != null) ok++;
        for (int i = 0; i < 8; i++)
        {
            float z = -126f + i * 36f;
            if (Colocar("poste", new Vector3(-8f, 0f, z), 0f, 7.5f, 0f, true) != null) ok++;
            if (Colocar("poste", new Vector3(8f, 0f, z + 18f), 180f, 7.5f, 0f, true) != null) ok++;
        }
        foreach (float z in new[] { -96f, -6f, 84f })
            if (Colocar("orelhao", new Vector3(-8.6f, 0.14f, z), 90f, 2.3f, 0f, true) != null) ok++;
        // lombadas atravessando a avenida (modelo Sketchfab veio com
        // geometria quebrada; lombada listrada com colisor baixo)
        foreach (float z in new[] { -84f, -2f, 72f, 124f })
        {
            var lom = new GameObject("Sketchfab_lombada");
            lom.transform.position = new Vector3(0f, 0f, z);
            for (int i = 0; i < 7; i++)
            {
                var faixaL = GameObject.CreatePrimitive(PrimitiveType.Cube);
                faixaL.name = "LombadaFaixa";
                faixaL.transform.SetParent(lom.transform, false);
                faixaL.transform.localPosition = new Vector3(-6f + i * 2f, 0.14f, 0f);
                faixaL.transform.localScale = new Vector3(2f, 0.28f, 1.1f);
                var matBase = Resources.Load<Material>("MatBase");
                var m = new Material(matBase);
                m.color = i % 2 == 0 ? new Color(0.95f, 0.75f, 0.1f) : Color.black;
                faixaL.GetComponent<Renderer>().material = m;
                Object.DestroyImmediate(faixaL.GetComponent<Collider>());
            }
            var colL = lom.AddComponent<BoxCollider>();
            colL.center = new Vector3(0f, 0.14f, 0f);
            colL.size = new Vector3(14f, 0.28f, 1.1f);
            ok++;
        }
        foreach (float z in new[] { -110f, 14f, 110f })
            if (Colocar("ponto-onibus", new Vector3(9.8f, 0.14f, z), -90f, 2.7f, 0f, true) != null) ok++;
        if (Colocar("caixa-dagua", new Vector3(-21f, 8.2f, 47f), 0f, 3f, 0f, false) != null) ok++;
        if (Colocar("caixa-dagua", new Vector3(21f, 9.2f, -93f), 40f, 3f, 0f, false) != null) ok++;
        var estac = new[] {
            ("gol-gt", 5.4f, -104f, 0f), ("saveiro", 5.4f, -64f, 0f),
            ("saveiro", 5.4f, 8f, 0f), ("gol-gt", 5.4f, 56f, 0f),
            ("gol-gt", -5.4f, -20f, 180f), ("gol-gt", -5.4f, 32f, 180f),
            ("saveiro", -5.4f, 104f, 180f), ("saveiro", 62f, -28f, 90f) };
        foreach (var e in estac)
            if (Colocar(e.Item1, new Vector3(e.Item2, 0f, e.Item3), e.Item4, 0f,
                    4.3f, true) != null) ok++;
        if (Colocar("blindado", new Vector3(-24f, 0.15f, -30f), 70f, 0f, 7.5f, true) != null) ok++;
        if (Colocar("policial", new Vector3(-8.6f, 0.14f, -44f), 90f, 1.85f, 0f, false) != null) ok++;
        if (Colocar("policial", new Vector3(8.6f, 0.14f, 66f), -90f, 1.85f, 0f, false) != null) ok++;
        // carro do jogador (Jogo adota no Start)
        corCarroIdx = 0; // Gol do jogador = vermelho GT
        var gol = Colocar("gol-gt", new Vector3(2.5f, 0.45f, -70f), 0f, 0f, 4.3f, false);
        if (gol != null) { gol.name = "GolJogador"; ok++; }
        // NPCs animados Sketchfab
        if (NpcAnimado("menina-anim", new Vector3(8.5f, 0.14f, -16f), -36f, 24f, 1.4f)) ok++;
        if (NpcAnimado("walk-anim", new Vector3(-8.5f, 0.14f, 44f), 24f, 84f, 1.5f)) ok++;
        if (NpcAnimado("personagem-anim", new Vector3(66f, 0.16f, 10f), -40f, 50f, 1.3f)) ok++;
        Debug.Log("MODELOS_CENA ok=" + ok);
        return ok;
    }

    static bool NpcAnimado(string nome, Vector3 pos, float zMin, float zMax, float vel)
    {
        var h = Colocar(nome, pos, 0f, 1.7f, 0f, false);
        if (h == null) return false;
        h.name = "PersonagemCria";
        var ped = h.AddComponent<Pedestre>();
        ped.zMin = zMin; ped.zMax = zMax; ped.velocidade = vel;
        var animator = h.GetComponentInChildren<Animator>(true);
        AnimationClip clip = null;
        foreach (var c in AssetDatabase.LoadAllAssetsAtPath("Assets/Modelos/" + nome + ".glb"))
            if (c is AnimationClip ac) { clip = ac; break; }
        if (animator != null && clip != null)
        {
            System.IO.Directory.CreateDirectory("Assets/Animacoes");
            string caminho = "Assets/Animacoes/" + nome + ".controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(caminho);
            if (ctrl == null)
            {
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(caminho);
                var estado = ctrl.layers[0].stateMachine.AddState("andar");
                estado.motion = clip;
                ctrl.layers[0].stateMachine.defaultState = estado;
            }
            animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
        }
        Debug.Log("NPC_ANIM " + nome + " animator=" + (animator != null) +
                  " clip=" + (clip != null ? clip.name : "null"));
        return true;
    }

    static GameObject Colocar(string nome, Vector3 pos, float rotY,
        float altura, float comp, bool collider)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Modelos/" + nome + ".glb");
        if (prefab == null) { Debug.LogWarning("MODELO_FALTA " + nome); return null; }
        var holder = new GameObject("Sketchfab_" + nome);
        holder.transform.position = pos;
        holder.transform.rotation = Quaternion.Euler(0, rotY, 0);
        var filho = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        filho.name = "modelo";
        filho.transform.SetParent(holder.transform, false);
        var rends = filho.GetComponentsInChildren<Renderer>(true);
        if (rends.Length == 0) return holder;
        Bounds b = BoundsDe(rends);
        if (comp > 0f && b.size.x > b.size.z)
        {
            filho.transform.Rotate(0, 90f, 0, Space.Self);
            b = BoundsDe(rends);
        }
        float atual = comp > 0f ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
        float alvo = comp > 0f ? comp : altura;
        float esc = atual > 0.001f ? alvo / atual : 1f;
        // modelo com terreno/base gigante: limita a pegada no chão
        if (comp <= 0f)
        {
            float pegada = Mathf.Max(b.size.x, b.size.z) * esc;
            float maxPegada = altura * 2.4f;
            if (pegada > maxPegada) esc *= maxPegada / pegada;
        }
        filho.transform.localScale = Vector3.one * esc;
        b = BoundsDe(rends);
        Vector3 centroLocal = holder.transform.InverseTransformPoint(b.center);
        filho.transform.localPosition -= new Vector3(centroLocal.x, b.min.y - pos.y, centroLocal.z);
        if (nome == "gol-gt" || nome == "saveiro" || nome == "blindado")
            PintarCarro(filho, nome);
        if (collider)
        {
            b = BoundsDe(rends);
            var col = holder.AddComponent<BoxCollider>();
            col.center = holder.transform.InverseTransformPoint(b.center);
            bool girado = Mathf.Abs(Mathf.Abs(rotY) - 90f) < 1f;
            col.size = girado ? new Vector3(b.size.z, b.size.y, b.size.x) : b.size;
        }
        return holder;
    }

    static int corCarroIdx;
    // v0.7: carros vinham BRANCOS (GLB sem textura, materiais cinza/clay;
    // repack perdeu as cores). Pinta por nome de material: Saveiro codifica
    // a cor no nome (Matte_FFxxxxxx), Gol GT ganha cor de verdade (jogador
    // vermelho), vidro/trim/pneu escuros. Material com textura é preservado.
    static void PintarCarro(GameObject filho, string nome)
    {
        var paleta = new[] {
            new Color(0.75f, 0.08f, 0.08f), new Color(0.1f, 0.3f, 0.75f),
            new Color(0.9f, 0.75f, 0.1f), new Color(0.15f, 0.6f, 0.3f),
            new Color(0.85f, 0.85f, 0.88f), new Color(0.45f, 0.2f, 0.65f) };
        Color corpo = paleta[corCarroIdx++ % paleta.Length];
        foreach (var r in filho.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                var m = new Material(mats[i]);
                string n = m.name.ToLowerInvariant();
                bool temTextura = m.mainTexture != null;
                Color? cor = null;
                float metal = 0.1f, smooth = 0.55f;
                if (n.StartsWith("matte_ff") && n.Length >= 14)
                {
                    // Matte_FFRRGGBB[_n]: cor codificada no nome
                    string hex = n.Substring(8, 6);
                    if (ColorUtility.TryParseHtmlString("#" + hex, out var c)) cor = c;
                }
                else if (n.Contains("clay") || n.Contains("clearcoat") || n.Contains("_metal"))
                { cor = corpo; metal = 0.35f; smooth = 0.8f; }
                else if (n.Contains("glossy") || n.Contains("vidro") || n.Contains("textura"))
                { cor = new Color(0.08f, 0.14f, 0.22f); metal = 0.6f; smooth = 0.9f; }
                else if (n.Contains("emit") || n.Contains("vehiclelights") || n.Contains("farol"))
                { cor = new Color(1f, 0.92f, 0.65f); smooth = 0.9f; }
                else if (n.Contains("espelho") || n.Contains("cromo") || n.Contains("alu") ||
                         n.Contains("rim") || n.Contains("konig") || n.Contains("roda"))
                { cor = new Color(0.75f, 0.78f, 0.82f); metal = 0.85f; smooth = 0.85f; }
                else if (n.Contains("tire") || n.Contains("pneu") || n.Contains("preto") ||
                         n.Contains("diffuse") || n.Contains("para_") || n.Contains("motor"))
                { cor = new Color(0.07f, 0.07f, 0.08f); smooth = 0.3f; }
                else if (n.Contains("branco"))
                { cor = new Color(0.94f, 0.94f, 0.95f); }
                else if (nome == "blindado" && !temTextura)
                { cor = new Color(0.22f, 0.28f, 0.2f); smooth = 0.4f; }
                else if (!temTextura && m.color.r > 0.55f && m.color.g > 0.55f &&
                         m.color.b > 0.55f && Mathf.Abs(m.color.r - m.color.b) < 0.08f)
                { cor = corpo; metal = 0.35f; smooth = 0.8f; } // cinza genérico = lataria
                if (cor.HasValue && !temTextura)
                {
                    m.color = cor.Value;
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
                }
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    // bounds pelos vértices reais com corte de outliers (vértices
    // perdidos/rig inflavam escala e colisor de vários modelos)
    static Bounds BoundsDe(Renderer[] rends)
    {
        var xs = new List<float>(); var ys = new List<float>(); var zs = new List<float>();
        foreach (var r in rends)
        {
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
            else
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
            }
            if (mesh == null) continue;
            var verts = mesh.vertices;
            var m = r.transform.localToWorldMatrix;
            int passo = Mathf.Max(1, verts.Length / 6000);
            for (int i = 0; i < verts.Length; i += passo)
            {
                var mundo = m.MultiplyPoint3x4(verts[i]);
                xs.Add(mundo.x); ys.Add(mundo.y); zs.Add(mundo.z);
            }
        }
        if (xs.Count == 0) return new Bounds();
        xs.Sort(); ys.Sort(); zs.Sort();
        int corte = Mathf.Max(0, xs.Count / 200);
        var min = new Vector3(xs[corte], ys[corte], zs[corte]);
        var max = new Vector3(xs[xs.Count - 1 - corte], ys[ys.Count - 1 - corte], zs[zs.Count - 1 - corte]);
        var b = new Bounds();
        b.SetMinMax(min, max);
        return b;
    }
}
