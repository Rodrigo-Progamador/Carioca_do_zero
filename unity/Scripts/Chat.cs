using System.Collections.Generic;
using UnityEngine;

// Chat RP texto: T/botao abre, Enter envia. Proximidade 25m padrao,
// /g global, /me acao, /do ambiente, /190 policia, /192 SAMU, /ajuda.
// Anti-spam: 120 chars, 1 msg/1.5s. Historico some sozinho.
public class Chat : MonoBehaviour
{
    public struct Mensagem
    {
        public string texto;
        public Color cor;
        public float ate;
    }
    public List<Mensagem> historico = new List<Mensagem>();
    public bool aberto;
    public string digitando = "";
    public string meuNick = "Cria RJ";
    float ultimoEnvio;

    public void Receber(string nick, string texto, Color cor)
    {
        historico.Add(new Mensagem
        {
            texto = nick + ": " + texto,
            cor = cor,
            ate = Time.time + 12f
        });
        if (historico.Count > 8) historico.RemoveAt(0);
    }

    public string Enviar()
    {
        string msg = (digitando ?? "").Trim();
        digitando = "";
        aberto = false;
        if (msg.Length == 0) return null;
        if (msg.Length > 120) msg = msg.Substring(0, 120);
        if (Time.time - ultimoEnvio < 1.5f)
        {
            Receber("Sistema", "Calma! Aguarde para enviar outra mensagem.",
                Color.yellow);
            return null;
        }
        ultimoEnvio = Time.time;
        if (msg == "/ajuda")
        {
            Receber("Sistema",
                "Comandos: /g global · /me ação · /do ambiente · " +
                "/190 polícia · /192 SAMU · sem comando = perto (25m)",
                new Color(0.6f, 0.9f, 1f));
            return null;
        }
        if (msg.StartsWith("/me "))
        {
            Receber("* " + meuNick, msg.Substring(4), new Color(0.8f, 0.55f, 1f));
            return msg;
        }
        if (msg.StartsWith("/do "))
        {
            Receber("Ambiente", msg.Substring(4), new Color(0.55f, 0.85f, 0.6f));
            return msg;
        }
        if (msg.StartsWith("/190") || msg.StartsWith("/192"))
        {
            Receber(meuNick + " → " + msg.Substring(1, 3),
                msg.Length > 4 ? msg.Substring(4).Trim() : "preciso de ajuda!",
                new Color(1f, 0.6f, 0.4f));
            return msg;
        }
        if (msg.StartsWith("/g "))
        {
            Receber("[Global] " + meuNick, msg.Substring(3), Color.white);
            return msg;
        }
        Receber(meuNick, msg, new Color(0.92f, 0.95f, 1f));
        return msg;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.T) && !aberto) aberto = true;
        historico.RemoveAll(m => Time.time > m.ate);
    }
}
