using UnityEngine;
using Unity.Netcode;

public class Missile : Bullet
{
	[SerializeField]
	protected MissileData missileData;
	[SerializeField] 
	protected LayerMask targetLayers;

	protected Rigidbody rb;
	protected bool launched = false;
	protected bool isThrust = false;
	protected Vector3 spawnPos;

	public override float Damage { get => missileData.Damage; set {} }

	// Start is called once before the first execution of Update after the MonoBehaviour is created
	protected void Awake()
	{
		rb = GetComponent<Rigidbody>();
	}

	public void Launch()
	{
		if (missileData.ThrustDelay == 0)
		{
			_Launch();
		} 
		else
		{
			Invoke("_Launch", missileData.ThrustDelay);
		}
		
	}

	public void _Launch()
	{
		spawnPos = transform.position;
		rb.isKinematic = false;
		launched = true;
		isThrust = true;

		if (missileData.ForceDown > 0)
		{
			rb.AddRelativeForce(0, -missileData.ForceDown, 0);
		}

		if (ParentInfo.Rigidbody)
		{
			rb.linearVelocity += ParentInfo.Rigidbody.linearVelocity;
		}

		InstantiateTrailRpc();

		Invoke("UnLaunch", missileData.ThrustTime);
	}

	[Rpc(SendTo.Everyone)]
	private void InstantiateTrailRpc()
	{
		var trail = Instantiate(missileData.TrailPrefab, transform);
		trail.transform.localPosition = Vector3.zero;
	}

	protected void UnLaunch()
	{
		isThrust = false;
	}

	protected void Detonate()
	{
		// смотрим кто попал под взрыв
		Collider[] colliders = Physics.OverlapSphere(transform.position, missileData.ExplosionRadius);
		foreach (Collider hit in colliders)
		{
			Debug.Log($"rocket hit {hit.name}");

			// проверяем объект - целевой, если да, то смотрим разрушаемый ли он
			if ((targetLayers & (1 << hit.gameObject.layer)) != 0)
			{
				Destructable destructable = hit.gameObject.GetComponent<Destructable>();
				if (destructable)
				{
					destructable.Hit(ParentInfo.Owning, Damage - Damage*(int)(Vector3.Distance(transform.position, hit.transform.position)/missileData.ExplosionRadius));
				}
			}

			// сообщаем объекту силу от взрыва
			Rigidbody rb = hit.GetComponent<Rigidbody>();
			if (rb != null)
			{
				rb.AddExplosionForce(missileData.ExplosionForce, transform.position, missileData.ExplosionRadius, 0.0f, ForceMode.Impulse);
			}
		}

		// эффект взрыва
		if (missileData.ExplosionEffectPrefab)
		{
			GameObject effect = Instantiate (
				missileData.ExplosionEffectPrefab, 
				transform.position,
				transform.rotation
			);
			
			foreach (Transform child in effect.GetComponentsInChildren<Transform>())
			{
				child.localScale *= missileData.ExplosionRadius;
			}
		}
		
		Destroy(gameObject);
	}

	protected virtual void FixedUpdate()
	{
		if (launched)
		{
			if (Vector3.Distance (spawnPos, transform.position) > missileData.MaxDistance) {
				Detonate();
			}

			float distance = rb.linearVelocity.magnitude * Time.fixedDeltaTime;

			// проверка столкновения
			if (Physics.Raycast(
				transform.position, 
				rb.linearVelocity.normalized, 
				out RaycastHit hit,
				distance) && hit.collider.gameObject != ParentInfo.Instance
			) {
				transform.position = hit.point;

				Detonate();
			}

			if (isThrust)
			{
				rb.AddForce(transform.forward * missileData.ThrustForse);
			}
		}
	}
}
