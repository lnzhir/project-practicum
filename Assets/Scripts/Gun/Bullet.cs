using UnityEngine;
using Unity.Netcode;

public abstract class Bullet : NetworkBehaviour
{
	public virtual ParentInfo ParentInfo { get; set; }
	public virtual float Damage { get; set; }
}




public class ParentInfo
{
	public GameObject Instance { get; set; } = null;
	public Owning Owning { get; set; } = null;
	public Rigidbody Rigidbody { get; set; } = null;

	public ParentInfo()
	{
	}
}