using System;
using UnityEngine;
using Unity.Netcode;

public class Owning : MonoBehaviour
{

	[SerializeField]
	private int team = 0;

	public int Team { get => team; set { team = value; } }
	
	//public Player Player { get; set; }
}

public enum TeamId
{
	Team1 = 1,
	Team2 = 2
}