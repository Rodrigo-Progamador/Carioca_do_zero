using UnityEngine;

// Pedestre/NPC animado andando de um lado pro outro (eixo Z na calcada,
// eixo X na praca). Animator do GLB (glTFast) com clip em loop; fallback
// legacy Animation se existir.
public class Pedestre : MonoBehaviour
{
    public float zMin = -72f, zMax = -44f, velocidade = 1.5f;
    public bool moverEmX;
    public float min = -50f, max = -22f;
    int sentido = 1;

    void Start()
    {
        var animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.speed = 0.85f + velocidade * 0.18f;
        var anim = GetComponentInChildren<Animation>();
        if (anim != null)
        {
            string clip = null;
            foreach (AnimationState st in anim) { clip = st.name; break; }
            if (clip != null)
            {
                anim[clip].wrapMode = WrapMode.Loop;
                anim.Play(clip);
            }
        }
    }

    void Update()
    {
        var p = transform.position;
        if (moverEmX)
        {
            p.x += sentido * velocidade * Time.deltaTime;
            if (p.x > max) { p.x = max; sentido = -1; }
            if (p.x < min) { p.x = min; sentido = 1; }
            transform.position = p;
            var alvoX = Quaternion.Euler(0f, sentido > 0 ? 90f : -90f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, alvoX, Time.deltaTime * 5f);
        }
        else
        {
            p.z += sentido * velocidade * Time.deltaTime;
            if (p.z > zMax) { p.z = zMax; sentido = -1; }
            if (p.z < zMin) { p.z = zMin; sentido = 1; }
            transform.position = p;
            var alvo = Quaternion.Euler(0f, sentido > 0 ? 0f : 180f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, alvo, Time.deltaTime * 5f);
        }
    }
}
