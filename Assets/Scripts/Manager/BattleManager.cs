using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

public class BattleManager : SingletonNetwork<BattleManager>
{
	[SerializeField] private GameObject planePrefab;
	[SerializeField] private AirplaneControllerData airplaneControllerData;
	[SerializeField] private Transform spawnPoint1;
	[SerializeField] private Transform spawnPoint2;
	[SerializeField] private float startForce = 100000f;
	[SerializeField] private float matchTime = 300f;
	[SerializeField] private float breakTime = 5f;
	[SerializeField] private float spawnDelayTime = 5f;

	private const int MaxSpawnAttempts = 30;
	private const int OverlapBufferSize = 64;

	private readonly Dictionary<int, Transform> spawnPoints = new();
	private readonly Collider[] overlapBuffer = new Collider[OverlapBufferSize];

	private int hostId;
	private bool hasHostPlayer;
	private int playerIdSeed;
	private int planeIdSeed;

	public AirplaneInfo HostPlane { get; private set; }

	public PlayerMatch HostPlayer
	{
		get
		{
			if (TryGetHostPlayer(out PlayerMatch player))
				return player;

			return default;
		}
	}

	public NetworkList<PlayerMatch> Players { get; private set; } =
		new NetworkList<PlayerMatch>();

	public Dictionary<int, AirplaneInfo> Airplanes { get; } = new();

	public event Action<AirplaneInfo, AirplaneInfo, DeathType> planeDestructed;
	public event Action<AirplaneInfo> planeSpawned;
	public event Action<PlayerMatch> playerAdded;
	public event Action<PlayerMatch> playerRemoved;
	public event Action<PlayerMatch> playerInited;

	private new void Awake()
	{
		base.Awake();
		spawnPoints[1] = spawnPoint1;
		spawnPoints[2] = spawnPoint2;
	}

	public override void OnNetworkSpawn()
	{
		Players.OnListChanged += OnPlayersChanged;

		// Важно: список может быть уже заполнен, когда вызывается OnNetworkSpawn.
		// foreach (PlayerMatch player in Players)
		// {
		// 	RegisterLocalPlayer(player);
		// 	playerAdded?.Invoke(player);
		// }

		if (!IsServer)
			return;

		NetworkManager.Singleton.OnClientConnectedCallback += ClientConnected;
		NetworkManager.Singleton.OnClientDisconnectCallback += ClientDisconnected;

		SpawnTeam(1, spawnPoint1);
		SpawnTeam(2, spawnPoint2);

		Invoke(nameof(EndMatch), matchTime);
	}

	public override void OnNetworkDespawn()
	{
		Players.OnListChanged -= OnPlayersChanged;

		if (NetworkManager.Singleton != null)
			NetworkManager.Singleton.OnClientConnectedCallback -= ClientConnected;

		base.OnNetworkDespawn();
	}

	private new void OnDestroy()
	{
		planeSpawned = null;
		playerAdded = null;
		planeDestructed = null;
		playerInited = null;
		base.OnDestroy();
	}

	private void ClientConnected(ulong clientId)
	{
		Debug.Log($"BattleManager: client {clientId} connected");
	}

	private void ClientDisconnected(ulong clientId)
	{
		if (IsServer && clientId != 0)
		{
			Players.Remove(Utils.Enumerate(Players).First(x => x.Player.Id == clientId));
		}
	}

	public bool TryGetHostPlayer(out PlayerMatch player)
	{
		if (!hasHostPlayer)
		{
			player = default;
			return false;
		}

		int index = GetPlayerIndex(hostId);

		if (index < 0)
		{
			player = default;
			return false;
		}

		player = Players[index];
		return true;
	}

	public int GetPlayerIndex(int id)
	{
		for (int i = 0; i < Players.Count; i++)
		{
			if (Players[i].Id == id)
				return i;
		}

		Debug.LogWarning($"player with id={id} not found");

		return -1;
	}

	// public PlayerMatch GetPlayerById(int id)
	// {
	// 	int index = GetPlayerIndex(id);

