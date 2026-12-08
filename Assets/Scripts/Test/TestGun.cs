using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class TestGun : MonoBehaviour
{
	[SerializeField]
	private GameObject prefab;

	MissileLauncher missileLauncher;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		missileLauncher = GetComponent<MissileLauncher>();
	}

	// Update is called once per frame
	void Update()
	{
		if (Mouse.current.leftButton.wasPressedThisFrame)
		{
			GameObject missileClone = Instantiate(prefab, transform.position, transform.rotation);
			Missile missile = missileClone.GetComponent<Missile>();
			missile.enabled = false;
			missileLauncher.Missiles.Add(missile);
			missileLauncher.Fire();
		}
	}
}
