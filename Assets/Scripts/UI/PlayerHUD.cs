using System.Collections.Generic;
using System.Linq;
using Unity.Properties;
using UnityEngine;
using UnityEngine.UIElements;

public class PlayerHUD : MonoBehaviour
{
	private static class UIElementNames
	{
		public const string Markers = "markers";
		public const string FPS = "fps";
		public const string Speed = "speed";
		public const string Altitude = "altitude";
		public const string Missiles = "missiles";
		public const string Team1 = "team1";
		public const string Team2 = "team2";
		public const string Messages = "messages";
		public const string RespawnLabel = "respawnLabel";
		public const string Score = "score";
		public const string Name = "name";
	}

	[SerializeField] private float messageLiveTime = 5f;
	[SerializeField] private float maxCrossDistance = 3000f;
	[SerializeField] private float crossMarkerSize = 1f;
	[SerializeField] private VectorImage crossAsset;
	[SerializeField] private Vector3 markerPlaneOffset = Vector3.zero;
	[SerializeField] private Color markerFriendColor = Color.blue;
	[SerializeField] private Color markerEnemyColor = Color.red;
	[SerializeField] private VisualTreeAsset uxmlLeftPlayerLabel;
	[SerializeField] private VisualTreeAsset uxmlRightPlayerLabel;

	private VisualElement visualTree;
	private VisualElement markers;
	private VisualElement team1;
	private VisualElement team2;
	private VisualElement messages;
	private Label respawnLabel;

	private Label speed;
	private Label altitude;
	private Label missiles;
	private Label fpsLabel;

	private readonly Dictionary<GameObject, VisualElement> planeMarkers = new();
	private readonly Dictionary<int, VisualElement> playerLabels = new();
	private readonly Dictionary<Label, float> messageLabels = new();

	private VisualElement crossMarker;
	private Rigidbody hostRigidBody;

	private bool updatedFPS;
	private bool updatedInfo;

	private void OnEnable()
	{
		UIDocument document = GetComponent<UIDocument>();

		visualTree = document.rootVisualElement;
		visualTree.ClearBindings();


		visualTree.SetBinding("style.display", new DataBinding
		{
			dataSource = GameSettings.Instance,
			dataSourcePath = new PropertyPath(
				GameSettings.PlayerHUDStylePropertyName),
			bindingMode = BindingMode.ToTarget
		});

		markers = visualTree.Q<VisualElement>(UIElementNames.Markers);
		fpsLabel = visualTree.Q<Label>(UIElementNames.FPS);
		speed = visualTree.Q<Label>(UIElementNames.Speed);
		altitude = visualTree.Q<Label>(UIElementNames.Altitude);
		missiles = visualTree.Q<Label>(UIElementNames.Missiles);
		team1 = visualTree.Q<VisualElement>(UIElementNames.Team1);
		team2 = visualTree.Q<VisualElement>(UIElementNames.Team2);
		messages = visualTree.Q<VisualElement>(UIElementNames.Messages);
		respawnLabel = visualTree.Q<Label>(UIElementNames.RespawnLabel);
	}

	private void Start()
	{
		LoadLevelManager.Instance.levelLoaded -= LevelLoaded;
		LoadLevelManager.Instance.levelUnloads -= LevelUnloads;

		LoadLevelManager.Instance.levelLoaded += LevelLoaded;
		LoadLevelManager.Instance.levelUnloads += LevelUnloads;


		GameSettings.Instance.gameScreenStateChanged -= PauseChanged;
		GameSettings.Instance.gameStateChanged -= GameStateChanged;

		GameSettings.Instance.gameScreenStateChanged += PauseChanged;
		GameSettings.Instance.gameStateChanged += GameStateChanged;
	}

	private void OnDestroy()
	{
		LoadLevelManager.Instance.levelLoaded -= LevelLoaded;
		LoadLevelManager.Instance.levelUnloads -= LevelUnloads;

		GameSettings.Instance.gameScreenStateChanged -= PauseChanged;
		GameSettings.Instance.gameStateChanged -= GameStateChanged;
	}

	private void PauseChanged(GameScreenState state)
	{
		enabled = GameSettings.Instance.GameScreenState == GameScreenState.PlayerHUD && GameSettings.Instance.GameState == GlobalGameState.InGame;

		if (enabled)
		{
			Utils.SetCursorVisible(false);
		}
	}

