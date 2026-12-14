using System;
using UnityEngine;

// Camadas de monitoramento: desempenho (FPS -> preset), anti-cheat
// leve (velocidade/teleporte/spam) e status. Avisos em portugues.
public class MonitorIA : MonoBehaviour
{
    public string aviso = "";
    public float fpsAtual = 60f;
    public Action<int> AjustarPreset; // 0 baixo 1 medio 2 alto
    public Func<Vector3> PegarPosicao;
    public Func<bool> EstaNoCarro;
    float acumulado;
    int quadros;
    float relogio;
    Vector3 ultimaPos;
    bool temUltima;
    int ocorrencias;

    void Update()
    {
        acumulado += Time.unscaledDeltaTime;
        quadros++;
        relogio += Time.unscaledDeltaTime;
        if (relogio >= 2f)
        {
            fpsAtual = quadros / Mathf.Max(0.001f, acumulado);
            acumulado = 0f; quadros = 0; relogio = 0f;
            int preset = PlayerPrefs.GetInt("cfg_preset", 1);
            if (fpsAtual < 24f && preset > 0)
            {
                AjustarPreset?.Invoke(preset - 1);
                aviso = "IA de desempenho: FPS baixo (" +
                        Mathf.RoundToInt(fpsAtual) +
                        ") — baixei a qualidade para rodar liso.";
            }
            else if (fpsAtual > 55f)
                aviso = "";
            // anti-cheat: teleporte/velocidade impossivel a pe
            if (PegarPosicao != null && EstaNoCarro != null && !EstaNoCarro())
            {
                var pos = PegarPosicao();
                if (temUltima)
                {
                    float dist = Vector3.Distance(pos, ultimaPos);
                    if (dist > 60f)
                    {
                        ocorrencias++;
                        aviso = "IA moderadora: movimento impossível detectado " +
                                "(ocorrência " + ocorrencias + " registrada).";
                    }
                }
                ultimaPos = pos; temUltima = true;
            }
        }
    }
}
