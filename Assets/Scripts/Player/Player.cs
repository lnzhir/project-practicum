using UnityEngine;
using System;
using Unity.Collections;
using Unity.Netcode;


// public class Player
// {
//    public ulong Id { get; set; }
// 	public string Name { get; set; }
// }

// public class PlayerMatch
// {
// 	public Player Player { get; set; }
// 	public int TeamId { get; set; }
// 	public int Kills { get; set; }
// 	public int Death { get; set; }
// 	public Transform LastSpawnPoint { get; set; }
// }


public struct Player : INetworkSerializable, IEquatable<Player>
{
   public ulong Id;
	public FixedString64Bytes Name;

	public void NetworkSerialize<T>(BufferSerializer<T> serializer)
		where T : IReaderWriter
	{
		serializer.SerializeValue(ref Id);
		serializer.SerializeValue(ref Name);
	}

	public bool Equals(Player other) =>
      Id == other.Id;
}

public struct PlayerMatch : INetworkSerializable, IEquatable<PlayerMatch>
{
	public int Id;
	public Player Player;
	public int TeamId;
	public int Kills;
	public int Death;

	public void NetworkSerialize<T>(BufferSerializer<T> serializer)
		where T : IReaderWriter
	{
		serializer.SerializeValue(ref Id);
		serializer.SerializeValue(ref Player);
		serializer.SerializeValue(ref TeamId);
		serializer.SerializeValue(ref Kills);
		serializer.SerializeValue(ref Death);
	}

	public bool Equals(PlayerMatch other) =>
      Id == other.Id && TeamId == other.TeamId && Kills == other.Kills && Death == other.Death;
}