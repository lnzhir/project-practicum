using UnityEngine;
using Unity.Collections;
using Unity.Netcode.Transports.UTP;
using Unity.Netcode;
using System.Net;

public class ConnectionManager : SingletonNetworkPersistent<ConnectionManager>
{
	public Player HostPlayer;
	public NetworkList<Player> Players { get; set; } = new NetworkList<Player>();
	UnityTransport transport;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
		NetworkManager.Singleton.OnClientConnectedCallback += ClientConnected;
		LoadLevelManager.Instance.levelLoaded += OnLevelLoaded;
	}

	// Update is called once per frame
	void Update()
	{

	}

	private void OnLevelLoaded()
	{
		Debug.Log("levelLoaded");

		if (IsServer)
		{
			BattleManager.Instance.InitPlayers(Utils.Enumerate(Players));
		}
	}

	[Rpc(SendTo.Everyone)]
	private void NewPlayerRpc(Player player)
	{
		
	}

	[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
	private void SendPlayerParamsServerRpc(Player player)
	{
		Players.Add(player);
		//NewPlayerRpc(player);

		if (LoadLevelManager.Instance.LevelIsLoaded)
		{
			BattleManager.Instance.NewPlayer(player);
		}
	}

	private void ClientConnected(ulong clientId)
	{
		Debug.Log($"client {clientId} connected");
		
		//AddPlayer("new player", clientId);

		if (clientId == NetworkManager.Singleton.LocalClientId)
		{
			HostPlayer.Id = clientId;
			SendPlayerParamsServerRpc(HostPlayer);
		}
	}

	

	public void StartHost(string hostname, ushort port)
	{
		IPAddress ipAddress;
		if (!IPAddress.TryParse(hostname, out ipAddress) && !Utils.IsHostAvailable(ipAddress, port))
		{
			Debug.Log("Host is not available");
			return;
		}
		transport.SetConnectionData(hostname, port);
		NetworkManager.Singleton.StartHost();
	}

	public void StartClient(string hostname, ushort port)
	{
		transport.SetConnectionData(hostname, port);
		NetworkManager.Singleton.StartClient();
	}

	public void PlayerDisconnects(ulong clientId)
	{
		Debug.Log($"PlayerDisconnects {clientId}");

		if (clientId == 0)
		{
			NetworkManager.Singleton.Shutdown();
		}
	}

	public override void OnNetworkSpawn()
	{
		if (IsServer)
		{
			//NetworkManager.Singleton.OnClientDisconnectCallback += PlayerDisconnects;
		}
	}
}
