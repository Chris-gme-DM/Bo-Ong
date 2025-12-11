using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


public class OwnNetworkGameManager : NetworkBehaviour
{
    public static OwnNetworkGameManager Instance { get; private set; }

    [Header("UI")]
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private TMP_Text player1NameText;
    [SerializeField] private TMP_Text player1ReadyText;
    [SerializeField] private TMP_Text player2NameText; 
    [SerializeField] private TMP_Text player2ReadyText; 
    [SerializeField] private TMP_InputField PlayerNameField;
    [SerializeField] private Button ReadyButton;
    [SerializeField] private TMP_Text PlayerCounter;
    // SyncVars for player info
    public readonly SyncVar<string> Player1 = new();                    // Name of Player 1, stores the name of player 1
    public readonly SyncVar<string> Player2 = new();                    // Name of Player 2, stores the name of player 2
    public readonly SyncVar<bool> IsPlayer1Ready = new();               // Ready status of Player 1, checks if player 1 is ready
    public readonly SyncVar<bool> IsPlayer2Ready = new();               // Ready status of Player 2, checks if player 2 is ready
    public readonly SyncVar<int> ConnectedPlayers = new();              // Number of connected players

    [Header("Score")]
    private readonly SyncVar<int> scoreP1 = new();                      // Score of Player 1, counts up to 10
    private readonly SyncVar<int> scoreP2 = new();                      // Score of Player 2, counts up to 10

    [Header("Game")]
    private readonly SyncVar<GameState> gameState = new();              // Current game state, to synchronize the game state across clients
    public GameState CurrentState => gameState.Value;


    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        gameState.OnChange += OnStateChanged;
        scoreP1.OnChange += (oldVal, newVal, asServer) => UpdateStateText();
        scoreP2.OnChange += (oldVal, newVal, asServer) => UpdateStateText();
        Player1.OnChange += (oldVal, newVal, asServer) =>
        {
            if (player1NameText != null)
                player1NameText.text = newVal;
        };
        Player2.OnChange += (oldVal, newVal, asServer) =>
        {
            if (player2NameText != null)
                player2NameText.text = newVal;
        };
        IsPlayer1Ready.OnChange += (oldVal, newVal, asServer) =>
        {
            if (player1ReadyText != null)
                player1ReadyText.text = newVal ? "Ready" : "Not Ready";
        };
        IsPlayer2Ready.OnChange += (oldVal, newVal, asServer) =>
        {
            if (player2ReadyText != null)
                player2ReadyText.text = newVal ? "Ready" : "Not Ready";
        };
        ConnectedPlayers.OnChange += (oldVal, newVal, asServer) =>
        {
            if (PlayerCounter != null)
                PlayerCounter.text = $"Players Connected: {newVal}";
        };
    }
    public override void OnStartServer()
    {
        base.OnStartServer();
        gameState.Value = GameState.WaitingForPlayers;
        scoreP1.Value = 0;
        scoreP2.Value = 0;
        player1ReadyText.text = "Not Ready";
        player2ReadyText.text = "Not Ready";
        Debug.Log("Server started GameManager");
        UpdateConnectedPlayers();
        UpdateStateText();
    }

    #region State-Handling

    /// <summary>
    /// Diese Methode überprüft, ob das Spiel gestartet werden kann, und startet es gegebenenfalls.
    /// </summary>
    [Server]
    public void CheckAndStartGame()
    {
        if (CurrentState != GameState.WaitingForPlayers) return;        // Nur im Wartezustand prüfen
        UpdateConnectedPlayers();                                       // Verbundene Spieler aktualisieren
        var players = FindObjectsByType<OwnPlayerController>(FindObjectsSortMode.None);     // Alle Spieler finden
        if (players.Length >= 2 && players.All(p => p.IsReady))         // Mindestens 2 Spieler und alle bereit
        {
            scoreP1.Value = 0;                                          // Punktestand zurücksetzen
            scoreP2.Value = 0;
            gameState.Value = GameState.Playing;                        // Spielzustand auf "Playing" setzen
            players.ToList().ForEach( (p) => DisableNameField(p.Owner, true) ); // Namensfelder deaktivieren
            StartCoroutine(OwnBallSpawner.Instance.SpawnBall(5f));      // Ball nach 5 Sekunden spawnen
        }
    }
    // Count players and synchronize across clients
    [Server]
    public void UpdateConnectedPlayers()
    {
        ConnectedPlayers.Value = FindObjectsByType<OwnPlayerController>(FindObjectsSortMode.InstanceID).Count();
    }
    /// <summary>
    /// This method sets the player as ready and updates the UI accordingly.
    /// </summary>
    public void SetPlayerReady()
    {
        var playerIndex = FindObjectsByType<OwnPlayerController>(FindObjectsSortMode.InstanceID);
        foreach (var player in playerIndex)
        {
            if (player.IsOwner)
            {
                ReadyButton.image.color = player.IsReady ? Color.white : Color.green;      // Bereit-Button färben
                ReadyButton.GetComponentInChildren<TMP_Text>().text = player.IsReady ? "Ready?" : "Unready";    // Ändere den Text des Buttons
                player.SetReadyStateServerRpc(PlayerNameField.text); // Set the ready state on the server
            }
        }
    }
    [TargetRpc]
    public void DisableNameField(NetworkConnection con, bool isOff)
    {
        PlayerNameField.gameObject.SetActive(!isOff);
    }
    /// <summary>
    /// This method is called whenever the game state changes.
    /// </summary>
    /// <param name="oldState"></param>
    /// <param name="newState"></param>
    /// <param name="asServer"></param>
    private void OnStateChanged(GameState oldState, GameState newState, bool asServer)
    {
        UpdateStateText();
    }
    /// <summary>
    /// This method updates the state text UI based on the current game state.
    /// </summary>
    private void UpdateStateText()
    {
        if (stateText == null) return;
        var players = FindObjectsByType<OwnPlayerController>(FindObjectsSortMode.InstanceID);
        switch (gameState.Value)
        {
            case GameState.WaitingForPlayers:
                stateText.text = players.Length switch
                {
                    0 => "No players connected",
                    1 => "Only one player connected",
                    _ => "Waiting for Players",
                };
                break;
            case GameState.Playing:
                stateText.text = $"Score: \n{scoreP1.Value}:{scoreP2.Value}";
                break;
            case GameState.Finished:
                stateText.text = "Finished";
                if (scoreP1.Value >= 10)
                    stateText.text = $"{Player1.Value} Wins! \nFinal Score: {scoreP1.Value}:{scoreP2.Value}";
                else
                    stateText.text = $"{Player2.Value} Wins! \nFinal Score: {scoreP1.Value}:{scoreP2.Value}";
                break;
        }
    }
    #endregion

    #region Scoring
    [Server]
    public void ScorePoint(int playerIndex)
    {
        if (gameState.Value != GameState.Playing) return;
        if (playerIndex == 0)
            scoreP1.Value++;
        else if (playerIndex == 1)
            scoreP2.Value++;
        // Check for win condition
        if (scoreP1.Value >= 10 || scoreP2.Value >= 10)
        {
            gameState.Value = GameState.Finished;
        }
        else
        {
            StartCoroutine(OwnBallSpawner.Instance.SpawnBall(6f));
        }
    }

    #endregion
}


public enum GameState       // Markierung des Spielzustands
{
    WaitingForPlayers,
    Playing,
    Finished
}