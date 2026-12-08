using UnityEngine;
using UnityEngine.UIElements;
using Unity.Properties;

public class ResultScreen : MonoBehaviour
{
	static class UIElementNames
	{
		public const string Result = "result";
		public const string MatchCountdown = "matchCountdown";
		public const string ExitButton = "exitButton";
	}

   VisualElement m_visualTree;
	Label m_result;
	Label m_matchCountdown;
	Button m_exitButton;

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
	}

	static void OnExitPressed()
	{
		LoadLevelManager.Instance.UnLoadLevel();
	}
}
