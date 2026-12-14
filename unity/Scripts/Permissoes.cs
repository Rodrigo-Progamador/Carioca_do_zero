using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

// Permissoes Android pedidas com explicacao, so quando fazem sentido.
// Recusar nunca trava: segue offline/sem voz.
public class Permissoes : MonoBehaviour
{
    public string pendente = ""; // mic | notificacao | armazenamento
    public string status = "";

    public bool TemMicrofone
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
            return true;
#endif
        }
    }

    public void PedirMicrofone()
    {
        if (TemMicrofone) return;
        pendente = "mic";
    }

    public void ConfirmarPedido()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (pendente == "mic")
            Permission.RequestUserPermission(Permission.Microphone);
        else if (pendente == "notificacao" &&
                 AndroidVersion() >= 33)
            Permission.RequestUserPermission("android.permission.POST_NOTIFICATIONS");
#endif
        status = "Permissão pedida: " + pendente;
        pendente = "";
    }

    public void RecusarPedido()
    {
        status = "Permissão recusada (" + pendente + ") — segue sem ela.";
        pendente = "";
    }

    static int AndroidVersion()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using (var v = new AndroidJavaClass("android.os.Build$VERSION"))
            return v.GetStatic<int>("SDK_INT");
#else
        return 0;
#endif
    }

    public string TextoExplicacao =>
        pendente == "mic"
            ? "O microfone é usado só para o chat de voz por proximidade " +
              "e rádio online. Sem ele, você joga normal, só não fala."
            : pendente == "notificacao"
            ? "Notificações avisam de atualizações e chamados. " +
              "Sem elas, o jogo funciona igual."
            : "";
}
