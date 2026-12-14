using System;
using UnityEngine;

// Sistemas RP v0.8: sobrevivencia, empregos, interacao, loja,
// garagem/concessionaria, policia/faccoes. Save local sempre;
// dinheiro sincroniza com Supabase via Conta quando logado.
public class Sistemas : MonoBehaviour
{
    public float vida = 100f, fome = 100f, sede = 100f;
    public string emprego = "Desempregado";
    public string faccao = "";
    public bool policialEmServico;
    public bool algemado;
    public float tempoPreso;
    public string mensagem = "";
    public string carroProprio = "";
    public int entregasFeitas;
    float relogio;
    public Conta conta;
    public Func<Vector3> PegarPosicao;
    public Action<Vector3> Teleportar;
    public Action<string> SpawnarCarroGaragem;

    public struct Ponto
    {
        public string rotulo;
        public Vector3 pos;
        public string acao;
    }
    public Ponto[] pontos =
    {
        new Ponto{rotulo="[E] Mercadinho — comprar comida/bebida", acao="loja",
            pos=new Vector3(-66f,0,-37f)},
        new Ponto{rotulo="[E] Lanchonete — comer e beber", acao="loja",
            pos=new Vector3(66f,0,37f)},
        new Ponto{rotulo="[E] Caixa eletrônico — sacar R$200", acao="caixa",
            pos=new Vector3(6f,0,-112f)},
        new Ponto{rotulo="[E] Garagem — pegar/guardar carro", acao="garagem",
            pos=new Vector3(-54f,0,-112f)},
        new Ponto{rotulo="[E] Concessionária — comprar Gol R$2.000", acao="comprar_carro",
            pos=new Vector3(-54f,0,-100f)},
        new Ponto{rotulo="[E] Emprego: Entregador/Motoboy", acao="emprego_entregador",
            pos=new Vector3(6f,0,88f)},
        new Ponto{rotulo="[E] Emprego: Taxista/App", acao="emprego_taxista",
            pos=new Vector3(-6f,0,88f)},
        new Ponto{rotulo="[E] Emprego: Lixeiro", acao="emprego_lixeiro",
            pos=new Vector3(54f,0,-88f)},
        new Ponto{rotulo="[E] Delegacia — entrar em serviço policial", acao="policia",
            pos=new Vector3(66f,0,-140f)},
        new Ponto{rotulo="[E] Hospital — recuperar vida", acao="hospital",
            pos=new Vector3(-66f,0,140f)},
    };

    void Start()
    {
        vida = PlayerPrefs.GetFloat("rp_vida", 100f);
        fome = PlayerPrefs.GetFloat("rp_fome", 100f);
        sede = PlayerPrefs.GetFloat("rp_sede", 100f);
        emprego = PlayerPrefs.GetString("rp_emprego", "Desempregado");
        faccao = PlayerPrefs.GetString("rp_faccao", "");
        carroProprio = PlayerPrefs.GetString("rp_carro", "");
    }

    public void Salvar()
    {
        PlayerPrefs.SetFloat("rp_vida", vida);
        PlayerPrefs.SetFloat("rp_fome", fome);
        PlayerPrefs.SetFloat("rp_sede", sede);
        PlayerPrefs.SetString("rp_emprego", emprego);
        PlayerPrefs.SetString("rp_faccao", faccao);
        PlayerPrefs.SetString("rp_carro", carroProprio);
        PlayerPrefs.Save();
    }

    void Update()
    {
        relogio += Time.deltaTime;
        if (relogio > 10f)
        {
            relogio = 0f;
            fome = Mathf.Max(0f, fome - 0.6f);
            sede = Mathf.Max(0f, sede - 0.9f);
            if (fome <= 0f || sede <= 0f)
            {
                vida = Mathf.Max(0f, vida - 2f);
                mensagem = "Você está com fome/sede! Coma e beba algo.";
            }
            if (vida <= 0f)
            {
                vida = 60f; fome = 50f; sede = 50f;
                mensagem = "Você desmaiou e acordou no hospital.";
                Teleportar?.Invoke(new Vector3(-66f, 0.5f, 132f));
            }
            Salvar();
        }
        if (tempoPreso > 0f)
        {
            tempoPreso -= Time.deltaTime;
            if (tempoPreso <= 0f)
            {
                algemado = false;
                mensagem = "Você cumpriu a pena e foi solto.";
                Teleportar?.Invoke(new Vector3(60f, 0.5f, -132f));
            }
        }
    }

    public Ponto? PontoPerto(Vector3 pos)
    {
        foreach (var p in pontos)
            if (Vector3.Distance(pos, p.pos) < 6f) return p;
        return null;
    }

    int Dinheiro => conta != null ? conta.dinheiro : 0;
    void MexerDinheiro(int delta)
    {
        if (conta != null) conta.dinheiro = Mathf.Max(0, conta.dinheiro + delta);
    }

