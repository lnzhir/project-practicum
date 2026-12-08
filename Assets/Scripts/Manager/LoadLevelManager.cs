using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;

public partial class LoadLevelManager : SingletonPersistent<LoadLevelManager>
{
	[SerializeField]
	public string mainSceneName = "main";
	[SerializeField]
	public string menuSceneName = "menuScene";
	public event Action levelLoaded;
	public event Action levelUnloads;
	public bool IsLocal { get; set; } = true;
	public bool LevelIsLoaded { get; private set; } = false;
	
	LevelData currentLevel = null;

	// Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		GameSettings.Instance.GameState = GlobalGameState.Loading;
		
		LoadMenuScene();
	}

	private void OnEnable()
	{
		SceneManager.sceneLoaded += OnSceneLoaded;
		NetworkManager.Singleton.OnServerStarted += ServerStarted;
	}

	private void OnDisable()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
	}

	private void ServerStarted()
	{
		
		
	}

	private async void LoadMenuScene()
	{
		await SceneManager.LoadSceneAsync(menuSceneName, LoadSceneMode.Additive);

		GameSettings.Instance.GameState = GlobalGameState.MainMenu;
		GameSettings.Instance.MainMenuState = MainMenuState.MainMenuScreen;
	}

	private void OnLoadEventCompleted(
		string sceneName,
		LoadSceneMode mode,
		List<ulong> clientsCompleted,
		List<ulong> clientsTimedOut)
	{
		if (sceneName != currentLevel.LevelSceneName)
		{
			return;
		}

		NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;

		var status = NetworkManager.Singleton.SceneManager.LoadScene(
			currentLevel.MapSceneName,
			LoadSceneMode.Additive
		);
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		if (currentLevel != null && currentLevel.LevelSceneName == scene.name)
		{
			SceneManager.SetActiveScene(scene);
			levelLoaded?.Invoke();

			LevelIsLoaded = true;
		
			GameSettings.Instance.GameState = GlobalGameState.InGame;
			GameSettings.Instance.IsPauseMenuOpen = false;
			GameSettings.Instance.IsFinished = false;
		}
	}

	private async Task UnLoadLevel_() {
		if (currentLevel != null)
		{
			levelUnloads?.Invoke();

			Scene mapScene = SceneManager.GetSceneByName(currentLevel.MapSceneName);
			Scene levelScene = SceneManager.GetSceneByName(currentLevel.LevelSceneName);
			if (mapScene.IsValid())
			{
				if (IsLocal)
				{
					await SceneManager.UnloadSceneAsync(mapScene);
				}
				else
				{
					NetworkManager.Singleton.SceneManager.UnloadScene(mapScene);
				}
			}

			if (levelScene.IsValid())
			{
				if (IsLocal)
				{
					await SceneManager.UnloadSceneAsync(levelScene);
				}
				else
				{
					NetworkManager.Singleton.SceneManager.UnloadScene(levelScene);
				}
			}

			LevelIsLoaded = false;
		}
	}

	public async void UnLoadLevel()
	{
		GameSettings.Instance.GameState = GlobalGameState.Loading;

		await UnLoadLevel_();
		await SceneManager.LoadSceneAsync(menuSceneName, LoadSceneMode.Additive);

		SceneManager.SetActiveScene(SceneManager.GetSceneByName(mainSceneName));
		//MainCameraSingleton.Instance.enabled = true;
		GameSettings.Instance.GameState = GlobalGameState.MainMenu;
		GameSettings.Instance.MainMenuState = MainMenuState.LevelsMenuScreen;
	}

	public void ReloadLevel()
	{
		if (currentLevel != null)
		{
			LoadLevel(currentLevel);
		}
	}
	
	public async void LoadLevel(LevelData levelData)
	{
		GameSettings.Instance.GameState = GlobalGameState.Loading;

		await UnLoadLevel_();

		Scene menuScene = SceneManager.GetSceneByName(menuSceneName);
		if (menuScene.IsValid())
		{
			await SceneManager.UnloadSceneAsync(menuScene);
		}
		

		currentLevel = levelData;
		if (IsLocal)
		{
			await SceneManager.LoadSceneAsync(levelData.LevelSceneName, LoadSceneMode.Additive);
			await SceneManager.LoadSceneAsync(levelData.MapSceneName, LoadSceneMode.Additive);
		}
		else
		{
			if (NetworkManager.Singleton.IsServer)
			{
				NetworkManager.Singleton.SceneManager.LoadScene(levelData.LevelSceneName, LoadSceneMode.Additive);
				NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
			}
			
		}

		//MainCameraSingleton.Instance.enabled = false;

		
	}
}