	private void GameStateChanged(GlobalGameState state)
	{
		if (state == GlobalGameState.InGame)
			Utils.SetCursorVisible(false);
	}

	private void LevelLoaded()
	{
		BattleManager.Instance.planeDestructed -= PlaneDestructed;
		BattleManager.Instance.planeSpawned -= PlaneSpawned;
		BattleManager.Instance.playerAdded -= PlayerAdded;
		BattleManager.Instance.playerRemoved -= PlayerRemoved;
		BattleManager.Instance.playerInited -= PlayerInited;

		BattleManager.Instance.planeDestructed += PlaneDestructed;
		BattleManager.Instance.planeSpawned += PlaneSpawned;
		BattleManager.Instance.playerAdded += PlayerAdded;
		BattleManager.Instance.playerInited += PlayerInited;
	}

	private void LevelUnloads()
	{
		team1?.Clear();
		team2?.Clear();
		markers?.Clear();

		planeMarkers.Clear();
		playerLabels.Clear();
		crossMarker = null;
		hostRigidBody = null;
	}

	private void AddMessage(string msg)
	{
		Label label = new Label(msg);
		label.style.paddingBottom = 0;
		label.style.paddingTop = 0;
		messageLabels[label] = messageLiveTime;
		messages.Add(label);
	}

	private void PlayerInited(PlayerMatch hostPlayer)
	{
		foreach (AirplaneInfo plane in BattleManager.Instance.Airplanes.Values)
			AddPlaneMarker(plane, hostPlayer);

		foreach (PlayerMatch player in BattleManager.Instance.Players)
			AddPlayerLabel(player, hostPlayer);
	}

	private void PlayerRemoved(PlayerMatch player)
	{
		if (playerLabels.TryGetValue(player.Id, out VisualElement oldLabel))
		{
			oldLabel.RemoveFromHierarchy();
			playerLabels.Remove(player.Id);
		}
	}

	private void PlayerAdded(PlayerMatch player)
	{
		AddMessage($"Новый игрок - {player.Player.Name}");

		// Если событие пришло до определения локального игрока,
		// подписи будут созданы при следующем RefreshMarkers.
		if (!BattleManager.Instance.TryGetHostPlayer(out PlayerMatch hostPlayer))
		{
			return;
		}

		AddPlayerLabel(player, hostPlayer);
	}

	private void PlaneSpawned(AirplaneInfo plane)
	{
		if (!BattleManager.Instance.TryGetHostPlayer(out PlayerMatch hostPlayer))
		{
			return;
		}

		AddPlaneMarker(plane, hostPlayer);
	}

	private void PlaneDestructed(AirplaneInfo plane, AirplaneInfo otherPlane, DeathType deathType)
	{
		AddMessage(deathType == DeathType.Kill ?
			$"{otherPlane.Player.Player.Name} уничтожил игрока {plane.Player.Player.Name}" :
			$"{plane.Player.Player.Name} разбился");

		if (deathType == DeathType.Kill)
		{
			PlayerMatch playerMatch = Utils.Enumerate(BattleManager.Instance.Players).First(x => x.Id == otherPlane.Player.Id);
			Label scoreLabel = playerLabels[playerMatch.Id].Q<Label>(UIElementNames.Score);
			scoreLabel.text = playerMatch.Kills.ToString();
		}

		if (BattleManager.Instance.TryGetHostPlayer(out PlayerMatch hostPlayer) &&
			plane.Player.Player.Id == hostPlayer.Player.Id)
		{
			crossMarker?.RemoveFromHierarchy();
			crossMarker = null;
			hostRigidBody = null;
			respawnLabel.style.display = DisplayStyle.Flex;
			return;
		}

		if (plane.GameObject != null &&
			planeMarkers.TryGetValue(plane.GameObject, out VisualElement marker))
		{
			marker.RemoveFromHierarchy();
			planeMarkers.Remove(plane.GameObject);
		}
	}

	private void AddPlayerLabel(PlayerMatch player, PlayerMatch hostPlayer)
	{
		PlayerRemoved(player);

		bool isFriend = player.TeamId == hostPlayer.TeamId;

		// Label label = new Label(player.Player.Name.ToString());
		// label.style.paddingBottom = 0;
		// label.style.paddingTop = 0;
		VisualElement root = isFriend ? uxmlLeftPlayerLabel.CloneTree() : uxmlRightPlayerLabel.CloneTree();
		Label nameLabel = root.Q<Label>(UIElementNames.Name);
		nameLabel.text = player.Player.Name.ToString();

		(isFriend ? team1 : team2).Add(root);
		playerLabels[player.Id] = root;
	}

