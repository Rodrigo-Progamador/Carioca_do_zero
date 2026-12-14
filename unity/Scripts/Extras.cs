using UnityEngine;

// Trem/metro em trilho elevado circulando o mapa, helicoptero
// procedural no heliponto da delegacia e ciclo dia/noite + clima.
public class TremMetro : MonoBehaviour
{
    Transform[] vagoes;
    float progresso;
    public string estacaoAtual = "Central";
    static readonly string[] Estacoes =
        { "Central", "Praça", "Praia", "Morro", "Centro" };

    void Start()
    {
        vagoes = new Transform[4];
        var mat = new Material(Shader.Find("Standard"))
        { color = new Color(0.85f, 0.3f, 0.12f) };
        var matVidro = new Material(Shader.Find("Standard"))
        { color = new Color(0.1f, 0.16f, 0.22f) };
        for (int i = 0; i < vagoes.Length; i++)
        {
            var vagao = GameObject.CreatePrimitive(PrimitiveType.Cube);
            vagao.name = "VagaoTrem" + i;
            vagao.transform.localScale = new Vector3(3f, 3.2f, 14f);
            vagao.GetComponent<Renderer>().material = mat;
            var janela = GameObject.CreatePrimitive(PrimitiveType.Cube);
            janela.transform.SetParent(vagao.transform, false);
            janela.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            janela.transform.localScale = new Vector3(1.02f, 0.32f, 0.96f);
            janela.GetComponent<Renderer>().material = matVidro;
            vagoes[i] = vagao.transform;
        }
        // trilho elevado retangular ao redor do centro
        var matTrilho = new Material(Shader.Find("Standard"))
        { color = new Color(0.35f, 0.36f, 0.38f) };
        CriarTrilho(new Vector3(0, 8f, -120f), new Vector3(190f, 0.4f, 3f), matTrilho);
        CriarTrilho(new Vector3(0, 8f, 120f), new Vector3(190f, 0.4f, 3f), matTrilho);
        CriarTrilho(new Vector3(-95f, 8f, 0), new Vector3(3f, 0.4f, 243f), matTrilho);
        CriarTrilho(new Vector3(95f, 8f, 0), new Vector3(3f, 0.4f, 243f), matTrilho);
    }

    void CriarTrilho(Vector3 pos, Vector3 escala, Material mat)
    {
        var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
        t.name = "TrilhoElevado";
        t.transform.position = pos;
        t.transform.localScale = escala;
        t.GetComponent<Renderer>().material = mat;
    }

    Vector3 PontoNoTrilho(float p)
    {
        // retangulo x[-95,95] z[-120,120] a 8m de altura
        float perimetro = 2f * (190f + 240f);
        float d = (p % 1f) * perimetro;
        if (d < 190f) return new Vector3(-95f + d, 9.8f, -120f);
        d -= 190f;
        if (d < 240f) return new Vector3(95f, 9.8f, -120f + d);
        d -= 240f;
        if (d < 190f) return new Vector3(95f - d, 9.8f, 120f);
        d -= 190f;
        return new Vector3(-95f, 9.8f, 120f - d);
    }

    void Update()
    {
        progresso += Time.deltaTime * 0.008f;
        for (int i = 0; i < vagoes.Length; i++)
        {
            float p = progresso - i * 0.018f;
            var pos = PontoNoTrilho(p);
            var frente = PontoNoTrilho(p + 0.004f);
            vagoes[i].position = pos;
            vagoes[i].LookAt(new Vector3(frente.x, pos.y, frente.z));
        }
        estacaoAtual = Estacoes[
            Mathf.FloorToInt((progresso % 1f) * Estacoes.Length) % Estacoes.Length];
    }
}

public class Helicoptero : MonoBehaviour
{
    Transform rotor;
    void Start()
    {
        var corpo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        corpo.name = "HelicopteroAguia";
        corpo.transform.position = new Vector3(72f, 1.6f, -128f);
        corpo.transform.rotation = Quaternion.Euler(90f, 0, 0);
        corpo.transform.localScale = new Vector3(2.2f, 3.4f, 2.2f);
        corpo.GetComponent<Renderer>().material =
            new Material(Shader.Find("Standard"))
            { color = new Color(0.12f, 0.25f, 0.6f) };
        rotor = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        rotor.name = "RotorHelicoptero";
        rotor.SetParent(corpo.transform, false);
        rotor.localPosition = new Vector3(0f, 0.55f, 0.35f);
        rotor.localScale = new Vector3(4.5f, 0.04f, 0.28f);
        var cauda = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cauda.transform.SetParent(corpo.transform, false);
        cauda.transform.localPosition = new Vector3(0f, 0.35f, -0.85f);
        cauda.transform.localScale = new Vector3(0.18f, 0.18f, 0.9f);
        var luz = new GameObject("HolofoteAguia").AddComponent<Light>();
        luz.type = LightType.Spot;
        luz.transform.SetParent(corpo.transform, false);
        luz.transform.localPosition = new Vector3(0f, -0.4f, 0.3f);
        luz.transform.rotation = Quaternion.Euler(90f, 0, 0);
        luz.intensity = 0f;
        luz.range = 45f;
    }
    void Update()
    {
        if (rotor != null) rotor.Rotate(0f, 900f * Time.deltaTime, 0f);
    }
}

public class ClimaTempo : MonoBehaviour
{
    public float hora = 10f; // 0-24, ciclo completo em ~12 min reais
    public string clima = "Ensolarado";
    Light sol;
    void Start()
    {
        sol = FindFirstObjectByType<Light>();
    }
    void Update()
    {
        hora = (hora + Time.deltaTime * 24f / 720f) % 24f;
        if (sol == null) sol = FindFirstObjectByType<Light>();
        if (sol != null && sol.type == LightType.Directional)
        {
            float angulo = (hora / 24f) * 360f - 90f;
            sol.transform.rotation = Quaternion.Euler(angulo, 35f, 0f);
            float dia = Mathf.Clamp01(Mathf.Sin((hora - 6f) / 12f * Mathf.PI));
            sol.intensity = 0.12f + dia * 1.05f;
            sol.color = Color.Lerp(new Color(1f, 0.55f, 0.3f),
                Color.white, dia);
            RenderSettings.ambientIntensity = 0.25f + dia * 0.75f;
        }
    }
    public string Relogio =>
        Mathf.FloorToInt(hora).ToString("00") + ":" +
        Mathf.FloorToInt((hora % 1f) * 60f).ToString("00");
}
