using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Unity.Properties;
using System.Collections.Generic;
using System.Linq;


public class PlayerHUD : MonoBehaviour
{
	static class UIElementNames
	{
		public const string Circle = "circle";
		public const string Markers = "markers";
		public const string FPS = "fps";
		public const string Speed = "speed";
		public const string Altitude = "altitude";
		public const string Missiles = "missiles";
		public const string Team1 = "team1";
		public const string Team2 = "team2";
	}

	[SerializeField]
	private float maxCrossDistance = 3000f;
	[SerializeField]
	private float crossMarkerSize = 1;
	[SerializeField] 
	private VectorImage crossAsset;
	[SerializeField]
	private Vector3 markerPlaneOffset = Vector3.zero;
	[SerializeField]
	private Color markerFriendColor = Color.blue;
	[SerializeField]
	private Color markerEnemyColor = Color.red;

	VisualElement m_visualTree;
	VisualElement m_markers;
	VisualElement m_team1;
	VisualElement m_team2;
	Label m_speed;
	Label m_altitude;
	Label m_missiles;
	Label m_fpsLabel;
	Dictionary<GameObject, VisualElement> planeMarkers = new Dictionary<GameObject, VisualElement>();
	Dictionary<int, Label> playerLabels = new Dictionary<int, Label>();
	VisualElement crossMarker;
	Rigidbody hostRigidBody;

	bool updatedFPS = false;
	bool updatedInfo = false;

	void Start()
	{
		LoadLevelManager.Instance.levelLoaded += LevelLoaded;
		LoadLevelManager.Instance.levelUnloads += LevelUnloads;
		GameSettings.Instance.pauseChanged += PauseChanged;
		GameSettings.Instance.isFinishedChanged += PauseChanged;
		GameSettings.Instance.gameStateChanged += GameStateChanged;
	}

	void PauseChanged(bool state)
	{
		enabled = !state;

		if (enabled && GameSettings.Instance.GameState == GlobalGameState.InGame)
		{
			Utils.SetCursorVisible(false);
		}
	}

	void GameStateChanged(GlobalGameState state)
	{
		if (state == GlobalGameState.InGame)
		{
			Utils.SetCursorVisible(false);
		}
	}

	void LevelLoaded()
	{
		BattleManager.Instance.destructed += PlaneDestructed;
		BattleManager.Instance.planeSpawned += PlaneSpawned;
		BattleManager.Instance.playerAdded += PlayerAdded;
	}

	void LevelUnloads()
	{
		m_team1.Clear();
		m_team2.Clear();
		m_markers.Clear();
		planeMarkers.Clear();
		playerLabels.Clear();
		crossMarker = null;
	}

	void PlaneDestructed(AirplaneInfo plane, AirplaneInfo otherPlane)
	{
		if (plane.Player.Id == BattleManager.Instance.HostPlayer.Id)
		{
			crossMarker.RemoveFromHierarchy();
			crossMarker = null;
		}
		else
		{
			planeMarkers.Remove(plane.GameObject);
		}
	}

	void PlayerAdded(PlayerMatch player)
	{
		Debug.Log($"PlayerHUD: add player {player.Player.Name}");

		bool isFriend = player.TeamId == BattleManager.Instance.HostPlayer.TeamId;

		Label nameLabel = new Label(player.Player.Name.ToString());
		nameLabel.style.paddingBottom = 0;
		nameLabel.style.paddingTop = 0;
		nameLabel.style.color = Color.white;
		VisualElement teamElement = isFriend ? m_team1 : m_team2;
		teamElement.Add(nameLabel);
		playerLabels[player.Id] = nameLabel;
	}

