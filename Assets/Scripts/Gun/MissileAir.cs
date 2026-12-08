using UnityEngine;

public class MissileAir : Missile
{
	[SerializeField]
	protected MissileAirData missileAirData;


    // Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		
	}

	// Update is called once per frame
	void Update()
	{
		
	}

	protected override void FixedUpdate()
	{
		base.FixedUpdate();

		if (launched)
		{

			float distance = rb.linearVelocity.magnitude * Time.fixedDeltaTime;

			Vector3 direction = rb.linearVelocity.sqrMagnitude > 0.01f 
				? rb.linearVelocity.normalized 
				: transform.forward;


			// поиск целей

			Collider[] hits = Physics.OverlapSphere(
				transform.position,
				missileAirData.ConusRange,
				targetLayers,
				QueryTriggerInteraction.Collide
			);

			Collider bestTarget = null;
			float bestDistance = float.MaxValue;

			foreach (Collider col in hits)
			{
				// Приближённая проверка по центру коллайдера
				Vector3 toTarget = col.bounds.center - transform.position;
				float distToTarget = toTarget.magnitude;

				if (distToTarget > missileAirData.ConusRange || distToTarget < 0.001f)
				{
					continue;
				}

				float angle = Vector3.Angle(direction, toTarget);

				if (angle <= missileAirData.ConusHalfAngle && distance < bestDistance)
				{
					bestTarget = col;
					bestDistance = distance;
				}
			}

			// поворот к найденной цели

			if (bestTarget != null)
			{
				Vector3 velocity = rb.linearVelocity;
				float speed = velocity.magnitude;

				if (speed > 0.01f)
				{
					Vector3 targetPosition = bestTarget.bounds.center;

					// Если цель движется — целимся в её примерное будущее положение.
					Rigidbody targetRb = bestTarget.attachedRigidbody;
					float timeToGo = Vector3.Distance(rb.position, targetPosition) / speed;

					if (targetRb != null)
					{
						targetPosition += targetRb.linearVelocity * timeToGo;
					}

					Vector3 r = targetPosition - rb.position;

					// Укажите реальное ускорение, действующее на ракету.
					// Для одной только гравитации используйте Physics.gravity.
					Vector3 acceleration = Physics.gravity;

					// v_aim = r/T − a*T/2
					Vector3 aimVelocity = r / timeToGo - 0.5f * acceleration * timeToGo;

					if (aimVelocity.sqrMagnitude > 0.001f)
					{
						float maxTurnRadians =
								missileAirData.TurnSpeed * Mathf.Deg2Rad * Time.fixedDeltaTime;

						Vector3 newDirection = Vector3.RotateTowards(
							velocity.normalized,
							aimVelocity.normalized,
							maxTurnRadians,
							0f
						);

						// Сохраняем модуль скорости, меняем только её направление.
						rb.linearVelocity = newDirection * speed;
						rb.MoveRotation(Quaternion.LookRotation(newDirection));
					}
				}
			}
			

			// проверка, что рядом что-то есть для уничтожения

			if (Physics.SphereCast(
				transform.position,
				missileAirData.DetonateRadius,
				direction,
				out RaycastHit hit,
				distance,
				targetLayers,
				QueryTriggerInteraction.Collide) && hit.collider.transform.root != ParentInfo.Instance.transform.root)
			{
				Detonate();
			}


		}
	}
}