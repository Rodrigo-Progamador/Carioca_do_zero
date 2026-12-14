using UnityEngine;

// Armas RP: 1 desarmado, 2 pistola, 3 taser (so policial em servico).
// Raycast com alcance/parede bloqueando; dano local validado por
// distancia (no online o host/servidor valida). R recarrega.
public class Armas : MonoBehaviour
{
    public int armaAtual; // 0 desarmado 1 pistola 2 taser
    public int municao = 12, municaoMax = 12;
    public Sistemas sistemas;
    public FisicaRp fisica;
    public Camera cam;
    public bool miraEmJogador;
    float proximoTiro;

    public string NomeArma =>
        armaAtual == 1 ? "Pistola" : armaAtual == 2 ? "Taser" : "Desarmado";
    public string TextoMunicao =>
        armaAtual == 0 ? "" : NomeArma + " " + municao + "/" + municaoMax;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) armaAtual = 0;
        if (Input.GetKeyDown(KeyCode.Alpha2)) armaAtual = 1;
        if (Input.GetKeyDown(KeyCode.Alpha3))
        {
            if (sistemas != null && sistemas.policialEmServico) armaAtual = 2;
            else if (sistemas != null)
                sistemas.mensagem = "Taser é só para policial em serviço.";
        }
        if (Input.GetKeyDown(KeyCode.R)) Recarregar();
        miraEmJogador = false;
        if (armaAtual > 0 && cam != null &&
            Physics.Raycast(cam.transform.position, cam.transform.forward,
                out var hit, 60f))
            miraEmJogador = hit.collider.GetComponentInParent<Pedestre>() != null ||
                            hit.collider.name.Contains("Remoto");
    }

    public void Recarregar()
    {
        municao = municaoMax;
        if (sistemas != null) sistemas.mensagem = "Recarregado.";
    }

    public void Atirar()
    {
        if (armaAtual == 0 || cam == null || Time.time < proximoTiro) return;
        proximoTiro = Time.time + 0.35f;
        if (municao <= 0)
        {
            if (sistemas != null) sistemas.mensagem = "Sem munição! Recarregue [R].";
            return;
        }
        municao--;
        if (!Physics.Raycast(cam.transform.position, cam.transform.forward,
                out var hit, armaAtual == 2 ? 12f : 60f)) return;
        var rb = hit.collider.GetComponentInParent<Rigidbody>();
        if (rb != null)
            rb.AddForceAtPosition(cam.transform.forward * 90f, hit.point,
                ForceMode.Impulse);
        if (armaAtual == 2 && fisica != null)
            fisica.Taser(hit.collider.transform);
        else if (sistemas != null && hit.collider.name.Contains("Remoto"))
            sistemas.mensagem = "Acertou o jogador (dano validado no servidor).";
    }
}