	// 	if (index < 0)
	// 		throw new KeyNotFoundException($"Игрок с Id={id} не найден.");

	// 	return Players[index];
	// }

	private void OnPlayersChanged(NetworkListEvent<PlayerMatch> change)
	{
		PlayerMatch playerMatch = change.Value;

		if (change.Type == NetworkListEvent<PlayerMatch>.EventType.Add)
		{
			if (playerMatch.Player.Id == NetworkManager.Singleton.LocalClientId)
			{
				hostId = playerMatch.Id;
				hasHostPlayer = true;
			}

			Debug.Log(
				$"Добавлен игрок: id={playerMatch.Id}, " +
				$"clientId={playerMatch.Player.Id}, name={playerMatch.Player.Name}");

			if (IsServer)
			{
				SpawnPlane(playerMatch, spawnPoints[playerMatch.TeamId]);

				var sendParams = new ClientRpcParams
				{
					Send = new ClientRpcSendParams
					{
						TargetClientIds = new[] { playerMatch.Player.Id }
					}
				};

				AirplaneInfoNet[] airplaneInfos = Airplanes.Values
					.Select(info => new AirplaneInfoNet
					{
						Id = info.Id,
						GameObject = new NetworkObjectReference(info.GameObject),
						Player = info.Player
					})
					.ToArray();

				InitPlayerClientRpc(airplaneInfos, playerMatch, sendParams);
			}

			playerAdded?.Invoke(playerMatch);
		}

		if (change.Type == NetworkListEvent<PlayerMatch>.EventType.RemoveAt)
		{
			Debug.Log(
				$"Удален игрок: id={playerMatch.Id}, " +
				$"clientId={playerMatch.Player.Id}, name={playerMatch.Player.Name}");

			playerRemoved?.Invoke(playerMatch);
		}
	}

	[ClientRpc]
	private void InitPlayerClientRpc(AirplaneInfoNet[] airplaneInfos, PlayerMatch hostPlayer, ClientRpcParams rpcParams = default)
	{
		Debug.Log("InitPlayerClientRpc");

		foreach (AirplaneInfoNet info in airplaneInfos)
		{
			if (!info.GameObject.TryGet(out NetworkObject planeObject) ||
				planeObject == null)
			{
				Debug.LogWarning(
					$"Не найден NetworkObject самолёта Id={info.Id}.");
				continue;
			}

			Airplanes[info.Id] = new AirplaneInfo
			{
				Id = info.Id,
				GameObject = planeObject.gameObject,
				Owning = planeObject.GetComponent<Owning>(),
				Player = info.Player
			};
		}

		playerInited?.Invoke(hostPlayer);
	}

	public void InitPlayers(IEnumerable<Player> players)
	{
		foreach (Player player in players)
			AddPlayer(player);
	}

	private PlayerMatch AddPlayer(Player player)
	{
		foreach (PlayerMatch existing in Players)
		{
			if (existing.Player.Id == player.Id)
				return existing;
		}

		PlayerMatch playerMatch = new PlayerMatch
		{
			Id = playerIdSeed++,
			Player = player,
			TeamId = SelectTeam()
		};

		Players.Add(playerMatch);
		return playerMatch;
	}

	[Rpc(SendTo.Everyone)]
	private void PlaneDestructedRpc(int planeId, int otherPlaneId, DeathType deathType)
	{
		if (!Airplanes.TryGetValue(planeId, out AirplaneInfo plane))
		{
			Debug.LogWarning(
				$"Не найдены самолёт {planeId} при уничтожении.");
			return;
		}

		Airplanes.TryGetValue(otherPlaneId, out AirplaneInfo otherPlane);

		planeDestructed?.Invoke(plane, otherPlane, deathType);
		Airplanes.Remove(planeId);
	}

