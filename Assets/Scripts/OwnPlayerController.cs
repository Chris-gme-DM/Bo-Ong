using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;


public class OwnPlayerController : NetworkBehaviour
{
    // SyncVars
    private readonly SyncVar<Color> playerColor = new();            // Player color SyncVar, synchronized across server and clients
    private readonly SyncVar<bool> isReady = new();                 // Player ready state SyncVar, synchronized across server and clients
    private readonly SyncVar<string> playerPaddleText = new();      // Player paddle text SyncVar, synchronized across server and clients
    public SyncVar<string> PlayerPaddleText => playerPaddleText;
    public bool IsReady => isReady.Value;

    private Renderer playerRenderer;

    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float minY = -4f;
    [SerializeField] private float maxY = 4f;

    [Header("Input System")]
    [SerializeField] private InputAction moveAction;
    [SerializeField] private InputAction colorChangeAction;

    #region Inits
    private void OnDisable()
    {
        playerColor.OnChange -= OnColorChanged;
        if (!IsOwner) return;

        moveAction?.Disable();
        colorChangeAction?.Disable();
        if (TimeManager != null)
            TimeManager.OnTick -= OnTick;
    }

    private void Start()    
    {
        StartCoroutine(DelayedIsOwner());
    }

    private IEnumerator DelayedIsOwner()
    {
        playerColor.OnChange += OnColorChanged;
        playerPaddleText.OnChange += OnNameChanged;
        playerRenderer = GetComponentInChildren<Renderer>();
        playerRenderer.material = new (playerRenderer.material);
        playerRenderer.material.color = playerColor.Value;
        playerPaddleText.Value = GetComponentInChildren<TMP_Text>().text;
        yield return null; // Wait a frame to ensure ownership is set
        if (IsOwner)
        {
            var players = FindObjectsByType<OwnPlayerController>(FindObjectsSortMode.InstanceID);
            if (this == players[0])
            {
                ChangeColor(0, 0 , 255);
            } else
            {
                ChangeColor(255, 0 ,0);
            }
            moveAction?.Enable();
            colorChangeAction?.Enable();
            if (TimeManager != null)
                TimeManager.OnTick += OnTick;
            Debug.Log("I am the owner of " + gameObject);
        }
        OwnNetworkGameManager.Instance.UpdateConnectedPlayers();
    }
    #endregion

    private void OnTick()
    {
        if (!IsOwner) return;
             
        if (isReady.Value)
        {
            HandleInput();
        }
        else
        {
            CheckForChangeColor();
        }
    }

    #region ReadyStateHandling
    [ServerRpc]
    public void SetReadyStateServerRpc(string name)
    {
        isReady.Value = !isReady.Value;

        if (transform.position.x < 0)
        {
            OwnNetworkGameManager.Instance.Player1.Value = name;
            playerPaddleText.Value = name;
            OwnNetworkGameManager.Instance.IsPlayer1Ready.Value = isReady.Value;
            Debug.Log(name + " is " + isReady.Value);
        }
        else
        {
            OwnNetworkGameManager.Instance.Player2.Value = name;
            playerPaddleText.Value = name;
            OwnNetworkGameManager.Instance.IsPlayer2Ready.Value = isReady.Value;
            Debug.Log(name + " is " + isReady.Value);
        }
        OwnNetworkGameManager.Instance.DisableNameField(Owner, isReady.Value);
        OwnNetworkGameManager.Instance.CheckAndStartGame();
    }

    #endregion

    #region Movement
    private void HandleInput()
    {
        float input = moveAction.ReadValue<float>();
        if(input != 0) Move(input);
    }

    [ServerRpc]
    private void Move(float input)
    {
        float newY = transform.position.y + input * moveSpeed * (float)TimeManager.TickDelta;
        newY = Mathf.Clamp(newY, minY, maxY);
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);
    }
    #endregion

    #region ColorChange
    private void CheckForChangeColor()
    {
        if (!colorChangeAction.triggered) return;
       
        float r = Random.value;
        float g = Random.value;
        float b = Random.value;
        ChangeColor(r, g, b); 
    }

    [ServerRpc]
    private void ChangeColor(float r, float g, float b)
    {
        playerColor.Value = new Color(r, g, b);
    }

    private void OnColorChanged(Color prevColor, Color newColor, bool asServer)
    {
        playerRenderer.material.color = newColor;
        //Also possible: playerRenderer.material.color = playerColor.Value;
    }
    private void OnNameChanged(string prevName, string newName, bool asServer)
    {
        TMP_Text textComponent = GetComponentInChildren<TMP_Text>();
        if (textComponent != null)
        {
            textComponent.text = newName;
        }
    }
    #endregion
}
