using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using UnityEditor.Animations;

// v0.8 MEGA MAPA: monta os bairros com modelos Sketchfab CC BY
// (normalizando altura/comprimento e base no chao), carros brasileiros
// coloridos, NPCs animados em escala humana com roupas variadas.
public static class ModelosCena
{
    static int corCarroIdx;
    static int tintIdx;
    static readonly Color[] PaletaCarro = {
        new Color(0.75f,0.08f,0.08f), new Color(0.1f,0.3f,0.75f),
        new Color(0.92f,0.75f,0.1f), new Color(0.15f,0.6f,0.3f),
        new Color(0.88f,0.88f,0.9f), new Color(0.5f,0.22f,0.68f),
        new Color(0.95f,0.5f,0.12f), new Color(0.12f,0.65f,0.7f),
        new Color(0.25f,0.25f,0.28f), new Color(0.65f,0.1f,0.35f) };
    static readonly Color[] PaletaRoupa = {
        new Color(0.9f,0.25f,0.2f), new Color(0.15f,0.45f,0.9f),
        new Color(0.95f,0.8f,0.15f), new Color(0.2f,0.75f,0.35f),
        new Color(0.95f,0.55f,0.15f), new Color(0.6f,0.3f,0.85f),
        new Color(0.95f,0.95f,0.95f), new Color(0.1f,0.7f,0.75f) };

    public static int Montar()
    {
        int ok = 0;
        corCarroIdx = 0; tintIdx = 0;
        ok += MontarQuarteiroes();
        ok += MontarEspeciais();
        ok += MontarCarros();
        ok += MontarProps();
        ok += MontarNpcs();
        // carro do jogador (vermelho)
        corCarroIdx = 0;
        var gol = Colocar("gol-gt", new Vector3(2.5f, 0.45f, -70f), 0f, 0f, 4.3f, false);
        if (gol != null) { gol.name = "GolJogador"; ok++; }
        Debug.Log("MODELOS_CENA ok=" + ok);
        return ok;
    }

    static bool EhEspecial(float bx, float bz)
    {
        // praca, quadra, delegacia, posto, escola, igreja, centro
        if (bx == -30f && bz == -112f) return true;
        if (bx == -90f && bz == 112f) return true;
        if (bx == 30f && bz == 112f) return true;
        if (bx == 82f && bz == 37f) return true;
        if (bx == 82f && bz == -112f) return true;
        if (bx == -30f && bz == 37f) return true;
        return false;
    }

    static int MontarQuarteiroes()
    {
        int ok = 0, ci = 0;
        string[] casas = { "casa-br", "casa-comum", "sobrado", "casa-bohnen",
                           "favela1", "casa-br", "casa-comum", "favela2" };
        float[] alturas = { 7.5f, 6.8f, 9f, 7f, 8.5f, 7.5f, 6.8f, 9.5f };
        float[] blocosX = { -90f, -30f, 30f, 82f };
        float[] blocosZ = { -187f, -112f, -37f, 37f, 112f, 180f };
        foreach (float bx in blocosX)
            foreach (float bz in blocosZ)
            {
                if (EhEspecial(bx, bz)) continue;
                bool centro = Mathf.Abs(bx) == 30f && bz == -37f;
                bool praia = bx == 82f;
                // 4 construcoes por quarteirao encarando as ruas
                var vagas = new[] {
                    (bx - 13f, bz - 17f, 180f), (bx + 13f, bz - 17f, 180f),
                    (bx - 13f, bz + 17f, 0f),   (bx + 13f, bz + 17f, 0f),
                    (bx, bz, ci % 2 == 0 ? 90f : -90f) };
                foreach (var (x, z, rot) in vagas)
                {
                    if (praia && x > bx + 5f) continue;
                    if (centro)
                    {
                        float alt = 20f + (ci % 3) * 6f;
                        if (Colocar("predio-apto", new Vector3(x, 0.14f, z), rot,
                                alt, 0f, true, PaletaRoupa[ci % PaletaRoupa.Length]) != null) ok++;
                        ci++;
                    }
                    else
                    {
                        int k = ci++ % casas.Length;
                        if (Colocar(casas[k], new Vector3(x, 0.14f, z), rot,
                                alturas[k], 0f, true) != null) ok++;
                    }
                }
            }
        return ok;
    }

