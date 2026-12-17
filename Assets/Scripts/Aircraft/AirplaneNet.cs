using UnityEngine;
using Unity.Netcode;

public class AirplaneNet : NetworkBehaviour
{
	Airplane airplane;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		airplane = GetComponent<Airplane>();
	}

	[ServerRpc]
	public void SetThrustPercentServerRpc(float value)
	{
	}

	[ServerRpc]
	private void FireCannonServerRpc()
	{
	}

	public void FireCannon()
	{
		FireCannonServerRpc();
	}

	[ServerRpc]
	public void FireMissileServerRpc()
	{
	}
}