	private void PlaneDestructed(GameObject planeObject, Owning owning)
	{
		AirplaneInfo planeInfo = Airplanes.Values
			.FirstOrDefault(info => info.GameObject == planeObject);

		AirplaneInfo otherPlaneInfo = new AirplaneInfo {Id = -1}; 

		if (owning != null)
		{
			otherPlaneInfo = Airplanes.Values.FirstOrDefault(info => info.Owning == owning);

			int index2 = GetPlayerIndex(otherPlaneInfo.Player.Id);
			PlayerMatch playerMatch2 = Players[index2];
			playerMatch2.Kills += planeInfo.Player.TeamId == otherPlaneInfo.Player.TeamId ? -1 : 1;
			Players[index2] = playerMatch2;
		}

		if (planeInfo.GameObject == null)
		{
			Debug.LogWarning("Не удалось определить самолёт при уничтожении.");
		}

		int index = GetPlayerIndex(planeInfo.Player.Id);
		PlayerMatch playerMatch = Players[index];
		playerMatch.Death++;
		Players[index] = playerMatch;

		StartCoroutine(SpawnPlaneDelay(planeInfo.Player, spawnPoints[planeInfo.Player.TeamId], spawnDelayTime));
		PlaneDestructedRpc(planeInfo.Id, otherPlaneInfo.Id, owning == null ? DeathType.Crash : DeathType.Kill);
	}

	private IEnumerator<WaitForSeconds> SpawnPlaneDelay(PlayerMatch player, Transform spawnPoint, float delay)
	{
		Debug.Log("SpawnPlaneDelay");
		yield return new WaitForSeconds(delay);

		SpawnPlane(player, spawnPoint);
	}

	private void SpawnPlane(PlayerMatch player, Transform spawnPoint)
	{
		Debug.Log($"Spawn plane {player.Player.Name}");

		GameObject planeObject = NetworkObjectSpawner.SpawnNewNetworkObject(planePrefab);

		planeObject.transform.rotation = spawnPoint.rotation;

		Collider planeCollider = planeObject.GetComponentInChildren<Collider>();
		float radius = planeCollider != null
			? Mathf.Max(planeCollider.bounds.extents.magnitude, 0.5f)
			: 1f;

		bool foundPosition = false;

		for (int attempt = 0; attempt < MaxSpawnAttempts; attempt++)
		{
			Vector3 candidate = spawnPoint.position +
				UnityEngine.Random.insideUnitSphere *
				Mathf.Max(Players.Count, 1) *
				radius;

			if (HasBlockingCollider(candidate, radius, planeObject.transform))
				continue;

			planeObject.transform.position = candidate;
			foundPosition = true;
			break;
		}

		if (!foundPosition)
		{
			planeObject.transform.position = spawnPoint.position;
			Debug.LogWarning(
				$"Для игрока {player.Player.Name} не найдена свободная позиция спавна.");
		}

		Destructable destructable = planeObject.GetComponent<Destructable>();
		if (destructable != null)
			destructable.destructed += PlaneDestructed;

		Airplane airplane = planeObject.GetComponent<Airplane>();
		if (airplane != null)
			airplane.ThrustPercent = 1f;

		Rigidbody body = planeObject.GetComponent<Rigidbody>();
		if (body != null)
			body.AddForce(
				planeObject.transform.forward * startForce,
				ForceMode.Impulse);

		Owning owning = planeObject.GetComponent<Owning>();
		if (owning != null)
			owning.Team = player.TeamId;

		int planeId = planeIdSeed++;

		// Передаём полный PlayerMatch, чтобы клиент сразу знал
		// владельца самолёта и его команду.
		ObtainPlaneRpc(
			new NetworkObjectReference(planeObject),
			player,
			planeId);
	}

	private bool HasBlockingCollider(Vector3 position, float radius, Transform planeTransform)
	{
		int count = Physics.OverlapSphereNonAlloc(
			position,
			radius,
			overlapBuffer,
			Physics.AllLayers,
			QueryTriggerInteraction.Ignore);

		if (count >= overlapBuffer.Length)
			return true;

		for (int i = 0; i < count; i++)
		{
			Collider hit = overlapBuffer[i];

			if (hit == null)
				continue;

			if (hit.transform == planeTransform || hit.transform.IsChildOf(planeTransform))
			{
				continue;
			}

			return true;
		}

		return false;
	}