    static int MontarEspeciais()
    {
        int ok = 0;
        if (Colocar("igreja", new Vector3(-36f, 0.14f, 42f), 180f, 13f, 0f, true) != null) ok++;
        if (Colocar("padaria", new Vector3(-18f, 0.14f, 30f), 180f, 7f, 0f, true) != null) ok++;
        if (Colocar("escola", new Vector3(82f, 0.14f, -112f), 180f, 11f, 0f, true) != null) ok++;
        if (Colocar("posto", new Vector3(82f, 0.14f, 37f), -90f, 0f, 30f, true) != null) ok++;
        if (Colocar("predio-apto", new Vector3(82f, 0.14f, -187f), 180f, 26f, 0f, true,
                new Color(0.7f, 0.85f, 1f)) != null) ok++;
        if (Colocar("predio-apto", new Vector3(-90f, 0.14f, -37f), 90f, 22f, 0f, true,
                new Color(1f, 0.85f, 0.7f)) != null) ok++;
        // favela no morro (modelos grandes nos terracoes)
        if (Colocar("favela2", new Vector3(-52f, 11f, 218f), 12f, 20f, 0f, false) != null) ok++;
        if (Colocar("favela1", new Vector3(48f, 15f, 226f), -15f, 18f, 0f, false) != null) ok++;
        if (Colocar("favela2", new Vector3(4f, 19f, 236f), 0f, 22f, 0f, false) != null) ok++;
        if (Colocar("casa-br", new Vector3(-84f, 6.5f, 210f), 25f, 7f, 0f, false) != null) ok++;
        if (Colocar("casa-comum", new Vector3(86f, 6.5f, 212f), -25f, 7f, 0f, false) != null) ok++;
        return ok;
    }

    static int MontarCarros()
    {
        int ok = 0, ci = 0;
        string[] carros = { "gol-quadrado", "uno", "chevette", "celta",
                            "kombi", "gol-gt", "uno", "celta" };
        float[] comps = { 4.2f, 3.9f, 4.3f, 3.9f, 5.2f, 4.3f, 3.9f, 3.9f };
        // estacionados na avenida (dois lados, sem bloquear cruzamentos)
        for (int i = 0; i < 14; i++)
        {
            float z = -182f + i * 28f;
            if (PertoTransversal(z)) continue;
            int k = ci++ % carros.Length;
            if (Colocar(carros[k], new Vector3(5.7f, 0f, z), 0f, 0f, comps[k], true) != null) ok++;
            k = ci++ % carros.Length;
            if (Colocar(carros[k], new Vector3(-5.7f, 0f, z + 13f), 180f, 0f, comps[k], true) != null) ok++;
        }
        // ruas paralelas
        foreach (float x in new[] { -60f, 60f, -120f })
            for (int i = 0; i < 6; i++)
            {
                float z = -165f + i * 62f + (x == 60f ? 24f : 0f);
                if (PertoTransversal(z)) continue;
                int k = ci++ % carros.Length;
                if (Colocar(carros[k], new Vector3(x + 4.4f, 0f, z), 0f, 0f, comps[k], true) != null) ok++;
            }
        // transversais
        foreach (float z in new[] { -150f, 0f, 150f })
            for (int i = 0; i < 4; i++)
            {
                float x = -96f + i * 52f;
                if (Mathf.Abs(x) < 12f || Mathf.Abs(x + 60f) < 12f) continue;
                int k = ci++ % carros.Length;
                if (Colocar(carros[k], new Vector3(x, 0f, z + 4.4f), 90f, 0f, comps[k], true) != null) ok++;
            }
        // viaturas na delegacia + kombi na praia
        if (Colocar("viatura", new Vector3(18f, 0.14f, 100f), 180f, 0f, 4.8f, true) != null) ok++;
        if (Colocar("viatura", new Vector3(30f, 0.14f, 100f), 180f, 0f, 4.8f, true) != null) ok++;
        if (Colocar("viatura", new Vector3(42f, 0.14f, 100f), 180f, 0f, 4.8f, true) != null) ok++;
        if (Colocar("kombi", new Vector3(96f, 0f, -40f), 0f, 0f, 5.2f, true) != null) ok++;
        if (Colocar("kombi", new Vector3(-44f, 0.14f, -98f), 90f, 0f, 5.2f, true) != null) ok++;
        return ok;
    }

    static bool PertoTransversal(float z)
    {
        foreach (float zh in Jogo.RuasH) if (Mathf.Abs(z - zh) < 11f) return true;
        return false;
    }

