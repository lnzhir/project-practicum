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

	// Оставлено для совместимости с остальным проектом.
	// Если NetworkManager запущен, сцены всё равно загружаются сетевым способом.
	public bool IsLocal { get; set; } = true;

	public bool LevelIsLoaded { get; private set; }

	private LevelData currentLevel;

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
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneUnloaded -= OnSceneUnloaded;

		SceneManager.sceneLoaded += OnSceneLoaded;
		SceneManager.sceneUnloaded += OnSceneUnloaded;
	}

	private void OnDisable()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneUnloaded -= OnSceneUnloaded;
	}

	private void ClientConnected(ulong clientId)
	{
		if (!IsServer)
			return;

		if (clientId == NetworkManager.Singleton.LocalClientId)
			return;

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
			GameSettings.Instance.MainMenuState =
				MainMenuState.MainMenuScreen;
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
		if (!IsServer || currentLevel == null)
			return;

		// Этот callback срабатывает после сетевой загрузки базовой сцены.
		if (sceneName != currentLevel.LevelSceneName)
			return;

		NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -=
			OnLoadEventCompleted;

		SceneEventProgressStatus status =
			NetworkManager.Singleton.SceneManager.LoadScene(
				currentLevel.MapSceneName,
				LoadSceneMode.Additive);

		if (status != SceneEventProgressStatus.Started)
		{
			Debug.LogError(
				$"Не удалось начать сетевую загрузку сцены " +
				$"'{currentLevel.MapSceneName}'. Статус: {status}");
		}
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		Debug.Log($"Сцена загружена: {scene.name}");

		if (scene.name == menuSceneName)
			LevelIsLoaded = false;

		if (currentLevel == null)
			return;

		if (scene.name == currentLevel.LevelSceneName)
			SceneManager.SetActiveScene(scene);

		if (scene.name == currentLevel.MapSceneName)
			LevelLoadedInvoke();
	}

	private void OnSceneUnloaded(Scene scene)
	{
		Debug.Log($"Сцена выгружена: {scene.name}");
	}

	public void LevelLoadedInvoke()
	{
		if (LevelIsLoaded)
			return;

		LevelIsLoaded = true;

		GameSettings.Instance.GameState = GlobalGameState.InGame;
		GameSettings.Instance.IsPauseMenuOpen = false;
		GameSettings.Instance.IsFinished = false;

		levelLoaded?.Invoke();
	}

	private async Task UnLoadLevelAsync()
	{
		if (currentLevel == null)
			return;

		levelUnloads?.Invoke();

		Scene mapScene = SceneManager.GetSceneByName(currentLevel.MapSceneName);
		Scene levelScene = SceneManager.GetSceneByName(currentLevel.LevelSceneName);

		if (IsNetworkSession)
		{
			// В сетевой игре выгрузку запускает только сервер.
			if (!IsServer)
			{
				LevelIsLoaded = false;
				return;
			}

			if (mapScene.IsValid() && mapScene.isLoaded)
			{
				NetworkManager.Singleton.SceneManager.UnloadScene(mapScene);
			}

			if (levelScene.IsValid() && levelScene.isLoaded)
			{
				NetworkManager.Singleton.SceneManager.UnloadScene(levelScene);
			}
		}
		else
		{
			if (mapScene.IsValid() && mapScene.isLoaded)
				await SceneManager.UnloadSceneAsync(mapScene);

			if (levelScene.IsValid() && levelScene.isLoaded)
				await SceneManager.UnloadSceneAsync(levelScene);
		}

		LevelIsLoaded = false;
	}

	public async void UnLoadLevel()
	{
		GameSettings.Instance.GameState = GlobalGameState.Loading;

		await UnLoadLevelAsync();

		// В сетевой игре меню у клиентов и сервера уже может быть загружено.
		Scene menuScene = SceneManager.GetSceneByName(menuSceneName);

		if (!menuScene.IsValid() || !menuScene.isLoaded)
			LoadMenuScene();
	}

	public void ReloadLevel()
	{
		if (currentLevel != null)
			LoadLevel(currentLevel);
		else
			Debug.LogWarning("Нельзя перезагрузить уровень: currentLevel не задан.");
	}

	public async void LoadLevel(LevelData levelData)
	{
		if (levelData == null)
		{
			Debug.LogError("Нельзя загрузить уровень: levelData равен null.");
			return;
		}

		GameSettings.Instance.GameState = GlobalGameState.Loading;

		try
		{
			await UnLoadLevelAsync();

			Scene menuScene = SceneManager.GetSceneByName(menuSceneName);

			if (menuScene.IsValid() && menuScene.isLoaded)
				await SceneManager.UnloadSceneAsync(menuScene);

			currentLevel = levelData;
			LevelIsLoaded = false;

			if (IsNetworkSession)
			{
				// Клиенты не запускают загрузку игровых сцен самостоятельно.
				// Сцены загружает сервер, NGO передаёт их клиентам.
				if (!IsServer)
					return;

				NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -=
					OnLoadEventCompleted;

				NetworkManager.Singleton.SceneManager.OnLoadEventCompleted +=
					OnLoadEventCompleted;

				SceneEventProgressStatus status =
					NetworkManager.Singleton.SceneManager.LoadScene(
						levelData.LevelSceneName,
						LoadSceneMode.Additive);

				if (status != SceneEventProgressStatus.Started)
				{
					NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -=
						OnLoadEventCompleted;

					Debug.LogError(
						$"Не удалось начать сетевую загрузку сцены " +
						$"'{levelData.LevelSceneName}'. Статус: {status}");
				}
			}
			else
			{
				await SceneManager.LoadSceneAsync(
					levelData.LevelSceneName,
					LoadSceneMode.Additive);

				await SceneManager.LoadSceneAsync(
					levelData.MapSceneName,
					LoadSceneMode.Additive);
			}
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}
}