using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using Unity.Collections;
using Unity.VisualScripting;

public class BattleManager : SingletonNetwork<BattleManager>
{
	[SerializeField]
	private GameObject planePrefab;
	[SerializeField]
	private AirplaneControllerData airplaneControllerData;
	[SerializeField]
	private Transform spawnPoint1;
	[SerializeField]
	private Transform spawnPoint2;
	[SerializeField]
	private float startForce = 100000f;
	[SerializeField]
	private float matchTime = 300f;
	[SerializeField]
	private float breakTime = 5f;

	public AirplaneInfo HostPlane { get; set; }
	public PlayerMatch HostPlayer { get => Players[GetPlayerIndex(HostId)]; }
	//public PlayerMatch[] Players { get; set; } = new PlayerMatch[0];
	public NetworkList<PlayerMatch> Players { get; set; } = new NetworkList<PlayerMatch>();
	//public NetworkVariable<List<PlayerMatch>> Players { get; set; } = new NetworkVariable<List<PlayerMatch>>(new List<PlayerMatch>());
	public Dictionary<int, AirplaneInfo> Airplanes { get; set; } = new Dictionary<int, AirplaneInfo>();
	public event Action<AirplaneInfo, AirplaneInfo> destructed;
	public event Action<AirplaneInfo> planeSpawned;
	public event Action<PlayerMatch> playerAdded;

	private int HostId = 0;
	private int playerIdSeed = 0;
	private int planeIdSeed = 0;
	private Dictionary<int, Transform> spawnPoints = new Dictionary<int, Transform>();

	public override void Awake()
	{
		base.Awake();
		spawnPoints[1] = spawnPoint1;
		spawnPoints[2] = spawnPoint2;
	}

	public override void OnNetworkSpawn()
	{
		Players.OnListChanged += OnPlayersChanged;

		if (!IsServer)
			return;

		Debug.Log($"BattleManager Init IsServer={IsServer}");
		Debug.Log(spawnPoints.Count);

		NetworkManager.Singleton.OnClientConnectedCallback += ClientConnected;

		foreach (var playerMatch in Players)
		{
			playerAdded?.Invoke(playerMatch);
		}

		//Reteam();
		SpawnTeam(1, spawnPoint1);
		SpawnTeam(2, spawnPoint2);

		Invoke("EndMatch", matchTime);
	}

	private void ClientConnected(ulong clientId)
	{
		if (IsServer)
		{
			Debug.Log($"BattleManager: client {clientId} connected");

			var sendParams = new ClientRpcParams
			{
				Send = new ClientRpcSendParams
				{
					TargetClientIds = new[] { clientId }
				}
			};

			InitPlayerClientRpc(Airplanes.Select(x => new AirplaneInfoNet
			{
				Id = x.Value.Id,
				GameObject = new NetworkObjectReference(x.Value.GameObject),
				Player = x.Value.Player
			}).ToArray(), sendParams);
		}
	}

	[ClientRpc]
	private void InitPlayerClientRpc(AirplaneInfoNet[] airplanes, ClientRpcParams rpcParams = default)
	{
		foreach (var airplaneInfoNet in airplanes)
		{
			Owning owning = null;
			if (airplaneInfoNet.GameObject.TryGet(out NetworkObject planeObject))
			{
				owning = planeObject.GetComponent<Owning>();
			}
			else
			{
				Debug.Log($"InitPlayerClientRpc: GameObject==null Id={airplaneInfoNet.Id}");
			}
			Airplanes[airplaneInfoNet.Id] = new AirplaneInfo
			{
				Id = airplaneInfoNet.Id,
				GameObject = planeObject.gameObject,
				Owning = owning
			};
		}
	}

	public void InitPlayers(IEnumerable<Player> players)
	{
		foreach (var player in players)
		{
			AddPlayer(player);
		}
	}

	public PlayerMatch GetPlayerById(int id)
	{
		return Utils.Enumerate(Players).First(x => x.Id == id);
	}

	public int GetPlayerIndex(int id)
	{
		for (int i = 0; i < Players.Count; i++)
		{
			if (Players[i].Id == id)
				return i;
		}

		//! This should never happen
		Debug.LogError("This should never happen");
		return -1;
	}