    static int MontarProps()
    {
        int ok = 0;
        foreach (var (x, z, rot) in new[] {
            (9.9f, -118f, -90f), (-9.9f, -58f, 90f), (9.9f, 22f, -90f),
            (-9.9f, 92f, 90f), (68.4f, -96f, -90f), (-68.4f, 58f, 90f) })
            if (Colocar("ponto-onibus", new Vector3(x, 0.16f, z), rot, 2.7f, 0f, true) != null) ok++;
        foreach (var (x, z, rot) in new[] {
            (-42f, -104f, 0f), (-18f, -104f, 0f), (-42f, -120f, 180f),
            (-18f, -120f, 180f), (100f, -60f, -90f), (100f, 30f, -90f),
            (100f, 120f, -90f), (-90f, 96f, 0f) })
            if (Colocar("banco-praca", new Vector3(x, 0.18f, z), rot, 0.95f, 0f, false) != null) ok++;
        foreach (var (x, z) in new[] {
            (-9.6f, -140f), (9.6f, -84f), (-9.6f, -12f), (9.6f, 58f),
            (-9.6f, 132f), (99.5f, -20f), (99.5f, 84f), (-36f, -96f) })
            if (Colocar("lixeira", new Vector3(x, 0.16f, z), 0f, 1.05f, 0f, false) != null) ok++;
        // policiais em escala humana (1,85 m)
        foreach (var (x, z, rot) in new[] {
            (14f, 102f, 180f), (46f, 102f, 180f),
            (-8.8f, -44f, 90f), (8.8f, 66f, -90f) })
            if (Colocar("policial", new Vector3(x, 0.16f, z), rot, 1.85f, 0f, false) != null) ok++;
        return ok;
    }

    static int MontarNpcs()
    {
        int ok = 0;
        // NPCs animados andando nas calcadas/praca/praia (1,65-1,78 m)
        var rotas = new[] {
            // modelo, x, z, min, max, vel, emX
            ("personagem-anim", -8.8f, -60f, -96f, -24f, 1.5f, 0f),
            ("menina-anim", 8.8f, -20f, -58f, 18f, 1.35f, 0f),
            ("personagem-anim", 8.8f, 52f, 16f, 88f, 1.45f, 0f),
            ("menina-anim", -8.8f, 118f, 88f, 158f, 1.3f, 0f),
            ("personagem-anim", -51.6f, -40f, -84f, 4f, 1.5f, 0f),
            ("menina-anim", 68.4f, 30f, -8f, 68f, 1.4f, 0f),
            ("personagem-anim", 100.5f, -60f, -120f, 0f, 1.55f, 0f),
            ("menina-anim", 100.5f, 70f, 10f, 130f, 1.35f, 0f),
            ("personagem-anim", -128.4f, 20f, -40f, 80f, 1.45f, 0f),
            ("menina-anim", -36f, -112f, -48f, -14f, 1.25f, 1f),
            ("personagem-anim", -24f, -98f, -46f, -12f, 1.4f, 1f),
            ("menina-anim", 30f, -8.8f, -6f, 52f, 1.35f, 1f),
        };
        foreach (var r in rotas)
            if (NpcAnimado(r.Item1, new Vector3(r.Item2, 0.16f, r.Item3),
                    r.Item4, r.Item5, r.Item6, r.Item7 > 0.5f)) ok++;
        return ok;
    }

