using UnityEngine;

// v0.7: personagem jogável a pé (cria RJ). Joystick analógico (entrada
// vem do Jogo), câmera orbitando, correr/pular/soco/dança. Animações
// legacy walk/run do GLB; idle/soco/dança procedurais sobre os ossos.
public class Jogador : MonoBehaviour
{
    public Vector2 entrada;       // joystick: x = lado, y = frente
    public float camYaw;          // direção da câmera (graus)
    public bool correr;
    public bool ativo;            // false no menu / dentro do carro
    public float dtTeste = -1f;   // só p/ teste headless (deltaTime=0 no editor)

    CharacterController cc;
    Animation anim;
    float velY;
    float socoAte, dancaAte;
    int combo;
    Transform bracoDir, antebracoDir, bracoEsq, quadril;
    Quaternion rotBracoDir, rotAnteDir, rotBracoEsq;
    Vector3 posQuadril;
    string clipAtual = "";

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cc == null) cc = gameObject.AddComponent<CharacterController>();
        cc.height = 1.75f; cc.radius = 0.35f;
        cc.center = new Vector3(0, 0.9f, 0);
        cc.stepOffset = 0.45f; cc.slopeLimit = 50f;
        anim = GetComponentInChildren<Animation>();
        if (anim != null)
            foreach (AnimationState st in anim) st.wrapMode = WrapMode.Loop;
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "RightArm") bracoDir = t;
            else if (t.name == "RightForeArm") antebracoDir = t;
            else if (t.name == "LeftArm") bracoEsq = t;
            else if (t.name == "Hips") quadril = t;
        }
        if (bracoDir) rotBracoDir = bracoDir.localRotation;
        if (antebracoDir) rotAnteDir = antebracoDir.localRotation;
        if (bracoEsq) rotBracoEsq = bracoEsq.localRotation;
        if (quadril) posQuadril = quadril.localPosition;
    }

    public void Pular()
    {
        if (ativo && cc != null && cc.isGrounded) velY = 5.6f;
    }

    public void Soco()
    {
        if (!ativo) return;
        combo = (combo + 1) % 3;
        socoAte = Time.time + 0.38f;
        dancaAte = 0f;
    }

    public void Dancar()
    {
        if (!ativo) return;
        dancaAte = Time.time + 3.2f;
        socoAte = 0f;
    }

    public bool Dancando => Time.time < dancaAte;
    public bool Socando => Time.time < socoAte;

    void TocarClip(string nome, float velocidade)
    {
        if (anim == null || anim.GetClip(nome) == null) return;
        if (clipAtual != nome)
        {
            anim.CrossFade(nome, 0.18f);
            clipAtual = nome;
        }
        anim[nome].speed = velocidade;
    }

    void Update()
    {
        if (!ativo || cc == null || !cc.enabled) return;
        float dt = dtTeste > 0f ? dtTeste : Time.deltaTime;
        bool dancando = Dancando;
        Vector2 e = dancando ? Vector2.zero : entrada;
        float mag = Mathf.Clamp01(e.magnitude);
        bool correndo = correr && mag > 0.55f;
        float velocidade = correndo ? 6.8f : 3.4f;

        Vector3 dir = Vector3.zero;
        if (mag > 0.12f)
        {
            float ang = camYaw + Mathf.Atan2(e.x, e.y) * Mathf.Rad2Deg;
            dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
            var alvo = Quaternion.Euler(0, ang, 0);
            transform.rotation = Quaternion.Slerp(transform.rotation, alvo,
                dt * 12f);
        }
        if (cc.isGrounded && velY < 0f) velY = -2f;
        velY -= 16f * dt;
        Vector3 movimento = dir * (velocidade * mag) + Vector3.up * velY;
        cc.Move(movimento * dt);

        // limites do mundo a pé (mesmas paredes do carro, reforço)
        var p = transform.position;
        p.x = Mathf.Clamp(p.x, -Jogo.LimX + 1f, Jogo.LimX - 1f);
        p.z = Mathf.Clamp(p.z, Jogo.LimZMin + 1f, Jogo.LimZMax - 1f);
        if (p.y < -3f) { p.y = 1f; velY = 0f; }
        transform.position = p;

        if (!cc.isGrounded)
            TocarClip("run", 0.35f); // pose no ar
        else if (dancando || mag <= 0.12f)
        {
            // idle: walk parado no começo do ciclo (sem T-pose)
            TocarClip("walk", 0f);
            if (anim != null && anim["walk"] != null) anim["walk"].time = 0.05f;
        }
        else if (correndo)
            TocarClip("run", 1f);
        else
            TocarClip("walk", 0.7f + mag * 0.6f);
    }

    // soco/dança por cima da animação (ossos dos braços/quadril)
    void LateUpdate()
    {
        if (!ativo) return;
        if (Socando && bracoDir != null)
        {
            float t = 1f - (socoAte - Time.time) / 0.38f;
            float golpe = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            float lado = combo == 1 ? -1f : 1f;
            bracoDir.localRotation = rotBracoDir *
                Quaternion.Euler(-95f * golpe, 18f * golpe * lado, 0f);
            if (antebracoDir != null)
                antebracoDir.localRotation = rotAnteDir *
                    Quaternion.Euler(-25f * (1f - golpe), 0f, 0f);
            transform.rotation *= Quaternion.Euler(0, 14f * golpe * lado * Time.deltaTime * 8f, 0);
        }
        else if (Dancando)
        {
            float t = Time.time * 6f;
            if (bracoDir != null)
                bracoDir.localRotation = rotBracoDir *
                    Quaternion.Euler(-150f + Mathf.Sin(t) * 35f, 0f, 25f);
            if (bracoEsq != null)
                bracoEsq.localRotation = rotBracoEsq *
                    Quaternion.Euler(-150f + Mathf.Cos(t) * 35f, 0f, -25f);
            if (quadril != null)
                quadril.localPosition = posQuadril +
                    Vector3.up * (Mathf.Abs(Mathf.Sin(t)) * 0.09f);
            transform.rotation *= Quaternion.Euler(0, 55f * Time.deltaTime, 0);
        }
        else if (quadril != null)
            quadril.localPosition = posQuadril;
    }

    public void Teleportar(Vector3 pos, float rotY)
    {
        bool estava = cc != null && cc.enabled;
        if (cc != null) cc.enabled = false;
        transform.position = pos;
        transform.rotation = Quaternion.Euler(0, rotY, 0);
        velY = 0f;
        if (cc != null) cc.enabled = estava;
    }
}
