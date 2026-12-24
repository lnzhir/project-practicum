using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class LoadLevelManager : SingletonNetworkPersistent<LoadLevelManager>
{
	[SerializeField] public string mainSceneName = "main";
	[SerializeField] public string menuSceneName = "menuScene";

	public event Action levelLoaded;
	public event Action levelUnloads;
	public event Action levelUnloaded;

	// Оставлено для совместимости с остальным проектом.
	// Если NetworkManager запущен, сцены всё равно загружаются сетевым способом.
	public bool IsLocal { get; set; } = true;

	public bool LevelIsLoaded { get; private set; }

	private LevelData currentLevel;
	private LevelData currentLevel2;

	private bool IsNetworkSession =>
		NetworkManager.Singleton != null &&
		NetworkManager.Singleton.IsListening;

	private void Start()
	{
		NetworkManager.Singleton.OnClientConnectedCallback -= ClientConnected;
		NetworkManager.Singleton.OnClientConnectedCallback += ClientConnected;

		GameSettings.Instance.GameState = GlobalGameState.Loading;

		LoadMenuScene();
	}

	private void OnEnable()
	{
		SceneManager.sceneLoaded += OnSceneLoaded;
	}

	private void ClientConnected(ulong clientId)
	{
		if (IsServer && clientId != NetworkManager.Singleton.LocalClientId)
		{
			var sendParams = new ClientRpcParams
			{
				Send = new ClientRpcSendParams
				{
					TargetClientIds = new[] { clientId }
				}
			};

			SendCurrentLevelClientRpc(
				new LevelDataNet
				{
					Title = currentLevel.Title,
					LevelSceneName = currentLevel.LevelSceneName,
					MapSceneName = currentLevel.MapSceneName
				},
				sendParams);
		}
	}

	[ClientRpc]
	private void SendCurrentLevelClientRpc(
		LevelDataNet levelData,
		ClientRpcParams rpcParams = default)
	{
		currentLevel = new LevelData
		{
			Title = levelData.Title.ToString(),
			LevelSceneName = levelData.LevelSceneName.ToString(),
			MapSceneName = levelData.MapSceneName.ToString()
		};

		// Новый клиент мог получить сетевые сцены до этого RPC.
		// Если карта уже загружена, отмечаем уровень как готовый.
		Scene mapScene = SceneManager.GetSceneByName(currentLevel.MapSceneName);

		if (mapScene.IsValid() && mapScene.isLoaded)
			LevelLoadedInvoke();
	}

	private async void LoadMenuScene()
	{
		try
		{
			Scene mainScene = SceneManager.GetSceneByName(mainSceneName);

			if (mainScene.IsValid() && mainScene.isLoaded)
				SceneManager.SetActiveScene(mainScene);

			Scene menuScene = SceneManager.GetSceneByName(menuSceneName);

			if (!menuScene.IsValid() || !menuScene.isLoaded)
			{
				await SceneManager.LoadSceneAsync(
					menuSceneName,
					LoadSceneMode.Additive);
			}

			GameSettings.Instance.GameState = GlobalGameState.MainMenu;
			GameSettings.Instance.MainMenuState = MainMenuState.MainMenuScreen;
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private void OnLoadEventCompleted(
		string sceneName,
		LoadSceneMode mode,
		List<ulong> clientsCompleted,
		List<ulong> clientsTimedOut)
	{
		//Debug.Log($"OnLoadEventCompleted IsServer={IsServer} currentLevel={currentLevel==null} sceneName={sceneName}");

		if (!IsServer || currentLevel == null)
			return;

		// Этот callback срабатывает после сетевой загрузки базовой сцены.
		if (sceneName != currentLevel.LevelSceneName)
			return;

		NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -=
			OnLoadEventCompleted;

		SceneEventProgressStatus status = NetworkManager.Singleton.SceneManager.LoadScene(
			currentLevel.MapSceneName,
			LoadSceneMode.Additive
		);
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		Debug.Log($"Сцена загружена: {scene.name}");

		if (currentLevel == null)
			return;

		if ((IsServer || !IsNetworkSession) && scene.name == currentLevel.LevelSceneName)
			SceneManager.SetActiveScene(scene);

		if (scene.name == currentLevel.MapSceneName)
			LevelLoadedInvoke();
	}

	private void UnloadLevelScene(string sceneName)
	{
		Debug.Log($"Сцена выгружена: {sceneName} {currentLevel == null}");

		if (currentLevel != null)
		{
			if (sceneName == currentLevel.MapSceneName)
			{
				Scene levelScene = SceneManager.GetSceneByName(currentLevel.LevelSceneName);

				if (!UnloadScene(levelScene))
				{
					LevelUnloadedInvoke();
				}
			}
			
			if (sceneName == currentLevel.LevelSceneName)
			{
				LevelUnloadedInvoke();
			}
		}
	}

	private void OnSceneUnloaded(Scene scene)
	{
		SceneManager.sceneUnloaded -= OnSceneUnloaded;
		UnloadLevelScene(scene.name);
	}

	private void OnUnLoadEventCompleted(
		string sceneName,
		LoadSceneMode mode,
		List<ulong> clientsCompleted,
		List<ulong> clientsTimedOut)
	{
		NetworkManager.Singleton.SceneManager.OnUnloadEventCompleted -= OnUnLoadEventCompleted;
		UnloadLevelScene(sceneName);
	}

	private bool UnloadScene(Scene scene)
	{
		//Debug.Log($"Выгружаем {scene.name} {scene.IsValid()} {IsServer}");

		if (scene.IsValid())
		{
			if (IsNetworkSession)
			{
				NetworkManager.Singleton.SceneManager.OnUnloadEventCompleted += OnUnLoadEventCompleted;
				var progress = NetworkManager.Singleton.SceneManager.UnloadScene(scene);
				Debug.Log($"Прогресс {progress}");
			}
			else
			{
				SceneManager.sceneUnloaded += OnSceneUnloaded;
				SceneManager.UnloadSceneAsync(scene);
			}
			return true;
		}
		return false;
	}

	public void LevelUnloadedInvoke()
	{
		//Debug.Log("LevelUnloadedInvoke");

		currentLevel = null;
		LevelIsLoaded = false;
		levelUnloaded?.Invoke();
	}

	public void LevelLoadedInvoke()
	{
		Debug.Log("LevelLoadedInvoke");

		if (LevelIsLoaded)
			return;

		LevelIsLoaded = true;

		GameSettings.Instance.GameState = GlobalGameState.InGame;
		GameSettings.Instance.GameScreenState = GameScreenState.PlayerHUD;

		levelLoaded?.Invoke();
	}

	private async Task UnLoadLevelAsync()
	{
		//Debug.Log("UnLoadLevelAsync");

		if (currentLevel == null)
			return;

		levelUnloads?.Invoke();

		Scene mapScene = SceneManager.GetSceneByName(currentLevel.MapSceneName);
		Scene levelScene = SceneManager.GetSceneByName(currentLevel.LevelSceneName);

		Debug.Log($"{IsNetworkSession} {mapScene.IsValid()} {levelScene.IsValid()}");

		if (!UnloadScene(mapScene))
		{
			if (!UnloadScene(levelScene))
			{
				LevelUnloadedInvoke();
			}
		}
	}

	public async void UnLoadLevel()
	{
		//Debug.Log("UnLoadLevel");

		GameSettings.Instance.GameState = GlobalGameState.Loading;

		await UnLoadLevelAsync();

		LoadMenuScene();
	}

	public void ReloadLevel()
	{
		if (currentLevel != null)
			LoadLevel(currentLevel);
		else
			Debug.LogWarning("Нельзя перезагрузить уровень: currentLevel не задан.");
	}

	private async Task LoadLevelAsync()
	{
		//Debug.Log("LoadLevelAsync");

		currentLevel = currentLevel2;

		if (IsNetworkSession)
		{
			if (!IsServer)
				return;

			NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -=
				OnLoadEventCompleted;
			NetworkManager.Singleton.SceneManager.OnLoadEventCompleted +=
				OnLoadEventCompleted;

			SceneEventProgressStatus status = NetworkManager.Singleton.SceneManager.LoadScene(
				currentLevel.LevelSceneName,
				LoadSceneMode.Additive
			);
		}
		else
		{
			await SceneManager.LoadSceneAsync(
				currentLevel.LevelSceneName,
				LoadSceneMode.Additive);

			await SceneManager.LoadSceneAsync(
				currentLevel.MapSceneName,
				LoadSceneMode.Additive);
		}

		levelUnloaded -= LoadLevel_;
	}

	private void LoadLevel_()
	{
		LoadLevelAsync();
	}

	

	public async void LoadLevel(LevelData levelData)
	{
		GameSettings.Instance.GameState = GlobalGameState.Loading;

		Scene menuScene = SceneManager.GetSceneByName(menuSceneName);
		if (menuScene.IsValid())
			await SceneManager.UnloadSceneAsync(menuScene);

		currentLevel2 = levelData;

		

		if (currentLevel == null)
		{
			await LoadLevelAsync();
		}
		else
		{
			levelUnloaded -= LoadLevel_;
			levelUnloaded += LoadLevel_;
			await UnLoadLevelAsync();
		}
		
	}
}