	void PlaneSpawned(AirplaneInfo plane)
	{
		

		if (plane.Player.Id != BattleManager.Instance.HostPlayer.Id)
		{
			bool isFriend = plane.Owning.Team == BattleManager.Instance.HostPlayer.TeamId;

			Label marker = new Label(plane.Player.Player.Name.ToString());
			marker.style.position = Position.Absolute;
			marker.style.width = StyleKeyword.Auto;
			marker.style.height = StyleKeyword.Auto;
			marker.style.whiteSpace = WhiteSpace.NoWrap;
			marker.style.color = isFriend ? markerFriendColor : markerEnemyColor;
			marker.pickingMode = PickingMode.Ignore;
			m_markers.Add(marker);
			planeMarkers[plane.GameObject] = marker;
		}
		else
		{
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
				m_markers.Add(crossMarker);
			}
			

			hostRigidBody = plane.GameObject.GetComponent<Rigidbody>();
		}
	}

	void OnEnable()
	{
		m_visualTree = GetComponent<UIDocument>().rootVisualElement;

		m_visualTree.ClearBindings();
		m_visualTree.SetBinding("style.display", new DataBinding
		{
			dataSource = GameSettings.Instance,
			dataSourcePath = new PropertyPath(GameSettings.PlayerHUDStylePropertyName),
			bindingMode = BindingMode.ToTarget,
		});

		m_markers = m_visualTree.Q<VisualElement>(UIElementNames.Markers);
		m_fpsLabel = m_visualTree.Q<Label>(UIElementNames.FPS);
		m_speed = m_visualTree.Q<Label>(UIElementNames.Speed);
		m_altitude = m_visualTree.Q<Label>(UIElementNames.Altitude);
		m_missiles = m_visualTree.Q<Label>(UIElementNames.Missiles);

		m_team1 = m_visualTree.Q<VisualElement>(UIElementNames.Team1);
		m_team2 = m_visualTree.Q<VisualElement>(UIElementNames.Team2);
	}

	void OnDisable()
	{
		Utils.SetCursorVisible(true);
	}

	void SetPosMarker(VisualElement marker, Vector3 position)
	{
		if (Camera.main == null)
		{
			return;
		}

		Vector3 screenPos = Camera.main.WorldToScreenPoint(position);

		if (screenPos.z <= 0)
		{
			marker.style.display = DisplayStyle.None;
			return;
		}

		marker.style.display = DisplayStyle.Flex;

		Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(
			marker.panel,
			new Vector2(screenPos.x, screenPos.y)
		);

		Vector2 localPos = marker.parent.WorldToLocal(
			new Vector2(panelPos.x, marker.panel.visualTree.layout.height - panelPos.y)
		);

		Vector2 markerSize = marker.layout.size;

		marker.style.left = localPos.x - markerSize.x * 0.5f;
		marker.style.top  = localPos.y - markerSize.y * 0.5f;
	}

	void LateUpdate()
	{
		foreach (var (planeObject, marker) in planeMarkers)
		{
			SetPosMarker(marker, planeObject.transform.position + markerPlaneOffset);
		}
		
		if (crossMarker != null)
		{
			Transform transformPlane = BattleManager.Instance.HostPlane.GameObject.transform;
			SetPosMarker(
				crossMarker, 
				transformPlane.position + transformPlane.forward * maxCrossDistance);
		}
		
	}

	void Update()
	{
		if (!updatedFPS)
		{
			updatedFPS = true;
			Invoke("UpdateFPS", 1f);
		}

		if (!updatedInfo)
		{
			updatedInfo = true;
			Invoke("UpdateInfo", 0.2f);
		}
	}

	void UpdateInfo()
	{
		if (BattleManager.Instance && BattleManager.Instance.HostPlane.GameObject != null)
		{
			m_speed.text = Mathf.Round(hostRigidBody.linearVelocity.magnitude * Utils.MS2KMH).ToString();
			m_altitude.text = Mathf.Round(BattleManager.Instance.HostPlane.GameObject.transform.position.y).ToString();
		}

		updatedInfo = false;
	}

	void UpdateFPS()
	{
		m_fpsLabel.text = Mathf.Round(1f / Time.unscaledDeltaTime).ToString();

		updatedFPS = false;
	}
}
