using System;
using UnityEngine;

public abstract class NetworkBehaviour : MonoBehaviour
{
    public abstract Guid Type {get; protected set;}
    public abstract int Length {get; protected set;}
    public abstract byte[] Serialize();
    public abstract void Deserialize(byte[] bytes);
}