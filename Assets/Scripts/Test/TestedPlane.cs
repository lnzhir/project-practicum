using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class TestedPlane : MonoBehaviour
{
	[SerializeField]
	int seed = 0;
	[SerializeField]
	int bodyType = 0;

	AircraftPhysics aircraftPhysics;
	Rigidbody rb;
	LargeLaser.Plane currentPlane;

	// Start is called once before the first execution of Update after the MonoBehaviour is created
	void Awake()
	{
		aircraftPhysics = GetComponent<AircraftPhysics>();
		rb = GetComponent<Rigidbody>();
		
		currentPlane = LargeLaser.Plane.Create(new LargeLaser.PlaneInit()
        {
			Seed = seed,
			BodyConfiguration = (LargeLaser.Plane.BodyConfiguration)bodyType
        });
		currentPlane.transform.SetParent(transform);
		currentPlane.transform.localPosition = Vector3.zero;
		currentPlane.transform.localRotation = Quaternion.identity;

		// генерация коллайдера

		MeshFilter meshFilter = GetComponentsInChildren<MeshFilter>().First(x => x.name == "Plane");
		var calc = new GK.ConvexHullCalculator();
		var verts = new List<Vector3>();
		var tris = new List<int>();
		var normals = new List<Vector3>();
		calc.GenerateHull(meshFilter.sharedMesh.vertices.ToList(), true, ref verts, ref tris, ref normals);

		var mesh = new Mesh();
		mesh.SetVertices(verts);
		mesh.SetTriangles(tris, 0);
		mesh.SetNormals(normals);

		MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
		meshCollider.convex = true;
		meshCollider.sharedMesh = mesh;

		//aircraftPhysics.SetThrustPercent(1);
	}

	 // Update is called once per frame
	void FixedUpdate()
	{
	}
}
