using System.Collections.Generic;
using UnityEngine;

// Audio do jogo: clips proprios sintetizados em Resources/Sons
// (sem licenca de terceiros). Volume salvo no CONFIG.
public class Sons : MonoBehaviour
{
    readonly Dictionary<string, AudioClip> cache =
        new Dictionary<string, AudioClip>();
    AudioSource fonte;
    AudioSource ambiente;

    void Start()
    {
        fonte = gameObject.AddComponent<AudioSource>();
        ambiente = gameObject.AddComponent<AudioSource>();
        ambiente.clip = Clip("ambiente_cidade");
        ambiente.loop = true;
        ambiente.volume = 0.16f * Volume();
        if (ambiente.clip != null) ambiente.Play();
    }

    public float Volume() => PlayerPrefs.GetFloat("cfg_volume", 0.8f);

    AudioClip Clip(string nome)
    {
        if (!cache.TryGetValue(nome, out var clip))
        {
            clip = Resources.Load<AudioClip>("Sons/" + nome);
            cache[nome] = clip;
        }
        return clip;
    }

    public void Tocar(string nome, float volume = 1f)
    {
        var clip = Clip(nome);
        if (clip != null && fonte != null)
            fonte.PlayOneShot(clip, volume * Volume());
    }

    public void Tocar3D(string nome, Vector3 pos, float volume = 1f)
    {
        var clip = Clip(nome);
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, pos, volume * Volume());
    }
}

// Som do carro: perfil por modelo (pitch/faixa diferente por carro),
// motor 3D loop com pitch por velocidade+acelerador, buzina H/botao.
public class SomCarro : MonoBehaviour
{
    public string perfil = "motor_popular";
    public bool motorLigado;
    AudioSource motor;
    public static string PerfilParaModelo(string modelo)
    {
        modelo = (modelo ?? "").ToLowerInvariant();
        if (modelo.Contains("kombi")) return "motor_kombi";
        if (modelo.Contains("viatura") || modelo.Contains("policia"))
            return "motor_viatura";
        if (modelo.Contains("gol") && modelo.Contains("gt"))
            return "motor_esportivo";
        if (modelo.Contains("uno") || modelo.Contains("celta"))
            return "motor_popular";
        if (modelo.Contains("chevette")) return "motor_hatch";
        if (modelo.Contains("moto")) return "motor_moto";
        if (modelo.Contains("toro") || modelo.Contains("pickup"))
            return "motor_diesel";
        return "motor_hatch";
    }

    void Start()
    {
        motor = gameObject.AddComponent<AudioSource>();
        motor.clip = Resources.Load<AudioClip>("Sons/" + perfil);
        motor.loop = true;
        motor.spatialBlend = 1f;
        motor.minDistance = 4f;
        motor.maxDistance = 60f;
        motor.volume = 0.5f;
    }

    public void Ligar(bool ligar)
    {
        motorLigado = ligar;
        if (motor == null) return;
        if (ligar && !motor.isPlaying) motor.Play();
        if (!ligar) motor.Stop();
    }

    public void Atualizar(float velocidadeKmh, float acelerador)
    {
        if (motor == null || !motorLigado) return;
        float intensidade = Mathf.Clamp01(
            Mathf.Abs(velocidadeKmh) / 140f * 0.7f +
            Mathf.Abs(acelerador) * 0.5f);
        motor.pitch = Mathf.Lerp(0.85f, 2.4f, intensidade);
    }
}
