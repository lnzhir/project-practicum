using UnityEngine;

[CreateAssetMenu(fileName = "NewMissileAirData", menuName = "MissileAir Data")]
public class MissileAirData : ScriptableObject {
	[SerializeField]
	private float conusHalfAngle = 15f;
	[SerializeField]
	private float conusRange = 1000f;
	[SerializeField]
	private float detonateRadius = 20f;
	[SerializeField]
	private float turnSpeed = 1f;

	public float ConusHalfAngle { get => conusHalfAngle; }
	public float ConusRange { get => conusRange; }
	public float DetonateRadius { get => detonateRadius; }
	public float TurnSpeed { get => turnSpeed; }
}
