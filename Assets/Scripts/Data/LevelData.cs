using System.Collections;
using System.Collections.Generic;
using Unity.VectorGraphics;
using UnityEngine;
using Unity.Collections;
using Unity.Netcode;

[CreateAssetMenu(fileName = "NewLevelData", menuName = "Level Data")]
public class LevelData : ScriptableObject {
	[SerializeField]
	private int id;
	[SerializeField]
	private string title;
    [SerializeField]
	private string levelSceneName;
	[SerializeField]
	private string mapSceneName;

	public int Id { get { return id; } set { id = value; } }
	public string Title { get { return title; } set { title = value; } }
   public string LevelSceneName { get { return levelSceneName; } set { levelSceneName = value; } }
	public string MapSceneName { get { return mapSceneName; } set { mapSceneName = value; } }
}


public struct LevelDataNet : INetworkSerializable
{
	public FixedString64Bytes Title;
	public FixedString64Bytes LevelSceneName;
	public FixedString64Bytes MapSceneName;

	public void NetworkSerialize<T>(BufferSerializer<T> serializer)
		where T : IReaderWriter
	{
		serializer.SerializeValue(ref Title);
		serializer.SerializeValue(ref LevelSceneName);
		serializer.SerializeValue(ref MapSceneName);
	}
}