	private void SpawnTeam(int teamId, Transform spawnPoint)
	{
		foreach (PlayerMatch player in Players)
		{
			if (player.TeamId == teamId)
				SpawnPlane(player, spawnPoint);
		}
	}

	// [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
	// public void RequestSpawnServerRpc(int playerId)
	// {
	// 	int index = GetPlayerIndex(playerId);

	// 	if (index < 0)
	// 	{
	// 		Debug.LogWarning($"Запрошен спавн неизвестного игрока Id={playerId}.");
	// 		return;
	// 	}

	// 	PlayerMatch playerMatch = Players[index];

	// 	if (spawnPoints.TryGetValue(playerMatch.TeamId, out Transform spawnPoint) && spawnPoint != null)
	// 	{
	// 		SpawnPlane(playerMatch, spawnPoint);
	// 	}
	// }

	[Rpc(SendTo.Everyone)]
	public void ObtainPlaneRpc(
		NetworkObjectReference planeObjectRef,
		PlayerMatch playerMatch,
		int planeId)
	{
		if (!planeObjectRef.TryGet(out NetworkObject planeObject) || planeObject == null)
		{
			Debug.LogWarning(
				$"Не найден NetworkObject самолёта Id={planeId}.");
			return;
		}

		Owning owning = planeObject.GetComponent<Owning>();

		AirplaneInfo airplaneInfo = new AirplaneInfo
		{
			Id = planeId,
			GameObject = planeObject.gameObject,
			Owning = owning,
			Player = playerMatch
		};

		Airplanes[airplaneInfo.Id] = airplaneInfo;

		if (playerMatch.Player.Id == NetworkManager.Singleton.LocalClientId)
		{
			HostPlane = airplaneInfo;

			if (planeObject.GetComponent<AirplaneController>() == null)
			{
				AirplaneController controller =
					planeObject.gameObject.AddComponent<AirplaneController>();

				controller.ControllerData = airplaneControllerData;
			}

			if (CameraOrbit.Instance != null)
				CameraOrbit.Instance.Target = planeObject.transform;
		}

		planeSpawned?.Invoke(airplaneInfo);
	}

	private int SelectTeam()
	{
		int team1 = Utils.Enumerate(Players).Count(player => player.TeamId == 1);
		int team2 = Utils.Enumerate(Players).Count(player => player.TeamId == 2);

		return team1 <= team2 ? 1 : 2;
	}

	public void NewPlayer(Player player)
	{
		if (IsServer)
			AddPlayer(player);
	}

	public void Reteam()
	{
		PlayerMatch[] shuffled = Utils.Enumerate(Players)
			.OrderBy(_ => UnityEngine.Random.value)
			.ToArray();

		for (int i = 0; i < shuffled.Length; i++)
		{
			int index = GetPlayerIndex(shuffled[i].Id);

			if (index < 0)
				continue;

			PlayerMatch player = Players[index];
			player.TeamId = (i % 2) + 1;
			Players[index] = player;
		}
	}

	public void EndMatch()
	{
		if (!IsServer)
			return;

		EndMatchRpc();

		Invoke(nameof(NextMatch), breakTime);
	}

	[Rpc(SendTo.Everyone)]
	public void EndMatchRpc()
	{
		if (!TryGetHostPlayer(out PlayerMatch hostPlayer))
		{
			Debug.LogWarning("Нельзя завершить матч: локальный игрок не найден.");
			return;
		}

		int superiority = 0;

		foreach (PlayerMatch player in Players)
		{
			superiority += player.TeamId == hostPlayer.TeamId
				? player.Kills
				: -player.Kills;
		}

		GameSettings.Instance.BattleResult = superiority > 0
				? BattleResultType.Win
				: superiority < 0
					? BattleResultType.Defeat
					: BattleResultType.Draw;

		GameSettings.Instance.GameScreenState = GameScreenState.ResultScreen;
	}

	public void NextMatch()
	{
		LoadLevelManager.Instance.ReloadLevel();
	}
}

public enum DeathType
{
	Kill = 0,
	Crash = 1,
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