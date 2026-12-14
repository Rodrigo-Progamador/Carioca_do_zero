#if NETCODE_RELAY
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using Unity.Networking.Transport.Relay;

// Online principal (stack do Rodrigo): Netcode for GameObjects + Relay +
// Multiplayer/Lobbies. Host/join por codigo de sala via Relay.
// EXIGE projeto vinculado ao Unity Services (Project ID) com Relay/Lobby
// habilitados no dashboard. Sem isso, reporta o passo que falta e o jogo
// usa o online pela API /salas (Online.cs) como reserva.
public class RedeNetcode : MonoBehaviour
{
    public string status = "Netcode: aguardando Unity Services";
    public string codigoJoin = "";
    bool inicializado;

    public bool ServicosVinculados =>
        !string.IsNullOrEmpty(Application.cloudProjectId);

    async Task<bool> Inicializar()
    {
        if (inicializado) return true;
        if (!ServicosVinculados)
        {
            status = "Netcode: falta vincular o projeto ao Unity Services " +
                     "(Project ID + Relay/Lobby no dashboard) — usando online pela API";
            return false;
        }
        try
        {
            await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            inicializado = true;
            status = "Netcode: Unity Services conectado ✓";
            return true;
        }
        catch (System.Exception e)
        {
            status = "Netcode: Unity Services indisponível (" + e.GetType().Name +
                     ") — usando online pela API";
            return false;
        }
    }

    NetworkManager GarantirNetworkManager()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null) return nm;
        var go = new GameObject("NetworkManager");
        nm = go.AddComponent<NetworkManager>();
        var transport = go.AddComponent<UnityTransport>();
        nm.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = false,
        };
        DontDestroyOnLoad(go);
        return nm;
    }

    public async void CriarSalaRelay(int maxJogadores = 8)
    {
        if (!await Inicializar()) return;
        try
        {
            status = "Netcode: criando sala Relay...";
            Allocation alocacao = await RelayService.Instance
                .CreateAllocationAsync(maxJogadores);
            codigoJoin = await RelayService.Instance
                .GetJoinCodeAsync(alocacao.AllocationId);
            var nm = GarantirNetworkManager();
            var transport = nm.GetComponent<UnityTransport>();
            var ep = alocacao.ServerEndpoints.First(e => e.ConnectionType == "dtls");
            transport.SetHostRelayData(ep.Host, (ushort)ep.Port,
                alocacao.AllocationIdBytes, alocacao.Key,
                alocacao.ConnectionData, true);
            if (nm.StartHost())
                status = "Netcode: sala criada, código " + codigoJoin + " ✓";
            else
                status = "Netcode: StartHost falhou — usando online pela API";
        }
        catch (System.Exception e)
        {
            status = "Netcode: Relay falhou (" + e.GetType().Name +
                     ") — usando online pela API";
        }
    }

    public async void EntrarSalaRelay(string codigo)
    {
        if (!await Inicializar()) return;
        try
        {
            status = "Netcode: entrando na sala Relay...";
            JoinAllocation alocacao = await RelayService.Instance
                .JoinAllocationAsync(codigo.Trim().ToUpperInvariant());
            codigoJoin = codigo.Trim().ToUpperInvariant();
            var nm = GarantirNetworkManager();
            var transport = nm.GetComponent<UnityTransport>();
            var ep = alocacao.ServerEndpoints.First(e => e.ConnectionType == "dtls");
            transport.SetClientRelayData(ep.Host, (ushort)ep.Port,
                alocacao.AllocationIdBytes, alocacao.Key,
                alocacao.ConnectionData, alocacao.HostConnectionData, true);
            if (nm.StartClient())
                status = "Netcode: conectado na sala " + codigoJoin + " ✓";
            else
                status = "Netcode: StartClient falhou — usando online pela API";
        }
        catch (System.Exception e)
        {
            status = "Netcode: join falhou (" + e.GetType().Name +
                     ") — confira o código ou use online pela API";
        }
    }

    public void Desconectar()
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening)
            NetworkManager.Singleton.Shutdown();
        status = "Netcode: desconectado";
    }
}

#endif
