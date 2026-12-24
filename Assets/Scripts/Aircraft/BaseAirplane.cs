using UnityEngine;

public class BaseAirplane : MonoBehaviour
{
	[SerializeField]
	int seed = 0;
	[SerializeField]
	int bodyType = 0;
	[SerializeField]
	GameObject trailPrefab;
	[SerializeField]
	GameObject enginePrefab;

	LargeLaser.IRand random;
	LargeLaser.Plane currentPlane;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
	void Start()
	{
		random = LargeLaser.Rand.Create(System.DateTime.Now.Millisecond);
		seed = random.Int();

		currentPlane = LargeLaser.Plane.Create(new LargeLaser.PlaneInit()
        {
			Seed = seed,
			BodyConfiguration = (LargeLaser.Plane.BodyConfiguration)bodyType
        });
		currentPlane.transform.SetParent(transform);
		currentPlane.transform.localPosition = Vector3.zero;
		currentPlane.transform.localRotation = Quaternion.identity;

		if (trailPrefab)
		{
			foreach(var wingTipLocator in currentPlane.WingTipLocators)
			{
				var trail = GameObject.Instantiate(trailPrefab, wingTipLocator.transform);
				trail.transform.localPosition = Vector3.zero;
			}
		}
		
		if (enginePrefab)
		{
			foreach(var engineLocator in currentPlane.EngineLocators)
			{
				var trail = GameObject.Instantiate(enginePrefab, engineLocator.transform);
				trail.transform.localPosition = Vector3.zero;
			}
		}
	}

	// Update is called once per frame
	void Update()
	{
		
	}
}
