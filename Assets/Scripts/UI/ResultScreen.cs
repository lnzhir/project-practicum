using UnityEngine;
using UnityEngine.UIElements;
using Unity.Properties;
using System.Collections.Generic;
using System;

public class ResultScreen : MonoBehaviour
{
	static class UIElementNames
	{
		public const string Result = "result";
		public const string MatchCountdown = "matchCountdown";
		public const string ExitButton = "exitButton";
		public const string LeftTeam = "leftTeam";
		public const string RightTeam = "rightTeam";

		public const string Kills = "kills";
		public const string Deaths = "kills";
		public const string PlayerName = "playerName";
	}

	[SerializeField]  
	private VisualTreeAsset uxmlLeftPlayerCard;
	[SerializeField]  
	private VisualTreeAsset uxmlRightPlayerCard;
	[SerializeField]  
	private VisualTreeAsset uxmlHostPlayerCard;

   VisualElement m_visualTree;
	Label m_result;
	Label m_matchCountdown;
	Button m_exitButton;
	VisualElement m_leftTeam;
	VisualElement m_rightTeam;
	readonly string[] battleResultsStr =
	{
		"Победа",
		"Поражение",
		"Ничья"
	};
	
	void Start()
	{
		//LoadLevelManager.Instance.levelLoaded -= LevelLoaded;

		GameSettings.Instance.gameScreenStateChanged += GameScreenStateChanged;
	}

	void OnEnable()
	{
		m_visualTree = GetComponent<UIDocument>().rootVisualElement;

		m_visualTree.ClearBindings();
		m_visualTree.SetBinding("style.display", new DataBinding
		{
			dataSource = GameSettings.Instance,
			dataSourcePath = new PropertyPath(GameSettings.BattleResultStylePropertyName),
			bindingMode = BindingMode.ToTarget,
		});

		m_result = m_visualTree.Q<Label>(UIElementNames.Result);
		m_matchCountdown = m_visualTree.Q<Label>(UIElementNames.MatchCountdown);

		m_exitButton = m_visualTree.Q<Button>(UIElementNames.ExitButton);
		m_exitButton.clicked += OnExitPressed;

		m_leftTeam = m_visualTree.Q<VisualElement>(UIElementNames.LeftTeam);
		m_rightTeam = m_visualTree.Q<VisualElement>(UIElementNames.RightTeam);
	}

	private void OnExitPressed()
	{
		ConnectionManager.Instance.Shutdown();
	}

	private void GameScreenStateChanged(GameScreenState state)
	{
		if (GameSettings.Instance.GameState == GlobalGameState.InGame && state == GameScreenState.ResultScreen && BattleManager.Instance)
		{
			m_leftTeam.Clear();
			m_rightTeam.Clear();

			m_result.text = battleResultsStr[(int)GameSettings.Instance.BattleResult];

			foreach (var playerMatch in BattleManager.Instance.Players)
			{
				bool isFriend = BattleManager.Instance.HostPlayer.TeamId == playerMatch.TeamId;
				VisualElement playerCard = null;

				if (isFriend)
				{
					playerCard = playerMatch.Id == BattleManager.Instance.HostPlayer.Id ? 
						uxmlHostPlayerCard.CloneTree() : uxmlLeftPlayerCard.CloneTree();

					m_leftTeam.Add(playerCard);
				}
				else
				{
					playerCard = uxmlRightPlayerCard.CloneTree();
					m_rightTeam.Add(playerCard);
				}

				Label nameLabel = playerCard.Q<Label>(UIElementNames.PlayerName);
				nameLabel.text = playerMatch.Player.Name.ToString();

				Label killsLabel = playerCard.Q<Label>(UIElementNames.Kills);
				killsLabel.text = playerMatch.Kills.ToString();

				Label deathsLabel = playerCard.Q<Label>(UIElementNames.Deaths);
				deathsLabel.text = playerMatch.Death.ToString();
			}
		}
	}
}
