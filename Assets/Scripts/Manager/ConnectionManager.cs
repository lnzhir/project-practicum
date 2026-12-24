using System.Linq;
using System.Net;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

public class ConnectionManager : SingletonNetworkPersistent<ConnectionManager>
{
	public Player HostPlayer;
	public NetworkList<Player> Players { get; private set; } = new NetworkList<Player>();

	private UnityTransport transport;

	private void Start()
	{
		transport = NetworkManager.Singleton.GetComponent<UnityTransport>();

		NetworkManager.Singleton.OnClientConnectedCallback += ClientConnected;
		NetworkManager.Singleton.OnClientDisconnectCallback += ClientDisconnected;

		LoadLevelManager.Instance.levelLoaded += OnLevelLoaded;
	}

	private void OnLevelLoaded()
	{
		Debug.Log("levelLoaded");

		if (IsServer && BattleManager.Instance != null)
			BattleManager.Instance.InitPlayers(Utils.Enumerate(Players));
	}

	[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
	private void SendPlayerParamsServerRpc(Player player)
	{
		foreach (Player existing in Players)
		{
			if (existing.Id == player.Id)
				return;
		}

		Players.Add(player);

		if (LoadLevelManager.Instance.LevelIsLoaded &&
			BattleManager.Instance != null)
		{
			BattleManager.Instance.NewPlayer(player);
		}
	}

	private void ClientConnected(ulong clientId)
	{
		Debug.Log($"client {clientId} connected");

		if (clientId != NetworkManager.Singleton.LocalClientId)
		{
			return;
		}

		HostPlayer.Id = clientId;
		SendPlayerParamsServerRpc(HostPlayer);
	}

	private void ClientDisconnected(ulong clientId)
	{
		Debug.Log($"client {clientId} disconnected: {NetworkManager.Singleton.DisconnectReason}");

		if (IsServer && clientId != 0)
		{
			Players.Remove(Utils.Enumerate(Players).First(x => x.Id == clientId));
		}
	}

	public void StartHost(string hostname, ushort port)
	{
		if (IPAddress.TryParse(hostname, out IPAddress ipAddress) && !Utils.IsHostAvailable(ipAddress, port))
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
			NetworkManager.Singleton.Shutdown();
	}

	public void Shutdown()
	{
		if (IsServer)
		{
			Players.Clear();
		}

		NetworkManager.Singleton.Shutdown();
		LoadLevelManager.Instance.UnLoadLevel();
	}
}