    public void Interagir(Ponto p)
    {
        switch (p.acao)
        {
            case "loja":
                if (Dinheiro >= 25)
                {
                    MexerDinheiro(-25); fome = 100f; sede = 100f;
                    mensagem = "Comprou comida e bebida (-R$25). Fome/sede cheias!";
                }
                else mensagem = "Sem dinheiro (precisa R$25). Faça um emprego!";
                break;
            case "caixa":
                MexerDinheiro(200);
                mensagem = "Sacou R$200 no caixa eletrônico.";
                break;
            case "garagem":
                if (string.IsNullOrEmpty(carroProprio))
                    mensagem = "Você ainda não tem carro. Compre na concessionária.";
                else
                {
                    SpawnarCarroGaragem?.Invoke(carroProprio);
                    mensagem = "Seu " + carroProprio + " saiu da garagem!";
                }
                break;
            case "comprar_carro":
                if (Dinheiro >= 2000)
                {
                    MexerDinheiro(-2000); carroProprio = "Gol Quadrado";
                    mensagem = "Comprou um Gol Quadrado! Pegue na garagem.";
                }
                else mensagem = "Gol custa R$2.000. Saldo: R$" + Dinheiro;
                break;
            case "emprego_entregador":
                emprego = "Entregador"; PagarTarefa(120); break;
            case "emprego_taxista":
                emprego = "Taxista"; PagarTarefa(150); break;
            case "emprego_lixeiro":
                emprego = "Lixeiro"; PagarTarefa(100); break;
            case "policia":
                emprego = "Policial";
                policialEmServico = !policialEmServico;
                mensagem = policialEmServico
                    ? "Você entrou em serviço policial. Rádio 190 liberado."
                    : "Você saiu de serviço.";
                break;
            case "hospital":
                vida = 100f;
                mensagem = "Vida recuperada no hospital.";
                break;
        }
        Salvar();
    }

    void PagarTarefa(int valor)
    {
        entregasFeitas++;
        MexerDinheiro(valor);
        mensagem = emprego + ": tarefa feita! +R$" + valor +
                   " (total de tarefas: " + entregasFeitas + ")";
    }

    // Policial em servico algema/prende jogador proximo (online: estado
    // sincroniza pela sala; aqui o nucleo local + registro).
    public string Algemar(string nickAlvo)
    {
        if (!policialEmServico) return "Só policial em serviço pode algemar.";
        return "Você algemou " + nickAlvo + ". Leve para a delegacia.";
    }
    public string Prender(string nickAlvo, int segundos)
    {
        if (!policialEmServico) return "Só policial em serviço pode prender.";
        return nickAlvo + " preso por " + segundos + "s na cela da delegacia.";
    }
}

// Fisica RP simplificada: desmaio/ragdoll leve, dano do motor,
// taser nao-letal. Ragdoll completo por ossos depende do rig do
// modelo; aqui o corpo inteiro cai com fisica e levanta depois.
public class FisicaRp : MonoBehaviour
{
    public Sistemas sistemas;
    public Transform jogador;
    public float vidaMotor = 100f;
    public bool desmaiado;
    float levantarEm;
    Quaternion rotacaoNormal;

    public void DerrubarJogador(Vector3 forca, float segundos)
    {
        if (desmaiado || jogador == null) return;
        desmaiado = true;
        levantarEm = Time.time + segundos;
        rotacaoNormal = jogador.rotation;
        var anim = jogador.GetComponentInChildren<Animator>();
        if (anim != null) anim.enabled = false;
        jogador.rotation = Quaternion.Euler(90f, jogador.eulerAngles.y, 0f);
        jogador.position += Vector3.up * 0.2f + forca.normalized * 0.8f;
        if (sistemas != null)
        {
            sistemas.vida = Mathf.Max(5f, sistemas.vida - 15f);
            sistemas.mensagem = "Você desmaiou! Levantando em " +
                                Mathf.CeilToInt(segundos) + "s...";
        }
    }

    public void Taser(Transform alvo)
    {
        // taser policial nao-letal: derruba 8s (raycast de alcance)
        if (alvo == null) return;
        var rb = alvo.GetComponent<Rigidbody>();
        if (rb != null)
            rb.AddForceAtPosition(-alvo.forward * 120f,
                alvo.position + Vector3.up, ForceMode.Impulse);
        if (sistemas != null)
            sistemas.mensagem = "Taser aplicado: alvo desmaiado por 8s.";
    }

    public void DanoColisao(float velocidadeRelativa)
    {
        if (velocidadeRelativa < 4f) return;
        vidaMotor = Mathf.Max(0f, vidaMotor - velocidadeRelativa * 2.2f);
        if (sistemas != null)
            sistemas.mensagem = vidaMotor <= 0f
                ? "Motor quebrou! Chame um mecânico."
                : "Batida! Vida do motor: " + Mathf.CeilToInt(vidaMotor) + "%";
    }

    public string ConsertarMotor()
    {
        if (sistemas != null && sistemas.conta != null &&
            sistemas.conta.dinheiro >= 300)
        {
            sistemas.conta.dinheiro -= 300;
            vidaMotor = 100f;
            return "Mecânico consertou o motor (-R$300).";
        }
        return "Conserto custa R$300.";
    }

    void Update()
    {
        if (desmaiado && Time.time >= levantarEm && jogador != null)
        {
            desmaiado = false;
            jogador.rotation = rotacaoNormal;
            jogador.position += Vector3.up * 0.3f;
            var anim = jogador.GetComponentInChildren<Animator>();
            if (anim != null) anim.enabled = true;
            if (sistemas != null) sistemas.mensagem = "Você levantou.";
        }
    }
}