	private void OnPlayersChanged(NetworkListEvent<PlayerMatch> change)
	{
		if (change.Type == NetworkListEvent<PlayerMatch>.EventType.Add)
		{
			PlayerMatch playerMatch = change.Value;
			Debug.Log($"added player id={playerMatch.Id} clientId={playerMatch.Player.Id} name={playerMatch.Player.Name}");

			if(IsServer)
			{
				SpawnPlane(playerMatch, spawnPoints[playerMatch.TeamId]);
			}

			if (playerMatch.Player.Id == NetworkManager.Singleton.LocalClientId)
			{
				HostId = playerMatch.Id;
				Debug.Log($"my id={HostId}");
			}
			playerAdded?.Invoke(playerMatch);
		}
	}

	private PlayerMatch AddPlayer(Player player)
	{
		PlayerMatch playerMatch = new PlayerMatch() { Id = playerIdSeed++, Player = player, TeamId = SelectTeam() };
		Players.Add(playerMatch);

		// if (IsSpawned)
		// {
		// 	AddPlayerRpc(playerMatch);
		// }

		return playerMatch;
	}

	// [Rpc(SendTo.Everyone)]
	// private void AddPlayerRpc(PlayerMatch playerMatch)
	// {
	// 	Debug.Log($"added player id={playerMatch.Id} clientId={playerMatch.Player.Id} name={playerMatch.Player.Name}");
	// 	if (playerMatch.Player.Id == NetworkManager.Singleton.LocalClientId)
	// 	{
	// 		HostId = playerMatch.Id;
	// 		Debug.Log($"my id={HostId}");
	// 	}
	// 	playerAdded?.Invoke(playerMatch);
	// }

	[Rpc(SendTo.Everyone)]
	private void PlaneDestructedRpc(int planeId, int planeId2)
	{
		destructed?.Invoke(Airplanes[planeId], Airplanes[planeId2]);
		Airplanes.Remove(planeId);
	}

	void PlaneDestructed(GameObject planeObject, Owning owning)
	{
		AirplaneInfo planeInfo = Airplanes.First(x => x.Value.GameObject == planeObject).Value;
		AirplaneInfo planeInfo2 = Airplanes.First(x => x.Value.Owning == owning).Value;
		PlaneDestructedRpc(
			//new AirplaneInfoNet { GameObject = new NetworkObjectReference(planeObject), Player = Airplanes[planeObject].Player}, 
			//new AirplaneInfoNet { GameObject = new NetworkObjectReference(planeInfo2.GameObject), Player = planeInfo2.Player}, 
			planeInfo.Id,
			planeInfo2.Id
		);
	}

	void SpawnPlane(PlayerMatch player, Transform spawnPoint)
	{
		Debug.Log($"SpawnPlane {player.Player.Id} {player.Player.Name}");

		//GameObject planeObject = Instantiate(planePrefab);
		GameObject planeObject = NetworkObjectSpawner.SpawnNewNetworkObject(planePrefab);
		planeObject.transform.rotation = spawnPoint.rotation;
		var collider = planeObject.GetComponentInChildren<Collider>();

		float sphereRadius = collider == null ? 1 : collider.bounds.extents.magnitude;
		do
		{
			planeObject.transform.position = spawnPoint.position + UnityEngine.Random.insideUnitSphere * Players.Count * sphereRadius;
		} while(Physics.OverlapSphere(planeObject.transform.position, sphereRadius).Count(c => c != collider) > 0);
		

		Destructable destructable = planeObject.GetComponent<Destructable>();
		if (destructable != null)
		{
			destructable.destructed += PlaneDestructed;
		}

		Airplane airplane = planeObject.GetComponent<Airplane>();
		if (airplane != null)
		{
			airplane.ThrustPercent = 1f;
		}

		Rigidbody rigidbody = planeObject.GetComponent<Rigidbody>();
		if (rigidbody != null)
		{
			rigidbody.AddForce(planeObject.transform.forward * startForce, ForceMode.Impulse);
		}

		Owning owning = planeObject.AddComponent<Owning>();
		owning.Team = player.TeamId;

		ObtainPlaneRpc(new NetworkObjectReference(planeObject), player.Id, planeIdSeed++);
	}