	private void AddPlaneMarker(AirplaneInfo plane, PlayerMatch hostPlayer)
	{
		bool isLocalPlane =
			plane.Player.Player.Id == hostPlayer.Player.Id;

		if (isLocalPlane)
		{
			respawnLabel.style.display = DisplayStyle.None;

			if (crossMarker == null)
			{
				crossMarker = new Image
				{
					vectorImage = crossAsset,
					scaleMode = ScaleMode.ScaleToFit
				};

				crossMarker.style.position = Position.Absolute;
				crossMarker.style.width = Length.Percent(crossMarkerSize);
				crossMarker.style.height = Length.Percent(crossMarkerSize);
				markers.Add(crossMarker);
			}

			hostRigidBody = plane.GameObject.GetComponent<Rigidbody>();
			return;
		}

		if (planeMarkers.ContainsKey(plane.GameObject))
			return;

		bool isFriend = plane.Player.TeamId == hostPlayer.TeamId;

		Label marker = new Label(plane.Player.Player.Name.ToString());
		marker.style.position = Position.Absolute;
		marker.style.width = StyleKeyword.Auto;
		marker.style.height = StyleKeyword.Auto;
		marker.style.whiteSpace = WhiteSpace.NoWrap;
		marker.style.color = isFriend ? markerFriendColor : markerEnemyColor;
		marker.pickingMode = PickingMode.Ignore;

		markers.Add(marker);
		planeMarkers[plane.GameObject] = marker;
	}

	private void LateUpdate()
	{
		foreach (var pair in planeMarkers)
		{
			if (pair.Key != null)
			{
				SetPosMarker(
					pair.Value,
					pair.Key.transform.position + markerPlaneOffset);
			}
		}

		if (crossMarker == null ||
			BattleManager.Instance == null ||
			BattleManager.Instance.HostPlane.GameObject == null)
		{
			return;
		}

		Transform planeTransform =
			BattleManager.Instance.HostPlane.GameObject.transform;

		SetPosMarker(
			crossMarker,
			planeTransform.position +
			planeTransform.forward * maxCrossDistance);
	}

	private void SetPosMarker(VisualElement marker, Vector3 position)
	{
		Vector3 screenPos = Camera.main.WorldToScreenPoint(position);

		if (screenPos.z <= 0)
		{
			marker.style.display = DisplayStyle.None;
			return;
		}

		marker.style.display = DisplayStyle.Flex;

		Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(
			marker.panel,
			new Vector2(screenPos.x, screenPos.y));

		Vector2 localPos = marker.parent.WorldToLocal(
			new Vector2(
				panelPos.x,
				marker.panel.visualTree.layout.height - panelPos.y));

		Vector2 markerSize = marker.layout.size;

		marker.style.left = localPos.x - markerSize.x * 0.5f;
		marker.style.top = localPos.y - markerSize.y * 0.5f;
	}

	private void Update()
	{
		foreach (var label in messageLabels.Keys.ToArray())
		{
			messageLabels[label] -= Time.unscaledDeltaTime;

			if (messageLabels[label] <= 0)
			{
				label.RemoveFromHierarchy();
				messageLabels.Remove(label);
			}
		}

		if (!updatedFPS)
		{
			updatedFPS = true;
			Invoke(nameof(UpdateFPS), 1f);
		}

		if (!updatedInfo)
		{
			updatedInfo = true;
			Invoke(nameof(UpdateInfo), 0.2f);
		}
	}

	private void UpdateInfo()
	{
		if (BattleManager.Instance && BattleManager.Instance.HostPlane.GameObject != null)
		{
			speed.text = Mathf.Round(
				hostRigidBody.linearVelocity.magnitude * Utils.MS2KMH
			).ToString();

			altitude.text = Mathf.Round(
				BattleManager.Instance.HostPlane.GameObject
					.transform.position.y
			).ToString();
			
		}

		updatedInfo = false;
	}

	private void UpdateFPS()
	{
		if (Time.unscaledDeltaTime > 0f)
		{
			fpsLabel.text = Mathf.Round(
				1f / Time.unscaledDeltaTime
			).ToString();
		}

		updatedFPS = false;
	}

	private void OnDisable()
	{
		Utils.SetCursorVisible(true);
	}
}