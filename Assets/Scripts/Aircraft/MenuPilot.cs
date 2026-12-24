using UnityEngine;

public class MenuPilot : MonoBehaviour
{
	[SerializeField]
	float speed = 200;
	[SerializeField]
	float maxDistance = 1000;
	[SerializeField]
	float assumption = 50;

	Rigidbody rb;
	Vector3 spawnPos;

	// Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		rb = GetComponent<Rigidbody>();
		rb.AddForce(transform.forward * speed, ForceMode.VelocityChange);

		spawnPos = transform.position;
	}

	// Update is called once per frame
	void FixedUpdate()
	{
		float dist = Vector3.Distance(transform.position, spawnPos);
		float offset = maxDistance - dist;

		if (Mathf.Abs(offset) < assumption)
		{
			transform.position = Vector3.MoveTowards(spawnPos, transform.position, -offset);
		}
	}
}