    public static AnimatorController ControllerDe(string nome)
    {
        AnimationClip clip = null;
        foreach (var c in AssetDatabase.LoadAllAssetsAtPath("Assets/Modelos/" + nome + ".glb"))
            if (c is AnimationClip ac && !ac.name.StartsWith("__")) { clip = ac; break; }
        if (clip == null) return null;
        try
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }
        catch (System.Exception) { }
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
        return ctrl;
    }

    static bool NpcAnimado(string nome, Vector3 pos, float min, float max,
                           float vel, bool emX)
    {
        float altura = 1.65f + (tintIdx % 3) * 0.06f;
        var h = Colocar(nome, pos, 0f, altura, 0f, false, PaletaRoupa[tintIdx++ % PaletaRoupa.Length]);
        if (h == null) return false;
        h.name = "PersonagemCria";
        var ped = h.AddComponent<Pedestre>();
        ped.moverEmX = emX;
        if (emX) { ped.min = min; ped.max = max; }
        else { ped.zMin = min; ped.zMax = max; }
        ped.velocidade = vel;
        var animator = h.GetComponentInChildren<Animator>(true);
        var ctrl = ControllerDe(nome);
        if (animator != null && ctrl != null)
        {
            animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
        }
        Debug.Log("NPC_ANIM " + nome + " altura=" + altura +
                  " animator=" + (animator != null) + " ctrl=" + (ctrl != null));
        return true;
    }

    // jogador a pe: personagem animado normalizado p/ 1,75 m
    public static GameObject CriarJogador()
    {
        var h = Colocar("personagem-anim", new Vector3(-6f, 0.3f, -64f), 90f,
                        1.75f, 0f, false, new Color(0.9f, 0.25f, 0.2f));
        if (h == null) return null;
        h.name = "Jogador";
        var cc = h.AddComponent<CharacterController>();
        cc.height = 1.75f; cc.radius = 0.35f;
        cc.center = new Vector3(0, 0.9f, 0);
        h.AddComponent<Jogador>();
        var animator = h.GetComponentInChildren<Animator>(true);
        var ctrl = ControllerDe("personagem-anim");
        if (animator != null && ctrl != null)
        {
            animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
        }
        Debug.Log("JOGADOR ok animator=" + (animator != null) + " ctrl=" + (ctrl != null));
        return h;
    }

    public static GameObject Colocar(string nome, Vector3 pos, float rotY,
        float altura, float comp, bool collider, Color? tint = null)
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
        if (comp <= 0f)
        {
            float pegada = Mathf.Max(b.size.x, b.size.z) * esc;
            float maxPegada = altura * 2.6f;
            if (pegada > maxPegada) esc *= maxPegada / pegada;
        }
        filho.transform.localScale = Vector3.one * esc;
        b = BoundsDe(rends);
        Vector3 centroLocal = holder.transform.InverseTransformPoint(b.center);
        filho.transform.localPosition -= new Vector3(centroLocal.x, b.min.y - pos.y, centroLocal.z);
        if (EhCarro(nome)) PintarCarro(filho, nome);
        else if (tint.HasValue) Tingir(filho, tint.Value);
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

    static bool EhCarro(string nome)
    {
        return nome == "gol-gt" || nome == "gol-quadrado" || nome == "uno" ||
               nome == "kombi" || nome == "chevette" || nome == "celta" ||
               nome == "viatura";
    }

    // tinge roupa/parede: multiplica a cor dos materiais (textura mantida)
    static void Tingir(GameObject filho, Color tint)
    {
        foreach (var r in filho.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string n = mats[i].name.ToLowerInvariant();
                bool roupa = n.Contains("top") || n.Contains("shirt") ||
                             n.Contains("material_0") || n.Contains("apartment") ||
                             n.Contains("body");
                if (!roupa) continue;
                var m = new Material(mats[i]);
                Color c = m.color;
                m.color = new Color(
                    Mathf.Lerp(c.r, tint.r, 0.55f),
                    Mathf.Lerp(c.g, tint.g, 0.55f),
                    Mathf.Lerp(c.b, tint.b, 0.55f), c.a);
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    // v0.8: TODOS os carros pintados (antes so Gol/Saveiro; resto vinha
    // branco/cinza). Lataria = cor da paleta, vidro escuro, pneu preto.
    static void PintarCarro(GameObject filho, string nome)
    {
        Color corpo = nome == "viatura"
            ? new Color(0.12f, 0.2f, 0.55f)
            : PaletaCarro[corCarroIdx++ % PaletaCarro.Length];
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
                float metal = 0.15f, smooth = 0.6f;
                if (n.Contains("wheel") || n.Contains("tire") || n.Contains("pneu"))
                { cor = new Color(0.06f, 0.06f, 0.07f); smooth = 0.25f; }
                else if (n.Contains("glass") || n.Contains("vidro") || n.Contains("glossy"))
                { cor = new Color(0.07f, 0.13f, 0.22f); metal = 0.6f; smooth = 0.92f; }
                else if (n.Contains("emit") || n.Contains("farol") || n.Contains("light"))
                { cor = new Color(1f, 0.92f, 0.65f); smooth = 0.9f; }
                else if (n.Contains("clay") || n.Contains("clearcoat") || n.Contains("_metal"))
                { cor = corpo; metal = 0.35f; smooth = 0.82f; }
                else if (n.Contains("espelho") || n.Contains("cromo") || n.Contains("rim") ||
                         n.Contains("roda") || n.Contains("alu"))
                { cor = new Color(0.72f, 0.75f, 0.8f); metal = 0.85f; smooth = 0.85f; }
                else if (!temTextura)
                {
                    Color c = m.color;
                    float lum = (c.r + c.g + c.b) / 3f;
                    float saturacao = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) -
                                      Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                    if (lum > 0.45f && saturacao < 0.18f)
                    { cor = corpo; metal = 0.35f; smooth = 0.82f; }
                    else if (lum < 0.16f)
                    { cor = new Color(0.07f, 0.07f, 0.08f); smooth = 0.3f; }
                    else if (nome == "kombi" && lum > 0.3f)
                    { cor = corpo; metal = 0.3f; smooth = 0.8f; }
                }
                if (temTextura && !n.Contains("wheel") && !n.Contains("tire"))
                {
                    // textura cinza/neutra da lataria: tinge com a paleta
                    Color tinge = Color.Lerp(Color.white, corpo, 0.62f);
                    tinge.a = m.color.a;
                    m.color = tinge;
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.25f);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.75f);
                }
                else if (cor.HasValue && !temTextura)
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
