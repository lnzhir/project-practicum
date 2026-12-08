using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Unity.Properties;

public class ServersMenu : MonoBehaviour
{
	static class UIElementNames
	{
		public const string BackButton = "backButton";
		public const string StartButton = "startButton";
		public const string Port = "port";
		public const string Hostname = "hostname";
		public const string PlayerName = "playerName";
	}

	[SerializeField]  
	private VisualTreeAsset uxml;

	VisualElement m_visualTree;
	Button m_backButton;
	Button m_startButton;
	UnsignedIntegerField m_portField;
	TextField m_hostnameField;
	TextField m_playerNameField;

	void OnEnable()
	{
		//m_visualTree = GetComponent<UIDocument>().rootVisualElement;
		m_visualTree = uxml.CloneTree();

		m_visualTree.SetBinding("style.display", new DataBinding
		{
			dataSource = GameSettings.Instance,
			dataSourcePath = new PropertyPath(GameSettings.ServersMenuStylePropertyName),
			bindingMode = BindingMode.ToTarget,
		});

		m_backButton = m_visualTree.Q<Button>(UIElementNames.BackButton);
		m_backButton.clicked += OnPrevPressed;

		m_startButton = m_visualTree.Q<Button>(UIElementNames.StartButton);
		m_startButton.clicked += OnStartPressed;

		m_portField = m_visualTree.Q<UnsignedIntegerField>(UIElementNames.Port);
		m_hostnameField = m_visualTree.Q<TextField>(UIElementNames.Hostname);
		m_playerNameField = m_visualTree.Q<TextField>(UIElementNames.PlayerName);
	}

	void Start()
	{
		MainScreen mainScreen = GetComponent<MainScreen>();
		mainScreen.AddChild(m_visualTree);
	}

	void OnPrevPressed()
	{
		GameSettings.Instance.MainMenuState = MainMenuState.LevelsMenuScreen;
	}

	void OnStartPressed()
	{
		GameSettings.Instance.GameState = GlobalGameState.Loading;
		ConnectionManager.Instance.HostPlayer.Name = m_playerNameField.value;
		ConnectionManager.Instance.StartClient(m_hostnameField.value, (ushort)m_portField.value);
	}
}
