using System;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

// Voz Vivox por proximidade + push-to-talk + alcance + radio.
// Canal posicional unico da sala; alcance ajusta Channel3DProperties
// (Sussurrar 5m / Normal 25m / Gritar 60m). Radio = canal de grupo por
// frequencia (190 policia). So online e logado (regra do Rodrigo).
// Se o Vivox/Services nao estiver habilitado no dashboard, a UI funciona
// e o status explica o passo que falta, sem travar o jogo.
public class Voz : MonoBehaviour
{
    public string status = "Voz: aguardando entrar online logado";
    public bool falando;
    public bool segurandoMic;
    public bool segurandoRadio;
    public bool vozAberta;
    public int alcance = 1; // 0 sussurrar 1 normal 2 gritar
    public string frequenciaRadio = "";
    public Func<Vector3> PegarPosicao;
    public Func<Transform> PegarTransform;
    float proximaPosicao;
    object vivox; // VivoxService.Instance via reflexao (API varia por versao)
    bool vivoxPronto;
    string canalAtual = "";

    public string TextoAlcance =>
        alcance == 0 ? "Voz: Sussurrar (5m)" :
        alcance == 2 ? "Voz: Gritar (60m)" : "Voz: Normal (25m)";
    float DistanciaAudivel => alcance == 0 ? 5f : alcance == 2 ? 60f : 25f;

    void Start()
    {
        alcance = PlayerPrefs.GetInt("cfg_voz_alcance", 1);
        vozAberta = PlayerPrefs.GetInt("cfg_voz_aberta", 0) == 1;
        frequenciaRadio = PlayerPrefs.GetString("cfg_radio_freq", "");
    }

    public void AlternarAlcance()
    {
        alcance = (alcance + 1) % 3;
        PlayerPrefs.SetInt("cfg_voz_alcance", alcance);
        PlayerPrefs.Save();
        if (vivoxPronto && !string.IsNullOrEmpty(canalAtual))
            _ = EntrarCanalPosicional(canalAtual); // rejoin c/ novas propriedades
    }

    public async Task<bool> Iniciar(string canalSala, string nick)
    {
        canalAtual = "CidadeRP_" + canalSala;
        try
        {
            var tipo = Type.GetType("Unity.Services.Vivox.VivoxService, Unity.Services.Vivox");
            if (tipo == null)
            {
                status = "Voz: pacote Vivox não carregou — UI pronta, " +
                         "habilite o Vivox no Unity Cloud";
                return false;
            }
            vivox = tipo.GetProperty("Instance",
                BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            if (vivox == null) throw new Exception("sem instancia");
            await ChamarAsync(vivox, "InitializeAsync");
            // login anonimo interno dos Services (nao libera online sem conta)
            var loginOptions = CriarLoginOptions(nick);
            await ChamarAsync(vivox, "LoginAsync", loginOptions);
            await EntrarCanalPosicional(canalAtual);
            vivoxPronto = true;
            MutarMic(!vozAberta);
            status = "Voz: conectado no canal da sala ✓ " + TextoAlcance;
            return true;
        }
        catch (Exception e)
        {
            status = "Voz: Vivox não ativou (" + e.GetType().Name +
                     ") — confira Vivox/Relay no Unity Cloud do projeto";
            return false;
        }
    }

    object CriarLoginOptions(string nick)
    {
        var tipo = Type.GetType("Unity.Services.Vivox.LoginOptions, Unity.Services.Vivox");
        if (tipo == null) return null;
        var op = Activator.CreateInstance(tipo);
        tipo.GetProperty("DisplayName")?.SetValue(op, nick);
        return op;
    }

    async Task EntrarCanalPosicional(string canal)
    {
        var tipoProps = Type.GetType(
            "Unity.Services.Vivox.Channel3DProperties, Unity.Services.Vivox");
        var tipoCap = Type.GetType(
            "Unity.Services.Vivox.ChatCapability, Unity.Services.Vivox");
        object props = null;
        if (tipoProps != null)
        {
            // (audibleDistance, conversationalDistance, audioFadeIntensityByDistance, audioFadeModel)
            try
            {
                var tipoFade = Type.GetType(
                    "Unity.Services.Vivox.AudioFadeModel, Unity.Services.Vivox");
                object fade = tipoFade != null
                    ? Enum.Parse(tipoFade, "InverseByDistance") : null;
                props = Activator.CreateInstance(tipoProps,
                    (int)DistanciaAudivel, 2, 1f, fade);
            }
            catch (Exception) { props = Activator.CreateInstance(tipoProps); }
        }
        object cap = tipoCap != null ? Enum.Parse(tipoCap, "AudioOnly") : null;
        await ChamarAsync(vivox, "JoinPositionalChannelAsync", canal, cap, props);
    }

    public async void EntrarRadio(string frequencia)
    {
        frequenciaRadio = (frequencia ?? "").Trim();
        PlayerPrefs.SetString("cfg_radio_freq", frequenciaRadio);
        PlayerPrefs.Save();
        if (!vivoxPronto || string.IsNullOrEmpty(frequenciaRadio)) return;
        try
        {
            var tipoCap = Type.GetType(
                "Unity.Services.Vivox.ChatCapability, Unity.Services.Vivox");
            object cap = tipoCap != null ? Enum.Parse(tipoCap, "AudioOnly") : null;
            await ChamarAsync(vivox, "JoinGroupChannelAsync",
                "Radio_" + frequenciaRadio, cap);
            status = "Rádio: frequência " + frequenciaRadio + " ✓";
        }
        catch (Exception)
        {
            status = "Rádio: não entrou na frequência " + frequenciaRadio;
        }
    }

    void MutarMic(bool mutar)
    {
        falando = !mutar;
        if (!vivoxPronto || vivox == null) return;
        try
        {
            var metodo = vivox.GetType().GetMethod(
                mutar ? "MuteInputDevice" : "UnmuteInputDevice");
            metodo?.Invoke(vivox, null);
        }
        catch (Exception) { }
    }

    void Update()
    {
        bool querFalar = vozAberta || segurandoMic || segurandoRadio ||
                         Input.GetKey(KeyCode.V) || Input.GetKey(KeyCode.N);
        if (querFalar != falando) MutarMic(!querFalar);
        if (Input.GetKeyDown(KeyCode.Z)) AlternarAlcance();
        // posicao 3D do ouvinte/falante a cada 0.2s
        if (vivoxPronto && Time.time > proximaPosicao && PegarTransform != null)
        {
            proximaPosicao = Time.time + 0.2f;
            var t = PegarTransform();
            if (t != null)
            {
                try
                {
                    var metodo = vivox.GetType().GetMethod("Set3DPositionAsync");
                    metodo?.Invoke(vivox, new object[] { t.gameObject, canalAtual });
                }
                catch (Exception) { }
            }
        }
    }

    static async Task ChamarAsync(object alvo, string metodo, params object[] args)
    {
        var m = alvo.GetType().GetMethod(metodo);
        if (m == null) throw new MissingMethodException(metodo);
        object resultado = m.Invoke(alvo, args);
        if (resultado is Task tarefa) await tarefa;
    }

    void OnDestroy()
    {
        // limpa canal/assinaturas ao sair
        if (vivoxPronto && vivox != null)
        {
            try
            {
                vivox.GetType().GetMethod("LeaveAllChannelsAsync")
                    ?.Invoke(vivox, null);
            }
            catch (Exception) { }
        }
    }
}