	void SpawnTeam(int teamId, Transform spawnPoint)
	{
		Debug.Log($"SpawnTeam teamId={teamId} spawnPoint={spawnPoint.name} {Players.Count}");

		foreach (var player in Players)
		{
			if (player.TeamId == teamId)
			{
				SpawnPlane(player, spawnPoint);
			}
		}
	}

	// [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
	// public void RequestTeamServerRpc(int playerId)
	// {
	// 	int team1 = Utils.Enumerate(Players).Count(x => x.TeamId == 1);
	// 	int team2 = Utils.Enumerate(Players).Count(x => x.TeamId == 2);
	// 	int team = Math.Min(team1, team2);

	// 	var playerIndex = GetPlayerIndex(playerId);
	// 	var newPlayer = Players[playerIndex];
	// 	newPlayer.TeamId = team;
	// 	Players[playerIndex] = newPlayer;
	// }

	[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
	public void RequestSpawnServerRpc(int playerId)
	{
		PlayerMatch playerMatch = Players[GetPlayerIndex(playerId)];
		SpawnPlane(playerMatch, spawnPoints[playerMatch.TeamId]);
	}

	[Rpc(SendTo.Everyone)]
	public void ObtainPlaneRpc(NetworkObjectReference planeObjectRef, int playerId, int planeId)
	{
		if (planeObjectRef.TryGet(out NetworkObject planeObject))
		{
			foreach (var player in Players)
			{
				Debug.Log($"id={player.Id} name={player.Player.Name}");
			}

			Owning owning = planeObject.GetComponent<Owning>();
			var playerIndex = GetPlayerIndex(playerId);
			AirplaneInfo airplaneInfo = new AirplaneInfo { 
				Id = planeId, 
				GameObject = planeObject.gameObject, 
				Owning = owning, 
				Player = Players[playerIndex] 
			};

			if (playerId == HostPlayer.Id)
			{
				HostPlane = airplaneInfo;
				var controller = planeObject.AddComponent<AirplaneController>();
				controller.ControllerData = airplaneControllerData;
				
				CameraOrbit.Instance.Target = planeObject.transform;
			}

			Airplanes[airplaneInfo.Id] = airplaneInfo;

			planeSpawned?.Invoke(airplaneInfo);
		}
	}

	private int SelectTeam()
	{
		int team1 = Utils.Enumerate(Players).Count(x => x.TeamId == 1);
		int team2 = Utils.Enumerate(Players).Count(x => x.TeamId == 2);
		return team1 < team2 ? 1 : 2;
	}

	public void NewPlayer(Player player)
	{
		if (IsServer)
		{
			PlayerMatch playerMatch = AddPlayer(player);

			
		}
	}

	public void Reteam()
	{
		var shuffled = Utils.Enumerate(Players).OrderBy(_ => UnityEngine.Random.value).ToArray();

		for (int i = 0; i < shuffled.Length; i++)
		{
			var index = GetPlayerIndex(shuffled[i].Id);
			var newPlayer = Players[index];
			newPlayer.TeamId = (i % 2) + 1;
			Players[index] = newPlayer;
		}
	}

	public void EndMatch()
	{
		int superiority = 0;
		foreach (var player in Players)
		{
			superiority += player.TeamId == HostPlayer.TeamId ? player.Kills : -player.Kills;
		}

		GameSettings.Instance.BattleResult = superiority > 0 ? BattleResultType.Win : (superiority < 0 ? BattleResultType.Defeat : BattleResultType.Draw);
		GameSettings.Instance.IsFinished = true;

		Invoke("NextMatch", breakTime);
	}

	public void NextMatch()
	{
		LoadLevelManager.Instance.ReloadLevel();
	}

	new void OnDestroy()
	{
		planeSpawned = null;
		playerAdded = null;
		destructed = null;
		base.OnDestroy();
	}
}




public struct AirplaneInfo
{
	public int Id;
	public GameObject GameObject;
	public Owning Owning;
	public PlayerMatch Player;
}


public struct AirplaneInfoNet : INetworkSerializable
{
	public int Id;
	public NetworkObjectReference GameObject;
	public PlayerMatch Player;

	public void NetworkSerialize<T>(BufferSerializer<T> serializer)
		where T : IReaderWriter
	{
		serializer.SerializeValue(ref Id);
		serializer.SerializeValue(ref GameObject);
		serializer.SerializeValue(ref Player);
	}
}